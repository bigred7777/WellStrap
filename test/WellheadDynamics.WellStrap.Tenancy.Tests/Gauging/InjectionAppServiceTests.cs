using System;
using System.Linq;
using System.Threading.Tasks;
using Shouldly;
using Volo.Abp;
using Volo.Abp.Authorization;
using Volo.Abp.Domain.Entities;
using Volo.Abp.Domain.Repositories;
using WellheadDynamics.WellStrap.Gauging;
using WellheadDynamics.WellStrap.Permissions;
using WellheadDynamics.WellStrap.Tenants;
using WellheadDynamics.WellStrap.Wells;
using Xunit;

namespace WellheadDynamics.WellStrap.Tenancy.Gauging;

public class InjectionAppServiceTests : GaugingTestBase
{
    /// <summary>
    /// Injectors 5 (route A, no battery) and 6 (route B, flows to the first battery), and a producer.
    /// Injector 5's water meter read 1,000 six days ago and 1,300 three days ago.
    /// </summary>
    private record Site(Basics B, Completion Five, Completion Six, Completion Producer);

    private async Task<Site> SeedSiteAsync()
    {
        var b = await SeedBasicsAsync();
        var five = await AddInjectorAsync(b, "5");
        var six = (await AddWellAsync(b, "6", new AssignmentValues(b.Active, b.Injection, BatteryId: b.BatteryId, RouteId: b.Route2Id))).completion;
        var producer = (await AddWellAsync(b, "1")).completion;
        await InjectionApp.SaveAsync(five.Id, new SaveInjectionReadingDto { Date = Day(6), Reading = 1000 });
        await InjectionApp.SaveAsync(five.Id, new SaveInjectionReadingDto { Date = Day(3), Reading = 1300 });
        return new Site(b, five, six, producer);
    }

    private Task<InjectionSheetDto> SheetAsync(int daysAgo) => InjectionApp.GetSheetAsync(new GetInjectionSheetInput { Date = Day(daysAgo) });

    private async Task<InjectionSheetDto> SaveAsync(int daysAgo, params SaveInjectionRowDto[] rows)
    {
        var sheet = await SheetAsync(daysAgo);
        var input = new SaveInjectionSheetDto { Date = Day(daysAgo), Version = sheet.Version };
        input.Rows.AddRange(rows);
        return await InjectionApp.SaveSheetAsync(input);
    }

    [Fact]
    public async Task A_sheet_lists_injection_wells_by_route_with_their_last_reading()
    {
        var tenant = await NewTenantAsync("inj-sheet");
        await InTenantAsync(tenant, async () =>
        {
            var s = await SeedSiteAsync();

            // An injector that is shut in is not waiting to be read, unless it was read that day anyway.
            var shutIn = (await AddWellAsync(s.B, "9", new AssignmentValues(s.B.ShutIn, s.B.Injection, RouteId: s.B.RouteId))).completion;
            await InjectAsync(shutIn, 8, 500);
            (await SheetAsync(8)).Rows.Select(x => x.Name).ShouldContain("Arroyo State # 9");

            var sheet = await SheetAsync(1);

            sheet.Date.ShouldBe(Day(1));
            sheet.CanEnter.ShouldBeTrue();
            sheet.Rows.Select(x => (x.Name, x.RouteName!, x.Product)).ShouldBe(new[]
            {
                ("Arroyo State # 5", "Route A", InjectionProduct.Water),
                ("Arroyo State # 6", "Route B", InjectionProduct.Water)
            });
            var five = sheet.Rows[0];
            (five.CompletionId, five.WellId, five.RouteId).ShouldBe((s.Five.Id, s.Five.WellId, (Guid?)s.B.RouteId));
            (five.LastDate, five.LastReading, five.Reading, five.Volume, five.CanChange, five.ClosedThrough)
                .ShouldBe((Day(3), 1300m, null, null, true, null));
            (sheet.Rows[1].LastDate, sheet.Rows[1].LastReading).ShouldBe(((DateOnly?)null, (decimal?)null));

            // A day inside a gap shows its share, estimated; the day read shows the reading.
            var gap = (await SheetAsync(4)).Rows[0];
            (gap.Reading, gap.Volume, gap.IsEstimated, gap.LastDate).ShouldBe((null, 100m, true, Day(6)));
            var read = (await SheetAsync(3)).Rows[0];
            (read.Reading, read.Adjustment, read.Volume, read.IsEstimated).ShouldBe((1300m, 0m, 100m, true));
        });
    }

