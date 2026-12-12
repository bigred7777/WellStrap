using System;
using System.Linq;
using System.Threading.Tasks;
using Shouldly;
using Volo.Abp.Authorization;
using Volo.Abp.Domain.Entities;
using Volo.Abp.Domain.Repositories;
using WellheadDynamics.WellStrap.Access;
using WellheadDynamics.WellStrap.Permissions;
using WellheadDynamics.WellStrap.Production;
using WellheadDynamics.WellStrap.Wells;
using Xunit;

namespace WellheadDynamics.WellStrap.Tenancy.Production;

/// <summary>
/// A well's production as points for a graph. The site is NetTestBase's: well 1 made 5.40 of oil on
/// days 1 to 3, 9 and 10 of last month and nothing on 6 to 8, when it was shut in.
/// </summary>
public class WellHistoryTests : NetTestBase
{
    private static GetWellHistoryInput Of(WellHistoryRange range) => new() { Range = range };

    private static DateOnly ThisMonth => new(Today.Year, Today.Month, 1);

    /// <summary>Takes a product off some of a completion's days, as when it could not be allocated.</summary>
    private async Task WithoutOilAsync(Completion completion, params int[] days)
    {
        var rows = GetRequiredService<IRepository<WellDailyAllocation, Guid>>();
        foreach (var row in await rows.GetListAsync(x => x.CompletionId == completion.Id))
        {
            if (days.Contains(row.Date.Day) && row.Date >= LastMonth(1) && row.Date < ThisMonth)
            {
                row.Set(row.ToDay() with { Oil = null, OilShare = null });
                await rows.UpdateAsync(row, autoSave: true);
            }
        }
    }

    [Fact]
    public async Task Ninety_days_is_one_point_a_day_per_completion_oldest_first()
    {
        var tenant = await NewTenantAsync("history-days");
        await InTenantAsync(tenant, async () =>
        {
            var s = await SeedAsync();

            var history = await Production.GetWellHistoryAsync(s.One.Id, Of(WellHistoryRange.Days90));

            (history.Range, history.Monthly, history.From, history.To).ShouldBe((WellHistoryRange.Days90, false, Today.AddDays(-89), Today));
            history.Completions.Single().CompletionId.ShouldBe(s.C1.Id);
            history.Points.Select(x => x.Date).ShouldBe(new[] { 1, 2, 3, 6, 7, 8, 9, 10 }.Select(LastMonth));
            var first = history.Points[0];
            (first.CompletionId, first.Oil, first.Water, first.Gas).ShouldBe((s.C1.Id, 5.40m, 16.60m, 11m));
            (first.OilDays, first.WaterDays, first.GasDays, first.Days).ShouldBe((1, 1, 1, 1));
            (first.NetOil, first.NetWater, first.NetGas).ShouldBe((4.455m, 16.60m, 9.075m));
            // A shut-in day was allocated nothing, which is a figure.
            var shut = history.Points.Single(x => x.Date == LastMonth(7));
            (shut.Oil, shut.OilDays).ShouldBe((0m, 1));

            // A year is daily too, and starts a year back.
            var year = await Production.GetWellHistoryAsync(s.One.Id, Of(WellHistoryRange.Year1));
            (year.Monthly, year.From, year.Points.Count).ShouldBe((false, Today.AddYears(-1).AddDays(1), 8));
        });
    }

    [Fact]
    public async Task A_day_with_a_product_not_allocated_has_no_figure_for_it_and_rests_on_no_day()
    {
        var tenant = await NewTenantAsync("history-gap");
        await InTenantAsync(tenant, async () =>
        {
            var s = await SeedAsync();
            await WithoutOilAsync(s.C1, 2);

            var point = (await Production.GetWellHistoryAsync(s.One.Id, Of(WellHistoryRange.Days90))).Points.Single(x => x.Date == LastMonth(2));

            (point.Oil, point.NetOil, point.OilDays).ShouldBe((null, null, 0));
            (point.Water, point.WaterDays, point.Days).ShouldBe((16.60m, 1, 1));
        });
    }

    [Fact]
    public async Task Three_years_is_one_point_a_month_and_its_rate_is_the_volume_over_the_days_allocated()
    {
        var tenant = await NewTenantAsync("history-months");
        await InTenantAsync(tenant, async () =>
        {
            var s = await SeedAsync();
            // Oil was allocated on five of the month's eight days: 27.00 over five days.
            await WithoutOilAsync(s.C1, 6, 7, 8);

            var history = await Production.GetWellHistoryAsync(s.One.Id, Of(WellHistoryRange.Years3));

            (history.Monthly, history.From, history.To).ShouldBe((true, ThisMonth.AddMonths(-35), Today));
            var point = history.Points.Single();
            (point.Date, point.CompletionId).ShouldBe((LastMonth(1), s.C1.Id));
            (point.Oil, point.OilDays, point.Days).ShouldBe((5.40m, 5, 8));
            // Gas was allocated on all eight: 55 over eight days.
            (point.Gas, point.GasDays).ShouldBe((6.88m, 8));
        });
    }

