using System;
using System.Collections.Generic;
using System.Linq;
using Shouldly;
using Xunit;

namespace WellheadDynamics.WellStrap.Production;

public class AllocationRulesTests
{
    private static readonly Guid A = Guid.Parse("00000000-0000-0000-0000-00000000000a");
    private static readonly Guid B = Guid.Parse("00000000-0000-0000-0000-00000000000b");
    private static readonly Guid C = Guid.Parse("00000000-0000-0000-0000-00000000000c");

    private static Participant Producing(Guid id, decimal? rate, string? name = null) => new(id, name ?? id.ToString()[^1..], true, false, rate, false);

    private static Participant Down(Guid id, decimal? rate, bool justShutIn = false, bool fullDayTestToday = false) =>
        new(id, id.ToString()[^1..], false, justShutIn, rate, fullDayTestToday);

    private static decimal[] Volumes(ProductResult result, params Guid[] ids) => ids.Select(x => result.Wells[x].Volume).ToArray();

    [Fact]
    public void No_battery_figure_is_not_gauged()
    {
        var result = AllocationRules.Share(null, new[] { Producing(A, 4), Producing(B, 6) });
        result.Status.ShouldBe(AllocationStatus.NotGauged);
        result.Wells.ShouldBeEmpty();
    }

    [Fact]
    public void One_producing_well_takes_everything()
    {
        // Even with no test, and whatever the others' old tests say.
        var result = AllocationRules.Share(41.77m, new[] { Producing(A, null), Down(B, 9), Down(C, null) });
        result.Status.ShouldBe(AllocationStatus.Allocated);
        Volumes(result, A, B, C).ShouldBe(new[] { 41.77m, 0m, 0m });
        result.Wells[A].Share.ShouldBe(1);
        result.Wells[B].Share.ShouldBe(0);
    }

    [Fact]
    public void Wells_share_by_their_tests()
    {
        var result = AllocationRules.Share(25.00m, new[] { Producing(A, 4.20m), Producing(B, 3.10m), Producing(C, 18.40m) });
        result.Status.ShouldBe(AllocationStatus.Allocated);
        // 25.70 of tests: 4.0856, 3.0156 and 17.8988 round to 25.01, and the largest gives up the cent.
        Volumes(result, A, B, C).ShouldBe(new[] { 4.09m, 3.02m, 17.89m });
        result.Wells[C].Share.ShouldBe(18.40m / 25.70m, 0.00000001m);
        result.EffectiveTotal.ShouldBe(25.70m);
        result.LackingTest.ShouldBe(0);
    }

    [Fact]
    public void A_well_that_is_not_producing_gets_nothing()
    {
        var result = AllocationRules.Share(30m, new[] { Producing(A, 10), Producing(B, 20), Down(C, 50) });
        Volumes(result, A, B, C).ShouldBe(new[] { 10m, 20m, 0m });
        result.EffectiveTotal.ShouldBe(30);
    }

    [Fact]
    public void A_full_day_test_today_counts_even_when_not_producing()
    {
        // Tested for the whole day, then shut in: the day's test is what it made.
        var result = AllocationRules.Share(30m, new[] { Producing(A, 10), Down(B, 5, fullDayTestToday: true) });
        Volumes(result, A, B).ShouldBe(new[] { 20m, 10m });

        // And it is the only well with anything to its name when the other is down too.
        var alone = AllocationRules.Share(12m, new[] { Down(A, 10), Down(B, 5, fullDayTestToday: true) });
        Volumes(alone, A, B).ShouldBe(new[] { 0m, 12m });
    }

    [Fact]
    public void A_producing_well_without_a_test_stops_the_day()
    {
        var result = AllocationRules.Share(30m, new[] { Producing(A, 10), Producing(B, null), Producing(C, null), Down(Guid.NewGuid(), null) });
        result.Status.ShouldBe(AllocationStatus.NoTest);
        result.LackingTest.ShouldBe(2);
        result.Wells.ShouldBeEmpty();
    }

    [Fact]
    public void A_zero_day_gives_every_well_zero_even_without_tests()
    {
        var result = AllocationRules.Share(0m, new[] { Producing(A, 10), Producing(B, null), Down(C, null) });
        result.Status.ShouldBe(AllocationStatus.Allocated);
        Volumes(result, A, B, C).ShouldBe(new[] { 0m, 0m, 0m });
    }

    [Fact]
    public void Tests_that_are_all_zero_share_evenly()
    {
        var result = AllocationRules.Share(9m, new[] { Producing(A, 0), Producing(B, 0), Producing(C, 0), Down(Guid.NewGuid(), 7) });
        Volumes(result, A, B, C).ShouldBe(new[] { 3m, 3m, 3m });
    }

