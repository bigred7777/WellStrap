using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using Shouldly;
using WellheadDynamics.WellStrap.JobCosts;
using WellheadDynamics.WellStrap.Lists;
using WellheadDynamics.WellStrap.Wells;
using Xunit;

namespace WellheadDynamics.WellStrap.DemoData;

public class DemoCostPlanBuilderTests
{
    private static readonly string[] Summaries = { "Rod part", "Pump change", "Tubing leak", "Hole in casing", "Stuck pump" };

    /// <summary>Forty rig jobs of two to four days, on ten wells.</summary>
    private static List<DemoRigJob> Jobs(int count = 40) => Enumerable.Range(0, count)
        .Select(i => new DemoRigJob(
            Guid.Parse($"00000000-0000-0000-0000-{i + 1:D12}"), i % 2 == 0 ? "Mesa Verde Unit" : "Cottonwood Draw", (i % 10 + 1).ToString(), new DateOnly(2025, 1, 1).AddDays(i * 9),
            Summaries[i % Summaries.Length],
            Enumerable.Range(0, 2 + i % 3).Select(d => new DemoRigDay(new DateOnly(2025, 1, 2).AddDays(i * 9 + d), d == 0 ? 9.5m : 4 + d)).ToList()))
        .ToList();

    private static readonly DemoCostPlan Plan = DemoCostPlanBuilder.Build(Jobs());

    [Fact]
    public void The_plan_is_the_same_for_the_same_events_in_any_order()
    {
        var shuffled = Jobs();
        shuffled.Reverse();
        JsonSerializer.Serialize(DemoCostPlanBuilder.Build(shuffled)).ShouldBe(JsonSerializer.Serialize(Plan));
    }

    [Fact]
    public void Every_day_of_every_job_gets_three_to_six_lines_that_keep_the_rules()
    {
        var items = DefaultListsDataSeedContributor.DefaultExpenseItems.Select(x => x.Name).ToHashSet();
        var companies = Plan.ServiceCompanies.Select(x => x.Name).ToHashSet();
        companies.Count.ShouldBe(3);
        Plan.Jobs.Count.ShouldBe(40);
        foreach (var (job, source) in Plan.Jobs.Zip(Jobs().OrderBy(x => x.Date).ThenBy(x => x.EventId)))
        {
            job.EventId.ShouldBe(source.EventId);
            job.Days.Select(x => x.WorkDate).ShouldBe(source.Days.Select(x => x.WorkDate));
            foreach (var day in job.Days)
            {
                day.Lines.Count.ShouldBeInRange(3, 6);
                day.Lines.ShouldAllBe(x => items.Contains(x.ExpenseItem) && x.Amount != 0 && decimal.Round(x.Amount, 2) == x.Amount && Math.Abs(x.Amount) <= JobCostConsts.MaxAmount);
                day.Lines.Where(x => x.ServiceCompany != null).ShouldAllBe(x => companies.Contains(x.ServiceCompany!));
                // Rig time is what the day's hours come to.
                day.Lines.Count(x => x.ExpenseItem == "Rig time").ShouldBe(1);
            }
        }

        var lines = Plan.Jobs.SelectMany(x => x.Days).SelectMany(x => x.Lines).ToList();
        lines.Count(x => x.ServiceCompany != null).ShouldBeInRange(lines.Count / 5, lines.Count * 4 / 5);
        lines.Select(x => x.ExpenseItem).Distinct().Count().ShouldBeGreaterThan(6);
        lines.ShouldContain(x => x.Amount < 0, "a credit, so a demo shows one");
        Plan.Jobs.Select(x => x.ExpenseClass).Distinct().Count().ShouldBe(3);
    }

    [Fact]
    public void About_a_dozen_jobs_have_an_afe_two_are_over_and_two_share_one()
    {
        var withAfe = Plan.Jobs.Where(x => x.AfeNumber != null).ToList();
        withAfe.Count.ShouldBe(13);
        withAfe.Select(x => x.AfeNumber).Distinct().Count().ShouldBe(12);
        Plan.Jobs.Where(x => x.AfeNumber == null).ShouldAllBe(x => x.AfeAmount == null);

        static decimal Spent(DemoJobCosts job) => job.Days.SelectMany(x => x.Lines).Sum(x => x.Amount);
        withAfe.Count(x => x.AfeAmount != null && Spent(x) > x.AfeAmount).ShouldBe(2);
        withAfe.Where(x => x.AfeAmount != null).ShouldAllBe(x => x.AfeAmount > 0 && x.AfeAmount % 500 == 0);

        // The shared AFE is one budget, on one of its two events, and the two together are inside it.
        var shared = withAfe.GroupBy(x => x.AfeNumber).Single(x => x.Count() == 2).ToList();
        shared.Count(x => x.AfeAmount != null).ShouldBe(1);
        shared.Sum(Spent).ShouldBeLessThan(shared.Max(x => x.AfeAmount)!.Value);
        withAfe.ShouldAllBe(x => x.ExpenseClass != ExpenseClass.LeaseOperating);
    }

    [Fact]
    public void A_tenant_with_few_jobs_or_none_still_gets_a_plan()
    {
        DemoCostPlanBuilder.Build(new List<DemoRigJob>()).Jobs.ShouldBeEmpty();
        var few = DemoCostPlanBuilder.Build(Jobs(4));
        few.Jobs.Count.ShouldBe(4);
        few.Jobs.Count(x => x.AfeNumber != null).ShouldBeInRange(1, 4);
    }
}
