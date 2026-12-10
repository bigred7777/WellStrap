using System;
using System.Linq;
using Shouldly;
using Xunit;

namespace WellheadDynamics.WellStrap.Production;

public class NetRulesTests
{
    private static readonly Interests Full = new(1m, 0.825m, 0.825m);

    [Fact]
    public void Net_multiplies_each_volume_by_its_own_interest()
    {
        var net = NetRules.Net(new Volumes(162.40m, 498.60m, 338m), Full);
        (Math.Round(net.Oil!.Value, 2), net.Water, net.Gas).ShouldBe((133.98m, 498.60m, 278.85m));

        // Water goes by the working interest, oil and gas each by their own.
        NetRules.Net(new Volumes(100, 100, 100), new Interests(0.5m, 0.4m, 0.3m)).ShouldBe(new Volumes(40, 50, 30));
    }

    [Fact]
    public void A_missing_interest_or_volume_gives_null_not_zero()
    {
        NetRules.Net(new Volumes(100, 100, 100), new Interests(null, 0.8m, null)).ShouldBe(new Volumes(80, null, null));
        NetRules.Net(new Volumes(null, 100, null), Full).ShouldBe(new Volumes(null, 100, null));
        NetRules.Net(new Volumes(100, 100, 100), new Interests(0, 0, 0)).ShouldBe(new Volumes(0, 0, 0));
    }

    [Fact]
    public void A_day_without_a_target_is_zero_only_when_not_producing()
    {
        NetRules.DayTarget(null, isProducing: true).ShouldBeNull();
        NetRules.DayTarget(null, isProducing: false).ShouldBe(new Volumes(0, 0, 0));
    }

    [Fact]
    public void A_day_with_a_target_keeps_it_when_not_producing()
    {
        var target = new Volumes(5.5m, null, 11m);
        NetRules.DayTarget(target, isProducing: false).ShouldBe(target);
        NetRules.DayTarget(target, isProducing: true).ShouldBe(target);
    }

    [Fact]
    public void A_sum_skips_blank_days_and_is_null_when_all_are_blank()
    {
        NetRules.Sum(new Volumes?[] { new(5.5m, 17, null), null, new(5.5m, null, null), new(0, 0, 0) }).ShouldBe(new Volumes(11m, 17, 0));
        NetRules.Sum(new Volumes?[] { null, new(null, null, null) }).ShouldBe(new Volumes(null, null, null));
        NetRules.Sum(Array.Empty<Volumes?>()).ShouldBe(new Volumes(null, null, null));
    }

    [Fact]
    public void Against_gives_difference_and_percent_and_no_percent_for_a_zero_or_blank_target()
    {
        NetRules.Against(133.98m, 136.125m).ShouldBe((-2.145m, 98.4m));
        NetRules.Against(141.57m, 136.13m).ShouldBe((5.44m, 104.0m));
        NetRules.Against(5m, 0m).ShouldBe((5m, null));
        NetRules.Against(5m, null).ShouldBe((null, null));
        NetRules.Against(null, 5m).ShouldBe((null, null));
        NetRules.Against(0m, 5m).ShouldBe((-5m, 0m));
    }

    [Fact]
    public void Missing_interests_are_named()
    {
        NetRules.MissingInterests(Full).ShouldBeNull();
        NetRules.MissingInterests(new Interests(1, null, 0.8m)).ShouldBe("net oil");
        NetRules.MissingInterests(new Interests(1, null, null)).ShouldBe("net oil and net gas");
        NetRules.MissingInterests(new Interests(null, null, null)).ShouldBe("working, net oil and net gas");
        // An interest of nothing is an interest.
        NetRules.MissingInterests(new Interests(0, 0, 0)).ShouldBeNull();
    }

    private static DayFigures Day(decimal? oil, decimal? target, decimal? water = null, decimal? waterTarget = null) =>
        new(new Volumes(oil, water, null), target == null && waterTarget == null ? null : new Volumes(target, waterTarget, null));

