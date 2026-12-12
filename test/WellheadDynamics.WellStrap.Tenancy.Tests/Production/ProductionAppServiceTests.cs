using System;
using System.Linq;
using System.Threading.Tasks;
using Shouldly;
using Volo.Abp;
using Volo.Abp.Authorization;
using Volo.Abp.Domain.Entities;
using WellheadDynamics.WellStrap.Gauging;
using WellheadDynamics.WellStrap.Permissions;
using WellheadDynamics.WellStrap.Production;
using WellheadDynamics.WellStrap.Tenants;
using WellheadDynamics.WellStrap.Wells;
using Xunit;

namespace WellheadDynamics.WellStrap.Tenancy.Production;

public class ProductionAppServiceTests : ProductionTestBase
{
    private IProductionAppService Production => GetRequiredService<IProductionAppService>();

    /// <summary>A day well inside last month, so that the tests do not depend on today's place in its month.</summary>
    private static DateOnly LastMonth(int day) => new DateOnly(Today.Year, Today.Month, 1).AddMonths(-1).AddDays(day - 1);

    private static string Month => LastMonth(1).ToString("yyyy-MM");

    private static int Ago(DateOnly date) => Today.DayNumber - date.DayNumber;

    private static GetMonthInput In(string? month = null) => new() { Month = month ?? Month };

    /// <summary>
    /// Last month: three producers on the first battery (tests 4.20 / 3.10 / 18.40, with water and gas on
    /// the first and third), which made 25.70 of oil, 36 of water and 142 of gas on the 10th to the 14th.
    /// Well 3 moved to the second battery on the 13th; the second battery made 10 of oil on the 12th to 14th.
    /// A fourth well came onto the first battery on the 14th with no test.
    /// </summary>
    private record Site(Basics B, Completion One, Completion Two, Completion Three, Completion Four);

    private async Task<Site> SeedSiteAsync()
    {
        var b = await SeedBasicsAsync();
        var one = (await AddWellAsync(b, "1")).completion;
        var two = (await AddWellAsync(b, "2")).completion;
        var three = (await AddWellAsync(b, "3")).completion;
        await TestAsync(one, Ago(LastMonth(1)), 4.20m, 12, 9);
        await TestAsync(two, Ago(LastMonth(1)), 3.10m);
        await TestAsync(three, Ago(LastMonth(1)), 18.40m, 6, 62);
        var four = (await AddWellAsync(b, "4", effective: LastMonth(14))).completion;
        await ChangeAsync(three, Ago(LastMonth(13)), b.ActiveValues with { BatteryId = b.Battery2Id });
        for (var day = 10; day <= 14; day++)
        {
            await DirectAsync(b.BatteryId, Ago(LastMonth(day)), 25.70m, 36, 142);
            if (day >= 12)
            {
                await DirectAsync(b.Battery2Id, Ago(LastMonth(day)), 10, 0, 0);
            }
        }

        return new Site(b, one, two, three, four);
    }

    [Fact]
    public async Task The_month_lists_batteries_with_totals_and_days_not_allocated()
    {
        var tenant = await NewTenantAsync("prod-month");
        await InTenantAsync(tenant, async () =>
        {
            var s = await SeedSiteAsync();

            var month = await Production.GetMonthAsync(In());

            month.Month.ShouldBe(Month);
            month.Days.ShouldBe(DateTime.DaysInMonth(LastMonth(1).Year, LastMonth(1).Month));
            month.Batteries.Select(x => x.Name).ShouldBe(new[] { "Arroyo Central", "Bluff North" });
            var first = month.Batteries[0];
            (first.Id, first.Oil, first.Water, first.Gas, first.DaysGauged).ShouldBe((s.B.BatteryId, 128.50m, 180m, 710m, 5));
            // The 14th has an untested well.
            (first.DaysNotAllocated, first.Wells).ShouldBe((1, 3));
            first.RouteName.ShouldBeNull();
            // The second battery made oil on the 12th with nobody on it.
            var second = month.Batteries[1];
            (second.Oil, second.DaysGauged, second.DaysNotAllocated, second.Wells).ShouldBe((30m, 3, 1, 1));

            // This month has nothing yet, and counts only the days that have come.
            var now = await Production.GetMonthAsync(In(Today.ToString("yyyy-MM")));
            now.Days.ShouldBe(Today.Day);
            now.Batteries.ShouldAllBe(x => x.DaysGauged == 0 && x.Oil == 0 && x.Wells == 0);
            (await Production.GetMonthAsync(In(Today.AddMonths(1).ToString("yyyy-MM")))).Days.ShouldBe(0);
        });
    }

