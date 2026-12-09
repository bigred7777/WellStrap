using System;
using System.Linq;
using System.Threading.Tasks;
using Shouldly;
using Volo.Abp;
using Volo.Abp.Authorization;
using Volo.Abp.Domain.Entities;
using WellheadDynamics.WellStrap.Gauging;
using WellheadDynamics.WellStrap.Permissions;
using WellheadDynamics.WellStrap.Tenants;
using WellheadDynamics.WellStrap.Wells;
using Xunit;

namespace WellheadDynamics.WellStrap.Tenancy.Gauging;

public class WellTestsAppServiceTests : GaugingTestBase
{
    /// <summary>Wells 1, 2 and 10 produce to the first battery; well 1 was tested ten days ago.</summary>
    private record Site(Basics B, Well Well1, Completion One, Completion Two, Completion Ten);

    private async Task<Site> SeedSiteAsync()
    {
        var b = await SeedBasicsAsync();
        var (well1, one) = await AddWellAsync(b, "1");
        var two = (await AddWellAsync(b, "2")).completion;
        var ten = (await AddWellAsync(b, "10")).completion;
        await TestsApp.SaveAsync(one.Id, new SaveWellTestDto { Date = Day(10), Oil = 4.2m, Water = 12, Gas = 9 });
        return new Site(b, well1, one, two, ten);
    }

    private Task<TestSheetDto> SheetAsync(Site s, int daysAgo) =>
        TestsApp.GetSheetAsync(s.B.BatteryId, new GetSheetInput { Date = Day(daysAgo) });

    private async Task<TestSheetDto> SaveAsync(Site s, int daysAgo, params SaveTestRowDto[] rows)
    {
        var sheet = await SheetAsync(s, daysAgo);
        var input = new SaveTestSheetDto { Date = Day(daysAgo), Version = sheet.Version };
        input.Rows.AddRange(rows);
        return await TestsApp.SaveSheetAsync(s.B.BatteryId, input);
    }

    [Fact]
    public async Task A_sheet_lists_the_batterys_producing_wells_with_their_last_test()
    {
        var tenant = await NewTenantAsync("tests-sheet");
        await InTenantAsync(tenant, async () =>
        {
            var s = await SeedSiteAsync();
            await AddWellAsync(s.B, "3", new AssignmentValues(s.B.Active, s.B.Oil, BatteryId: s.B.Battery2Id));
            await AddWellAsync(s.B, "4", new AssignmentValues(s.B.Active, s.B.Injection, BatteryId: s.B.BatteryId));

            // A well that is shut in is not waiting for a test, unless it was tested that day anyway.
            var shutIn = (await AddWellAsync(s.B, "6", s.B.ActiveValues with { StatusId = s.B.ShutIn })).completion;
            await Tests.SetAsync(shutIn, Day(7), new WellTestValues(Oil: 1), true);
            (await SheetAsync(s, 7)).Rows.Select(x => x.Name).ShouldContain("Arroyo State # 6");

            var sheet = await SheetAsync(s, 1);

            sheet.BatteryId.ShouldBe(s.B.BatteryId);
            sheet.BatteryName.ShouldBe("Arroyo Central");
            sheet.Date.ShouldBe(Day(1));
            sheet.IsClosed.ShouldBeFalse();
            sheet.CanChange.ShouldBeTrue();
            sheet.Rows.Select(x => x.Name).ShouldBe(new[] { "Arroyo State # 1", "Arroyo State # 2", "Arroyo State # 10" });
            var first = sheet.Rows[0];
            first.CompletionId.ShouldBe(s.One.Id);
            first.WellId.ShouldBe(s.Well1.Id);
            first.LiftTypeName.ShouldNotBeNullOrEmpty();
            first.LastDate.ShouldBe(Day(10));
            (first.LastOilRate, first.LastWaterRate, first.LastGasRate).ShouldBe((4.2m, 12m, 9m));
            first.Test.ShouldBeNull();
            sheet.Rows[1].LastDate.ShouldBeNull();

            // On the day of the test it is the day's test, and there is none before it.
            var then = await SheetAsync(s, 10);
            then.Rows[0].LastDate.ShouldBeNull();
            then.Rows[0].Test!.OilRate.ShouldBe(4.2m);
            then.Rows[0].Test!.CanChange.ShouldBeTrue();
        });
    }

