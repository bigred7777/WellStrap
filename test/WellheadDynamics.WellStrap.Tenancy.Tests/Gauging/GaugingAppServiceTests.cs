using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Shouldly;
using Volo.Abp;
using Volo.Abp.Authorization;
using Volo.Abp.Domain.Entities;
using Volo.Abp.Domain.Repositories;
using WellheadDynamics.WellStrap.Gauging;
using WellheadDynamics.WellStrap.Lists;
using WellheadDynamics.WellStrap.Operators;
using WellheadDynamics.WellStrap.Permissions;
using WellheadDynamics.WellStrap.Tenants;
using Xunit;

namespace WellheadDynamics.WellStrap.Tenancy.Gauging;

public class GaugingAppServiceTests : GaugingTestBase
{
    /// <summary>Two oil tanks, a water tank and a gas meter on the first battery, gauged two days ago.</summary>
    private record Site(Basics B, Guid One, Guid Two, Guid Water, Guid Gas);

    private async Task<Site> SeedSiteAsync()
    {
        var b = await SeedBasicsAsync();
        var site = new Site(
            b,
            (await AddTankAsync(b.BatteryId, "1")).Id,
            (await AddTankAsync(b.BatteryId, "2")).Id,
            (await AddTankAsync(b.BatteryId, "Water", TankProduct.Water)).Id,
            (await AddMeterAsync(b.BatteryId, "Gas sales")).Id);
        await SaveAsync(b.BatteryId, 2, x =>
        {
            x.Gauges.Add(new SaveGaugeDto { TankId = site.One, Height = 122 });
            x.Gauges.Add(new SaveGaugeDto { TankId = site.Two, Height = 96.25m });
            x.Gauges.Add(new SaveGaugeDto { TankId = site.Water, Height = 60 });
            x.Readings.Add(new SaveReadingDto { MeterId = site.Gas, Reading = 184220 });
        });
        return site;
    }

    [Fact]
    public async Task A_sheet_lists_active_tanks_and_meters_with_yesterdays_values()
    {
        var tenant = await NewTenantAsync("sheet-read");
        await InTenantAsync(tenant, async () =>
        {
            var s = await SeedSiteAsync();
            var old = await AddTankAsync(s.B.BatteryId, "3");
            await Equipment.UpdateTankAsync(s.B.BatteryId, old.Id, new SaveTankDto { Name = "3", BarrelsPerInch = 1.17m, IsActive = false });
            var batteries = GetRequiredService<IBatteriesAppService>();
            await batteries.UpdateAsync(s.B.BatteryId, new SaveBatteryDto { OperatorId = s.B.OperatorId, Name = "Arroyo Central", RouteId = s.B.RouteId });

            var sheet = await SheetAsync(s.B.BatteryId, 1);

            sheet.BatteryId.ShouldBe(s.B.BatteryId);
            sheet.BatteryName.ShouldBe("Arroyo Central");
            sheet.RouteName.ShouldBe("Route A");
            sheet.Date.ShouldBe(Day(1));
            sheet.IsClosed.ShouldBeFalse();
            sheet.CanChange.ShouldBeTrue();
            sheet.Version.ShouldNotBeNullOrEmpty();
            sheet.Tanks.Select(x => x.Name).ShouldBe(new[] { "1", "2", "Water" });
            var one = sheet.Tanks[0];
            one.Product.ShouldBe(TankProduct.Oil);
            one.BarrelsPerInch.ShouldBe(1.67m);
            one.StrapRows.ShouldBeNull();
            one.PreviousDate.ShouldBe(Day(2));
            one.PreviousHeight.ShouldBe(122);
            one.PreviousVolume.ShouldBe(203.74m);
            one.Height.ShouldBeNull();
            one.Volume.ShouldBeNull();
            var meter = sheet.Meters.Single();
            meter.Name.ShouldBe("Gas sales");
            meter.PreviousDate.ShouldBe(Day(2));
            meter.PreviousReading.ShouldBe(184220);
            meter.Reading.ShouldBeNull();
            sheet.Tickets.ShouldBeEmpty();
            sheet.Direct.ShouldBeNull();
            sheet.Production.ShouldBeNull();
            sheet.PreviousProduction.ShouldNotBeNull();
            sheet.Dispositions.Select(x => x.Name).ShouldContain("Sale");

            // The day that was gauged shows its own values, and an inactive tank only where it has a gauge.
            var gauged = await SheetAsync(s.B.BatteryId, 2);
            gauged.Tanks[1].Height.ShouldBe(96.25m);
            gauged.Tanks[1].Volume.ShouldBe(160.74m);
            gauged.Tanks[1].PreviousDate.ShouldBeNull();
            gauged.Meters.Single().Reading.ShouldBe(184220);
            gauged.Version.ShouldNotBe(sheet.Version);
        });
    }

