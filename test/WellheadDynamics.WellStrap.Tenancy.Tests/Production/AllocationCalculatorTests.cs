using System;
using System.Linq;
using System.Threading.Tasks;
using Shouldly;
using Volo.Abp.Domain.Repositories;
using WellheadDynamics.WellStrap.Production;
using WellheadDynamics.WellStrap.Tenants;
using WellheadDynamics.WellStrap.Wells;
using Xunit;

namespace WellheadDynamics.WellStrap.Tenancy.Production;

public class AllocationCalculatorTests : ProductionTestBase
{
    /// <summary>Three producers on the first battery, tested long ago at 4.20, 3.10 and 18.40 barrels of oil a day.</summary>
    private record Site(Basics B, Completion One, Completion Two, Completion Three);

    private async Task<Site> SeedSiteAsync()
    {
        var b = await SeedBasicsAsync();
        var one = (await AddWellAsync(b, "1")).completion;
        var two = (await AddWellAsync(b, "2")).completion;
        var three = (await AddWellAsync(b, "3")).completion;
        await TestAsync(one, 60, 4.20m, 12, 9);
        await TestAsync(two, 60, 3.10m, 0, 0);
        await TestAsync(three, 60, 18.40m, 6, 62);
        return new Site(b, one, two, three);
    }

    [Fact]
    public async Task Three_wells_share_a_gauged_day_by_their_tests()
    {
        var tenant = await NewTenantAsync("alloc-share");
        await InTenantAsync(tenant, async () =>
        {
            var s = await SeedSiteAsync();
            await DirectAsync(s.B.BatteryId, 3, 25.00m, 36.00m, 142);

            (await Allocations.RebuildAsync(s.B.BatteryId)).ShouldBe(4);

            (await OilAsync(3, s.One, s.Two, s.Three)).ShouldBe(new decimal?[] { 4.09m, 3.02m, 17.89m });
            var one = (await WellDayAsync(s.One, 3))!;
            (one.BatteryId, one.Water, one.Gas, one.IsProducing).ShouldBe((s.B.BatteryId, 24.00m, 18.00m, true));
            (one.TestDate, one.TestOilRate, one.TestWaterRate, one.TestGasRate).ShouldBe((Day(60), 4.20m, 12m, 9m));
            one.OilShare!.Value.ShouldBe(4.20m / 25.70m, 0.000000001m);
            // A well whose test shows no water or gas gets none of them.
            var two = (await WellDayAsync(s.Two, 3))!;
            (two.Water, two.Gas, two.WaterShare).ShouldBe((0m, 0m, 0m));

            var day = (await BatteryDayAsync(s.B.BatteryId, 3))!;
            (day.OilStatus, day.WaterStatus, day.GasStatus).ShouldBe((AllocationStatus.Allocated, AllocationStatus.Allocated, AllocationStatus.Allocated));
            (day.Participants, day.Producing, day.LackingTest).ShouldBe((3, 3, 0));
            (day.OilTestTotal, day.WaterTestTotal, day.GasTestTotal).ShouldBe((25.70m, 18m, 71m));
            (await AllocatedDaysThatAddUpAsync(s.B.BatteryId)).ShouldBe(1);
        });
    }

