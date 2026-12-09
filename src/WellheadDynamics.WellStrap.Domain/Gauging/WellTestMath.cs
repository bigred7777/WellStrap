using System;

namespace WellheadDynamics.WellStrap.Gauging;

/// <summary>What a well makes in a day: barrels of oil, barrels of water, MCF of gas.</summary>
public record TestRates(decimal Oil, decimal Water, decimal Gas);

public static class WellTestMath
{
    /// <summary>The longest a test may run: a month of hours.</summary>
    public const decimal MaxHours = 744;

    /// <summary>
    /// Daily rates from what a test measured over a number of hours: volume ÷ hours × 24, to the hundredth.
    /// Gas injected during the test (gas lift) is taken off the gas measured, and the result is never
    /// below zero. A product that was not measured has a rate of zero.
    /// </summary>
    public static TestRates Rates(decimal hours, decimal? oil, decimal? water, decimal? gas, decimal? gasInjected)
    {
        decimal PerDay(decimal volume) => GaugingMath.Round(volume / hours * 24);
        var netGas = Math.Max((gas ?? 0) - (gasInjected ?? 0), 0);
        return new TestRates(PerDay(oil ?? 0), PerDay(water ?? 0), PerDay(netGas));
    }
}