    [Fact]
    public async Task A_sheet_gives_the_strap_table_in_force_and_keeps_an_inactive_tank_that_was_gauged()
    {
        var tenant = await NewTenantAsync("sheet-strap");
        await InTenantAsync(tenant, async () =>
        {
            var s = await SeedSiteAsync();
            await Equipment.UpdateTankAsync(s.B.BatteryId, s.One, new SaveTankDto { Name = "1", BarrelsPerInch = 1.67m, UsesStrapTable = true });
            await Equipment.SaveStrapTableAsync(s.B.BatteryId, s.One, new SaveStrapTableDto
            {
                EffectiveDate = Day(1),
                Rows = { new StrapRowDto { Height = 120, Barrels = 198, BarrelsPerInch = 1.65m } }
            });
            await Equipment.UpdateTankAsync(s.B.BatteryId, s.Two, new SaveTankDto { Name = "2", BarrelsPerInch = 1.67m, IsActive = false });

            (await SheetAsync(s.B.BatteryId, 1)).Tanks.Select(x => x.Name).ShouldBe(new[] { "1", "Water" });
            (await SheetAsync(s.B.BatteryId, 1)).Tanks[0].StrapRows!.Single().Barrels.ShouldBe(198);
            var earlier = await SheetAsync(s.B.BatteryId, 2);
            earlier.Tanks.Select(x => x.Name).ShouldBe(new[] { "1", "2", "Water" });
            earlier.Tanks[0].StrapRows.ShouldBeNull();
            earlier.Tanks[1].IsActive.ShouldBeFalse();
        });
    }

    [Fact]
    public async Task Saving_a_sheet_stores_entries_and_returns_the_days_production_with_its_parts()
    {
        var tenant = await NewTenantAsync("sheet-save");
        await InTenantAsync(tenant, async () =>
        {
            var s = await SeedSiteAsync();
            var lists = GetRequiredService<IListsAppService>();
            var sale = (await lists.GetItemsAsync(ListKind.RunTicketDisposition)).Items.Single(x => x.Name == "Sale");

            // The numbers of the entry-sheet mockup.
            var sheet = await SaveAsync(s.B.BatteryId, 1, x =>
            {
                x.Gauges.Add(new SaveGaugeDto { TankId = s.One, Height = 171 });
                x.Gauges.Add(new SaveGaugeDto { TankId = s.Two, Height = 45, SealOff = "48211", SealOn = "48367", Comments = "Hauled this morning" });
                x.Gauges.Add(new SaveGaugeDto { TankId = s.Water, Height = 84.5m });
                x.Readings.Add(new SaveReadingDto { MeterId = s.Gas, Reading = 184409 });
                x.Tickets.Add(new SaveTicketDto
                {
                    TankId = s.Two, TicketNumber = "RT-20418", OpeningHeight = 96.25m, ClosingHeight = 45, DispositionId = sale.Id,
                    BsAndW = 0.3m, Gravity = 38.4m, Temperature = 62
                });
            });

            sheet.Tanks.Select(x => x.Volume).ShouldBe(new decimal?[] { 285.57m, 75.15m, 141.12m });
            sheet.Tanks[1].Comments.ShouldBe("Hauled this morning");
            sheet.Meters.Single().Volume.ShouldBe(189);
            var ticket = sheet.Tickets.Single();
            ticket.TicketNumber.ShouldBe("RT-20418");
            ticket.Barrels.ShouldBeNull();
            ticket.ComputedBarrels.ShouldBe(85.59m);
            ticket.DispositionId.ShouldBe(sale.Id);

            var p = sheet.Production!;
            (p.OilStock, p.OilPreviousStock, p.OilTickets, p.OilMeters, p.OilDirect).ShouldBe((360.72m, 364.48m, 85.59m, 0m, 0m));
            p.Oil.ShouldBe(81.83m);
            (p.WaterStock, p.WaterPreviousStock).ShouldBe((141.12m, 100.20m));
            p.Water.ShouldBe(40.92m);
            (p.GasMeters, p.Gas).ShouldBe((189m, 189m));
            p.IsOilEstimated.ShouldBeFalse();
            (await Calculator.MatchesRebuildAsync(s.B.BatteryId)).ShouldBeTrue();

            // Reading it again gives the same sheet, and a direct entry lands on top.
            var again = await SheetAsync(s.B.BatteryId, 1);
            again.Version.ShouldBe(sheet.Version);
            again.Production!.Oil.ShouldBe(81.83m);
            var corrected = await SaveAsync(s.B.BatteryId, 1, x => x.Direct = new SaveDirectDto { Oil = -1.83m, Gas = 1, Comments = "Correction" });
            corrected.Direct!.Oil.ShouldBe(-1.83m);
            corrected.Direct.Comments.ShouldBe("Correction");
            corrected.Production!.Oil.ShouldBe(80);
            corrected.Production.Gas.ShouldBe(190);
        });
    }

