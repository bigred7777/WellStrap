using System;
using System.Collections.Generic;

namespace WellheadDynamics.WellStrap.Gauging;

public record DatedValue(DateOnly Date, decimal Value);

/// <summary>A value for one day. <see cref="DaysCovered"/> is how many days the measurement behind it spans.</summary>
public record DailyValue(DateOnly Date, decimal Value, bool IsEstimated, int DaysCovered);

/// <summary>The parts of one product's daily production for a battery, and their sum.</summary>
public record ProductParts(decimal Stock, decimal PreviousStock, decimal Meters, decimal Tickets, decimal Direct)
{
    /// <summary>What was metered away, plus what stock grew by, plus what was hauled, plus what was typed in directly.</summary>
    public decimal Total => Meters + Stock - PreviousStock + Tickets + Direct;
}

/// <summary>The arithmetic of gauging, free of any storage.</summary>
public static class GaugingMath
{
    /// <summary>To the hundredth, halves away from zero, as a person rounds.</summary>
    public static decimal Round(decimal value) => Math.Round(value, 2, MidpointRounding.AwayFromZero);

    /// <summary>
    /// The days after <paramref name="earlier"/> through <paramref name="later"/>. Days nobody gauged
    /// get a value on the straight line between the two and are marked estimated; the later day is the
    /// measurement itself and says how many days it spans.
    /// </summary>
    public static IEnumerable<DailyValue> Interpolate(DatedValue earlier, DatedValue later)
    {
        var gap = later.Date.DayNumber - earlier.Date.DayNumber;
        for (var day = 1; day < gap; day++)
        {
            var value = earlier.Value + (later.Value - earlier.Value) * day / gap;
            yield return new DailyValue(earlier.Date.AddDays(day), Round(value), true, 1);
        }

        yield return new DailyValue(later.Date, Round(later.Value), false, Math.Max(gap, 1));
    }

    /// <summary>
    /// A volume that built up since <paramref name="previous"/>, shared equally over the days after it
    /// through <paramref name="current"/>. Over more than one day every share is an estimate. Shares
    /// are rounded and the last day takes the remainder, so they add up to the volume.
    /// </summary>
    public static IEnumerable<DailyValue> Spread(DateOnly previous, DateOnly current, decimal volume)
    {
        var gap = Math.Max(current.DayNumber - previous.DayNumber, 1);
        var share = Round(volume / gap);
        var estimated = gap > 1;
        for (var day = 1; day < gap; day++)
        {
            yield return new DailyValue(previous.AddDays(day), share, estimated, 1);
        }

        yield return new DailyValue(current, Round(volume) - share * (gap - 1), estimated, gap);
    }
}
