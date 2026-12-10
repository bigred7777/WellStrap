using System;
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
}