    [Fact]
    public async Task A_batterys_month_has_its_days_and_what_each_well_got()
    {
        var tenant = await NewTenantAsync("prod-battery");
        await InTenantAsync(tenant, async () =>
        {
            var s = await SeedSiteAsync();
            await CloseAsync(s.B.BatteryId, Ago(LastMonth(10)));

            var month = await Production.GetBatteryMonthAsync(s.B.BatteryId, In());

            (month.BatteryId, month.BatteryName, month.Month, month.ClosedThrough, month.CanRecalculate)
                .ShouldBe((s.B.BatteryId, "Arroyo Central", Month, LastMonth(10), true));
            month.BatteryDays.Select(x => x.Date).ShouldBe(Enumerable.Range(10, 5).Select(LastMonth));
            var tenth = month.BatteryDays[0];
            (tenth.Oil, tenth.Water, tenth.Gas, tenth.Participants, tenth.Producing).ShouldBe((25.70m, 36m, 142m, 3, 3));
            (tenth.OilStatus, tenth.OilTestTotal, tenth.WaterTestTotal, tenth.GasTestTotal).ShouldBe((AllocationStatus.Allocated, 25.70m, 18m, 71m));
            var thirteenth = month.BatteryDays[3];
            (thirteenth.Participants, thirteenth.OilTestTotal).ShouldBe((2, 7.30m));
            var fourteenth = month.BatteryDays[4];
            (fourteenth.OilStatus, fourteenth.WaterStatus, fourteenth.LackingTest, fourteenth.OilTestTotal)
                .ShouldBe((AllocationStatus.NoTest, AllocationStatus.NoTest, 1, null));

            month.Wells.Select(x => x.Name).ShouldBe(new[] { "Arroyo State # 1", "Arroyo State # 2", "Arroyo State # 3", "Arroyo State # 4" });
            var one = month.Wells[0];
            (one.CompletionId, one.WellId, one.StatusName, one.IsProducing).ShouldBe((s.One.Id, s.One.WellId, "Active", true));
            (one.TestDate, one.TestOilRate, one.TestWaterRate, one.TestGasRate).ShouldBe((LastMonth(1), 4.20m, 12m, 9m));
            one.Days.Select(x => (x.Date, x.Oil)).ShouldBe(new (DateOnly, decimal?)[]
            {
                (LastMonth(10), 4.20m), (LastMonth(11), 4.20m), (LastMonth(12), 4.20m), (LastMonth(13), 14.79m), (LastMonth(14), null)
            });
            (one.Days[0].Water, one.Days[0].Gas).ShouldBe((24m, 18m));
            // Well 3 left on the 13th: it has only the days it was here, and its share is as of its last one.
            var three = month.Wells[2];
            three.Days.Select(x => x.Date).ShouldBe(new[] { LastMonth(10), LastMonth(11), LastMonth(12) });
            three.OilShare!.Value.ShouldBe(18.40m / 25.70m, 0.0000001m);
            // Well 4 came on the 14th and has no test.
            var four = month.Wells[3];
            (four.Days.Single().Date, four.Days.Single().Oil, four.TestDate, four.OilShare).ShouldBe((LastMonth(14), null, null, null));

            // The other battery in the same month.
            var other = await Production.GetBatteryMonthAsync(s.B.Battery2Id, In());
            other.BatteryDays.Select(x => x.OilStatus).ShouldBe(new[] { AllocationStatus.NoProducingWell, AllocationStatus.Allocated, AllocationStatus.Allocated });
            other.Wells.Single().Days.Select(x => x.Oil).ShouldBe(new decimal?[] { 10m, 10m });

            // A month with nothing.
            var empty = await Production.GetBatteryMonthAsync(s.B.BatteryId, In("2020-01"));
            (empty.Days, empty.BatteryDays.Count, empty.Wells.Count).ShouldBe((31, 0, 0));
        });
    }

