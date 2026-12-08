using System;
using System.Linq;
using System.Threading.Tasks;
using Shouldly;
using Volo.Abp;
using Volo.Abp.Domain.Repositories;
using WellheadDynamics.WellStrap.Gauging;
using WellheadDynamics.WellStrap.Lists;
using Xunit;

namespace WellheadDynamics.WellStrap.Tenancy.Gauging;

public class EntryManagerTests : GaugingTestBase
{
    private IRepository<TankGauge, Guid> Gauges => GetRequiredService<IRepository<TankGauge, Guid>>();
    private IRepository<RunTicket, Guid> Tickets => GetRequiredService<IRepository<RunTicket, Guid>>();

    private async Task<string> CodeAsync(Func<Task> call) => (await Should.ThrowAsync<BusinessException>(call)).Code!;

    [Fact]
    public async Task Setting_a_gauge_twice_for_a_day_keeps_one_row_with_the_later_values()
    {
        var tenant = await NewTenantAsync("entry-gauge");
        await InTenantAsync(tenant, async () =>
        {
            var b = await SeedBasicsAsync();
            var battery = await BatteryAsync(b.BatteryId);
            var tank = await TankAsync((await AddTankAsync(b.BatteryId, "1")).Id);

            await Entries.SetGaugeAsync(battery, tank, Day(2), new GaugeValues(120), false);
            var second = await Entries.SetGaugeAsync(
                battery, tank, Day(2), new GaugeValues(122.25m, 1.5m, "48211", "48367", " Regauged "), false);
            await Entries.SetGaugeAsync(battery, tank, Day(1), new GaugeValues(130), false);

            var rows = (await Gauges.GetListAsync()).OrderBy(x => x.Date).ToList();
            rows.Count.ShouldBe(2);
            rows[0].Id.ShouldBe(second.Id);
            rows[0].TankId.ShouldBe(tank.Id);
            rows[0].BatteryId.ShouldBe(battery.Id);
            rows[0].Date.ShouldBe(Day(2));
            rows[0].Height.ShouldBe(122.25m);
            rows[0].WaterInOil.ShouldBe(1.5m);
            rows[0].SealOff.ShouldBe("48211");
            rows[0].SealOn.ShouldBe("48367");
            rows[0].Comments.ShouldBe("Regauged");

            (await Entries.RemoveGaugeAsync(battery, tank, Day(2), false)).ShouldBeTrue();
            (await Entries.RemoveGaugeAsync(battery, tank, Day(2), false)).ShouldBeFalse();
            (await Gauges.GetListAsync()).Single().Date.ShouldBe(Day(1));
        });
    }

    [Fact]
    public async Task A_gauge_after_today_is_refused()
    {
        var tenant = await NewTenantAsync("entry-future");
        await InTenantAsync(tenant, async () =>
        {
            var b = await SeedBasicsAsync();
            var battery = await BatteryAsync(b.BatteryId);
            var tank = await TankAsync((await AddTankAsync(b.BatteryId, "1")).Id);
            var meter = await MeterAsync((await AddMeterAsync(b.BatteryId, "Gas sales")).Id);
            var tomorrow = Today.AddDays(1);

            (await CodeAsync(() => Entries.SetGaugeAsync(battery, tank, tomorrow, new GaugeValues(120), true)))
                .ShouldBe("WellStrap:Gauging:FutureDate");
            (await CodeAsync(() => Entries.SetReadingAsync(battery, meter, tomorrow, new ReadingValues(100), true)))
                .ShouldBe("WellStrap:Gauging:FutureDate");
            (await CodeAsync(() => Entries.SetDirectAsync(battery, tomorrow, new DirectValues(1, 1, 1), true)))
                .ShouldBe("WellStrap:Gauging:FutureDate");
            (await CodeAsync(() => Entries.SetTicketAsync(battery, tank, tomorrow, null, new TicketValues("T1", Barrels: 10), true)))
                .ShouldBe("WellStrap:Gauging:FutureDate");

            await Entries.SetGaugeAsync(battery, tank, Today, new GaugeValues(120), false);
        });
    }