    [Fact]
    public async Task The_latest_usable_test_on_or_before_the_day_is_used()
    {
        var tenant = await NewTenantAsync("alloc-basis");
        await InTenantAsync(tenant, async () =>
        {
            var s = await SeedSiteAsync();
            foreach (var day in new[] { 6, 5, 4, 3, 2 })
            {
                await DirectAsync(s.B.BatteryId, day, 100, 0, 0);
            }

            await TestAsync(s.One, 5, 9.20m);
            // Not marked for allocation: on record, and not used...
            await TestAsync(s.One, 4, 50m, use: false);
            // ...unless it ran the whole of the very day in question.
            await TestOverAsync(s.One, 3, 24, 30m, use: false);

            await Allocations.RebuildAsync(s.B.BatteryId);

            async Task<(DateOnly?, decimal?)> BasisAsync(int daysAgo)
            {
                var row = (await WellDayAsync(s.One, daysAgo))!;
                return (row.TestDate, row.TestOilRate);
            }

            (await BasisAsync(6)).ShouldBe((Day(60), 4.20m));
            (await BasisAsync(5)).ShouldBe((Day(5), 9.20m));
            (await BasisAsync(4)).ShouldBe((Day(5), 9.20m));
            (await BasisAsync(3)).ShouldBe((Day(3), 30m));
            (await BasisAsync(2)).ShouldBe((Day(5), 9.20m));
            // 9.20 of 30.70, and on the day of the full-day test 30 of 51.50.
            (await OilAsync(4, s.One))[0].ShouldBe(29.97m);
            (await OilAsync(3, s.One))[0].ShouldBe(58.25m);
        });
    }

    [Fact]
    public async Task A_well_is_allocated_on_the_battery_it_flowed_to_that_day()
    {
        var tenant = await NewTenantAsync("alloc-move");
        await InTenantAsync(tenant, async () =>
        {
            var s = await SeedSiteAsync();
            foreach (var day in new[] { 5, 4, 3 })
            {
                await DirectAsync(s.B.BatteryId, day, 25.70m, 0, 0);
                await DirectAsync(s.B.Battery2Id, day, 10, 0, 0);
            }

            await Allocations.RebuildAsync(s.B.BatteryId);
            await Allocations.RebuildAsync(s.B.Battery2Id);
            (await BatteryDayAsync(s.B.Battery2Id, 4))!.OilStatus.ShouldBe(AllocationStatus.NoProducingWell);

            // Well 3 moved to the second battery four days ago. The second battery is worked out first, while
            // the first still holds rows for the days that are no longer its own.
            await ChangeAsync(s.Three, 4, s.B.ActiveValues with { BatteryId = s.B.Battery2Id });
            await Allocations.RebuildAsync(s.B.Battery2Id);
            await Allocations.RebuildAsync(s.B.BatteryId);

            (await OilAsync(5, s.One, s.Two, s.Three)).ShouldBe(new decimal?[] { 4.20m, 3.10m, 18.40m });
            (await OilAsync(4, s.One, s.Two, s.Three)).ShouldBe(new decimal?[] { 14.79m, 10.91m, 10m });
            (await WellDayAsync(s.Three, 5))!.BatteryId.ShouldBe(s.B.BatteryId);
            (await WellDayAsync(s.Three, 4))!.BatteryId.ShouldBe(s.B.Battery2Id);
            (await WellDayAsync(s.Three, 3))!.BatteryId.ShouldBe(s.B.Battery2Id);
            (await BatteryDayAsync(s.B.BatteryId, 4))!.Participants.ShouldBe(2);
            (await BatteryDayAsync(s.B.Battery2Id, 4))!.OilStatus.ShouldBe(AllocationStatus.Allocated);
            (await AllocatedDaysThatAddUpAsync(s.B.BatteryId)).ShouldBe(3);
            (await AllocatedDaysThatAddUpAsync(s.B.Battery2Id)).ShouldBe(2);
            (await Allocations.MatchesRebuildAsync(s.B.BatteryId)).ShouldBeTrue();
            (await Allocations.MatchesRebuildAsync(s.B.Battery2Id)).ShouldBeTrue();
        });
    }