    [Fact]
    public async Task Saving_only_sends_what_changed_and_leaves_other_rows_alone()
    {
        var tenant = await NewTenantAsync("sheet-partial");
        await InTenantAsync(tenant, async () =>
        {
            var s = await SeedSiteAsync();
            var gauges = GetRequiredService<IRepository<TankGauge, Guid>>();
            var before = (await gauges.GetListAsync(x => x.Date == Day(2))).ToDictionary(x => x.TankId, x => x.ConcurrencyStamp);

            var sheet = await SaveAsync(s.B.BatteryId, 2, x => x.Gauges.Add(new SaveGaugeDto { TankId = s.One, Height = 123, WaterInOil = 1.5m }));

            sheet.Tanks[0].Height.ShouldBe(123);
            sheet.Tanks[0].WaterInOil.ShouldBe(1.5m);
            sheet.Tanks[1].Height.ShouldBe(96.25m);
            sheet.Meters.Single().Reading.ShouldBe(184220);
            var after = (await gauges.GetListAsync(x => x.Date == Day(2))).ToDictionary(x => x.TankId, x => x.ConcurrencyStamp);
            after[s.One].ShouldNotBe(before[s.One]);
            after[s.Two].ShouldBe(before[s.Two]);
            after[s.Water].ShouldBe(before[s.Water]);

            // An empty save is allowed and changes nothing.
            (await SaveAsync(s.B.BatteryId, 2, _ => { })).Version.ShouldBe(sheet.Version);
        });
    }

    [Fact]
    public async Task Removing_entries_through_the_sheet_removes_them()
    {
        var tenant = await NewTenantAsync("sheet-remove");
        await InTenantAsync(tenant, async () =>
        {
            var s = await SeedSiteAsync();
            var saved = await SaveAsync(s.B.BatteryId, 1, x =>
            {
                x.Gauges.Add(new SaveGaugeDto { TankId = s.One, Height = 130 });
                x.Readings.Add(new SaveReadingDto { MeterId = s.Gas, Reading = 184400 });
                x.Tickets.Add(new SaveTicketDto { TankId = s.Two, TicketNumber = "T1", Barrels = 50 });
                x.Direct = new SaveDirectDto { Oil = 1 };
            });
            saved.Production!.Oil.ShouldBe(64.36m);

            var changed = await SaveAsync(s.B.BatteryId, 1, x =>
                x.Tickets.Add(new SaveTicketDto { Id = saved.Tickets.Single().Id, TankId = s.Two, TicketNumber = "T1", Barrels = 60 }));
            changed.Tickets.Single().Barrels.ShouldBe(60);
            changed.Production!.Oil.ShouldBe(74.36m);

            var sheet = await SaveAsync(s.B.BatteryId, 1, x =>
            {
                x.Gauges.Add(new SaveGaugeDto { TankId = s.One, Remove = true });
                x.Readings.Add(new SaveReadingDto { MeterId = s.Gas, Remove = true });
                x.Tickets.Add(new SaveTicketDto { Id = saved.Tickets.Single().Id, Remove = true });
                x.Direct = new SaveDirectDto { Remove = true };
            });

            sheet.Tanks[0].Height.ShouldBeNull();
            sheet.Meters.Single().Reading.ShouldBeNull();
            sheet.Tickets.ShouldBeEmpty();
            sheet.Direct.ShouldBeNull();
            sheet.Production.ShouldBeNull();
            (await Calculator.MatchesRebuildAsync(s.B.BatteryId)).ShouldBeTrue();
        });
    }

