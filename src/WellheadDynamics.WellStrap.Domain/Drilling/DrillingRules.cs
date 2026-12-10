using System;
using System.Collections.Generic;
using System.Linq;

namespace WellheadDynamics.WellStrap.Drilling;

/// <summary>A day of a drilling job and how deep it had got.</summary>
public record DayDepth(DateOnly Date, decimal? Depth);

/// <summary>What a bit did over all the days it ran.</summary>
public record BitTotals(decimal Hours, decimal Feet, decimal? FeetPerHour);

/// <summary>
/// Every figure a drilling report works out. A time-log line is kept as the minutes from the
/// day's start to the line's end, so a day that runs past midnight needs no date.
/// </summary>
public static class DrillingRules
{
    public const int DayMinutes = 1440;
    public const int Step = 15;

    private static int Minutes(TimeOnly t) => t.Hour * 60 + t.Minute;

    /// <summary>A clock time as minutes after the day's start. A time at or before the start is the next day.</summary>
    public static int EndMinutes(TimeOnly start, TimeOnly clock)
    {
        var minutes = Minutes(clock) - Minutes(start);
        return minutes <= 0 ? minutes + DayMinutes : minutes;
    }

    public static TimeOnly Clock(TimeOnly start, int endMinutes) => start.AddMinutes(endMinutes);

    public static bool IsNextDay(TimeOnly start, int endMinutes) => Minutes(start) + endMinutes >= DayMinutes;

    /// <summary>Each line's hours: from the line before it, or from the day's start.</summary>
    public static IReadOnlyList<decimal> Hours(IEnumerable<int> endMinutesInOrder)
    {
        var hours = new List<decimal>();
        var previous = 0;
        foreach (var end in endMinutesInOrder)
        {
            hours.Add((end - previous) / 60m);
            previous = end;
        }

        return hours;
    }

    public static decimal? DayHours(IEnumerable<int> endMinutes)
    {
        var ends = endMinutes.ToList();
        return ends.Count == 0 ? null : ends.Max() / 60m;
    }

    /// <summary>How far each day got beyond the day before. The first day counts from the first bit's depth in.</summary>
    public static IReadOnlyList<decimal?> Made(IReadOnlyList<DayDepth> daysInDateOrder, decimal? firstBitDepthIn)
    {
        var made = new List<decimal?>();
        var previous = firstBitDepthIn;
        foreach (var day in daysInDateOrder)
        {
            made.Add(day.Depth - previous);
            previous = day.Depth;
        }

        return made;
    }

    public static int DaysFromSpud(DateOnly day, DateOnly? spud, DateOnly firstDay) =>
        day.DayNumber - (spud ?? firstDay).DayNumber;

    public static BitTotals Bit(IEnumerable<(decimal? Hours, decimal? Feet)> runs)
    {
        var list = runs.ToList();
        var hours = list.Sum(r => r.Hours ?? 0);
        var feet = list.Sum(r => r.Feet ?? 0);
        return new BitTotals(hours, feet, hours == 0 ? null : Math.Round(feet / hours, 1, MidpointRounding.AwayFromZero));
    }

    /// <summary>How far depth out less depth in is from the feet the runs add up to; null when they agree.</summary>
    public static decimal? Mismatch(decimal? depthIn, decimal? depthOut, decimal feet)
    {
        var difference = depthOut - depthIn - feet;
        return difference == 0 ? null : difference;
    }

    /// <summary>How many minutes later the new start is: between -719 and 720.</summary>
    public static int Shift(TimeOnly oldStart, TimeOnly newStart)
    {
        var shift = Minutes(newStart) - Minutes(oldStart);
        return shift > DayMinutes / 2 ? shift - DayMinutes : shift <= -DayMinutes / 2 ? shift + DayMinutes : shift;
    }

    /// <summary>Whether every line, kept at its clock time, still ends within the day after its start moves.</summary>
    public static bool StartChangeFits(TimeOnly oldStart, TimeOnly newStart, IEnumerable<int> endMinutes)
    {
        var shift = Shift(oldStart, newStart);
        return endMinutes.All(end => end - shift is >= 1 and <= DayMinutes);
    }
}
