using System;
using System.Collections.Generic;
using System.Linq;

namespace WellheadDynamics.WellStrap.Timing;

/// <summary>
/// Arithmetic on wall-clock times in a time zone. WellStrap stores the times people type as wall-clock
/// values with no zone; these rules say what moment such a value was, and how long it is between two.
/// Free of any storage and of the clock.
/// </summary>
public static class ZoneRules
{
    private sealed record Known(string Name, string Display, string Standard, string Daylight);

    private static readonly Known[] Zones =
    {
        new("America/New_York", "Eastern (New York)", "EST", "EDT"),
        new("America/Chicago", "Central (Chicago)", "CST", "CDT"),
        new("America/Denver", "Mountain (Denver)", "MST", "MDT"),
        new("America/Phoenix", "Mountain, no daylight saving (Phoenix)", "MST", "MST"),
        new("America/Los_Angeles", "Pacific (Los Angeles)", "PST", "PDT"),
        new("America/Anchorage", "Alaska (Anchorage)", "AKST", "AKDT"),
        new("Pacific/Honolulu", "Hawaii (Honolulu)", "HST", "HST")
    };

    /// <summary>The zones offered by name, in the order they are offered.</summary>
    public static IReadOnlyList<(string Name, string Display)> Usual { get; } = Zones.Select(x => (x.Name, x.Display)).ToList();

    /// <summary>"Central (Chicago)" for a usual zone; otherwise the zone's own name.</summary>
    public static string DisplayName(string ianaName) => Zones.FirstOrDefault(x => x.Name == ianaName)?.Display ?? ianaName;

    /// <summary>
    /// The moment a wall-clock time was. A time in the hour skipped in spring is read as that far past the
    /// next hour; a time in the hour repeated in autumn is read as the first of the two.
    /// </summary>
    public static DateTime ToUtc(TimeZoneInfo zone, DateTime wall)
    {
        wall = DateTime.SpecifyKind(wall, DateTimeKind.Unspecified);
        if (zone.IsInvalidTime(wall))
        {
            // The clocks jumped over this time. Moving on by the size of the jump lands the same minutes past the next hour.
            var before = zone.GetUtcOffset(wall.AddDays(-1));
            var after = zone.GetUtcOffset(wall.AddDays(1));
            wall = wall.Add(after - before);
        }

        var offset = zone.IsAmbiguousTime(wall) ? zone.GetAmbiguousTimeOffsets(wall).Max() : zone.GetUtcOffset(wall);
        return DateTime.SpecifyKind(wall - offset, DateTimeKind.Utc);
    }

    /// <summary>What the zone's wall clock showed at a moment.</summary>
    public static DateTime ToWall(TimeZoneInfo zone, DateTime utc) =>
        DateTime.SpecifyKind(TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(utc, DateTimeKind.Utc), zone), DateTimeKind.Unspecified);

    /// <summary>The real hours from one wall-clock time to another. Negative when the second is the earlier.</summary>
    public static decimal Hours(TimeZoneInfo zone, DateTime wallFrom, DateTime wallTo) =>
        (decimal)(ToUtc(zone, wallTo) - ToUtc(zone, wallFrom)).Ticks / TimeSpan.TicksPerHour;

    /// <summary>The length of a day: 24, or 23 or 25 on a day the clocks change.</summary>
    public static decimal HoursIn(TimeZoneInfo zone, DateOnly day) =>
        Hours(zone, day.ToDateTime(TimeOnly.MinValue), day.AddDays(1).ToDateTime(TimeOnly.MinValue));

    /// <summary>"CST" or "CDT" for a usual zone, "UTC" for UTC, and otherwise the distance from UTC at that time: "UTC−04:00".</summary>
    public static string ShortName(TimeZoneInfo zone, DateTime wall)
    {
        var known = Zones.FirstOrDefault(x => x.Name == zone.Id);
        var moment = ToUtc(zone, wall);
        if (known != null)
        {
            return zone.IsDaylightSavingTime(moment) ? known.Daylight : known.Standard;
        }

        var offset = zone.GetUtcOffset(moment);
        if (offset == TimeSpan.Zero && (zone.Id == "UTC" || zone.Id == "Etc/UTC" || zone.Equals(TimeZoneInfo.Utc)))
        {
            return "UTC";
        }

        return $"UTC{(offset < TimeSpan.Zero ? '−' : '+')}{Math.Abs(offset.Hours):00}:{Math.Abs(offset.Minutes):00}";
    }
}