    [Fact]
    public async Task Saving_a_sheet_that_changed_underneath_is_refused()
    {
        var tenant = await NewTenantAsync("sheet-stale");
        Site s = null!;
        string stale = null!;
        await InTenantAsync(tenant, async () =>
        {
            s = await SeedSiteAsync();
            stale = (await SheetAsync(s.B.BatteryId, 1)).Version;

            // Someone else saves the same battery and day first.
            await SaveAsync(s.B.BatteryId, 1, x => x.Gauges.Add(new SaveGaugeDto { TankId = s.One, Height = 130 }));
        });

        var ex = await Should.ThrowAsync<BusinessException>(() => AsARequestAsync(tenant, () => Gauging.SaveSheetAsync(s.B.BatteryId, new SaveSheetDto
        {
            Date = Day(1), Version = stale,
            Gauges = { new SaveGaugeDto { TankId = s.One, Height = 100 }, new SaveGaugeDto { TankId = s.Two, Height = 100 } }
        })));
        ex.Code.ShouldBe("WellStrap:Gauging:SheetChanged");

        await InTenantAsync(tenant, async () =>
        {
            var sheet = await SheetAsync(s.B.BatteryId, 1);
            sheet.Tanks[0].Height.ShouldBe(130);
            sheet.Tanks[1].Height.ShouldBeNull();
        });
    }

    [Fact]
    public async Task One_bad_row_saves_nothing()
    {
        var tenant = await NewTenantAsync("sheet-atomic");
        Site s = null!;
        await InTenantAsync(tenant, async () => s = await SeedSiteAsync());

        foreach (var (fill, code) in new (Action<SaveSheetDto>, string)[]
                 {
                     (x => x.Gauges.Add(new SaveGaugeDto { TankId = s.Two, Height = 120.1m }), "WellStrap:Gauging:InvalidHeight"),
                     (x => x.Readings.Add(new SaveReadingDto { MeterId = s.Gas, Reading = -1 }), "WellStrap:Gauging:NegativeValue"),
                     (x => x.Tickets.Add(new SaveTicketDto { TankId = s.Two, TicketNumber = "T1" }), "WellStrap:Gauging:TicketNeedsHeightsOrBarrels"),
                     (x => x.Tickets.AddRange(new[]
                     {
                         new SaveTicketDto { TankId = s.Two, TicketNumber = "T1", Barrels = 5 },
                         new SaveTicketDto { TankId = s.Two, TicketNumber = "t1", Barrels = 6 }
                     }), "WellStrap:Gauging:TicketNumberInUse"),
                     (x => x.Gauges.Add(new SaveGaugeDto { TankId = s.One, Height = 131 }), "WellStrap:Gauging:DuplicateRow"),
                     (x => x.Gauges.Add(new SaveGaugeDto { TankId = s.Two }), "WellStrap:Gauging:InvalidHeight")
                 })
        {
            var ex = await Should.ThrowAsync<BusinessException>(() => AsARequestAsync(tenant, () => SaveAsync(s.B.BatteryId, 1, x =>
            {
                x.Gauges.Add(new SaveGaugeDto { TankId = s.One, Height = 130 });
                x.Direct = new SaveDirectDto { Oil = 5 };
                fill(x);
            })));
            ex.Code.ShouldBe(code);

            await InTenantAsync(tenant, async () =>
            {
                var sheet = await SheetAsync(s.B.BatteryId, 1);
                sheet.Tanks.ShouldAllBe(x => x.Height == null, code);
                sheet.Meters.Single().Reading.ShouldBeNull();
                sheet.Tickets.ShouldBeEmpty();
                sheet.Direct.ShouldBeNull();
                sheet.Production.ShouldBeNull();
            });
        }
    }

    [Fact]
    public async Task A_tank_of_another_battery_cannot_be_saved_on_this_sheet()
    {
        var tenant = await NewTenantAsync("sheet-other");
        await InTenantAsync(tenant, async () =>
        {
            var s = await SeedSiteAsync();
            var elsewhere = (await AddTankAsync(s.B.Battery2Id, "1")).Id;
            (await Should.ThrowAsync<BusinessException>(() => SaveAsync(
                    s.B.BatteryId, 1, x => x.Gauges.Add(new SaveGaugeDto { TankId = elsewhere, Height = 100 }))))
                .Code.ShouldBe("WellStrap:Gauging:NotInThisBattery");
        });
    }

