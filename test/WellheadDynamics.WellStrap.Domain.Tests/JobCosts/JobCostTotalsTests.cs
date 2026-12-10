using System;
using Shouldly;
using Xunit;

namespace WellheadDynamics.WellStrap.JobCosts;

public class JobCostTotalsTests
{
    [Fact]
    public void A_credit_takes_away_and_a_cent_is_kept()
    {
        JobCostTotals.Sum(new[] { 1050m, 975m, 400m, -1200m }).ShouldBe(1225m);
        JobCostTotals.Sum(new[] { 0.01m, 0.01m, 0.01m }).ShouldBe(0.03m);
        JobCostTotals.Sum(Array.Empty<decimal>()).ShouldBe(0m);
    }

    [Fact]
    public void Spending_is_set_against_the_budget()
    {
        JobCostTotals.Against(13620m, 28000m).ShouldBe((14380m, 48.6m));
        JobCostTotals.Against(13620m, null).ShouldBe((null, null));
        JobCostTotals.Against(30000m, 28000m).ShouldBe((-2000m, 107.1m));
        JobCostTotals.Against(-500m, 1000m).ShouldBe((1500m, -50m));
        JobCostTotals.Against(0m, 28000m).ShouldBe((28000m, 0m));
    }

    [Fact]
    public void An_afe_number_is_matched_whatever_its_case_or_spacing()
    {
        JobCostTotals.AfeKey(" w-2611 ").ShouldBe(JobCostTotals.AfeKey("W-2611"));
        JobCostTotals.AfeKey("W-2611").ShouldBe("W-2611");
        JobCostTotals.AfeKey("W-2612").ShouldNotBe(JobCostTotals.AfeKey("W-2611"));
        JobCostTotals.AfeKey(null).ShouldBeNull();
        JobCostTotals.AfeKey("  ").ShouldBeNull();
    }

    [Fact]
    public void Events_that_share_a_number_share_its_largest_amount()
    {
        JobCostTotals.SharedBudget(new decimal?[] { 20000m, null, 28000m, 25000m }).ShouldBe(28000m);
        JobCostTotals.SharedBudget(new decimal?[] { null, null }).ShouldBeNull();
        JobCostTotals.SharedBudget(Array.Empty<decimal?>()).ShouldBeNull();
    }
}