    [Fact]
    public void Nobody_producing_and_nothing_made_is_zero()
    {
        var result = AllocationRules.Share(0m, new[] { Down(A, 4), Down(B, null) });
        result.Status.ShouldBe(AllocationStatus.Allocated);
        Volumes(result, A, B).ShouldBe(new[] { 0m, 0m });
    }

    [Fact]
    public void Wells_just_shut_in_share_what_was_made()
    {
        // The tank still rose on the day the wells went down: it is theirs, by their tests.
        var result = AllocationRules.Share(12m, new[] { Down(A, 2, justShutIn: true), Down(B, 6, justShutIn: true), Down(C, 100) });
        result.Status.ShouldBe(AllocationStatus.Allocated);
        Volumes(result, A, B, C).ShouldBe(new[] { 3m, 9m, 0m });

        var even = AllocationRules.Share(12m, new[] { Down(A, 0, justShutIn: true), Down(B, 0, justShutIn: true), Down(C, 100) });
        Volumes(even, A, B, C).ShouldBe(new[] { 6m, 6m, 0m });
    }

    [Fact]
    public void Just_shut_in_without_a_test_is_no_test()
    {
        var result = AllocationRules.Share(12m, new[] { Down(A, 2, justShutIn: true), Down(B, null, justShutIn: true) });
        result.Status.ShouldBe(AllocationStatus.NoTest);
        result.LackingTest.ShouldBe(1);
    }

    [Fact]
    public void Nobody_producing_and_something_made_is_no_producing_well()
    {
        AllocationRules.Share(12m, new[] { Down(A, 2), Down(B, 6) }).Status.ShouldBe(AllocationStatus.NoProducingWell);
    }

    [Fact]
    public void No_participants_and_something_made_is_no_producing_well()
    {
        AllocationRules.Share(12m, Array.Empty<Participant>()).Status.ShouldBe(AllocationStatus.NoProducingWell);
        AllocationRules.Share(0m, Array.Empty<Participant>()).Status.ShouldBe(AllocationStatus.Allocated);
    }

    [Fact]
    public void The_remainder_goes_to_the_largest_share_first_by_name_on_a_tie()
    {
        var result = AllocationRules.Share(10m, new[] { Producing(C, 5, "Unit # 3"), Producing(A, 5, "Unit # 1"), Producing(B, 5, "Unit # 2") });
        Volumes(result, A, B, C).ShouldBe(new[] { 3.34m, 3.33m, 3.33m });
    }

    [Theory]
    [InlineData("0.01")]
    [InlineData("0.05")]
    [InlineData("-12.37")]
    [InlineData("1000000.01")]
    [InlineData("33.33")]
    [InlineData("7")]
    public void Wells_always_sum_to_the_battery(string figure)
    {
        var battery = decimal.Parse(figure, System.Globalization.CultureInfo.InvariantCulture);
        var rates = new[] { 4.2m, 3.1m, 18.4m, 5.1m, 3.3m, 2.9m, 6.0m };
        var wells = rates.Select((x, i) => Producing(Guid.NewGuid(), x, $"Unit # {i}")).ToList();

        var result = AllocationRules.Share(battery, wells);

        result.Wells.Values.Sum(x => x.Volume).ShouldBe(battery);
        result.Wells.Values.Sum(x => x.Share).ShouldBe(1m, 0.0000001m);
        // Nobody but the well holding the remainder can be pushed across zero.
        var holder = wells.Single(x => x.BasisRate == 18.4m).CompletionId;
        result.Wells.Where(x => x.Key != holder).ShouldAllBe(x => battery >= 0 ? x.Value.Volume >= 0 : x.Value.Volume <= 0);
        result.Wells.Values.ShouldAllBe(x => x.Volume == Math.Round(x.Volume, 2));
    }

    // Stage 9: downtime.

    private static readonly Guid D = Guid.Parse("00000000-0000-0000-0000-00000000000d");

    private static Participant ProducingDown(Guid id, decimal? rate, decimal hoursDown, bool fullDayTestToday = false) =>
        new(id, id.ToString()[^1..], true, false, rate, fullDayTestToday, hoursDown);

