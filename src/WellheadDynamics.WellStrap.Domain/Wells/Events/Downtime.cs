using System;
using System.Collections.Generic;
using System.Linq;
using WellheadDynamics.WellStrap.Timing;

namespace WellheadDynamics.WellStrap.Wells;

/// <summary>A stretch of time a well was not producing. No end means it is still down.</summary>
public readonly record struct DownInterval(DateTime From, DateTime? To);

/// <summary>
/// How long a well was down, from its events' down and back-on times. Intervals that overlap are
/// counted once, and one with no end runs on. Times are wall-clock times in a zone, and hours are the
/// real hours between them there: a night the clocks change is an hour short or long. Free of any storage.
/// </summary>
public static class Downtime
{
    /// <summary>Hours of the day the well was down: 0 to the day's length, which is 24 but for the two days the clocks change.</summary>
    public static decimal HoursDown(IEnumerable<DownInterval> intervals, DateOnly day, TimeZoneInfo zone)
    {
        var start = day.ToDateTime(TimeOnly.MinValue);
        return Hours(intervals, start, start.AddDays(1), null, zone);
    }

    /// <summary>
    /// Hours down from <paramref name="from"/> up to <paramref name="to"/>. A well still down is counted
    /// to <paramref name="now"/> when that is earlier: nobody knows yet that it will stay down.
    /// </summary>
    public static decimal HoursDown(IEnumerable<DownInterval> intervals, DateTime from, DateTime to, DateTime now, TimeZoneInfo zone) =>
        Hours(intervals, from, to, now, zone);

    /// <summary>The first and last day any interval covers part of. One still down ends at <paramref name="through"/>.</summary>
    public static (DateOnly From, DateOnly To)? DaysTouched(IEnumerable<DownInterval> intervals, DateOnly through)
    {
        var list = intervals.ToList();
        if (list.Count == 0)
        {
            return null;
        }

        var first = DateOnly.FromDateTime(list.Min(x => x.From));
        // The moment of coming back on belongs to the time up: back on at midnight leaves the new day untouched.
        var last = list.Max(x => x.To == null ? through : DateOnly.FromDateTime(x.To.Value > x.From ? x.To.Value.AddTicks(-1) : x.From));
        return (first, last < first ? first : last);
    }

    private static decimal Hours(IEnumerable<DownInterval> intervals, DateTime from, DateTime to, DateTime? now, TimeZoneInfo zone)
    {
        var clipped = intervals
            .Select(x => (From: x.From < from ? from : x.From, To: Min(x.To ?? (now != null && now < to ? now.Value : to), to)))
            .Where(x => x.To > x.From)
            .OrderBy(x => x.From)
            .ToList();

        // The pieces are cut on the wall clock and measured in real hours.
        decimal hours = 0;
        DateTime? reached = null;
        foreach (var (start, end) in clipped)
        {
            var begin = reached != null && reached > start ? reached.Value : start;
            if (end > begin)
            {
                hours += Math.Max(0, ZoneRules.Hours(zone, begin, end));
                reached = end;
            }
        }

        return hours;
    }

    private static DateTime Min(DateTime a, DateTime b) => a < b ? a : b;
}