    [Fact]
    public async Task A_height_off_the_quarter_inch_or_out_of_range_is_refused()
    {
        var tenant = await NewTenantAsync("entry-height");
        await InTenantAsync(tenant, async () =>
        {
            var b = await SeedBasicsAsync();
            var battery = await BatteryAsync(b.BatteryId);
            var tank = await TankAsync((await AddTankAsync(b.BatteryId, "1")).Id);

            foreach (var height in new[] { 120.1m, -0.25m, 600.25m })
            {
                (await CodeAsync(() => Entries.SetGaugeAsync(battery, tank, Day(1), new GaugeValues(height), false)))
                    .ShouldBe("WellStrap:Gauging:InvalidHeight");
            }

            (await CodeAsync(() => Entries.SetTicketAsync(
                    battery, tank, Day(1), null, new TicketValues("T1", OpeningHeight: 96.1m, ClosingHeight: 45), false)))
                .ShouldBe("WellStrap:Gauging:InvalidHeight");
            (await Gauges.GetCountAsync()).ShouldBe(0);

            await Entries.SetGaugeAsync(battery, tank, Day(1), new GaugeValues(0), false);
            await Entries.SetGaugeAsync(battery, tank, Day(2), new GaugeValues(600), false);
        });
    }

    [Fact]
    public async Task Water_in_oil_is_refused_on_a_water_tank_and_above_the_tanks_volume()
    {
        var tenant = await NewTenantAsync("entry-wio");
        await InTenantAsync(tenant, async () =>
        {
            var b = await SeedBasicsAsync();
            var battery = await BatteryAsync(b.BatteryId);
            var oil = await TankAsync((await AddTankAsync(b.BatteryId, "1")).Id);
            var water = await TankAsync((await AddTankAsync(b.BatteryId, "Water", TankProduct.Water)).Id);

            (await CodeAsync(() => Entries.SetGaugeAsync(battery, water, Day(1), new GaugeValues(60, 1), false)))
                .ShouldBe("WellStrap:Gauging:WaterInOilNotOilTank");
            (await CodeAsync(() => Entries.SetGaugeAsync(battery, oil, Day(1), new GaugeValues(60, -1), false)))
                .ShouldBe("WellStrap:Gauging:NegativeValue");

            // 60 inches at 1.67 is 100.2 barrels.
            (await CodeAsync(() => Entries.SetGaugeAsync(battery, oil, Day(1), new GaugeValues(60, 100.21m), false)))
                .ShouldBe("WellStrap:Gauging:WaterInOilAboveVolume");
            await Entries.SetGaugeAsync(battery, oil, Day(1), new GaugeValues(60, 100.2m), false);

            // With a strap table in force the limit follows the table: 60 inches is 90 barrels there.
            await Equipment.UpdateTankAsync(b.BatteryId, oil.Id, new SaveTankDto { Name = "1", BarrelsPerInch = 1.67m, UsesStrapTable = true });
            await Equipment.SaveStrapTableAsync(b.BatteryId, oil.Id, new SaveStrapTableDto
            {
                EffectiveDate = Day(30),
                Rows = { new StrapRowDto { Height = 60, Barrels = 90, BarrelsPerInch = 1.5m } }
            });
            oil = await TankAsync(oil.Id);
            (await CodeAsync(() => Entries.SetGaugeAsync(battery, oil, Day(2), new GaugeValues(60, 95), false)))
                .ShouldBe("WellStrap:Gauging:WaterInOilAboveVolume");
            await Entries.SetGaugeAsync(battery, oil, Day(40), new GaugeValues(60, 95), false);
        });
    }