    [Fact]
    public async Task A_shut_in_well_gets_nothing_and_a_status_left_out_of_allocation_is_not_listed()
    {
        var tenant = await NewTenantAsync("alloc-status");
        await InTenantAsync(tenant, async () =>
        {
            var s = await SeedSiteAsync();
            var statuses = GetRequiredService<IRepository<WellheadDynamics.WellStrap.Lists.CompletionStatus, Guid>>();
            var plugged = await statuses.GetAsync(x => x.Code == "PA");
            foreach (var day in new[] { 5, 4, 3 })
            {
                await DirectAsync(s.B.BatteryId, day, 21.50m, 0, 0);
            }

            // Well 1 was shut in four days ago; well 2 was plugged three days ago.
            await ChangeAsync(s.One, 4, s.B.ActiveValues with { StatusId = s.B.ShutIn });
            await ChangeAsync(s.Two, 3, s.B.ActiveValues with { StatusId = plugged.Id });
            await Allocations.RebuildAsync(s.B.BatteryId);

            (await OilAsync(4, s.One, s.Two, s.Three)).ShouldBe(new decimal?[] { 0m, 3.10m, 18.40m });
            var shutIn = (await WellDayAsync(s.One, 4))!;
            (shutIn.IsProducing, shutIn.OilShare, shutIn.TestDate).ShouldBe((false, 0m, Day(60)));
            var day4 = (await BatteryDayAsync(s.B.BatteryId, 4))!;
            (day4.Participants, day4.Producing, day4.OilTestTotal).ShouldBe((3, 2, 21.50m));

            // Plugged is not a status that takes part: no row at all, and the one producing well takes the day.
            (await OilAsync(3, s.One, s.Two, s.Three)).ShouldBe(new decimal?[] { 0m, null, 21.50m });
            (await WellDayAsync(s.Two, 3)).ShouldBeNull();
            (await BatteryDayAsync(s.B.BatteryId, 3))!.Participants.ShouldBe(2);
        });
    }

    [Fact]
    public async Task Wells_shut_in_together_share_what_the_battery_made_that_day()
    {
        var tenant = await NewTenantAsync("alloc-shutin");
        await InTenantAsync(tenant, async () =>
        {
            var s = await SeedSiteAsync();
            await DirectAsync(s.B.BatteryId, 4, 12.85m, 0, 0);
            await DirectAsync(s.B.BatteryId, 3, 5, 0, 0);
            foreach (var completion in new[] { s.One, s.Two, s.Three })
            {
                await ChangeAsync(completion, 4, s.B.ActiveValues with { StatusId = s.B.ShutIn });
            }

            await Allocations.RebuildAsync(s.B.BatteryId);

            // The day they went down, the tank still rose: theirs, by their tests. The day after, nobody's.
            (await OilAsync(4, s.One, s.Two, s.Three)).ShouldBe(new decimal?[] { 2.10m, 1.55m, 9.20m });
            (await BatteryDayAsync(s.B.BatteryId, 3))!.OilStatus.ShouldBe(AllocationStatus.NoProducingWell);
            (await OilAsync(3, s.One, s.Two, s.Three)).ShouldBe(new decimal?[] { null, null, null });
            // Water and gas were zero that day, so they are allocated: nothing to nobody.
            (await BatteryDayAsync(s.B.BatteryId, 3))!.WaterStatus.ShouldBe(AllocationStatus.Allocated);
            (await WellDayAsync(s.One, 3))!.Water.ShouldBe(0);
        });
    }

    [Fact]
    public async Task An_injection_well_on_the_battery_takes_no_part()
    {
        var tenant = await NewTenantAsync("alloc-class");
        await InTenantAsync(tenant, async () =>
        {
            var s = await SeedSiteAsync();
            var injector = (await AddWellAsync(s.B, "9", new AssignmentValues(s.B.Active, s.B.Injection, BatteryId: s.B.BatteryId))).completion;
            // A completion with no class recorded is taken to produce.
            var unclassed = (await AddWellAsync(s.B, "8", new AssignmentValues(s.B.Active, BatteryId: s.B.BatteryId))).completion;
            await TestAsync(unclassed, 30, 4.30m);
            await DirectAsync(s.B.BatteryId, 3, 30, 0, 0);

            await Allocations.RebuildAsync(s.B.BatteryId);

            (await WellDayAsync(injector, 3)).ShouldBeNull();
            (await OilAsync(3, unclassed))[0].ShouldBe(4.30m);
            (await BatteryDayAsync(s.B.BatteryId, 3))!.Participants.ShouldBe(4);
        });
    }