    [Fact]
    public async Task A_wells_production_is_by_month_and_by_day_across_a_battery_change()
    {
        var tenant = await NewTenantAsync("prod-well");
        await InTenantAsync(tenant, async () =>
        {
            var s = await SeedSiteAsync();
            await DirectAsync(s.B.Battery2Id, 0, 7.50m, 2, 3);

            var well = await Production.GetForWellAsync(s.Three.WellId);

            well.Completions.Single().CompletionId.ShouldBe(s.Three.Id);
            well.Completions.Single().Name.ShouldBe("Arroyo State # 3");
            well.Months.Select(x => x.Month).ShouldBe(new[] { Today.ToString("yyyy-MM"), Month });
            // 18.40 on the 10th to 12th on the first battery, then 10 on the 13th and 14th on the second.
            var last = well.Months[1];
            last.BatteryNames.ShouldBe(new[] { "Arroyo Central", "Bluff North" });
            (last.CompletionId, last.Days, last.DaysAllocated, last.DaysProducing).ShouldBe((s.Three.Id, 5, 5, 5));
            (last.Oil, last.Water, last.Gas).ShouldBe((75.20m, 36m, 372m));
            var now = well.Months[0];
            (now.Oil, now.Water, now.Gas, now.Days, now.BatteryNames.Single()).ShouldBe((7.50m, 2m, 3m, 1, "Bluff North"));

            // The last ninety days, oldest first, for the graph.
            var recent = (await Production.GetWellHistoryAsync(s.Three.WellId, new GetWellHistoryInput { Range = WellHistoryRange.Days90 })).Points;
            recent.Select(x => x.Date).ShouldBe(recent.Select(x => x.Date).OrderBy(x => x));
            (recent.Last().Date, recent.Last().Oil, recent.Last().CompletionId).ShouldBe((Today, 7.50m, s.Three.Id));
            recent.Count.ShouldBe(6);

            var days = (await Production.GetWellMonthAsync(s.Three.WellId, In())).Items;
            days.Select(x => x.Date).ShouldBe(new[] { 14, 13, 12, 11, 10 }.Select(LastMonth));
            var thirteenth = days[1];
            (thirteenth.BatteryId, thirteenth.BatteryName, thirteenth.Oil, thirteenth.OilShare, thirteenth.OilStatus)
                .ShouldBe((s.B.Battery2Id, "Bluff North", 10m, 1m, AllocationStatus.Allocated));
            var twelfth = days[2];
            (twelfth.BatteryName, twelfth.Oil, twelfth.Water, twelfth.Gas).ShouldBe(("Arroyo Central", 18.40m, 12m, 124m));
            (twelfth.TestDate, twelfth.TestOilRate, twelfth.TestWaterRate, twelfth.TestGasRate, twelfth.IsProducing)
                .ShouldBe((LastMonth(1), 18.40m, 6m, 62m, true));
        });
    }

    [Fact]
    public async Task A_month_with_days_not_allocated_says_how_many_days_its_totals_cover()
    {
        var tenant = await NewTenantAsync("prod-partial");
        await InTenantAsync(tenant, async () =>
        {
            var s = await SeedSiteAsync();

            // Well 1: four allocated days and the 14th, which was not, with the reason on the day.
            var month = (await Production.GetForWellAsync(s.One.WellId)).Months.Single(x => x.Month == Month);
            (month.Days, month.DaysAllocated, month.Oil).ShouldBe((5, 4, 4.20m * 3 + 14.79m));
            var day = (await Production.GetWellMonthAsync(s.One.WellId, In())).Items[0];
            (day.Date, day.Oil, day.Water, day.OilStatus, day.OilShare).ShouldBe((LastMonth(14), null, null, AllocationStatus.NoTest, null));

            // A well shut in for a day is there, allocated nothing, and counted as not producing.
            await ChangeAsync(s.Two, Ago(LastMonth(11)), s.B.ActiveValues with { StatusId = s.B.ShutIn });
            await ChangeAsync(s.Two, Ago(LastMonth(12)), s.B.ActiveValues);
            await Allocations.RebuildAsync(s.B.BatteryId);
            var two = (await Production.GetForWellAsync(s.Two.WellId)).Months.Single(x => x.Month == Month);
            (two.Days, two.DaysAllocated, two.DaysProducing).ShouldBe((5, 4, 4));

            // A well never on a gauged battery has nothing to show.
            var injector = await AddInjectorAsync(s.B, "9");
            var nothing = await Production.GetForWellAsync(injector.WellId);
            (nothing.Months.Count, nothing.Completions.Count).ShouldBe((0, 1));
        });
    }

    [Fact]
    public async Task Recalculate_redoes_the_month_and_touches_closed_days_only_when_asked()
    {
        var tenant = await NewTenantAsync("prod-recalc");
        await InTenantAsync(tenant, async () =>
        {
            var s = await SeedSiteAsync();
            await CloseAsync(s.B.BatteryId, Ago(LastMonth(11)));
            // A test entered behind the product's back, dated in the closed days.
            await Tests.SetAsync(s.One, LastMonth(10), new WellTestValues(Oil: 8.40m), true);

            var month = await Production.RecalculateAsync(s.B.BatteryId, new RecalculateInput { Month = Month });
            month.Wells[0].Days.Select(x => x.Oil).ShouldBe(new decimal?[] { 4.20m, 4.20m, 7.22m, 18.77m, null });

            month = await Production.RecalculateAsync(s.B.BatteryId, new RecalculateInput { Month = Month, IncludeClosed = true });
            month.Wells[0].Days.Select(x => x.Oil).ShouldBe(new decimal?[] { 7.22m, 7.22m, 7.22m, 18.77m, null });
            (await Allocations.MatchesRebuildAsync(s.B.BatteryId)).ShouldBeTrue();
        });
    }