    [Fact]
    public async Task A_sheet_follows_where_a_well_flowed_and_what_it_was_on_the_date()
    {
        var tenant = await NewTenantAsync("tests-sheet-dates");
        await InTenantAsync(tenant, async () =>
        {
            var s = await SeedSiteAsync();

            // Well 2 moved to the other battery five days ago; well 10 became an injector three days ago,
            // and had been tested the day after anyway.
            await ChangeAsync(s.Two, 5, s.B.ActiveValues with { BatteryId = s.B.Battery2Id });
            await ChangeAsync(s.Ten, 3, new AssignmentValues(s.B.Active, s.B.Injection, BatteryId: s.B.BatteryId));
            await Tests.SetAsync(s.Ten, Day(2), new WellTestValues(Oil: 1), true);

            (await SheetAsync(s, 6)).Rows.Select(x => x.Name).ShouldBe(new[] { "Arroyo State # 1", "Arroyo State # 2", "Arroyo State # 10" });
            (await SheetAsync(s, 4)).Rows.Select(x => x.Name).ShouldBe(new[] { "Arroyo State # 1", "Arroyo State # 10" });
            (await SheetAsync(s, 1)).Rows.Select(x => x.Name).ShouldBe(new[] { "Arroyo State # 1" });
            (await SheetAsync(s, 2)).Rows.Select(x => x.Name).ShouldBe(new[] { "Arroyo State # 1", "Arroyo State # 10" });
            (await TestsApp.GetSheetAsync(s.B.Battery2Id, new GetSheetInput { Date = Day(4) })).Rows.Single().Name.ShouldBe("Arroyo State # 2");

            // A well that has left cannot be tested on this battery's sheet for a later day.
            (await Should.ThrowAsync<BusinessException>(() => SaveAsync(s, 4, new SaveTestRowDto { CompletionId = s.Two.Id, Oil = 3 })))
                .Code.ShouldBe("WellStrap:WellTests:NotInThisBattery");
        });
    }

    [Fact]
    public async Task Saving_a_sheet_stores_rates_and_volumes_and_removes()
    {
        var tenant = await NewTenantAsync("tests-save");
        await InTenantAsync(tenant, async () =>
        {
            var s = await SeedSiteAsync();

            var saved = await SaveAsync(
                s, 1,
                new SaveTestRowDto { CompletionId = s.One.Id, Oil = 5.5m, Water = 10, Gas = 8, TubingPressure = 40, Choke = "24/64", Comments = "Steady" },
                new SaveTestRowDto { CompletionId = s.Ten.Id, TestHours = 6, Oil = 4.5m, Water = 1.6m, Gas = 40, GasInjected = 25, UseForAllocation = false });

            var one = saved.Rows[0].Test!;
            (one.TestHours, one.OilVolume, one.OilRate, one.WaterRate, one.GasRate).ShouldBe(((decimal?)null, (decimal?)null, 5.5m, 10m, 8m));
            (one.TubingPressure, one.Choke, one.Comments, one.UseForAllocation).ShouldBe((40, "24/64", "Steady", true));
            saved.Rows[1].Test.ShouldBeNull();
            var ten = saved.Rows[2].Test!;
            (ten.TestHours, ten.OilVolume, ten.WaterVolume, ten.GasVolume, ten.GasInjected).ShouldBe((6m, 4.5m, 1.6m, 40m, 25m));
            (ten.OilRate, ten.WaterRate, ten.GasRate, ten.UseForAllocation).ShouldBe((18m, 6.4m, 60m, false));
            saved.Version.ShouldNotBe((await SheetAsync(s, 2)).Version);

            // Only what changed is sent; the other row stays. Switching well 10 to rates keeps nothing of the volumes.
            var again = await SaveAsync(
                s, 1,
                new SaveTestRowDto { CompletionId = s.One.Id, Remove = true },
                new SaveTestRowDto { CompletionId = s.Ten.Id, Oil = 20 });
            again.Rows[0].Test.ShouldBeNull();
            again.Rows[0].LastDate.ShouldBe(Day(10));
            var changed = again.Rows[2].Test!;
            (changed.TestHours, changed.OilVolume, changed.GasInjected, changed.OilRate, changed.WaterRate, changed.UseForAllocation)
                .ShouldBe(((decimal?)null, (decimal?)null, (decimal?)null, 20m, 0m, true));
        });
    }