    [Fact]
    public async Task Saving_a_sheet_stores_readings_and_works_out_what_went_in()
    {
        var tenant = await NewTenantAsync("inj-save");
        await InTenantAsync(tenant, async () =>
        {
            var s = await SeedSiteAsync();

            await SaveAsync(2, new SaveInjectionRowDto { CompletionId = s.Five.Id, Reading = 1420, TubingPressure = 900, CasingPressure = 20, Comments = "Steady" });
            var saved = await SaveAsync(
                1,
                new SaveInjectionRowDto { CompletionId = s.Five.Id, Reading = 30, Adjustment = 1500 },
                new SaveInjectionRowDto { CompletionId = s.Five.Id, Product = InjectionProduct.CarbonDioxide, Reading = 50 },
                new SaveInjectionRowDto { CompletionId = s.Six.Id, Reading = 700 });

            // Two products on one well are two meters: one row each, each with its own last reading.
            saved.Rows.Select(x => (x.Name, x.Product)).ShouldBe(new[]
            {
                ("Arroyo State # 5", InjectionProduct.Water), ("Arroyo State # 5", InjectionProduct.CarbonDioxide),
                ("Arroyo State # 6", InjectionProduct.Water)
            });
            var water = saved.Rows[0];
            (water.Reading, water.Adjustment, water.Volume, water.IsEstimated, water.LastDate, water.LastReading)
                .ShouldBe((30m, 1500m, 110m, false, Day(2), 1420m));
            var co2 = saved.Rows[1];
            (co2.Reading, co2.Volume, co2.LastDate).ShouldBe((50m, 0m, null));
            (saved.Rows[2].Reading, saved.Rows[2].Volume).ShouldBe((700m, 0m));
            var before = (await SheetAsync(2)).Rows[0];
            (before.Reading, before.Volume, before.IsEstimated, before.TubingPressure, before.CasingPressure, before.Comments)
                .ShouldBe((1420m, 120m, false, 900, 20, "Steady"));

            // Only what changed is sent. Taking the last water reading away leaves the CO2 meter alone.
            var again = await SaveAsync(1, new SaveInjectionRowDto { CompletionId = s.Five.Id, Remove = true });
            (again.Rows[0].Reading, again.Rows[0].Volume).ShouldBe(((decimal?)null, (decimal?)null));
            again.Rows[1].Reading.ShouldBe(50);
            again.Rows[2].Reading.ShouldBe(700);
        });
    }

    [Fact]
    public async Task Saving_a_sheet_that_changed_underneath_is_refused()
    {
        var tenant = await NewTenantAsync("inj-stale");
        Site s = null!;
        string stale = null!;
        await InTenantAsync(tenant, async () =>
        {
            s = await SeedSiteAsync();
            stale = (await SheetAsync(1)).Version;
            await SaveAsync(1, new SaveInjectionRowDto { CompletionId = s.Five.Id, Reading = 1500 });
        });

        var ex = await Should.ThrowAsync<BusinessException>(() => AsARequestAsync(tenant, () => InjectionApp.SaveSheetAsync(new SaveInjectionSheetDto
        {
            Date = Day(1), Version = stale, Rows = { new SaveInjectionRowDto { CompletionId = s.Six.Id, Reading = 10 } }
        })));
        ex.Code.ShouldBe("WellStrap:Gauging:SheetChanged");

        await InTenantAsync(tenant, async () =>
        {
            var sheet = await SheetAsync(1);
            sheet.Rows[0].Reading.ShouldBe(1500);
            sheet.Rows[1].Reading.ShouldBeNull();
        });
    }