    [Fact]
    public async Task An_entry_on_a_closed_day_is_refused_unless_the_caller_may_change_closed_days()
    {
        var tenant = await NewTenantAsync("entry-closed");
        await InTenantAsync(tenant, async () =>
        {
            var b = await SeedBasicsAsync();
            var battery = await BatteryAsync(b.BatteryId);
            var tank = await TankAsync((await AddTankAsync(b.BatteryId, "1")).Id);
            var meter = await MeterAsync((await AddMeterAsync(b.BatteryId, "Gas sales")).Id);
            await Entries.SetGaugeAsync(battery, tank, Day(10), new GaugeValues(100), false);
            var ticket = await Entries.SetTicketAsync(battery, tank, Day(10), null, new TicketValues("T1", Barrels: 10), false);
            battery.ClosedThrough = Day(10);

            const string closed = "WellStrap:Gauging:PeriodClosed";
            (await CodeAsync(() => Entries.SetGaugeAsync(battery, tank, Day(10), new GaugeValues(101), false))).ShouldBe(closed);
            (await CodeAsync(() => Entries.SetGaugeAsync(battery, tank, Day(11), new GaugeValues(101), false))).ShouldBe(closed);
            (await CodeAsync(() => Entries.RemoveGaugeAsync(battery, tank, Day(10), false))).ShouldBe(closed);
            (await CodeAsync(() => Entries.SetReadingAsync(battery, meter, Day(10), new ReadingValues(5), false))).ShouldBe(closed);
            (await CodeAsync(() => Entries.RemoveReadingAsync(battery, meter, Day(10), false))).ShouldBe(closed);
            (await CodeAsync(() => Entries.SetDirectAsync(battery, Day(10), new DirectValues(1, 1, 1), false))).ShouldBe(closed);
            (await CodeAsync(() => Entries.RemoveDirectAsync(battery, Day(10), false))).ShouldBe(closed);
            (await CodeAsync(() => Entries.SetTicketAsync(battery, tank, Day(10), ticket.Id, new TicketValues("T1", Barrels: 11), false)))
                .ShouldBe(closed);
            (await CodeAsync(() => Entries.RemoveTicketAsync(battery, ticket, false))).ShouldBe(closed);
            (await Gauges.GetListAsync()).Single().Height.ShouldBe(100);

            // The day after the closing date is open, and the close permission opens the rest.
            await Entries.SetGaugeAsync(battery, tank, Day(9), new GaugeValues(110), false);
            await Entries.SetGaugeAsync(battery, tank, Day(10), new GaugeValues(101), true);
            await Entries.SetReadingAsync(battery, meter, Day(10), new ReadingValues(5), true);
            await Entries.RemoveTicketAsync(battery, ticket, true);
            (await Gauges.GetListAsync()).Single(x => x.Date == Day(10)).Height.ShouldBe(101);
            (await Tickets.GetCountAsync()).ShouldBe(0);
        });
    }