    [Fact]
    public async Task Saving_a_sheet_that_changed_underneath_is_refused()
    {
        var tenant = await NewTenantAsync("tests-stale");
        Site s = null!;
        string stale = null!;
        await InTenantAsync(tenant, async () =>
        {
            s = await SeedSiteAsync();
            stale = (await SheetAsync(s, 1)).Version;
            await SaveAsync(s, 1, new SaveTestRowDto { CompletionId = s.One.Id, Oil = 5 });
        });

        var ex = await Should.ThrowAsync<BusinessException>(() => AsARequestAsync(tenant, () => TestsApp.SaveSheetAsync(s.B.BatteryId, new SaveTestSheetDto
        {
            Date = Day(1), Version = stale,
            Rows = { new SaveTestRowDto { CompletionId = s.One.Id, Oil = 7 }, new SaveTestRowDto { CompletionId = s.Two.Id, Oil = 7 } }
        })));
        ex.Code.ShouldBe("WellStrap:Gauging:SheetChanged");

        await InTenantAsync(tenant, async () =>
        {
            var sheet = await SheetAsync(s, 1);
            sheet.Rows[0].Test!.OilRate.ShouldBe(5);
            sheet.Rows[1].Test.ShouldBeNull();
        });
    }

    [Fact]
    public async Task One_bad_row_saves_nothing()
    {
        var tenant = await NewTenantAsync("tests-atomic");
        Site s = null!;
        await InTenantAsync(tenant, async () => s = await SeedSiteAsync());

        foreach (var (bad, code) in new (SaveTestRowDto, string)[]
                 {
                     (new SaveTestRowDto { CompletionId = s.Two.Id, Oil = -1 }, "WellStrap:Gauging:NegativeValue"),
                     (new SaveTestRowDto { CompletionId = s.Two.Id, Comments = "Nothing measured" }, "WellStrap:WellTests:NothingEntered"),
                     (new SaveTestRowDto { CompletionId = s.Two.Id, TestHours = 745, Oil = 1 }, "WellStrap:WellTests:InvalidHours"),
                     (new SaveTestRowDto { CompletionId = s.Two.Id, Gas = 5, GasInjected = 2 }, "WellStrap:WellTests:GasInjectedNeedsHours"),
                     (new SaveTestRowDto { CompletionId = s.One.Id, Oil = 9 }, "WellStrap:Gauging:DuplicateRow")
                 })
        {
            var ex = await Should.ThrowAsync<BusinessException>(() => AsARequestAsync(tenant, () => SaveAsync(
                s, 1, new SaveTestRowDto { CompletionId = s.One.Id, Oil = 5 }, bad)));
            ex.Code.ShouldBe(code);

            await InTenantAsync(tenant, async () => (await SheetAsync(s, 1)).Rows.ShouldAllBe(x => x.Test == null, code));
        }
    }

    [Fact]
    public async Task A_closed_day_cannot_be_changed_without_the_close_permission_and_can_with_it()
    {
        var tenant = await NewTenantAsync("tests-closed");
        await InTenantAsync(tenant, async () =>
        {
            var s = await SeedSiteAsync();
            await CloseAsync(s.B.BatteryId, 5);

            using (Permissions.Deny(WellStrapPermissions.Gauging.Close))
            {
                var closed = await SheetAsync(s, 10);
                (closed.IsClosed, closed.ClosedThrough, closed.CanChange).ShouldBe((true, Day(5), false));
                closed.Rows[0].Test!.CanChange.ShouldBeFalse();
                (await SheetAsync(s, 4)).CanChange.ShouldBeTrue();

                (await Should.ThrowAsync<BusinessException>(() => SaveAsync(s, 6, new SaveTestRowDto { CompletionId = s.Two.Id, Oil = 3 })))
                    .Code.ShouldBe("WellStrap:Gauging:PeriodClosed");
                (await Should.ThrowAsync<BusinessException>(() => TestsApp.SaveAsync(s.One.Id, new SaveWellTestDto { Date = Day(10), Oil = 3 })))
                    .Code.ShouldBe("WellStrap:Gauging:PeriodClosed");
                (await Should.ThrowAsync<BusinessException>(() => TestsApp.DeleteAsync(s.One.Id, new DeleteEntryInput { Date = Day(10) })))
                    .Code.ShouldBe("WellStrap:Gauging:PeriodClosed");
                await SaveAsync(s, 4, new SaveTestRowDto { CompletionId = s.Two.Id, Oil = 3 });

                var history = await TestsApp.GetForWellAsync(s.Well1.Id);
                history.Tests.Single().CanChange.ShouldBeFalse();
            }

            (await SheetAsync(s, 10)).CanChange.ShouldBeTrue();
            (await SaveAsync(s, 6, new SaveTestRowDto { CompletionId = s.Two.Id, Oil = 3 })).Rows[1].Test!.OilRate.ShouldBe(3);
            (await TestsApp.GetForWellAsync(s.Well1.Id)).Tests.Single().CanChange.ShouldBeTrue();
        });
    }

