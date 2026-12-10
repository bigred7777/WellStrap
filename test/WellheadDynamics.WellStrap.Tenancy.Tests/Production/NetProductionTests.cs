using System;
using System.Linq;
using System.Threading.Tasks;
using Shouldly;
using Volo.Abp.Domain.Entities;
using Volo.Abp.Domain.Repositories;
using WellheadDynamics.WellStrap.Access;
using WellheadDynamics.WellStrap.Production;
using WellheadDynamics.WellStrap.Tenancy.Reports;
using WellheadDynamics.WellStrap.Wells;
using Xunit;

namespace WellheadDynamics.WellStrap.Tenancy.Production;

/// <summary>
/// Two wells on one battery for the first ten days of last month. Well 1 tests 5.40 oil, 16.60 water and
/// 11 gas; well 2 half that. Days 4 and 5 are not gauged. Well 1 is shut in on days 6 to 8, when the
/// battery makes only well 2's share. Well 1 is 100% working and 82.5% net with a target of 5.5 oil and
/// 17 water from the 1st; well 2 has no interests and a target of 3 oil from the 7th.
/// </summary>
public class NetProductionTests : ReportTestBase
{
    private IProductionAppService Production => GetRequiredService<IProductionAppService>();
    private ITargetsAppService Targets => GetRequiredService<ITargetsAppService>();
    private static DateOnly LastMonth(int day) => new DateOnly(Today.Year, Today.Month, 1).AddMonths(-1).AddDays(day - 1);
    private static string Month => LastMonth(1).ToString("yyyy-MM");
    private static int Ago(DateOnly date) => Today.DayNumber - date.DayNumber;

    private record Site(Basics B, Well One, Completion C1, Well Two, Completion C2);

    private async Task<Site> SeedAsync()
    {
        var b = await SeedBasicsAsync();
        var (one, c1) = await AddWellAsync(b, "1");
        var (two, c2) = await AddWellAsync(b, "2");
        c1.SetInterests(1m, 0.825m, 0.825m);
        await GetRequiredService<IRepository<Completion, Guid>>().UpdateAsync(c1, autoSave: true);
        await TestAsync(c1, Ago(LastMonth(1)), 5.40m, 16.60m, 11);
        await TestAsync(c2, Ago(LastMonth(1)), 2.70m, 8.30m, 5.5m);
        await ChangeAsync(c1, Ago(LastMonth(6)), b.ActiveValues with { StatusId = b.ShutIn });
        await ChangeAsync(c1, Ago(LastMonth(9)), b.ActiveValues);
        foreach (var day in new[] { 1, 2, 3, 6, 7, 8, 9, 10 })
        {
            var down = day is >= 6 and <= 8;
            await DirectAsync(b.BatteryId, Ago(LastMonth(day)), down ? 2.70m : 8.10m, down ? 8.30m : 24.90m, down ? 5.5m : 16.5m);
        }

        await Targets.AddToCompletionAsync(c1.Id, new SaveTargetDto { From = LastMonth(1), Oil = 5.5m, Water = 17m });
        await Targets.AddToCompletionAsync(c2.Id, new SaveTargetDto { From = LastMonth(7), Oil = 3m });
        return new Site(b, one, c1, two, c2);
    }

    [Fact]
    public async Task A_wells_month_reads_gross_and_net_against_its_target()
    {
        var tenant = await NewTenantAsync("net-month");
        Site s = null!;
        await InTenantAsync(tenant, async () => s = await SeedAsync());
        await InTenantAsync(tenant, async () =>
        {
            var production = await Production.GetForWellAsync(s.One.Id);
            var completion = production.Completions.Single();
            (completion.WorkingInterest, completion.NetOilInterest, completion.NetGasInterest, completion.MissingInterests, completion.HasTargets)
                .ShouldBe((1m, 0.825m, 0.825m, null, true));

            var month = production.Months.Single(x => x.Month == Month);
            // Five producing days at 5.40 and three shut in at nothing: the shut-in days count against the target.
            (month.Oil, month.Water, month.Gas, month.Days).ShouldBe((27.00m, 83.00m, 55m, 8));
            (month.NetOil, month.NetWater, month.NetGas).ShouldBe((22.28m, 83.00m, 45.38m));
            (month.OilTarget, month.OilDifference, month.OilPercent).ShouldBe((44.00m, -17.00m, 61.4m));
            (month.NetOilTarget, month.NetOilDifference, month.NetOilPercent).ShouldBe((36.30m, -14.03m, 61.4m));
            month.DaysWithoutTarget.ShouldBe(0);

            // The days say the same, and add up to the month.
            var days = (await Production.GetWellMonthAsync(s.One.Id, new GetMonthInput { Month = Month })).Items;
            days.Count.ShouldBe(8);
            days.Single(x => x.Date == LastMonth(1)).ShouldSatisfyAllConditions(
                x => (x.Oil, x.NetOil, x.NetWater, x.NetGas).ShouldBe((5.40m, 4.455m, 16.60m, 9.075m)));
            days.Single(x => x.Date == LastMonth(7)).ShouldSatisfyAllConditions(x => (x.Oil, x.NetOil).ShouldBe((0m, 0m)));
            NetRules.Round2(days.Sum(x => x.NetOil)).ShouldBe(month.NetOil);
            NetRules.Round2(days.Sum(x => x.NetGas)).ShouldBe(month.NetGas);
            production.Recent.Where(x => x.Date == LastMonth(1)).ShouldAllBe(x => x.NetOil == 4.455m);
        });
    }