    [Fact]
    public async Task A_ticket_needs_heights_or_barrels_and_closing_not_above_opening()
    {
        var tenant = await NewTenantAsync("entry-ticket");
        await InTenantAsync(tenant, async () =>
        {
            var b = await SeedBasicsAsync();
            var lists = GetRequiredService<IListsAppService>();
            var sale = (await lists.GetItemsAsync(ListKind.RunTicketDisposition)).Items.Single(x => x.Name == "Sale");
            var hauler = await lists.CreateItemAsync(new SaveListItemDto { Kind = ListKind.PurchaserTransporter, Name = "Plains Transport" });
            var battery = await BatteryAsync(b.BatteryId);
            var tank = await TankAsync((await AddTankAsync(b.BatteryId, "1")).Id);

            const string needs = "WellStrap:Gauging:TicketNeedsHeightsOrBarrels";
            (await CodeAsync(() => Entries.SetTicketAsync(battery, tank, Day(1), null, new TicketValues("T1"), false))).ShouldBe(needs);
            (await CodeAsync(() => Entries.SetTicketAsync(battery, tank, Day(1), null, new TicketValues("T1", OpeningHeight: 96), false)))
                .ShouldBe(needs);
            (await CodeAsync(() => Entries.SetTicketAsync(
                battery, tank, Day(1), null, new TicketValues("T1", OpeningHeight: 96, ClosingHeight: 45, Barrels: 85), false))).ShouldBe(needs);
            (await CodeAsync(() => Entries.SetTicketAsync(
                    battery, tank, Day(1), null, new TicketValues("T1", OpeningHeight: 45, ClosingHeight: 96), false)))
                .ShouldBe("WellStrap:Gauging:TicketClosingAboveOpening");
            (await CodeAsync(() => Entries.SetTicketAsync(battery, tank, Day(1), null, new TicketValues("T1", Barrels: -1), false)))
                .ShouldBe("WellStrap:Gauging:NegativeValue");
            (await CodeAsync(() => Entries.SetTicketAsync(battery, tank, Day(1), null, new TicketValues("T1", Barrels: 10, BsAndW: 101), false)))
                .ShouldBe("WellStrap:Gauging:BsAndWOutOfRange");
            (await CodeAsync(() => Entries.SetTicketAsync(
                    battery, tank, Day(1), null, new TicketValues("T1", Barrels: 10, DispositionId: hauler.Id), false)))
                .ShouldBe("WellStrap:Gauging:UnknownReference");
            (await Tickets.GetCountAsync()).ShouldBe(0);

            var byHeights = await Entries.SetTicketAsync(battery, tank, Day(1), null, new TicketValues(
                " RT-20418 ", OpeningHeight: 96.25m, ClosingHeight: 45, DispositionId: sale.Id, PurchaserTransporterId: hauler.Id,
                BsAndW: 0.3m, Gravity: 38.4m, Temperature: 62, SealOff: "48211", SealOn: "48367", Time: new TimeOnly(7, 40),
                Comments: "Hauled this morning"), false);
            await Entries.SetTicketAsync(battery, tank, Day(1), null, new TicketValues("RT-20419", Barrels: 85.594m), false);

            var saved = (await Tickets.GetListAsync()).OrderBy(x => x.TicketNumber).ToList();
            saved[0].Id.ShouldBe(byHeights.Id);
            saved[0].TicketNumber.ShouldBe("RT-20418");
            saved[0].OpeningHeight.ShouldBe(96.25m);
            saved[0].ClosingHeight.ShouldBe(45);
            saved[0].Barrels.ShouldBeNull();
            saved[0].DispositionId.ShouldBe(sale.Id);
            saved[0].PurchaserTransporterId.ShouldBe(hauler.Id);
            saved[0].BsAndW.ShouldBe(0.3m);
            saved[0].Gravity.ShouldBe(38.4m);
            saved[0].Temperature.ShouldBe(62);
            saved[0].Time.ShouldBe(new TimeOnly(7, 40));
            saved[0].Comments.ShouldBe("Hauled this morning");
            saved[1].Barrels.ShouldBe(85.59m);
            saved[1].OpeningHeight.ShouldBeNull();

            // A disposition or hauler on a ticket cannot be deleted from its list.
            (await CodeAsync(() => lists.DeleteItemAsync(sale.Id))).ShouldBe("WellStrap:Lists:InUse");
            (await CodeAsync(() => lists.DeleteItemAsync(hauler.Id))).ShouldBe("WellStrap:Lists:InUse");
        });
    }