    [Fact]
    public async Task A_wells_tests_come_newest_first_and_can_be_saved_and_deleted()
    {
        var tenant = await NewTenantAsync("tests-well");
        await InTenantAsync(tenant, async () =>
        {
            var s = await SeedSiteAsync();

            var saved = await TestsApp.SaveAsync(s.One.Id, new SaveWellTestDto { Date = Day(3), TestHours = 24, Oil = 6, Water = 14 });
            (saved.CompletionName, saved.OilRate, saved.WaterRate, saved.GasRate, saved.CanChange).ShouldBe(("Arroyo State # 1", 6m, 14m, 0m, true));
            // Saving the same date again changes that test.
            await TestsApp.SaveAsync(s.One.Id, new SaveWellTestDto { Date = Day(3), Oil = 7 });

            var history = await TestsApp.GetForWellAsync(s.Well1.Id);
            history.CanEnter.ShouldBeTrue();
            var offered = history.Completions.Single();
            (offered.CompletionId, offered.Name, offered.IsOffered).ShouldBe((s.One.Id, "Arroyo State # 1", true));
            history.Tests.Select(x => (x.Date, x.OilRate, x.TestHours)).ShouldBe(new[] { (Day(3), 7m, (decimal?)null), (Day(10), 4.2m, null) });

            await TestsApp.DeleteAsync(s.One.Id, new DeleteEntryInput { Date = Day(3) });
            (await TestsApp.GetForWellAsync(s.Well1.Id)).Tests.Single().Date.ShouldBe(Day(10));
            (await Should.ThrowAsync<BusinessException>(() => TestsApp.SaveAsync(s.One.Id, new SaveWellTestDto { Date = Today.AddDays(1), Oil = 1 })))
                .Code.ShouldBe("WellStrap:Gauging:FutureDate");
            (await Should.ThrowAsync<BusinessException>(() => TestsApp.GetSheetAsync(s.B.BatteryId, new GetSheetInput { Date = Today.AddDays(1) })))
                .Code.ShouldBe("WellStrap:Gauging:FutureDate");
        });
    }

    [Fact]
    public async Task An_injection_well_is_not_offered_for_tests()
    {
        var tenant = await NewTenantAsync("tests-offered");
        await InTenantAsync(tenant, async () =>
        {
            var b = await SeedBasicsAsync();
            var injector = await AddInjectorAsync(b, "7");
            (await TestsApp.GetForWellAsync(injector.WellId)).Completions.Single().IsOffered.ShouldBeFalse();
        });
    }

    [Fact]
    public async Task The_battery_list_counts_wells_and_recent_tests()
    {
        var tenant = await NewTenantAsync("tests-batteries");
        await InTenantAsync(tenant, async () =>
        {
            var s = await SeedSiteAsync();
            await AddWellAsync(s.B, "4", new AssignmentValues(s.B.Active, s.B.Injection, BatteryId: s.B.BatteryId));
            await TestsApp.SaveAsync(s.Two.Id, new SaveWellTestDto { Date = Day(40), Oil = 2 });
            await TestsApp.SaveAsync(s.One.Id, new SaveWellTestDto { Date = Day(60), Oil = 2 });
            await AddWellAsync(s.B, "6", s.B.ActiveValues with { StatusId = s.B.ShutIn });

            var list = (await TestsApp.GetBatteriesAsync()).Items;

            list.Select(x => x.Name).ShouldBe(new[] { "Arroyo Central", "Bluff North" });
            (list[0].Id, list[0].WellCount, list[0].TestedRecently, list[0].LatestTest).ShouldBe((s.B.BatteryId, 3, 1, Day(10)));
            (list[1].WellCount, list[1].TestedRecently, list[1].LatestTest).ShouldBe((0, 0, (DateOnly?)null));
        });
    }