    [Fact]
    public void The_mockups_month_adds_up_gross_and_net()
    {
        // Thirty allocated days that come to 162.40 barrels, against 5.5 a day, at 82.5% net.
        var days = Enumerable.Range(1, 30).Select(d => Day(d == 30 ? 5.51m : 5.41m, 5.5m)).ToList();
        var month = NetRules.Period(days, Full);

        (month.Gross.Oil, NetRules.Round2(month.Net.Oil), month.Target.Oil, NetRules.Round2(month.NetTarget.Oil)).ShouldBe((162.40m, 133.98m, 165.00m, 136.13m));
        (month.Days, month.DaysWithoutTarget).ShouldBe((30, 0));
        var (difference, percent) = NetRules.Against(month.Targeted.Oil, month.Target.Oil);
        (difference, percent).ShouldBe((-2.60m, 98.4m));
        (difference, percent) = NetRules.Against(month.NetTargeted.Oil, month.NetTarget.Oil);
        (NetRules.Round2(difference), percent).ShouldBe((-2.15m, 98.4m));
        // The month's net is the sum of its days' net.
        month.Net.Oil.ShouldBe(days.Sum(x => NetRules.Net(x.Gross, Full).Oil));
    }

    [Fact]
    public void A_target_counts_only_on_days_that_have_production_and_production_only_on_days_that_have_a_target()
    {
        var month = NetRules.Period(new[]
        {
            Day(5, 5.5m), Day(6, 5.5m),
            // Not allocated: on neither side.
            Day(null, 5.5m),
            // Down all day with a target: nothing made, the target still counts.
            Day(0, 5.5m),
            // Producing with no target: in the month's production, not in what is set against the target.
            Day(7, null),
            // Not producing with no target: nothing was expected.
            new DayFigures(new Volumes(0, 0, 0), NetRules.DayTarget(null, isProducing: false))
        }, new Interests(1, 0.5m, null));

        (month.Gross.Oil, month.Target.Oil, month.Targeted.Oil).ShouldBe((18m, 16.5m, 11m));
        (month.Net.Oil, month.NetTarget.Oil, month.NetTargeted.Oil).ShouldBe((9m, 8.25m, 5.5m));
        (month.Days, month.DaysWithoutTarget).ShouldBe((5, 1));
        NetRules.Against(month.Targeted.Oil, month.Target.Oil).ShouldBe((-5.5m, 66.7m));
        // Each product by its own days: water was targeted on none.
        (month.Gross.Water, month.Target.Water, month.Targeted.Water).ShouldBe((0m, 0m, 0m));
        month.Net.Gas.ShouldBeNull();
    }

    [Fact]
    public void A_period_with_no_target_or_no_days_has_blank_targets()
    {
        var month = NetRules.Period(new[] { Day(5, null), Day(6, null) }, Full);
        (month.Gross.Oil, month.Target.Oil, month.Targeted.Oil, month.NetTarget.Oil, month.DaysWithoutTarget).ShouldBe((11m, null, null, null, 2));
        NetRules.Period(Array.Empty<DayFigures>(), Full).ShouldBe(new PeriodFigures(Volumes.None, Volumes.None, Volumes.None, Volumes.None, Volumes.None, Volumes.None, 0, 0));
    }

    [Fact]
    public void Rounding_for_show_is_away_from_zero()
    {
        (NetRules.Round2(22.275m), NetRules.Round2(-14.025m), NetRules.Round2(null)).ShouldBe((22.28m, -14.03m, null));
    }

    [Fact]
    public void A_net_total_is_blank_only_when_its_interest_is_missing()
    {
        // A product that was never allocated totals to nothing gross, so with an interest it is nothing net too.
        NetRules.NetTotal(null, 0.825m).ShouldBe(0m);
        NetRules.NetTotal(22.275m, 0.825m).ShouldBe(22.28m);
        NetRules.NetTotal(null, null).ShouldBeNull();
        NetRules.NetTotal(22.275m, null).ShouldBeNull();
    }
}
