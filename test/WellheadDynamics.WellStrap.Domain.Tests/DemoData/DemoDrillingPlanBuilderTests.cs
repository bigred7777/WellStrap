using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using Shouldly;
using WellheadDynamics.WellStrap.Drilling;
using Xunit;

namespace WellheadDynamics.WellStrap.DemoData;

public class DemoDrillingPlanBuilderTests
{
    /// <summary>Six wells: the third has two wellbores and the fourth has no total depth.</summary>
    private static List<DemoDrillingWell> Wells() => Enumerable.Range(0, 6)
        .Select(i => new DemoDrillingWell(
            Guid.Parse($"00000000-0000-0000-0001-{i + 1:D12}"), Guid.Parse($"00000000-0000-0000-0003-{i + 1:D12}"), new[] { "Mesa Verde Unit", "Cottonwood Draw" }[i % 2],
            (i + 1).ToString(), i == 3 ? null : 6200m + i * 950, i == 2 ? 2 : 1, new DateOnly(2024, 1, 1).AddDays(i * 40)))
        .ToList();

    private static readonly DemoDrillingPlan Plan = DemoDrillingPlanBuilder.Build(Wells());

    [Fact]
    public void The_plan_is_the_same_for_the_same_wells_in_any_order()
    {
        var shuffled = Wells();
        shuffled.Reverse();
        JsonSerializer.Serialize(DemoDrillingPlanBuilder.Build(shuffled)).ShouldBe(JsonSerializer.Serialize(Plan));
    }

    [Fact]
    public void Two_plain_wells_get_a_job_of_nine_to_twelve_days_that_ends_before_they_produced()
    {
        Plan.Jobs.Count.ShouldBe(2);
        var wells = Wells().ToDictionary(x => x.WellId);
        foreach (var job in Plan.Jobs)
        {
            var well = wells[job.WellId];
            (well.Wellbores, well.TotalDepth).ShouldBe((1, job.ProposedDepth));
            job.Days.Count.ShouldBeInRange(9, 12);
            job.Days.Select(x => x.Date).ShouldBe(Enumerable.Range(0, job.Days.Count).Select(i => job.Days[0].Date.AddDays(i)));
            job.Days.Last().Date.ShouldBeLessThan(well.FirstProduction);
            (job.Spud, job.Days.First().Date).ShouldBe((job.Days.First().Date, job.Spud));
            job.TotalDepthDate.ShouldBe(job.Days.First(x => x.Depth == job.ProposedDepth).Date);
        }

        Plan.Jobs.Select(x => x.Rig).ShouldBeUnique();
        DemoDrillingPlanBuilder.Build(new List<DemoDrillingWell>()).Jobs.ShouldBeEmpty();
    }

    [Fact]
    public void Every_days_log_covers_its_twenty_four_hours_on_the_quarter_hour_with_listed_operations()
    {
        var start = new TimeOnly(6, 0);
        foreach (var day in Plan.Jobs.SelectMany(x => x.Days))
        {
            var ends = day.Lines.Select(x => DrillingRules.EndMinutes(start, x.To)).ToList();
            ends.ShouldBe(ends.OrderBy(x => x));
            ends.ShouldBeUnique();
            ends.Last().ShouldBe(1440);
            day.Lines.ShouldAllBe(x => x.To.Minute % 15 == 0 && x.Description.Length > 0);
            day.Lines.Select(x => x.Operation).ShouldBeSubsetOf(DemoDrillingPlanBuilder.Operations);
        }

        DemoDrillingPlanBuilder.Operations.ShouldBeSubsetOf(Lists.DefaultListsDataSeedContributor.DefaultDrillingOperations);
    }

    [Fact]
    public void Depths_never_fall_and_end_at_the_proposed_depth_and_the_mud_is_within_range()
    {
        foreach (var job in Plan.Jobs)
        {
            var depths = job.Days.Select(x => x.Depth).ToList();
            depths.ShouldBe(depths.OrderBy(x => x));
            depths.Last().ShouldBe(job.ProposedDepth);
            depths.First().ShouldBeGreaterThan(0);
            job.Days.ShouldAllBe(x => x.MudWeight >= 8.3m && x.MudWeight <= 10.5m && decimal.Round(x.MudWeight, 1) == x.MudWeight && x.Viscosity >= 28 && x.Viscosity <= 60);
            job.Days.ShouldAllBe(x => decimal.Round(x.Depth, 0) == x.Depth);
        }
    }

    [Fact]
    public void Bits_follow_one_another_and_their_runs_add_up_to_what_they_drilled()
    {
        foreach (var job in Plan.Jobs)
        {
            job.Bits.Count.ShouldBeInRange(2, 3);
            job.Bits.Select(x => x.Number).ShouldBe(Enumerable.Range(1, job.Bits.Count));
            job.Bits[0].DepthIn.ShouldBe(0);
            job.Bits.Last().DepthOut.ShouldBe(job.ProposedDepth);
            for (var i = 1; i < job.Bits.Count; i++)
            {
                job.Bits[i].DepthIn.ShouldBe(job.Bits[i - 1].DepthOut);
            }

            foreach (var bit in job.Bits)
            {
                var runs = job.Days.SelectMany(x => x.Runs).Where(x => x.BitNumber == bit.Number).ToList();
                runs.ShouldNotBeEmpty();
                runs.Sum(x => x.Feet).ShouldBe(bit.DepthOut - bit.DepthIn);
                runs.ShouldAllBe(x => x.Hours > 0 && x.Hours <= 24 && decimal.Round(x.Hours, 1) == x.Hours && x.Feet > 0);
            }

            // A day's bit hours are the hours its log gives to drilling.
            foreach (var day in job.Days)
            {
                var ends = day.Lines.Select(x => DrillingRules.EndMinutes(new TimeOnly(6, 0), x.To)).ToList();
                var hours = DrillingRules.Hours(ends);
                var drilling = day.Lines.Select((x, i) => x.Operation == "Drilling" ? hours[i] : 0).Sum();
                day.Runs.Sum(x => x.Hours).ShouldBe(drilling);
                day.Runs.Select(x => x.BitNumber).ShouldBeUnique();
            }
        }
    }

    [Fact]
    public void Costs_are_in_dollars_and_cents_every_day_and_the_afe_is_a_little_more_than_was_spent()
    {
        foreach (var job in Plan.Jobs)
        {
            job.Days.ShouldAllBe(x => x.Costs.Count >= 3);
            var costs = job.Days.SelectMany(x => x.Costs).ToList();
            costs.ShouldAllBe(x => x.Amount > 0 && decimal.Round(x.Amount, 2) == x.Amount);
            costs.Select(x => x.Item).Distinct().ShouldBeSubsetOf(DemoDrillingPlanBuilder.ExpenseItems.Select(x => x.Name));
            var spent = costs.Sum(x => x.Amount);
            job.AfeAmount.ShouldBeGreaterThan(spent);
            job.AfeAmount.ShouldBeLessThan(spent * 1.2m);
            (job.AfeAmount % 1000).ShouldBe(0);
            job.AfeNumber.ShouldStartWith("D-");
        }

        Plan.Jobs.Select(x => x.AfeNumber).ShouldBeUnique();
        DemoDrillingPlanBuilder.ExpenseItems.ShouldContain(x => x.Class == DrillingClass.TangibleDrilling);
        DemoDrillingPlanBuilder.ExpenseItems.ShouldContain(x => x.Class == DrillingClass.IntangibleDrilling);
    }
}