    [Fact]
    public async Task A_closed_day_cannot_be_saved_without_the_close_permission_and_can_with_it()
    {
        var tenant = await NewTenantAsync("sheet-closed");
        await InTenantAsync(tenant, async () =>
        {
            var s = await SeedSiteAsync();
            var closing = await Gauging.CloseAsync(s.B.BatteryId, new CloseDto { ClosedThrough = Day(2) });
            closing.ClosedThrough.ShouldBe(Day(2));
            (await Equipment.GetAsync(s.B.BatteryId)).ClosedThrough.ShouldBe(Day(2));

            using (Permissions.Deny(WellStrapPermissions.Gauging.Close))
            {
                var closed = await SheetAsync(s.B.BatteryId, 2);
                closed.IsClosed.ShouldBeTrue();
                closed.ClosedThrough.ShouldBe(Day(2));
                closed.CanChange.ShouldBeFalse();
                (await SheetAsync(s.B.BatteryId, 1)).CanChange.ShouldBeTrue();

                (await Should.ThrowAsync<BusinessException>(() => SaveAsync(
                        s.B.BatteryId, 2, x => x.Gauges.Add(new SaveGaugeDto { TankId = s.One, Height = 100 }))))
                    .Code.ShouldBe("WellStrap:Gauging:PeriodClosed");
                await SaveAsync(s.B.BatteryId, 1, x => x.Gauges.Add(new SaveGaugeDto { TankId = s.One, Height = 130 }));
                await Should.ThrowAsync<AbpAuthorizationException>(() => Gauging.CloseAsync(s.B.BatteryId, new CloseDto()));
                await Should.ThrowAsync<AbpAuthorizationException>(() => Gauging.RecalculateAsync(s.B.BatteryId));
            }

            var open = await SheetAsync(s.B.BatteryId, 2);
            open.IsClosed.ShouldBeTrue();
            open.CanChange.ShouldBeTrue();
            (await SaveAsync(s.B.BatteryId, 2, x => x.Gauges.Add(new SaveGaugeDto { TankId = s.One, Height = 100 })))
                .Tanks[0].Volume.ShouldBe(167);
            (await SheetAsync(s.B.BatteryId, 1)).Production!.Oil.ShouldBe(50.1m);

            // Clearing the date opens the battery again.
            (await Gauging.CloseAsync(s.B.BatteryId, new CloseDto())).ClosedThrough.ShouldBeNull();
            (await SheetAsync(s.B.BatteryId, 2)).IsClosed.ShouldBeFalse();
        });
    }

    [Fact]
    public async Task Closing_cannot_be_dated_after_today()
    {
        var tenant = await NewTenantAsync("sheet-closefuture");
        await InTenantAsync(tenant, async () =>
        {
            var b = await SeedBasicsAsync();
            (await Should.ThrowAsync<BusinessException>(() => Gauging.CloseAsync(b.BatteryId, new CloseDto { ClosedThrough = Today.AddDays(1) })))
                .Code.ShouldBe("WellStrap:Gauging:CloseAfterToday");
            (await Gauging.CloseAsync(b.BatteryId, new CloseDto { ClosedThrough = Today })).ClosedThrough.ShouldBe(Today);
            (await Should.ThrowAsync<BusinessException>(() => SheetAsync(b.BatteryId, -1))).Code.ShouldBe("WellStrap:Gauging:FutureDate");
        });
    }