    [Fact]
    public async Task A_month_with_a_product_allocated_on_no_day_has_no_figure_for_it()
    {
        var tenant = await NewTenantAsync("history-none");
        await InTenantAsync(tenant, async () =>
        {
            var s = await SeedAsync();
            await WithoutOilAsync(s.C1, 1, 2, 3, 6, 7, 8, 9, 10);

            var point = (await Production.GetWellHistoryAsync(s.One.Id, Of(WellHistoryRange.Years3))).Points.Single();

            (point.Oil, point.NetOil, point.OilDays).ShouldBe((null, null, 0));
            point.Water.ShouldNotBeNull();
            (point.WaterDays, point.Days).ShouldBe((8, 8));
        });
    }

    [Fact]
    public async Task All_starts_at_the_month_of_the_wells_first_allocated_day()
    {
        var tenant = await NewTenantAsync("history-all");
        await InTenantAsync(tenant, async () =>
        {
            var s = await SeedAsync();
            await DirectAsync(s.B.BatteryId, 0, 8.10m, 24.90m, 16.5m);

            var history = await Production.GetWellHistoryAsync(s.One.Id, Of(WellHistoryRange.All));

            (history.Monthly, history.From, history.To).ShouldBe((true, LastMonth(1), Today));
            history.Points.Select(x => x.Date).ShouldBe(new[] { LastMonth(1), ThisMonth });
            (history.Points[1].Oil, history.Points[1].OilDays).ShouldBe((5.40m, 1));
        });
    }

    [Fact]
    public async Task A_well_with_nothing_allocated_has_no_points()
    {
        var tenant = await NewTenantAsync("history-empty");
        await InTenantAsync(tenant, async () =>
        {
            var s = await SeedAsync();
            var (well, _) = await AddWellAsync(s.B, "9", s.B.ActiveValues with { BatteryId = null });

            var history = await Production.GetWellHistoryAsync(well.Id, Of(WellHistoryRange.All));

            (history.Points.Count, history.Completions.Count, history.Targets.Count).ShouldBe((0, 1, 0));
            (history.From, history.To).ShouldBe((ThisMonth, Today));
        });
    }

    [Fact]
    public async Task Net_figures_use_the_interests_and_are_blank_without_them()
    {
        var tenant = await NewTenantAsync("history-net");
        await InTenantAsync(tenant, async () =>
        {
            var s = await SeedAsync();

            // Well 1: five days of 4.455 net oil and 9.075 net gas, over the month's eight days.
            var one = (await Production.GetWellHistoryAsync(s.One.Id, Of(WellHistoryRange.Years3))).Points.Single();
            (one.NetOil, one.NetGas).ShouldBe((2.78m, 5.67m));

            // Well 2 has no interests: its net is blank, never the gross figure.
            var two = (await Production.GetWellHistoryAsync(s.Two.Id, Of(WellHistoryRange.Years3))).Points.Single();
            two.Oil.ShouldNotBeNull();
            (two.NetOil, two.NetWater, two.NetGas).ShouldBe((null, null, null));
            (await Production.GetWellHistoryAsync(s.Two.Id, Of(WellHistoryRange.Days90))).Points.ShouldAllBe(x => x.NetOil == null && x.Oil != null);
        });
    }

    [Fact]
    public async Task Targets_that_overlap_the_range_come_with_it()
    {
        var tenant = await NewTenantAsync("history-targets");
        await InTenantAsync(tenant, async () =>
        {
            var s = await SeedAsync();
            await Targets.AddToCompletionAsync(s.C1.Id, new SaveTargetDto { From = new DateOnly(2001, 1, 1), To = new DateOnly(2001, 12, 31), Oil = 40m });

            var history = await Production.GetWellHistoryAsync(s.One.Id, Of(WellHistoryRange.Days90));

            var target = history.Targets.Single();
            (target.CompletionId, target.From, target.To, target.Oil, target.Water).ShouldBe((s.C1.Id, LastMonth(1), null, 5.5m, 17m));
            (await Targets.GetForWellAsync(s.One.Id)).Items.Count.ShouldBe(2);
        });
    }

    [Fact]
    public async Task A_well_outside_a_limited_users_access_is_not_found()
    {
        var tenant = await NewTenantAsync("history-access");
        await InTenantAsync(tenant, async () =>
        {
            var s = await SeedAsync();
            var user = Guid.NewGuid();
            await LimitAsync(user, (AccessKind.Route, s.B.Route2Id));

            await AsUserAsync(user, async () =>
                (await Should.ThrowAsync<EntityNotFoundException>(() => Production.GetWellHistoryAsync(s.One.Id, Of(WellHistoryRange.All)))).Id.ShouldBe(s.One.Id));
        });
    }

    [Fact]
    public async Task It_needs_wells_and_production()
    {
        var tenant = await NewTenantAsync("history-permissions");
        await InTenantAsync(tenant, async () =>
        {
            var s = await SeedAsync();
            using (Permissions.Deny(WellStrapPermissions.Production.Default))
            {
                await Should.ThrowAsync<AbpAuthorizationException>(() => Production.GetWellHistoryAsync(s.One.Id, Of(WellHistoryRange.Days90)));
            }

            using (Permissions.Deny(WellStrapPermissions.Wells.Default))
            {
                await Should.ThrowAsync<AbpAuthorizationException>(() => Production.GetWellHistoryAsync(s.One.Id, Of(WellHistoryRange.Days90)));
            }

            (await Production.GetWellHistoryAsync(s.One.Id, Of(WellHistoryRange.Days90))).Points.Count.ShouldBe(8);
        });
    }
}
