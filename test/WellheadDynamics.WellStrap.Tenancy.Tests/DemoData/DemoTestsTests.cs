using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Shouldly;
using Volo.Abp;
using Volo.Abp.Domain.Repositories;
using WellheadDynamics.WellStrap.DemoData;
using WellheadDynamics.WellStrap.Gauging;
using WellheadDynamics.WellStrap.Operators;
using WellheadDynamics.WellStrap.Tenancy.Gauging;
using WellheadDynamics.WellStrap.Wells;
using Xunit;

namespace WellheadDynamics.WellStrap.Tenancy.DemoData;

public class DemoTestsTests : GaugingTestBase
{
    private IDemoDataAppService Demo => GetRequiredService<IDemoDataAppService>();

    private static int Ago(int planDay) => DemoTestPlanBuilder.InjectionDays - planDay;

    private async Task<Dictionary<string, Well>> CaseWellsAsync()
    {
        var lease = await GetRequiredService<IRepository<Lease, Guid>>().GetAsync(x => x.Name == DemoDataPlanBuilder.CaseLease);
        return (await GetRequiredService<IRepository<Well, Guid>>().GetListAsync(x => x.LeaseId == lease.Id)).ToDictionary(x => x.WellNumber);
    }

    [Fact]
    public async Task Add_tests_completes_a_tenant_loaded_before_this_stage()
    {
        var tenant = await NewTenantAsync("tests-add");

        // Wells only, the way an earlier stage loaded them, and on an earlier day.
        await InTenantAsync(tenant, () => GetRequiredService<DemoDataLoader>().LoadAsync(DemoDataPlanBuilder.Build(new DateOnly(2026, 6, 1))));
        await InTenantAsync(tenant, async () =>
        {
            (await Demo.GetStatusAsync()).CanAddTests.ShouldBeTrue();
            await Demo.AddTestsAsync();
        });
        await InTenantAsync(tenant, async () =>
        {
            (await Demo.GetStatusAsync()).CanAddTests.ShouldBeFalse();
            (await Should.ThrowAsync<BusinessException>(() => Demo.AddTestsAsync())).Code.ShouldBe("WellStrap:DemoData:TestsAlreadyLoaded");

            var tests = await GetRequiredService<IRepository<WellTest, Guid>>().GetListAsync();
            tests.Count.ShouldBeGreaterThan(1500);
            tests.ShouldAllBe(x => x.Date < Today && x.OilRate >= 0 && x.WaterRate >= 0 && x.GasRate >= 0);
            tests.Count(x => x.GasInjected > 0).ShouldBeGreaterThan(0);
            tests.Count(x => !x.UseForAllocation).ShouldBe(1);

            // Every injector's stored days are what a rebuild makes of its readings.
            var readings = await GetRequiredService<IRepository<InjectionReading, Guid>>().GetListAsync();
            var injectors = readings.Select(x => x.CompletionId).Distinct().ToList();
            injectors.Count.ShouldBeGreaterThan(20);
            foreach (var id in injectors)
            {
                (await InjectionCalculator.MatchesRebuildAsync(id)).ShouldBeTrue();
            }

            await The_named_test_cases_read_back_through_the_services();
            await The_named_injection_cases_read_back_through_the_services();
        });
    }

    private async Task The_named_test_cases_read_back_through_the_services()
    {
        var wells = await CaseWellsAsync();
        var six = (await TestsApp.GetForWellAsync(wells[DemoTestPlanBuilder.SixHourCase].Id)).Tests;
        six.Count.ShouldBeGreaterThanOrEqualTo(12);
        six.ShouldAllBe(x => x.TestHours == 6 && x.OilRate == GaugingMath.Round(x.OilVolume!.Value * 4));
        (await TestsApp.GetForWellAsync(wells[DemoTestPlanBuilder.DayLongCase].Id)).Tests.ShouldAllBe(x => x.TestHours == 24 && x.OilRate == x.OilVolume);

        // Two completions in one well: both are tested, and only the first has the test left out of allocation.
        var two = await TestsApp.GetForWellAsync(wells[DemoTestPlanBuilder.NotForAllocationCase].Id);
        two.Completions.Count.ShouldBe(2);
        two.Completions.ShouldAllBe(x => x.IsOffered);
        two.Tests.Select(x => x.CompletionName).Distinct().Count().ShouldBe(2);
        var skipped = two.Tests.Single(x => !x.UseForAllocation);
        skipped.Comments.ShouldNotBeNullOrEmpty();
        skipped.CompletionId.ShouldBe(two.Completions[0].CompletionId);

        var twice = (await TestsApp.GetForWellAsync(wells[DemoTestPlanBuilder.TwiceInAWeekCase].Id)).Tests.Select(x => x.Date).ToList();
        twice.Zip(twice.Skip(1), (later, earlier) => later.DayNumber - earlier.DayNumber).Count(x => x <= 7).ShouldBe(1);

        // The converted well is an injector now: no tests, and not offered for one.
        var injector = await TestsApp.GetForWellAsync(wells[DemoTestPlanBuilder.InjectionCase].Id);
        injector.Tests.ShouldBeEmpty();
        injector.Completions.Single().IsOffered.ShouldBeFalse();

        // The battery list and a sheet see them too.
        var batteries = (await TestsApp.GetBatteriesAsync()).Items;
        batteries.Count.ShouldBe(12);
        batteries.Where(x => x.WellCount > 0).ShouldAllBe(x => x.TestedRecently == x.WellCount && x.LatestTest != null);
        var sheet = await TestsApp.GetSheetAsync(batteries.First(x => x.WellCount > 0).Id, new GetSheetInput { Date = Today });
        sheet.Rows.Count.ShouldBeGreaterThan(0);
        sheet.Rows.ShouldAllBe(x => x.LastDate != null && x.Test == null);
    }