    [Fact]
    public async Task What_is_stored_is_rounded_as_the_database_keeps_it_and_kept_within_what_it_can_hold()
    {
        var tenant = await NewTenantAsync("entry-rounding");
        await InTenantAsync(tenant, async () =>
        {
            var b = await SeedBasicsAsync();
            var battery = await BatteryAsync(b.BatteryId);
            var tank = await TankAsync((await AddTankAsync(b.BatteryId, "1")).Id);

            // The database keeps these to two places and one place. Rounding here means what was just saved
            // and what is read back later are the same numbers.
            var ticket = await Entries.SetTicketAsync(battery, tank, Day(1), null, new TicketValues(
                "T1", Barrels: 10, BsAndW: 0.345m, Gravity: 38.456m, Temperature: 62.04m), false);
            (ticket.BsAndW, ticket.Gravity, ticket.Temperature).ShouldBe((0.35m, 38.46m, 62.0m));

            foreach (var values in new[]
                     {
                         new TicketValues("T2", Barrels: 10, Gravity: 1000),
                         new TicketValues("T2", Barrels: 10, Gravity: -1),
                         new TicketValues("T2", Barrels: 10, Temperature: 10000),
                         new TicketValues("T2", Barrels: 10_000_000_000m)
                     })
            {
                (await CodeAsync(() => Entries.SetTicketAsync(battery, tank, Day(1), null, values, false)))
                    .ShouldBe("WellStrap:Gauging:OutOfRange");
            }

            var meter = await MeterAsync((await AddMeterAsync(b.BatteryId, "Gas sales")).Id);
            (await CodeAsync(() => Entries.SetReadingAsync(battery, meter, Day(1), new ReadingValues(100_000_000_000_000m), false)))
                .ShouldBe("WellStrap:Gauging:OutOfRange");
            (await CodeAsync(() => Entries.SetDirectAsync(battery, Day(1), new DirectValues(10_000_000_000m, 0, 0), false)))
                .ShouldBe("WellStrap:Gauging:OutOfRange");

            // A strap row and a tank's factor are rounded the same way.
            await Equipment.UpdateTankAsync(b.BatteryId, tank.Id, new SaveTankDto { Name = "1", BarrelsPerInch = 1.666666m, NominalCapacity = 500.004m });
            var table = (await Equipment.SaveStrapTableAsync(b.BatteryId, tank.Id, new SaveStrapTableDto
            {
                EffectiveDate = Day(30),
                Rows = { new StrapRowDto { Height = 12, Barrels = 19.996m, BarrelsPerInch = 1.666666m } }
            })).Tanks.Single();
            table.BarrelsPerInch.ShouldBe(1.6667m);
            table.NominalCapacity.ShouldBe(500);
            (table.StrapTables.Single().Rows.Single().Barrels, table.StrapTables.Single().Rows.Single().BarrelsPerInch).ShouldBe((20.00m, 1.6667m));
        });
    }

    [Fact]
    public async Task Two_tickets_on_a_tank_and_day_cannot_share_a_number()
    {
        var tenant = await NewTenantAsync("entry-ticketno");
        await InTenantAsync(tenant, async () =>
        {
            var b = await SeedBasicsAsync();
            var battery = await BatteryAsync(b.BatteryId);
            var one = await TankAsync((await AddTankAsync(b.BatteryId, "1")).Id);
            var two = await TankAsync((await AddTankAsync(b.BatteryId, "2")).Id);

            var first = await Entries.SetTicketAsync(battery, one, Day(1), null, new TicketValues("T1", Barrels: 10), false);
            var second = await Entries.SetTicketAsync(battery, one, Day(1), null, new TicketValues("T2", Barrels: 10), false);
            await Entries.SetTicketAsync(battery, two, Day(1), null, new TicketValues("T1", Barrels: 10), false);
            await Entries.SetTicketAsync(battery, one, Day(2), null, new TicketValues("T1", Barrels: 10), false);

            const string inUse = "WellStrap:Gauging:TicketNumberInUse";
            (await CodeAsync(() => Entries.SetTicketAsync(battery, one, Day(1), null, new TicketValues(" t1 ", Barrels: 5), false))).ShouldBe(inUse);
            (await CodeAsync(() => Entries.SetTicketAsync(battery, one, Day(1), second.Id, new TicketValues("T1", Barrels: 5), false))).ShouldBe(inUse);

            // A ticket keeps its own number when changed, and may move to the other tank when the number is free there.
            await Entries.SetTicketAsync(battery, one, Day(1), first.Id, new TicketValues("T1", Barrels: 12), false);
            await Entries.SetTicketAsync(battery, two, Day(1), second.Id, new TicketValues("T2", Barrels: 10), false);
            (await Tickets.GetAsync(first.Id)).Barrels.ShouldBe(12);
            (await Tickets.GetAsync(second.Id)).TankId.ShouldBe(two.Id);

            // A ticket is changed on its own day only.
            (await CodeAsync(() => Entries.SetTicketAsync(battery, one, Day(2), first.Id, new TicketValues("T9", Barrels: 12), false)))
                .ShouldBe("WellStrap:Gauging:NotOnThisDay");
        });
    }