    [Fact]
    public async Task A_completion_without_interests_has_blank_net_and_production_is_set_against_the_days_that_have_a_target()
    {
        var tenant = await NewTenantAsync("net-blank");
        await InTenantAsync(tenant, async () =>
        {
            var s = await SeedAsync();
            var production = await Production.GetForWellAsync(s.Two.Id);
            var completion = production.Completions.Single();
            (completion.WorkingInterest, completion.MissingInterests, completion.HasTargets).ShouldBe((null, "working, net oil and net gas", true));

            var month = production.Months.Single(x => x.Month == Month);
            (month.Oil, month.NetOil, month.NetWater, month.NetGas).ShouldBe((21.60m, null, null, null));
            // Days 1 to 3 were producing with no target; 7 to 10 had one. Four days at 2.70 against four at 3.
            (month.OilTarget, month.OilDifference, month.OilPercent, month.DaysWithoutTarget).ShouldBe((12.00m, -1.20m, 90.0m, 4));
            (month.NetOilTarget, month.NetOilDifference, month.NetOilPercent).ShouldBe((null, null, null));
            (await Production.GetWellMonthAsync(s.Two.Id, new GetMonthInput { Month = Month })).Items.ShouldAllBe(x => x.NetOil == null && x.Oil == 2.70m);

            // Only the net oil interest: oil is net, the others stay blank and are named.
            s.C2.SetInterests(null, 0.5m, null);
            await GetRequiredService<IRepository<Completion, Guid>>().UpdateAsync(s.C2, autoSave: true);
            production = await Production.GetForWellAsync(s.Two.Id);
            production.Completions.Single().MissingInterests.ShouldBe("working and net gas");
            month = production.Months.Single(x => x.Month == Month);
            (month.NetOil, month.NetWater, month.NetGas, month.NetOilTarget, month.NetOilDifference).ShouldBe((10.80m, null, null, 6.00m, -0.60m));
        });
    }

    [Fact]
    public async Task A_well_with_no_target_has_blank_target_columns_and_a_shut_in_day_expects_nothing()
    {
        var tenant = await NewTenantAsync("net-none");
        await InTenantAsync(tenant, async () =>
        {
            var s = await SeedAsync();
            foreach (var target in (await Targets.GetForWellAsync(s.One.Id)).Items)
            {
                await Targets.DeleteAsync(target.Id);
            }

            var production = await Production.GetForWellAsync(s.One.Id);
            production.Completions.Single().HasTargets.ShouldBeFalse();
            var month = production.Months.Single(x => x.Month == Month);
            // The three shut-in days expect nothing, which is a target of nothing met by nothing; the five producing days have none.
            (month.OilTarget, month.OilDifference, month.OilPercent, month.DaysWithoutTarget).ShouldBe((0m, 0m, null, 5));
            (month.Oil, month.NetOil).ShouldBe((27.00m, 22.28m));

            var user = Guid.NewGuid();
            await LimitAsync(user, (AccessKind.Route, s.B.Route2Id));
            await AsUserAsync(user, async () =>
            {
                (await Should.ThrowAsync<EntityNotFoundException>(() => Production.GetForWellAsync(s.One.Id))).Id.ShouldBe(s.One.Id);
                (await Should.ThrowAsync<EntityNotFoundException>(() => Production.GetWellMonthAsync(s.One.Id, new GetMonthInput { Month = Month }))).Id.ShouldBe(s.One.Id);
            });
        });
    }
}