    private async Task The_named_injection_cases_read_back_through_the_services()
    {
        var wells = await CaseWellsAsync();
        var tab = await InjectionApp.GetForWellAsync(wells[DemoTestPlanBuilder.InjectionCase].Id);
        tab.Completions.Single().IsOffered.ShouldBeTrue();
        var water = tab.Days.Where(x => x.Product == InjectionProduct.Water).ToDictionary(x => x.Date);
        var co2 = tab.Days.Where(x => x.Product == InjectionProduct.CarbonDioxide).ToList();
        water.Count.ShouldBe(DemoTestPlanBuilder.InjectionDays);
        co2.Count.ShouldBe(DemoTestPlanBuilder.InjectionDays);
        co2.SkipLast(1).ShouldAllBe(x => x.Reading != null && !x.IsEstimated && x.Volume >= 250);

        // The week nobody read it is shared out evenly and marked estimated, with the day it was read again.
        var week = DemoTestPlanBuilder.MissedWeek.Append(DemoTestPlanBuilder.MissedWeek[^1] + 1).Select(x => water[Day(Ago(x))]).ToList();
        week.Take(7).ShouldAllBe(x => x.Reading == null);
        week[7].Reading.ShouldNotBeNull();
        week.ShouldAllBe(x => x.IsEstimated && x.Volume >= 130 && x.Volume <= 670);
        (week.Max(x => x.Volume!.Value) - week.Min(x => x.Volume!.Value)).ShouldBeLessThanOrEqualTo(0.02m);

        // Replaced with an adjustment: an ordinary day. Replaced without: a negative one, to be found and fixed.
        var adjusted = water[Day(Ago(DemoTestPlanBuilder.AdjustedReplacementDay))];
        adjusted.Adjustment!.Value.ShouldBeGreaterThan(0);
        adjusted.Volume!.Value.ShouldBeInRange(130, 670);
        var plain = water[Day(Ago(DemoTestPlanBuilder.PlainReplacementDay))];
        plain.Volume!.Value.ShouldBeLessThan(0);
        water.Values.Count(x => x.Volume < 0).ShouldBe(1);

        // Yesterday's sheet has every injector read, and the named well on two rows.
        var sheet = await InjectionApp.GetSheetAsync(new GetInjectionSheetInput { Date = Day(1) });
        sheet.Rows.Count.ShouldBeGreaterThan(20);
        sheet.Rows.ShouldAllBe(x => x.Reading != null && x.RouteName != null);
        sheet.Rows.Count(x => x.WellId == wells[DemoTestPlanBuilder.InjectionCase].Id).ShouldBe(2);
        (await InjectionApp.GetSheetAsync(new GetInjectionSheetInput { Date = Today })).Rows.ShouldAllBe(x => x.Reading == null && x.LastDate == Day(1));
    }

    [Fact]
    public async Task Add_tests_without_demo_wells_is_refused()
    {
        var tenant = await NewTenantAsync("tests-none");
        await InTenantAsync(tenant, async () =>
        {
            var b = await SeedBasicsAsync();
            await AddWellAsync(b, "1");
            (await Demo.GetStatusAsync()).CanAddTests.ShouldBeFalse();
            (await Should.ThrowAsync<BusinessException>(() => Demo.AddTestsAsync())).Code.ShouldBe("WellStrap:DemoData:NoDemoWells");
        });
    }
}
