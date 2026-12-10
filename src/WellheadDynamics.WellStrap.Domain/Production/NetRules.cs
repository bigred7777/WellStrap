using System;
using System.Collections.Generic;
using System.Linq;

namespace WellheadDynamics.WellStrap.Production;

/// <summary>A completion's share of what it makes, as fractions from 0 to 1. Any may be missing.</summary>
public record Interests(decimal? Working, decimal? NetOil, decimal? NetGas);

/// <summary>Oil and water in barrels and gas in MCF: a day's production, a target, or a sum of either.</summary>
public record Volumes(decimal? Oil, decimal? Water, decimal? Gas)
{
    public static readonly Volumes None = new(null, null, null);
    public static readonly Volumes Zero = new(0, 0, 0);
}

/// <summary>
/// The arithmetic of net volumes and targets, in one place so that a screen and a report cannot
/// disagree. Nothing here rounds: a caller rounds a sum once, for show.
/// </summary>
public static class NetRules
{
    /// <summary>
    /// Oil by the net oil interest, gas by the net gas interest, water by the working interest. A
    /// figure whose interest is missing is missing: never nothing, and never the gross figure.
    /// </summary>
    public static Volumes Net(Volumes gross, Interests interests) =>
        new(gross.Oil * interests.NetOil, gross.Water * interests.Working, gross.Gas * interests.NetGas);

    /// <summary>
    /// What a completion was expected to make on a day. The target that covers the day stands whatever
    /// the status, so a well that is down shows a shortfall. With no target, nothing is expected of a
    /// completion that is not producing, and nothing is known of one that is.
    /// </summary>
    public static Volumes? DayTarget(Volumes? covering, bool isProducing) => covering ?? (isProducing ? null : Volumes.Zero);

    /// <summary>Adds days up. A blank day adds nothing; a figure that is blank on every day stays blank.</summary>
    public static Volumes Sum(IEnumerable<Volumes?> days)
    {
        var list = days.Where(x => x != null).Select(x => x!).ToList();
        decimal? Of(Func<Volumes, decimal?> figure) => list.Any(x => figure(x) != null) ? list.Sum(figure) : null;
        return new Volumes(Of(x => x.Oil), Of(x => x.Water), Of(x => x.Gas));
    }

    /// <summary>Production less target, and production as a percentage of target to one decimal.</summary>
    public static (decimal? Difference, decimal? Percent) Against(decimal? production, decimal? target)
    {
        if (production == null || target == null)
        {
            return (null, null);
        }

        return (production - target, target == 0 ? null : Math.Round(production.Value / target.Value * 100, 1, MidpointRounding.AwayFromZero));
    }

    /// <summary>Which interests have not been entered, in words, or null when all three have.</summary>
    public static string? MissingInterests(Interests interests)
    {
        var missing = new[] { (interests.Working, "working"), (interests.NetOil, "net oil"), (interests.NetGas, "net gas") }
            .Where(x => x.Item1 == null).Select(x => x.Item2).ToList();
        return missing.Count switch
        {
            0 => null,
            1 => missing[0],
            _ => string.Join(", ", missing.Take(missing.Count - 1)) + " and " + missing[^1]
        };
    }
}
