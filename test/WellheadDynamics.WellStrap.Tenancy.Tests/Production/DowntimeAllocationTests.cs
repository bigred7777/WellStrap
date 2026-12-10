using System;
using System.Linq;
using System.Threading.Tasks;
using Shouldly;
using Volo.Abp.Domain.Repositories;
using WellheadDynamics.WellStrap.Production;
using WellheadDynamics.WellStrap.Wells;
using Xunit;

namespace WellheadDynamics.WellStrap.Tenancy.Production;

/// <summary>
/// Two wells on the first battery, tested at 6 and 4 barrels a day; the battery makes 20 a day for six
/// days. With nobody down the wells get 12 and 8.
/// </summary>
public class DowntimeAllocationTests : ProductionTestBase
{
    private record Site(Basics B, Well Well, Completion One, Completion Two);

    private WellEventManager Events => GetRequiredService<WellEventManager>();

    private static DateTime At(int daysAgo, int hour, int minute = 0) => Day(daysAgo).ToDateTime(new TimeOnly(hour, minute));

    private static WellEventValues Down(DateTime from, DateTime? to = null) => new(WellEventCategory.Subsurface, "Rod part", DownFrom: from, BackOn: to);

    private async Task<Site> SeedSiteAsync(int firstDay = 6, int lastDay = 1)
    {
        var b = await SeedBasicsAsync();
        var (well, one) = await AddWellAsync(b, "1");
        var two = (await AddWellAsync(b, "2")).completion;
        await TestAsync(one, 60, 6);
        await TestAsync(two, 60, 4);
        for (var day = firstDay; day >= lastDay; day--)
        {
            await DirectAsync(b.BatteryId, day, 20, 0, 0);
        }

        return new Site(b, well, one, two);
    }

    private async Task<(decimal? One, decimal? Two, decimal Hours)> OnAsync(Site s, int daysAgo)
    {
        var oil = await OilAsync(daysAgo, s.One, s.Two);
        return (oil[0], oil[1], (await WellDayAsync(s.One, daysAgo))!.HoursDown);
    }

    [Fact]
    public async Task With_no_events_nothing_stored_changes()
    {
        var tenant = await NewTenantAsync("dt-none");
        await InTenantAsync(tenant, async () =>
        {
            var s = await SeedSiteAsync();
            (await OnAsync(s, 3)).ShouldBe((12m, 8m, 0m));
            (await GetRequiredService<IRepository<WellDailyAllocation, Guid>>().GetListAsync()).ShouldAllBe(x => x.HoursDown == 0);
            (await Allocations.MatchesRebuildAsync(s.B.BatteryId)).ShouldBeTrue();
        });
    }

    [Fact]
    public async Task Marking_a_well_down_and_back_on_changes_the_days_it_covers_and_no_others()
    {
        var tenant = await NewTenantAsync("dt-mark");
        await InTenantAsync(tenant, async () =>
        {
            var s = await SeedSiteAsync();

            // Down at noon five days ago: half that day, and every day since.
            var e = await Events.MarkDownAsync(s.Well, At(5, 12), null, null);
            (await OnAsync(s, 6)).ShouldBe((12m, 8m, 0m));
            // 6 x 12/24 = 3 against 4: three sevenths of 20.
            (await OnAsync(s, 5)).ShouldBe((8.57m, 11.43m, 12m));
            (await OnAsync(s, 4)).ShouldBe((0m, 20m, 24m));
            (await OnAsync(s, 1)).ShouldBe((0m, 20m, 24m));

            // The Production pages are told the hours, on the battery's month and on the well's.
            var service = GetRequiredService<IProductionAppService>();
            var month = Day(5).ToString("yyyy-MM");
            var onBattery = await service.GetBatteryMonthAsync(s.B.BatteryId, new GetMonthInput { Month = month });
            onBattery.Wells.Single(x => x.CompletionId == s.One.Id).Days.Single(x => x.Date == Day(5)).HoursDown.ShouldBe(12);
            onBattery.Wells.Single(x => x.CompletionId == s.Two.Id).Days.Single(x => x.Date == Day(5)).HoursDown.ShouldBe(0);
            (await service.GetWellMonthAsync(s.Well.Id, new GetMonthInput { Month = month })).Items.Single(x => x.Date == Day(5)).HoursDown.ShouldBe(12);

            // Back on at six the next morning: 6 x 18/24 = 4.5 against 4.
            await Events.MarkBackOnAsync(e, At(4, 6), null);
            (await OnAsync(s, 5)).ShouldBe((8.57m, 11.43m, 12m));
            (await OnAsync(s, 4)).ShouldBe((10.59m, 9.41m, 6m));
            (await OnAsync(s, 3)).ShouldBe((12m, 8m, 0m));
            (await AllocatedDaysThatAddUpAsync(s.B.BatteryId)).ShouldBe(6);
            (await Allocations.MatchesRebuildAsync(s.B.BatteryId)).ShouldBeTrue();

            // It was really back on the same evening: the next day is no longer touched and is put back.
            await Events.UpdateFieldAsync(e, new FieldEventValues(At(5, 12), At(5, 18), null, null));
            (await OnAsync(s, 5)).ShouldBe((10.59m, 9.41m, 6m));
            (await OnAsync(s, 4)).ShouldBe((12m, 8m, 0m));

            // A second event over the same hours is not counted twice.
            var again = await Events.CreateAsync(s.Well, Down(At(5, 14), At(5, 16)));
            (await OnAsync(s, 5)).ShouldBe((10.59m, 9.41m, 6m));
            await Events.DeleteAsync(again, mayRemoveCosts: false);

            // The event was a mistake: everything is as it was before it.
            await Events.DeleteAsync(e, mayRemoveCosts: false);
            for (var day = 6; day >= 1; day--)
            {
                (await OnAsync(s, day)).ShouldBe((12m, 8m, 0m));
            }

            (await Allocations.MatchesRebuildAsync(s.B.BatteryId)).ShouldBeTrue();
        });
    }