    [Fact]
    public async Task A_day_with_no_production_row_has_no_allocation_rows()
    {
        var tenant = await NewTenantAsync("alloc-nofigure");
        await InTenantAsync(tenant, async () =>
        {
            var s = await SeedSiteAsync();
            await DirectAsync(s.B.BatteryId, 3, 25.70m, 0, 0);
            await Allocations.RebuildAsync(s.B.BatteryId);
            (await WellDayAsync(s.One, 3)).ShouldNotBeNull();
            (await WellDayAsync(s.One, 4)).ShouldBeNull();
            (await BatteryDayAsync(s.B.BatteryId, 4)).ShouldBeNull();

            // The figure goes away: so does what was shared out of it.
            await Entries.RemoveDirectAsync(await BatteryAsync(s.B.BatteryId), Day(3), true);
            await Calculator.BatteryDayChangedAsync(s.B.BatteryId, Day(3));
            (await Allocations.DaysChangedAsync(s.B.BatteryId, Day(3), Day(3))).ShouldBe(4);

            (await WellDayAsync(s.One, 3)).ShouldBeNull();
            (await BatteryDayAsync(s.B.BatteryId, 3)).ShouldBeNull();
        });
    }

    [Fact]
    public async Task An_untested_well_leaves_the_day_unallocated_with_the_count()
    {
        var tenant = await NewTenantAsync("alloc-notest");
        await InTenantAsync(tenant, async () =>
        {
            var s = await SeedSiteAsync();
            var four = (await AddWellAsync(s.B, "4")).completion;
            var five = (await AddWellAsync(s.B, "5")).completion;
            await DirectAsync(s.B.BatteryId, 3, 25.70m, 0, 10);
            await DirectAsync(s.B.BatteryId, 2, 25.70m, 0, 10);
            await TestAsync(four, 2, 1);
            await TestAsync(five, 2, 1);

            await Allocations.RebuildAsync(s.B.BatteryId);

            var day = (await BatteryDayAsync(s.B.BatteryId, 3))!;
            (day.OilStatus, day.GasStatus, day.LackingTest, day.OilTestTotal).ShouldBe((AllocationStatus.NoTest, AllocationStatus.NoTest, 2, 0m));
            // Nothing was made of water, so water is allocated all the same.
            day.WaterStatus.ShouldBe(AllocationStatus.Allocated);
            // Every well has a row, so the screens can show the day against it, with nothing in it.
            var row = (await WellDayAsync(s.One, 3))!;
            (row.Oil, row.OilShare, row.Water, row.Gas, row.TestDate).ShouldBe((null, null, 0m, null, Day(60)));
            (await WellDayAsync(four, 3))!.TestDate.ShouldBeNull();

            (await BatteryDayAsync(s.B.BatteryId, 2))!.OilStatus.ShouldBe(AllocationStatus.Allocated);
            (await OilAsync(2, four))[0].ShouldBe(GaugingRound(25.70m * 1 / 27.70m));
        });
    }

    private static decimal GaugingRound(decimal value) => Math.Round(value, 2, MidpointRounding.AwayFromZero);