    [Fact]
    public async Task One_bad_row_saves_nothing()
    {
        var tenant = await NewTenantAsync("inj-atomic");
        Site s = null!;
        await InTenantAsync(tenant, async () => s = await SeedSiteAsync());

        foreach (var (bad, code) in new (SaveInjectionRowDto, string)[]
                 {
                     (new SaveInjectionRowDto { CompletionId = s.Six.Id, Reading = -1 }, "WellStrap:Gauging:NegativeValue"),
                     (new SaveInjectionRowDto { CompletionId = s.Six.Id }, "WellStrap:Gauging:ReadingMissing"),
                     (new SaveInjectionRowDto { CompletionId = s.Five.Id, Reading = 1600 }, "WellStrap:Gauging:DuplicateRow")
                 })
        {
            var ex = await Should.ThrowAsync<BusinessException>(() => AsARequestAsync(tenant, () => SaveAsync(
                1, new SaveInjectionRowDto { CompletionId = s.Five.Id, Reading = 1500 }, bad)));
            ex.Code.ShouldBe(code);

            await InTenantAsync(tenant, async () =>
            {
                var sheet = await SheetAsync(1);
                sheet.Rows.ShouldAllBe(x => x.Reading == null && x.Volume == null, code);
            });
        }
    }

    [Fact]
    public async Task Each_row_is_closed_by_the_battery_its_well_flows_to()
    {
        var tenant = await NewTenantAsync("inj-closed");
        await InTenantAsync(tenant, async () =>
        {
            var s = await SeedSiteAsync();
            await CloseAsync(s.B.BatteryId, 2);

            using (Permissions.Deny(WellStrapPermissions.Gauging.Close))
            {
                var sheet = await SheetAsync(2);
                (sheet.Rows[0].ClosedThrough, sheet.Rows[0].CanChange).ShouldBe(((DateOnly?)null, true));
                (sheet.Rows[1].ClosedThrough, sheet.Rows[1].CanChange).ShouldBe((Day(2), false));
                (await SheetAsync(1)).Rows[1].CanChange.ShouldBeTrue();

                (await Should.ThrowAsync<BusinessException>(() => SaveAsync(2, new SaveInjectionRowDto { CompletionId = s.Six.Id, Reading = 10 })))
                    .Code.ShouldBe("WellStrap:Gauging:PeriodClosed");
                (await Should.ThrowAsync<BusinessException>(() => InjectionApp.SaveAsync(
                        s.Six.Id, new SaveInjectionReadingDto { Date = Day(2), Reading = 10 })))
                    .Code.ShouldBe("WellStrap:Gauging:PeriodClosed");
                (await SaveAsync(2, new SaveInjectionRowDto { CompletionId = s.Five.Id, Reading = 1400 })).Rows[0].Volume.ShouldBe(100);
            }

            (await SheetAsync(2)).Rows[1].CanChange.ShouldBeTrue();
            (await SaveAsync(2, new SaveInjectionRowDto { CompletionId = s.Six.Id, Reading = 10 })).Rows[1].Reading.ShouldBe(10);
            using (Permissions.Deny(WellStrapPermissions.Gauging.Close))
            {
                (await InjectionApp.GetForWellAsync(s.Six.WellId)).Days.Single().CanChange.ShouldBeFalse();
                (await Should.ThrowAsync<BusinessException>(() => InjectionApp.DeleteAsync(
                        s.Six.Id, new DeleteInjectionInput { Product = InjectionProduct.Water, Date = Day(2) })))
                    .Code.ShouldBe("WellStrap:Gauging:PeriodClosed");
            }
        });
    }