    [Fact]
    public async Task A_new_entry_for_inactive_equipment_is_refused_but_an_old_one_can_be_changed()
    {
        var tenant = await NewTenantAsync("entry-inactive");
        await InTenantAsync(tenant, async () =>
        {
            var b = await SeedBasicsAsync();
            var battery = await BatteryAsync(b.BatteryId);
            var tank = await TankAsync((await AddTankAsync(b.BatteryId, "1")).Id);
            var meter = await MeterAsync((await AddMeterAsync(b.BatteryId, "Gas sales")).Id);
            await Entries.SetGaugeAsync(battery, tank, Day(3), new GaugeValues(100), false);
            await Entries.SetReadingAsync(battery, meter, Day(3), new ReadingValues(1000), false);
            var ticket = await Entries.SetTicketAsync(battery, tank, Day(3), null, new TicketValues("T1", Barrels: 10), false);

            await Equipment.UpdateTankAsync(b.BatteryId, tank.Id, new SaveTankDto { Name = "1", BarrelsPerInch = 1.67m, IsActive = false });
            await Equipment.UpdateMeterAsync(b.BatteryId, meter.Id, new SaveMeterDto { Name = "Gas sales", IsActive = false });
            tank = await TankAsync(tank.Id);
            meter = await MeterAsync(meter.Id);

            const string inactive = "WellStrap:Gauging:InactiveEquipment";
            (await CodeAsync(() => Entries.SetGaugeAsync(battery, tank, Day(2), new GaugeValues(100), false))).ShouldBe(inactive);
            (await CodeAsync(() => Entries.SetReadingAsync(battery, meter, Day(2), new ReadingValues(1100), false))).ShouldBe(inactive);
            (await CodeAsync(() => Entries.SetTicketAsync(battery, tank, Day(2), null, new TicketValues("T2", Barrels: 10), false))).ShouldBe(inactive);

            await Entries.SetGaugeAsync(battery, tank, Day(3), new GaugeValues(101), false);
            await Entries.SetReadingAsync(battery, meter, Day(3), new ReadingValues(1001, -2.5m, "Reset"), false);
            await Entries.SetTicketAsync(battery, tank, Day(3), ticket.Id, new TicketValues("T1", Barrels: 11), false);
            (await Gauges.GetListAsync()).Single().Height.ShouldBe(101);
            var reading = (await GetRequiredService<IRepository<MeterReading, Guid>>().GetListAsync()).Single();
            reading.Reading.ShouldBe(1001);
            reading.Adjustment.ShouldBe(-2.5m);
            reading.Comments.ShouldBe("Reset");
        });
    }

    [Fact]
    public async Task Equipment_of_another_battery_is_refused()
    {
        var tenant = await NewTenantAsync("entry-other");
        await InTenantAsync(tenant, async () =>
        {
            var b = await SeedBasicsAsync();
            var other = await BatteryAsync(b.Battery2Id);
            var tank = await TankAsync((await AddTankAsync(b.BatteryId, "1")).Id);
            var meter = await MeterAsync((await AddMeterAsync(b.BatteryId, "Gas sales")).Id);

            const string wrong = "WellStrap:Gauging:NotInThisBattery";
            (await CodeAsync(() => Entries.SetGaugeAsync(other, tank, Day(1), new GaugeValues(100), false))).ShouldBe(wrong);
            (await CodeAsync(() => Entries.SetReadingAsync(other, meter, Day(1), new ReadingValues(100), false))).ShouldBe(wrong);
            (await CodeAsync(() => Entries.SetTicketAsync(other, tank, Day(1), null, new TicketValues("T1", Barrels: 1), false))).ShouldBe(wrong);
        });
    }