    [Fact]
    public async Task The_battery_list_shows_done_partial_and_not_started()
    {
        var tenant = await NewTenantAsync("list-states");
        await InTenantAsync(tenant, async () =>
        {
            var s = await SeedSiteAsync();
            await AddTankAsync(s.B.BatteryId, "Chemical", TankProduct.Other);
            await AddMeterAsync(s.B.BatteryId, "Check", MeterProduct.Gas, MeterCounts.NotCounted);
            var elsewhere = (await AddTankAsync(s.B.Battery2Id, "1")).Id;

            async Task<BatteryDayDto> RowAsync(int daysAgo, Guid? id = null) =>
                (await Gauging.GetBatteriesAsync(new GetGaugingBatteriesInput { Date = Day(daysAgo) })).Items.Single(x => x.Id == (id ?? s.B.BatteryId));

            var none = await RowAsync(1);
            none.State.ShouldBe(DayState.NotStarted);
            (none.Oil, none.Water, none.Gas).ShouldBe(((decimal?)null, (decimal?)null, (decimal?)null));
            (none.Required, none.Entered).ShouldBe((4, 0));

            await SaveAsync(s.B.BatteryId, 1, x => x.Gauges.Add(new SaveGaugeDto { TankId = s.One, Height = 130 }));
            var partial = await RowAsync(1);
            partial.State.ShouldBe(DayState.Partial);
            partial.Oil.ShouldBe(13.36m);
            (partial.Required, partial.Entered).ShouldBe((4, 1));

            // The "other" tank and the meter that is not counted are not needed for the day to be done.
            await SaveAsync(s.B.BatteryId, 1, x =>
            {
                x.Gauges.Add(new SaveGaugeDto { TankId = s.Two, Height = 96.25m });
                x.Gauges.Add(new SaveGaugeDto { TankId = s.Water, Height = 66 });
                x.Readings.Add(new SaveReadingDto { MeterId = s.Gas, Reading = 184409 });
                x.Tickets.Add(new SaveTicketDto { TankId = s.Two, TicketNumber = "T1", Barrels = 0 });
            });
            var done = await RowAsync(1);
            done.State.ShouldBe(DayState.Done);
            (done.Oil, done.Water, done.Gas).ShouldBe((13.36m, 10.02m, 189m));
            done.TicketCount.ShouldBe(1);
            done.IsClosed.ShouldBeFalse();
            done.OperatorName.ShouldBe("Juniper Basin Oil");

            (await RowAsync(2)).State.ShouldBe(DayState.Done);
            (await RowAsync(1, s.B.Battery2Id)).State.ShouldBe(DayState.NotStarted);

            // A ticket alone is a start. A closed battery says so. An inactive battery is left off.
            await SaveAsync(s.B.Battery2Id, 1, x => x.Tickets.Add(new SaveTicketDto { TankId = elsewhere, TicketNumber = "X", Barrels = 10 }));
            var started = await RowAsync(1, s.B.Battery2Id);
            (started.State, started.Entered, started.Oil).ShouldBe((DayState.Partial, 0, 10m));
            await Gauging.CloseAsync(s.B.BatteryId, new CloseDto { ClosedThrough = Day(1) });
            (await RowAsync(1)).IsClosed.ShouldBeTrue();
            (await RowAsync(0)).IsClosed.ShouldBeFalse();
            await GetRequiredService<IBatteriesAppService>().UpdateAsync(
                s.B.Battery2Id, new SaveBatteryDto { OperatorId = s.B.OperatorId, Name = "Bluff North", IsActive = false });
            (await Gauging.GetBatteriesAsync(new GetGaugingBatteriesInput { Date = Day(1) })).Items.Select(x => x.Name).ShouldBe(new[] { "Arroyo Central" });
        });
    }

    [Fact]
    public async Task A_direct_entry_battery_with_no_tanks_is_done_once_entered()
    {
        var tenant = await NewTenantAsync("list-direct");
        await InTenantAsync(tenant, async () =>
        {
            var b = await SeedBasicsAsync();
            async Task<BatteryDayDto> RowAsync() =>
                (await Gauging.GetBatteriesAsync(new GetGaugingBatteriesInput { Date = Day(1) })).Items.Single(x => x.Id == b.BatteryId);

            (await RowAsync()).State.ShouldBe(DayState.NotStarted);
            var sheet = await SaveAsync(b.BatteryId, 1, x => x.Direct = new SaveDirectDto { Oil = 23, Water = 5, Gas = 310 });
            sheet.Tanks.ShouldBeEmpty();
            sheet.Production!.Oil.ShouldBe(23);

            var row = await RowAsync();
            row.State.ShouldBe(DayState.Done);
            (row.Oil, row.Water, row.Gas).ShouldBe((23m, 5m, 310m));
            row.HasDirect.ShouldBeTrue();
        });
    }