    [Fact]
    public void A_well_down_for_part_of_the_day_shares_by_its_rate_for_the_part_it_was_up()
    {
        // The design's worked day: 16 a day, down 5.5 hours, shares by 16 x 18.5 / 24.
        var result = AllocationRules.Share(32.02m, new[] { Producing(A, 12), Producing(B, 8), ProducingDown(C, 16, 5.5m), Producing(D, 3.5m) });
        result.Status.ShouldBe(AllocationStatus.Allocated);
        Volumes(result, A, B, C, D).ShouldBe(new[] { 10.72m, 7.15m, 11.02m, 3.13m });
        Volumes(result, A, B, C, D).Sum().ShouldBe(32.02m);
        Math.Round(result.EffectiveTotal, 2).ShouldBe(35.83m);
    }

    [Fact]
    public void A_well_down_all_day_takes_nothing_and_needs_no_test()
    {
        var result = AllocationRules.Share(30m, new[] { Producing(A, 4), Producing(B, 6), ProducingDown(C, null, 24) });
        result.Status.ShouldBe(AllocationStatus.Allocated);
        Volumes(result, A, B, C).ShouldBe(new[] { 12m, 18m, 0m });
    }

    [Fact]
    public void The_only_well_that_was_up_takes_everything_even_untested()
    {
        var result = AllocationRules.Share(30m, new[] { Producing(A, null), ProducingDown(B, 6, 24) });
        result.Status.ShouldBe(AllocationStatus.Allocated);
        Volumes(result, A, B).ShouldBe(new[] { 30m, 0m });
    }

    [Fact]
    public void A_full_day_test_today_says_the_well_was_up_whatever_its_events_say()
    {
        var result = AllocationRules.Share(20m, new[] { Producing(A, 5), ProducingDown(B, 5, 12, fullDayTestToday: true) });
        Volumes(result, A, B).ShouldBe(new[] { 10m, 10m });
    }

    [Fact]
    public void When_every_well_was_down_all_day_the_day_is_shared_as_if_none_had_been()
    {
        var result = AllocationRules.Share(20m, new[] { ProducingDown(A, 4, 24), ProducingDown(B, 6, 24), Down(C, 50) });
        result.Status.ShouldBe(AllocationStatus.Allocated);
        Volumes(result, A, B, C).ShouldBe(new[] { 8m, 12m, 0m });
    }

    [Fact]
    public void One_producing_well_down_for_part_of_the_day_still_takes_everything()
    {
        var result = AllocationRules.Share(41.77m, new[] { ProducingDown(A, 3, 12), Down(B, 9) });
        Volumes(result, A, B).ShouldBe(new[] { 41.77m, 0m });
    }

    [Fact]
    public void Hours_down_change_nothing_for_a_well_that_is_not_producing()
    {
        var with = AllocationRules.Share(20m, new[] { Producing(A, 5), Producing(B, 5), new Participant(C, "c", false, false, 9, false, 6) });
        var without = AllocationRules.Share(20m, new[] { Producing(A, 5), Producing(B, 5), Down(C, 9) });
        Volumes(with, A, B, C).ShouldBe(Volumes(without, A, B, C));

        // The day its wells went down still belongs to them, by their tests, not by their hours.
        var shutIn = AllocationRules.Share(10m, new[] { new Participant(A, "a", false, true, 6, false, 20), new Participant(B, "b", false, true, 4, false, 0) });
        Volumes(shutIn, A, B).ShouldBe(new[] { 6m, 4m });
    }

    [Fact]
    public void A_part_day_well_with_no_test_still_holds_the_day_up()
    {
        var result = AllocationRules.Share(20m, new[] { Producing(A, 5), ProducingDown(B, null, 6) });
        result.Status.ShouldBe(AllocationStatus.NoTest);
        result.LackingTest.ShouldBe(1);
    }

    [Fact]
    public void A_wells_share_of_the_day_up_is_out_of_the_days_real_length()
    {
        new Participant(A, "a", true, false, 10, false, 6).UpShare.ShouldBe(0.75m);
        // The day the clocks go forward has 23 hours, the day they go back 25.
        new Participant(A, "a", true, false, 10, false, 11.5m, DayHours: 23).UpShare.ShouldBe(0.5m);
        new Participant(A, "a", true, false, 10, false, 23, DayHours: 23).UpShare.ShouldBe(0);
        new Participant(A, "a", true, false, 10, false, 25, DayHours: 25).UpShare.ShouldBe(0);
        new Participant(A, "a", true, false, 10, false, 5, DayHours: 25).UpShare.ShouldBe(0.8m);
        new Participant(A, "a", true, false, 10, false, 30, DayHours: 23).UpShare.ShouldBe(0);
        new Participant(A, "a", true, false, 10, true, 12, DayHours: 23).UpShare.ShouldBe(1);
    }
}