    [Fact]
    public async Task A_month_must_be_a_year_and_a_month()
    {
        var tenant = await NewTenantAsync("prod-badmonth");
        await InTenantAsync(tenant, async () =>
        {
            var s = await SeedSiteAsync();
            foreach (var bad in new[] { "2026", "2026-13", "December", "2026-1-1", "26-12" })
            {
                (await Should.ThrowAsync<BusinessException>(() => Production.GetMonthAsync(In(bad)))).Code.ShouldBe("WellStrap:Production:InvalidMonth");
            }

            (await Should.ThrowAsync<BusinessException>(() => Production.GetBatteryMonthAsync(s.B.BatteryId, In("x")))).Code
                .ShouldBe("WellStrap:Production:InvalidMonth");
        });
    }

    [Fact]
    public async Task Seeing_needs_production_a_wells_tab_needs_wells_and_recalculating_needs_close()
    {
        var tenant = await NewTenantAsync("prod-permissions");
        await InTenantAsync(tenant, async () =>
        {
            var s = await SeedSiteAsync();
            using (Permissions.Deny(WellStrapPermissions.Production.Default))
            {
                await Should.ThrowAsync<AbpAuthorizationException>(() => Production.GetMonthAsync(In()));
                await Should.ThrowAsync<AbpAuthorizationException>(() => Production.GetBatteryMonthAsync(s.B.BatteryId, In()));
                await Should.ThrowAsync<AbpAuthorizationException>(() => Production.GetForWellAsync(s.One.WellId));
                await Should.ThrowAsync<AbpAuthorizationException>(() => Production.GetWellMonthAsync(s.One.WellId, In()));
                await Should.ThrowAsync<AbpAuthorizationException>(() => Production.RecalculateAsync(s.B.BatteryId, new RecalculateInput { Month = Month }));
            }

            using (Permissions.Deny(WellStrapPermissions.Wells.Default))
            {
                await Should.ThrowAsync<AbpAuthorizationException>(() => Production.GetForWellAsync(s.One.WellId));
                await Should.ThrowAsync<AbpAuthorizationException>(() => Production.GetWellMonthAsync(s.One.WellId, In()));
                (await Production.GetMonthAsync(In())).Batteries.Count.ShouldBe(2);
            }

            using (Permissions.Deny(WellStrapPermissions.Gauging.Close))
            {
                (await Production.GetBatteryMonthAsync(s.B.BatteryId, In())).CanRecalculate.ShouldBeFalse();
                await Should.ThrowAsync<AbpAuthorizationException>(() => Production.RecalculateAsync(s.B.BatteryId, new RecalculateInput { Month = Month }));
            }

            // Production is its own permission: someone who may not gauge can still see it.
            using (Permissions.Deny(WellStrapPermissions.Gauging.Default))
            {
                (await Production.GetBatteryMonthAsync(s.B.BatteryId, In())).BatteryDays.Count.ShouldBe(5);
            }
        });
    }

    [Theory]
    [InlineData(TenantTier.Shared)]
    [InlineData(TenantTier.Dedicated)]
    public async Task Production_of_one_tenant_is_invisible_to_another_on_both_tiers(TenantTier tier)
    {
        var one = await NewTenantAsync($"prod-iso-one-{tier}".ToLowerInvariant(), tier);
        var two = await NewTenantAsync($"prod-iso-two-{tier}".ToLowerInvariant(), tier);
        Site s = null!;
        await InTenantAsync(one, async () => s = await SeedSiteAsync());
        await InTenantAsync(two, async () =>
        {
            await SeedBasicsAsync();
            (await Production.GetMonthAsync(In())).Batteries.ShouldAllBe(x => x.DaysGauged == 0 && x.Oil == 0);
            await Should.ThrowAsync<EntityNotFoundException>(() => Production.GetBatteryMonthAsync(s.B.BatteryId, In()));
            await Should.ThrowAsync<EntityNotFoundException>(() => Production.GetForWellAsync(s.One.WellId));
            await Should.ThrowAsync<EntityNotFoundException>(() => Production.GetWellMonthAsync(s.One.WellId, In()));
            await Should.ThrowAsync<EntityNotFoundException>(() => Production.RecalculateAsync(s.B.BatteryId, new RecalculateInput { Month = Month }));
        });
        await InTenantAsync(one, async () => (await Production.GetMonthAsync(In())).Batteries[0].Oil.ShouldBe(128.50m));
    }
}