    [Fact]
    public async Task The_battery_list_filters_by_route_and_text()
    {
        var tenant = await NewTenantAsync("list-filter");
        await InTenantAsync(tenant, async () =>
        {
            var b = await SeedBasicsAsync();
            var batteries = GetRequiredService<IBatteriesAppService>();
            await batteries.UpdateAsync(b.BatteryId, new SaveBatteryDto { OperatorId = b.OperatorId, Name = "Arroyo Central", RouteId = b.RouteId });
            await batteries.UpdateAsync(b.Battery2Id, new SaveBatteryDto { OperatorId = b.OperatorId, Name = "Bluff North", RouteId = b.Route2Id });
            await batteries.CreateAsync(new SaveBatteryDto { OperatorId = b.OperatorId, Name = "Old Camp" });

            async Task<string[]> NamesAsync(Guid? routeId = null, string? filter = null) =>
                (await Gauging.GetBatteriesAsync(new GetGaugingBatteriesInput { Date = Day(0), RouteId = routeId, Filter = filter }))
                .Items.Select(x => $"{x.RouteName ?? "-"}/{x.Name}").ToArray();

            // By route name, batteries without a route last; by name within a route.
            (await NamesAsync()).ShouldBe(new[] { "Route A/Arroyo Central", "Route B/Bluff North", "-/Old Camp" });
            (await NamesAsync(b.Route2Id)).ShouldBe(new[] { "Route B/Bluff North" });
            (await NamesAsync(filter: " CAMP ")).ShouldBe(new[] { "-/Old Camp" });
            (await NamesAsync(b.RouteId, "bluff")).ShouldBeEmpty();
        });
    }

    [Fact]
    public async Task Viewing_needs_the_gauging_permission_and_saving_needs_enter()
    {
        var tenant = await NewTenantAsync("sheet-perm");
        await InTenantAsync(tenant, async () =>
        {
            var s = await SeedSiteAsync();
            using (Permissions.Deny(WellStrapPermissions.Gauging.Enter))
            {
                (await SheetAsync(s.B.BatteryId, 1)).CanChange.ShouldBeFalse();
                await Should.ThrowAsync<AbpAuthorizationException>(() => Gauging.SaveSheetAsync(
                    s.B.BatteryId, new SaveSheetDto { Date = Day(1), Version = "x" }));
            }

            using (Permissions.Deny(WellStrapPermissions.Gauging.Default))
            {
                await Should.ThrowAsync<AbpAuthorizationException>(() => SheetAsync(s.B.BatteryId, 1));
                await Should.ThrowAsync<AbpAuthorizationException>(() =>
                    Gauging.GetBatteriesAsync(new GetGaugingBatteriesInput { Date = Day(1) }));
            }

            // A pumper needs neither the wells nor the setup permission to gauge.
            using (Permissions.Deny(WellStrapPermissions.Wells.Default, WellStrapPermissions.Setup, WellStrapPermissions.Gauging.Close))
            {
                await SaveAsync(s.B.BatteryId, 1, x => x.Gauges.Add(new SaveGaugeDto { TankId = s.One, Height = 130 }));
            }
        });
    }