    [Fact]
    public async Task A_wells_injection_shows_every_day_and_can_be_saved_and_deleted()
    {
        var tenant = await NewTenantAsync("inj-well");
        await InTenantAsync(tenant, async () =>
        {
            var s = await SeedSiteAsync();

            var saved = await InjectionApp.SaveAsync(s.Five.Id, new SaveInjectionReadingDto { Date = Day(2), Reading = 1420, TubingPressure = 900 });
            (saved.CompletionName, saved.Product, saved.Reading, saved.Volume, saved.IsEstimated, saved.TubingPressure, saved.CanChange)
                .ShouldBe(("Arroyo State # 5", InjectionProduct.Water, 1420m, 120m, false, 900, true));

            var tab = await InjectionApp.GetForWellAsync(s.Five.WellId);
            tab.CanEnter.ShouldBeTrue();
            (tab.Completions.Single().Name, tab.Completions.Single().IsOffered).ShouldBe(("Arroyo State # 5", true));
            tab.Days.Select(x => (x.Date, x.Reading, x.Volume, x.IsEstimated)).ShouldBe(new (DateOnly, decimal?, decimal?, bool)[]
            {
                (Day(2), 1420m, 120m, false), (Day(3), 1300m, 100m, true), (Day(4), null, 100m, true),
                (Day(5), null, 100m, true), (Day(6), 1000m, 0m, false)
            });

            // Taking the first reading away makes the next one the first: nothing went in before it.
            await InjectionApp.DeleteAsync(s.Five.Id, new DeleteInjectionInput { Product = InjectionProduct.Water, Date = Day(6) });
            (await InjectionApp.GetForWellAsync(s.Five.WellId)).Days.Select(x => (x.Date, x.Volume, x.IsEstimated))
                .ShouldBe(new (DateOnly, decimal?, bool)[] { (Day(2), 120m, false), (Day(3), 0m, false) });

            (await Should.ThrowAsync<BusinessException>(() => InjectionApp.SaveAsync(
                    s.Five.Id, new SaveInjectionReadingDto { Date = Today.AddDays(1), Reading = 1 })))
                .Code.ShouldBe("WellStrap:Gauging:FutureDate");
            (await Should.ThrowAsync<BusinessException>(() => SheetAsync(-1))).Code.ShouldBe("WellStrap:Gauging:FutureDate");
        });
    }

    [Fact]
    public async Task A_well_that_stopped_injecting_keeps_its_readings_and_leaves_later_sheets()
    {
        var tenant = await NewTenantAsync("inj-class");
        await InTenantAsync(tenant, async () =>
        {
            var s = await SeedSiteAsync();
            await ChangeAsync(s.Five, 2, s.B.ActiveValues);

            (await SheetAsync(1)).Rows.Select(x => x.Name).ShouldBe(new[] { "Arroyo State # 6" });
            (await SheetAsync(3)).Rows.Select(x => x.Name).ShouldBe(new[] { "Arroyo State # 5", "Arroyo State # 6" });
            var tab = await InjectionApp.GetForWellAsync(s.Five.WellId);
            tab.Completions.Single().IsOffered.ShouldBeFalse();
            tab.Days.Count.ShouldBe(4);

            // A producer read anyway shows on that day's sheet.
            await InjectionApp.SaveAsync(s.Producer.Id, new SaveInjectionReadingDto { Date = Day(1), Reading = 5, Product = InjectionProduct.Gas });
            (await SheetAsync(1)).Rows.Select(x => (x.Name, x.Product))
                .ShouldBe(new[] { ("Arroyo State # 1", InjectionProduct.Gas), ("Arroyo State # 6", InjectionProduct.Water) });
        });
    }

    [Fact]
    public async Task Deleting_a_well_takes_its_tests_readings_and_volumes_with_it()
    {
        var tenant = await NewTenantAsync("inj-delete");
        await InTenantAsync(tenant, async () =>
        {
            var s = await SeedSiteAsync();
            await TestsApp.SaveAsync(s.Producer.Id, new SaveWellTestDto { Date = Day(2), Oil = 4 });
            await InjectionApp.SaveAsync(s.Six.Id, new SaveInjectionReadingDto { Date = Day(3), Reading = 10 });
            var wells = GetRequiredService<IWellsAppService>();

            await wells.DeleteAsync(s.Five.WellId);
            await wells.DeleteAsync(s.Producer.WellId);

            // What is left belongs to the well that is left.
            (await GetRequiredService<IRepository<WellTest, Guid>>().GetListAsync()).ShouldBeEmpty();
            (await GetRequiredService<IRepository<InjectionReading, Guid>>().GetListAsync()).Select(x => x.CompletionId).ShouldBe(new[] { s.Six.Id });
            (await GetRequiredService<IRepository<InjectionDailyVolume, Guid>>().GetListAsync()).Select(x => x.CompletionId).ShouldBe(new[] { s.Six.Id });
            (await SheetAsync(3)).Rows.Select(x => x.Name).ShouldBe(new[] { "Arroyo State # 6" });
        });
    }