    [Fact]
    public async Task A_meter_reading_cannot_be_negative()
    {
        var tenant = await NewTenantAsync("entry-reading");
        await InTenantAsync(tenant, async () =>
        {
            var b = await SeedBasicsAsync();
            var battery = await BatteryAsync(b.BatteryId);
            var meter = await MeterAsync((await AddMeterAsync(b.BatteryId, "Gas sales")).Id);
            (await CodeAsync(() => Entries.SetReadingAsync(battery, meter, Day(1), new ReadingValues(-1), false)))
                .ShouldBe("WellStrap:Gauging:NegativeValue");
            await Entries.SetReadingAsync(battery, meter, Day(1), new ReadingValues(0, -4), false);
            (await Entries.RemoveReadingAsync(battery, meter, Day(1), false)).ShouldBeTrue();
            (await GetRequiredService<IRepository<MeterReading, Guid>>().GetCountAsync()).ShouldBe(0);
        });
    }

    [Fact]
    public async Task A_tank_or_meter_with_entries_cannot_be_deleted()
    {
        var tenant = await NewTenantAsync("entry-delete");
        await InTenantAsync(tenant, async () =>
        {
            var b = await SeedBasicsAsync();
            var battery = await BatteryAsync(b.BatteryId);
            var gauged = await TankAsync((await AddTankAsync(b.BatteryId, "1")).Id);
            var hauled = await TankAsync((await AddTankAsync(b.BatteryId, "2")).Id);
            var meter = await MeterAsync((await AddMeterAsync(b.BatteryId, "Gas sales")).Id);
            await Entries.SetGaugeAsync(battery, gauged, Day(1), new GaugeValues(100), false);
            var ticket = await Entries.SetTicketAsync(battery, hauled, Day(1), null, new TicketValues("T1", Barrels: 10), false);
            await Entries.SetReadingAsync(battery, meter, Day(1), new ReadingValues(100), false);

            (await CodeAsync(() => Equipment.DeleteTankAsync(b.BatteryId, gauged.Id))).ShouldBe("WellStrap:Gauging:TankHasEntries");
            (await CodeAsync(() => Equipment.DeleteTankAsync(b.BatteryId, hauled.Id))).ShouldBe("WellStrap:Gauging:TankHasEntries");
            (await CodeAsync(() => Equipment.DeleteMeterAsync(b.BatteryId, meter.Id))).ShouldBe("WellStrap:Gauging:MeterHasEntries");

            await Entries.RemoveGaugeAsync(battery, gauged, Day(1), false);
            await Entries.RemoveTicketAsync(battery, ticket, false);
            await Entries.RemoveReadingAsync(battery, meter, Day(1), false);
            await Equipment.DeleteTankAsync(b.BatteryId, gauged.Id);
            await Equipment.DeleteTankAsync(b.BatteryId, hauled.Id);
            var left = await Equipment.DeleteMeterAsync(b.BatteryId, meter.Id);
            left.Tanks.ShouldBeEmpty();
            left.Meters.ShouldBeEmpty();
        });
    }

    [Fact]
    public async Task A_direct_entry_may_be_negative()
    {
        var tenant = await NewTenantAsync("entry-direct");
        await InTenantAsync(tenant, async () =>
        {
            var b = await SeedBasicsAsync();
            var battery = await BatteryAsync(b.BatteryId);
            var directs = GetRequiredService<IRepository<DirectEntry, Guid>>();

            await Entries.SetDirectAsync(battery, Day(1), new DirectValues(23, 5, 310), false);
            var second = await Entries.SetDirectAsync(battery, Day(1), new DirectValues(-3.204m, 0, -12.5m, " Correction "), false);

            var row = (await directs.GetListAsync()).Single();
            row.Id.ShouldBe(second.Id);
            row.BatteryId.ShouldBe(battery.Id);
            row.Date.ShouldBe(Day(1));
            row.Oil.ShouldBe(-3.2m);
            row.Water.ShouldBe(0);
            row.Gas.ShouldBe(-12.5m);
            row.Comments.ShouldBe("Correction");

            (await Entries.RemoveDirectAsync(battery, Day(1), false)).ShouldBeTrue();
            (await directs.GetCountAsync()).ShouldBe(0);
        });
    }
}