    [Fact]
    public async Task A_well_left_down_gets_nothing_on_days_gauged_afterwards()
    {
        var tenant = await NewTenantAsync("dt-open");
        await InTenantAsync(tenant, async () =>
        {
            var s = await SeedSiteAsync(firstDay: 6, lastDay: 4);
            await Events.MarkDownAsync(s.Well, At(5, 0), null, null);

            await DirectAsync(s.B.BatteryId, 3, 20, 0, 0);
            (await OnAsync(s, 3)).ShouldBe((0m, 20m, 24m));
            (await Allocations.MatchesRebuildAsync(s.B.BatteryId)).ShouldBeTrue();
        });
    }

    [Fact]
    public async Task Closed_days_are_left_as_they_were_until_someone_redoes_them()
    {
        var tenant = await NewTenantAsync("dt-closed");
        await InTenantAsync(tenant, async () =>
        {
            var s = await SeedSiteAsync();
            await CloseAsync(s.B.BatteryId, 5);

            // Down across the last closed day and the first open one.
            await Events.CreateAsync(s.Well, Down(At(5, 12), At(4, 12)));
            (await OnAsync(s, 5)).ShouldBe((12m, 8m, 0m));
            (await OnAsync(s, 4)).ShouldBe((8.57m, 11.43m, 12m));

            // Both wells' rows for the closed day, and the battery's own row for it.
            (await Allocations.DaysChangedAsync(s.B.BatteryId, Day(6), Day(5), includeClosed: true)).ShouldBe(3);
            (await OnAsync(s, 5)).ShouldBe((8.57m, 11.43m, 12m));
            (await OnAsync(s, 6)).ShouldBe((12m, 8m, 0m));
        });
    }

    [Fact]
    public async Task A_well_that_changed_battery_while_down_is_reduced_on_each_for_its_own_days()
    {
        var tenant = await NewTenantAsync("dt-moved");
        await InTenantAsync(tenant, async () =>
        {
            var s = await SeedSiteAsync();
            var elsewhere = s.B.ActiveValues with { BatteryId = s.B.Battery2Id };
            var three = (await AddWellAsync(s.B, "3", elsewhere)).completion;
            await TestAsync(three, 60, 5);
            for (var day = 6; day >= 1; day--)
            {
                await DirectAsync(s.B.Battery2Id, day, 9, 0, 0);
            }

            // Well 1 goes to the second battery four days ago.
            await ChangeAsync(s.One, 4, elsewhere);
            await Allocations.RebuildAsync(s.B.BatteryId);
            await Allocations.RebuildAsync(s.B.Battery2Id);
            var before = (await OilAsync(4, s.One, three));
            before.Sum().ShouldBe(9m);

            await Events.CreateAsync(s.Well, Down(At(5, 12), At(4, 12)));

            // Five days ago it was still on the first battery, down half the day.
            (await OnAsync(s, 5)).ShouldBe((8.57m, 11.43m, 12m));
            // Four days ago it was on the second: 6 x 12/24 = 3 against 5, three eighths of 9.
            var after = await OilAsync(4, s.One, three);
            after.Sum().ShouldBe(9m);
            after[0]!.Value.ShouldBe(3.375m, 0.01m);
            after[0]!.Value.ShouldBeLessThan(before[0]!.Value);
            (await WellDayAsync(s.One, 4))!.HoursDown.ShouldBe(12);
            (await WellDayAsync(s.One, 4))!.BatteryId.ShouldBe(s.B.Battery2Id);
            (await Allocations.MatchesRebuildAsync(s.B.BatteryId)).ShouldBeTrue();
            (await Allocations.MatchesRebuildAsync(s.B.Battery2Id)).ShouldBeTrue();
        });
    }

    [Fact]
    public async Task A_status_that_is_not_producing_still_decides_and_a_full_day_test_still_wins()
    {
        var tenant = await NewTenantAsync("dt-status");
        await InTenantAsync(tenant, async () =>
        {
            var s = await SeedSiteAsync();

            // Both wells shut in four days ago: that day's oil is theirs by their tests, whatever one's events say.
            await ChangeAsync(s.One, 4, s.B.ActiveValues with { StatusId = s.B.ShutIn });
            await ChangeAsync(s.Two, 4, s.B.ActiveValues with { StatusId = s.B.ShutIn });
            await Allocations.RebuildAsync(s.B.BatteryId);
            (await OnAsync(s, 4)).ShouldBe((12m, 8m, 0m));
            await Events.CreateAsync(s.Well, Down(At(4, 2), At(4, 22)));
            (await OnAsync(s, 4)).ShouldBe((12m, 8m, 20m));

            // Six days ago well 1 was tested for the whole day, so it was up for the whole day.
            await Events.CreateAsync(s.Well, Down(At(6, 6), At(6, 18)));
            (await OnAsync(s, 6)).ShouldBe((8.57m, 11.43m, 12m));
            await Tests.SetAsync(s.One, Day(6), new WellheadDynamics.WellStrap.Gauging.WellTestValues(TestHours: 24, Oil: 6, UseForAllocation: true), true);
            await Allocations.RebuildAsync(s.B.BatteryId);
            (await OnAsync(s, 6)).ShouldBe((12m, 8m, 12m));
        });
    }
}