    [Fact]
    public async Task Changing_a_factor_through_setup_recalculates_open_days()
    {
        var tenant = await NewTenantAsync("sheet-factor");
        await InTenantAsync(tenant, async () =>
        {
            var s = await SeedSiteAsync();
            await SaveAsync(s.B.BatteryId, 1, x =>
            {
                x.Gauges.Add(new SaveGaugeDto { TankId = s.One, Height = 132 });
                x.Readings.Add(new SaveReadingDto { MeterId = s.Gas, Reading = 184409 });
                x.Tickets.Add(new SaveTicketDto { TankId = s.One, TicketNumber = "T1", OpeningHeight = 20, ClosingHeight = 10 });
            });
            (await SheetAsync(s.B.BatteryId, 1)).Production!.Oil.ShouldBe(33.40m);

            // 10 inches more stock and 10 inches hauled, now at 2 barrels to the inch.
            await Equipment.UpdateTankAsync(s.B.BatteryId, s.One, new SaveTankDto { Name = "1", BarrelsPerInch = 2 });
            (await SheetAsync(s.B.BatteryId, 1)).Production!.Oil.ShouldBe(40);

            // A strap table from yesterday on: 132 inches is now 210 barrels, 122 inches the day before still 244.
            await Equipment.UpdateTankAsync(s.B.BatteryId, s.One, new SaveTankDto { Name = "1", BarrelsPerInch = 2, UsesStrapTable = true });
            var table = (await Equipment.SaveStrapTableAsync(s.B.BatteryId, s.One, new SaveStrapTableDto
            {
                EffectiveDate = Day(1),
                Rows = { new StrapRowDto { Height = 132, Barrels = 210, BarrelsPerInch = 1.5m } }
            })).Tanks.Single(x => x.Id == s.One).StrapTables.Single();
            var strapped = (await SheetAsync(s.B.BatteryId, 1)).Production!;
            (strapped.OilStock, strapped.OilPreviousStock, strapped.OilTickets, strapped.Oil).ShouldBe((210m, 244m, 15m, -19m));

            await Equipment.DeleteStrapTableAsync(s.B.BatteryId, table.Id);
            (await SheetAsync(s.B.BatteryId, 1)).Production!.Oil.ShouldBe(40);

            // What a tank holds and whether a meter counts move the figures too.
            await Equipment.UpdateTankAsync(s.B.BatteryId, s.One, new SaveTankDto { Name = "1", BarrelsPerInch = 2, Product = TankProduct.Water });
            var asWater = (await SheetAsync(s.B.BatteryId, 1)).Production!;
            (asWater.Oil, asWater.Water).ShouldBe((0m, 40m));
            await Equipment.UpdateMeterAsync(s.B.BatteryId, s.Gas, new SaveMeterDto { Name = "Gas sales", Counts = MeterCounts.NotCounted });
            (await SheetAsync(s.B.BatteryId, 1)).Production!.Gas.ShouldBe(0);
            (await Calculator.MatchesRebuildAsync(s.B.BatteryId)).ShouldBeTrue();
        });
    }

    [Fact]
    public async Task Recalculate_rebuilds_and_changes_nothing_when_all_is_well()
    {
        var tenant = await NewTenantAsync("sheet-recalc");
        await InTenantAsync(tenant, async () =>
        {
            var s = await SeedSiteAsync();
            await SaveAsync(s.B.BatteryId, 1, x => x.Gauges.Add(new SaveGaugeDto { TankId = s.One, Height = 132 }));
            (await Gauging.RecalculateAsync(s.B.BatteryId)).RowsChanged.ShouldBe(0);

            var production = GetRequiredService<IRepository<BatteryDailyProduction, Guid>>();
            await production.DeleteAsync(x => x.BatteryId == s.B.BatteryId && x.Date == Day(1), autoSave: true);
            (await Gauging.RecalculateAsync(s.B.BatteryId)).RowsChanged.ShouldBe(1);
            (await SheetAsync(s.B.BatteryId, 1)).Production!.Oil.ShouldBe(16.70m);
        });
    }

    [Theory]
    [InlineData(TenantTier.Shared)]
    [InlineData(TenantTier.Dedicated)]
    public async Task Gauging_of_one_tenant_is_invisible_to_another_on_both_tiers(TenantTier tier)
    {
        var one = await NewTenantAsync($"gauging-iso-one-{tier}".ToLowerInvariant(), tier);
        var two = await NewTenantAsync($"gauging-iso-two-{tier}".ToLowerInvariant(), tier);
        Site s = null!;
        await InTenantAsync(one, async () => s = await SeedSiteAsync());
        await InTenantAsync(two, async () =>
        {
            var b = await SeedBasicsAsync();
            var list = await Gauging.GetBatteriesAsync(new GetGaugingBatteriesInput { Date = Day(2) });
            list.Items.Select(x => x.Id).ShouldBe(new[] { b.BatteryId, b.Battery2Id }, ignoreOrder: true);
            list.Items.ShouldAllBe(x => x.State == DayState.NotStarted && x.Oil == null);
            await Should.ThrowAsync<EntityNotFoundException>(() => SheetAsync(s.B.BatteryId, 2));
            await Should.ThrowAsync<EntityNotFoundException>(() => Gauging.SaveSheetAsync(
                s.B.BatteryId, new SaveSheetDto { Date = Day(2), Version = "x" }));
            await Should.ThrowAsync<EntityNotFoundException>(() => Gauging.RecalculateAsync(s.B.BatteryId));
            await Should.ThrowAsync<EntityNotFoundException>(() => Gauging.CloseAsync(s.B.BatteryId, new CloseDto()));
        });
        await InTenantAsync(one, async () => (await SheetAsync(s.B.BatteryId, 2)).Tanks[0].Height.ShouldBe(122));
    }
}