    [Fact]
    public async Task Viewing_needs_gauging_entering_needs_enter_and_a_wells_tab_needs_wells()
    {
        var tenant = await NewTenantAsync("inj-permissions");
        await InTenantAsync(tenant, async () =>
        {
            var s = await SeedSiteAsync();
            using (Permissions.Deny(WellStrapPermissions.Gauging.Enter))
            {
                var sheet = await SheetAsync(1);
                sheet.CanEnter.ShouldBeFalse();
                sheet.Rows.ShouldAllBe(x => !x.CanChange);
                var tab = await InjectionApp.GetForWellAsync(s.Five.WellId);
                tab.CanEnter.ShouldBeFalse();
                tab.Days.ShouldAllBe(x => !x.CanChange);
                await Should.ThrowAsync<AbpAuthorizationException>(() => InjectionApp.SaveAsync(
                    s.Five.Id, new SaveInjectionReadingDto { Date = Day(1), Reading = 1 }));
                await Should.ThrowAsync<AbpAuthorizationException>(() => InjectionApp.DeleteAsync(
                    s.Five.Id, new DeleteInjectionInput { Product = InjectionProduct.Water, Date = Day(3) }));
                await Should.ThrowAsync<AbpAuthorizationException>(() => InjectionApp.SaveSheetAsync(
                    new SaveInjectionSheetDto { Date = Day(1), Version = "x" }));
            }

            using (Permissions.Deny(WellStrapPermissions.Gauging.Default))
            {
                await Should.ThrowAsync<AbpAuthorizationException>(() => SheetAsync(1));
                await Should.ThrowAsync<AbpAuthorizationException>(() => InjectionApp.GetForWellAsync(s.Five.WellId));
            }

            using (Permissions.Deny(WellStrapPermissions.Wells.Default))
            {
                await Should.ThrowAsync<AbpAuthorizationException>(() => InjectionApp.GetForWellAsync(s.Five.WellId));
                (await SheetAsync(1)).Rows.Count.ShouldBe(2);
            }
        });
    }

    [Theory]
    [InlineData(TenantTier.Shared)]
    [InlineData(TenantTier.Dedicated)]
    public async Task Injection_of_one_tenant_is_invisible_to_another_on_both_tiers(TenantTier tier)
    {
        var one = await NewTenantAsync($"inj-iso-one-{tier}".ToLowerInvariant(), tier);
        var two = await NewTenantAsync($"inj-iso-two-{tier}".ToLowerInvariant(), tier);
        Site s = null!;
        await InTenantAsync(one, async () => s = await SeedSiteAsync());
        await InTenantAsync(two, async () =>
        {
            await SeedBasicsAsync();
            (await SheetAsync(3)).Rows.ShouldBeEmpty();
            await Should.ThrowAsync<EntityNotFoundException>(() => InjectionApp.GetForWellAsync(s.Five.WellId));
            await Should.ThrowAsync<EntityNotFoundException>(() => InjectionApp.SaveAsync(
                s.Five.Id, new SaveInjectionReadingDto { Date = Day(1), Reading = 1 }));
            await Should.ThrowAsync<EntityNotFoundException>(() => InjectionApp.DeleteAsync(
                s.Five.Id, new DeleteInjectionInput { Product = InjectionProduct.Water, Date = Day(3) }));
            var version = (await SheetAsync(1)).Version;
            await Should.ThrowAsync<EntityNotFoundException>(() => InjectionApp.SaveSheetAsync(new SaveInjectionSheetDto
            {
                Date = Day(1), Version = version, Rows = { new SaveInjectionRowDto { CompletionId = s.Five.Id, Reading = 1 } }
            }));
        });
        await InTenantAsync(one, async () => (await SheetAsync(3)).Rows[0].Reading.ShouldBe(1300));
    }
}
