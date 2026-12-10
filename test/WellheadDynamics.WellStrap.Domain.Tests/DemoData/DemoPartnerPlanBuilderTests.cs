using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using Shouldly;
using Xunit;

namespace WellheadDynamics.WellStrap.DemoData;

public class DemoPartnerPlanBuilderTests
{
    private static readonly DateOnly Today = new(2026, 12, 10);

    /// <summary>Sixty wells on three leases; two in three have a producing completion with a test, and every tenth has two completions.</summary>
    private static List<DemoPartnerWell> Wells(int count = 60) => Enumerable.Range(0, count)
        .Select(i => new DemoPartnerWell(
            Guid.Parse($"00000000-0000-0000-0001-{i + 1:D12}"), new[] { "Mesa Verde Unit", "Cottonwood Draw", "Arroyo Seco" }[i % 3], (i / 3 + 1).ToString(),
            Enumerable.Range(0, i % 10 == 9 ? 2 : 1).Select(c => new DemoTargetCompletion(
                Guid.Parse($"00000000-0000-0000-0002-{i * 2 + c + 1:D12}"), i % 3 != 2, i % 3 == 2 ? null : 4.2m + i % 7, 12.5m + i % 5, i % 4 == 0 ? null : 9m + i % 6)).ToList()))
        .ToList();

    private static readonly DemoPartnerPlan Plan = DemoPartnerPlanBuilder.Build(Wells(), Today);

    [Fact]
    public void The_plan_is_the_same_for_the_same_wells_in_any_order()
    {
        var shuffled = Wells();
        shuffled.Reverse();
        JsonSerializer.Serialize(DemoPartnerPlanBuilder.Build(shuffled, Today)).ShouldBe(JsonSerializer.Serialize(Plan));
    }

    [Fact]
    public void There_are_twelve_partners_and_every_well_has_one_to_three()
    {
        Plan.Partners.Count.ShouldBe(12);
        Plan.Partners[0].Name.ShouldBe(DemoDataPlanBuilder.OperatorName);
        Plan.Partners.Select(x => x.Name).ShouldBeUnique();
        Plan.Partners.ShouldAllBe(x => x.Email.EndsWith(".example") && x.Phone.StartsWith("555-01"));

        var names = Plan.Partners.Select(x => x.Name).ToHashSet();
        var byWell = Plan.Links.ToLookup(x => x.WellId);
        byWell.Count.ShouldBe(60);
        foreach (var well in byWell)
        {
            well.Count().ShouldBeInRange(1, 3);
            well.Select(x => x.PartnerName).ShouldBeUnique();
            well.ShouldAllBe(x => names.Contains(x.PartnerName) && (x.WorkingInterest == null || (x.WorkingInterest > 0 && x.WorkingInterest <= 1)));
            // The operator is in every well.
            well.ShouldContain(x => x.PartnerName == DemoDataPlanBuilder.OperatorName);
        }

        new[] { 1, 2, 3 }.ShouldAllBe(n => byWell.Any(x => x.Count() == n));
        // Exactly two add up to more than the whole well, some have nothing entered, and the rest add up to exactly all of it.
        var totals = byWell.Select(x => x.All(l => l.WorkingInterest == null) ? (decimal?)null : x.Sum(l => l.WorkingInterest ?? 0)).ToList();
        totals.Count(x => x > 1).ShouldBe(2);
        totals.Count(x => x == null).ShouldBeInRange(3, 12);
        totals.Where(x => x is <= 1).ShouldAllBe(x => x == 1m);
        Plan.Links.Count(x => x.PartnerName != DemoDataPlanBuilder.OperatorName).ShouldBeGreaterThan(30);
        Plan.Links.Where(x => x.PartnerName != DemoDataPlanBuilder.OperatorName).Select(x => x.PartnerName).Distinct().Count().ShouldBe(11);
    }

    [Fact]
    public void About_a_fifth_of_producing_completions_get_quarterly_targets_that_never_overlap()
    {
        var producing = Wells().SelectMany(x => x.Completions).Where(x => x.IsProducing && x.Oil != null).Select(x => x.CompletionId).ToHashSet();
        var byCompletion = Plan.Targets.ToLookup(x => x.CompletionId);
        byCompletion.Select(x => x.Key).ShouldAllBe(x => producing.Contains(x));
        byCompletion.Count.ShouldBeInRange(producing.Count / 6, producing.Count / 4);

        var gaps = 0;
        foreach (var completion in byCompletion)
        {
            var periods = completion.OrderBy(x => x.From).ToList();
            periods.Count.ShouldBe(4);
            // From the start of a quarter a year back, the last one until changed.
            periods[0].From.ShouldBe(new DateOnly(2026, 1, 1));
            periods.Last().From.ShouldBe(new DateOnly(2026, 10, 1));
            periods.Last().To.ShouldBeNull();
            periods.Take(3).ShouldAllBe(x => x.To != null && x.To >= x.From);
            for (var i = 1; i < periods.Count; i++)
            {
                periods[i].From.ShouldBeGreaterThan(periods[i - 1].To!.Value);
                gaps += periods[i].From.DayNumber - periods[i - 1].To!.Value.DayNumber > 1 ? 1 : 0;
            }

            periods.ShouldAllBe(x => x.Oil > 0 && decimal.Round(x.Oil!.Value, 2) == x.Oil && (x.Water == null || decimal.Round(x.Water.Value, 2) == x.Water) && x.Comment != null);
        }

        // A few have a gap, so the Missing targets report has something to show.
        gaps.ShouldBeInRange(1, byCompletion.Count - 1);
        Plan.Targets.ShouldContain(x => x.Gas == null);
        Plan.Targets.ShouldContain(x => x.Gas != null);
    }

    [Fact]
    public void A_tenant_with_few_wells_or_none_still_gets_a_plan()
    {
        var none = DemoPartnerPlanBuilder.Build(new List<DemoPartnerWell>(), Today);
        (none.Partners.Count, none.Links.Count, none.Targets.Count).ShouldBe((12, 0, 0));
        var few = DemoPartnerPlanBuilder.Build(Wells(4), Today);
        few.Links.Select(x => x.WellId).Distinct().Count().ShouldBe(4);
        few.Targets.Select(x => x.CompletionId).Distinct().Count().ShouldBeLessThanOrEqualTo(1);
    }
}