    [Fact]
    public async Task Closed_days_are_skipped_unless_asked()
    {
        var tenant = await NewTenantAsync("alloc-closed");
        await InTenantAsync(tenant, async () =>
        {
            var s = await SeedSiteAsync();
            foreach (var day in new[] { 6, 5, 4 })
            {
                await DirectAsync(s.B.BatteryId, day, 25.70m, 0, 0);
            }

            await Allocations.RebuildAsync(s.B.BatteryId);
            await CloseAsync(s.B.BatteryId, 5);

            // A test dated inside the closed days changes only what is open.
            await TestAsync(s.One, 6, 8.40m);
            (await Allocations.BatteryChangedAsync(s.B.BatteryId, Day(6))).ShouldBe(4);
            (await OilAsync(6, s.One))[0].ShouldBe(4.20m);
            (await OilAsync(5, s.One))[0].ShouldBe(4.20m);
            (await OilAsync(4, s.One))[0].ShouldBe(7.22m);
            (await Allocations.MatchesRebuildAsync(s.B.BatteryId)).ShouldBeTrue();
            (await Allocations.AllChangedAsync()).ShouldBe(0);

            // Asked for by name, the closed days are worked out again too.
            (await Allocations.DaysChangedAsync(s.B.BatteryId, Day(6), Day(5), includeClosed: true)).ShouldBe(8);
            (await OilAsync(6, s.One))[0].ShouldBe(7.22m);
        });
    }

    [Fact]
    public async Task A_rebuild_matches_what_is_stored_and_a_dry_run_changes_nothing()
    {
        var tenant = await NewTenantAsync("alloc-rebuild");
        await InTenantAsync(tenant, async () =>
        {
            var s = await SeedSiteAsync();
            await DirectAsync(s.B.BatteryId, 3, 25.70m, 1, 1);
            (await Allocations.MatchesRebuildAsync(s.B.BatteryId)).ShouldBeFalse();
            (await WellDayAsync(s.One, 3)).ShouldBeNull();

            await Allocations.RebuildAsync(s.B.BatteryId);
            (await Allocations.MatchesRebuildAsync(s.B.BatteryId)).ShouldBeTrue();
            (await Allocations.RebuildAsync(s.B.BatteryId)).ShouldBe(0);

            // Something changes underneath: the check says so, and leaves the stored rows as they were.
            await TestAsync(s.One, 10, 6);
            (await Allocations.MatchesRebuildAsync(s.B.BatteryId)).ShouldBeFalse();
            (await OilAsync(3, s.One))[0].ShouldBe(4.20m);
            (await WellDayAsync(s.One, 3))!.TestDate.ShouldBe(Day(60));
            (await Allocations.RebuildAsync(s.B.BatteryId)).ShouldBe(4);
            (await Allocations.MatchesRebuildAsync(s.B.BatteryId)).ShouldBeTrue();
            // A battery that does not exist has nothing to work out.
            (await Allocations.RebuildAsync(Guid.NewGuid())).ShouldBe(0);
        });
    }

    [Theory]
    [InlineData(TenantTier.Shared)]
    [InlineData(TenantTier.Dedicated)]
    public async Task Allocations_of_one_tenant_are_invisible_to_another_on_both_tiers(TenantTier tier)
    {
        var one = await NewTenantAsync($"alloc-iso-one-{tier}".ToLowerInvariant(), tier);
        var two = await NewTenantAsync($"alloc-iso-two-{tier}".ToLowerInvariant(), tier);
        Site s = null!;
        await InTenantAsync(one, async () =>
        {
            s = await SeedSiteAsync();
            await DirectAsync(s.B.BatteryId, 3, 25.70m, 0, 0);
            await Allocations.RebuildAsync(s.B.BatteryId);
        });
        await InTenantAsync(two, async () =>
        {
            (await GetRequiredService<IRepository<WellDailyAllocation, Guid>>().GetCountAsync()).ShouldBe(0);
            (await GetRequiredService<IRepository<BatteryAllocationDay, Guid>>().GetCountAsync()).ShouldBe(0);
            (await Allocations.RebuildAsync(s.B.BatteryId)).ShouldBe(0);
            (await Allocations.AllChangedAsync()).ShouldBe(0);
        });
        await InTenantAsync(one, async () =>
        {
            (await GetRequiredService<IRepository<WellDailyAllocation, Guid>>().GetCountAsync()).ShouldBe(3);
            (await Allocations.MatchesRebuildAsync(s.B.BatteryId)).ShouldBeTrue();
        });
    }
}