    [Fact]
    public async Task Viewing_needs_gauging_entering_needs_enter_and_a_wells_tab_needs_wells()
    {
        var tenant = await NewTenantAsync("tests-permissions");
        await InTenantAsync(tenant, async () =>
        {
            var s = await SeedSiteAsync();
            using (Permissions.Deny(WellStrapPermissions.Gauging.Enter))
            {
                (await SheetAsync(s, 1)).CanChange.ShouldBeFalse();
                var history = await TestsApp.GetForWellAsync(s.Well1.Id);
                history.CanEnter.ShouldBeFalse();
                history.Tests.Single().CanChange.ShouldBeFalse();
                await Should.ThrowAsync<AbpAuthorizationException>(() => TestsApp.SaveAsync(s.One.Id, new SaveWellTestDto { Date = Day(1), Oil = 1 }));
                await Should.ThrowAsync<AbpAuthorizationException>(() => TestsApp.DeleteAsync(s.One.Id, new DeleteEntryInput { Date = Day(10) }));
                await Should.ThrowAsync<AbpAuthorizationException>(() => TestsApp.SaveSheetAsync(
                    s.B.BatteryId, new SaveTestSheetDto { Date = Day(1), Version = "x" }));
            }

            using (Permissions.Deny(WellStrapPermissions.Gauging.Default))
            {
                await Should.ThrowAsync<AbpAuthorizationException>(() => SheetAsync(s, 1));
                await Should.ThrowAsync<AbpAuthorizationException>(() => TestsApp.GetBatteriesAsync());
                await Should.ThrowAsync<AbpAuthorizationException>(() => TestsApp.GetForWellAsync(s.Well1.Id));
            }

            using (Permissions.Deny(WellStrapPermissions.Wells.Default))
            {
                await Should.ThrowAsync<AbpAuthorizationException>(() => TestsApp.GetForWellAsync(s.Well1.Id));
                (await SheetAsync(s, 1)).Rows.Count.ShouldBe(3);
            }
        });
    }

    [Theory]
    [InlineData(TenantTier.Shared)]
    [InlineData(TenantTier.Dedicated)]
    public async Task Tests_of_one_tenant_are_invisible_to_another_on_both_tiers(TenantTier tier)
    {
        var one = await NewTenantAsync($"tests-iso-one-{tier}".ToLowerInvariant(), tier);
        var two = await NewTenantAsync($"tests-iso-two-{tier}".ToLowerInvariant(), tier);
        Site s = null!;
        await InTenantAsync(one, async () => s = await SeedSiteAsync());
        await InTenantAsync(two, async () =>
        {
            await SeedBasicsAsync();
            (await TestsApp.GetBatteriesAsync()).Items.ShouldAllBe(x => x.WellCount == 0 && x.LatestTest == null);
            await Should.ThrowAsync<EntityNotFoundException>(() => SheetAsync(s, 10));
            await Should.ThrowAsync<EntityNotFoundException>(() => TestsApp.GetForWellAsync(s.Well1.Id));
            await Should.ThrowAsync<EntityNotFoundException>(() => TestsApp.SaveAsync(s.One.Id, new SaveWellTestDto { Date = Day(1), Oil = 1 }));
            await Should.ThrowAsync<EntityNotFoundException>(() => TestsApp.DeleteAsync(s.One.Id, new DeleteEntryInput { Date = Day(10) }));
            await Should.ThrowAsync<EntityNotFoundException>(() => TestsApp.SaveSheetAsync(
                s.B.BatteryId, new SaveTestSheetDto { Date = Day(1), Version = "x" }));
        });
        await InTenantAsync(one, async () => (await SheetAsync(s, 10)).Rows[0].Test!.OilRate.ShouldBe(4.2m));
    }
}
