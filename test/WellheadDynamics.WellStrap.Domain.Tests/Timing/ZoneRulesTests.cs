using System;
using System.Linq;
using Shouldly;
using Xunit;

namespace WellheadDynamics.WellStrap.Timing;

/// <summary>Chicago's clocks go forward at 02:00 on 2026-03-08 and back at 02:00 on 2026-11-01.</summary>
public class ZoneRulesTests
{
    private static readonly TimeZoneInfo Chicago = TimeZoneInfo.FindSystemTimeZoneById("America/Chicago");
    private static readonly TimeZoneInfo Phoenix = TimeZoneInfo.FindSystemTimeZoneById("America/Phoenix");
    private static readonly TimeZoneInfo Halifax = TimeZoneInfo.FindSystemTimeZoneById("America/Halifax");
    private static readonly TimeZoneInfo Utc = TimeZoneInfo.Utc;

    private static DateTime Wall(int month, int day, int hour, int minute = 0) => new(2026, month, day, hour, minute, 0);
    private static DateTime Z(int month, int day, int hour, int minute = 0) => new(2026, month, day, hour, minute, 0, DateTimeKind.Utc);

    [Fact]
    public void A_wall_clock_time_becomes_the_moment_it_was_in_the_zone()
    {
        ZoneRules.ToUtc(Chicago, Wall(12, 11, 18, 30)).ShouldBe(Z(12, 12, 0, 30));
        ZoneRules.ToUtc(Chicago, Wall(7, 1, 12)).ShouldBe(Z(7, 1, 17));
        ZoneRules.ToUtc(Chicago, Wall(7, 1, 12)).Kind.ShouldBe(DateTimeKind.Utc);
        ZoneRules.ToUtc(Utc, Wall(7, 1, 12)).ShouldBe(Z(7, 1, 12));
        // Whatever kind the value arrives with, it is read as the zone's wall clock.
        ZoneRules.ToUtc(Chicago, DateTime.SpecifyKind(Wall(7, 1, 12), DateTimeKind.Utc)).ShouldBe(Z(7, 1, 17));
    }

    [Fact]
    public void A_moment_becomes_the_zones_wall_clock_time()
    {
        var wall = ZoneRules.ToWall(Chicago, Z(12, 12, 2, 30));
        wall.ShouldBe(Wall(12, 11, 20, 30));
        wall.Kind.ShouldBe(DateTimeKind.Unspecified);
        ZoneRules.ToWall(Chicago, ZoneRules.ToUtc(Chicago, Wall(6, 15, 9, 45))).ShouldBe(Wall(6, 15, 9, 45));
    }

    [Fact]
    public void A_time_in_the_hour_skipped_in_spring_is_read_as_that_far_past_the_next_hour()
    {
        ZoneRules.ToUtc(Chicago, Wall(3, 8, 2, 30)).ShouldBe(ZoneRules.ToUtc(Chicago, Wall(3, 8, 3, 30)));
        ZoneRules.ToUtc(Chicago, Wall(3, 8, 2, 0)).ShouldBe(Z(3, 8, 8));
    }

    [Fact]
    public void A_time_in_the_hour_repeated_in_autumn_is_read_as_the_first_of_the_two()
    {
        ZoneRules.ToUtc(Chicago, Wall(11, 1, 1, 30)).ShouldBe(Z(11, 1, 6, 30));
        ZoneRules.ToUtc(Chicago, Wall(11, 1, 2, 0)).ShouldBe(Z(11, 1, 8));
    }

    [Fact]
    public void Hours_between_two_times_are_the_real_hours()
    {
        ZoneRules.Hours(Chicago, Wall(6, 1, 6), Wall(6, 1, 11)).ShouldBe(5m);
        ZoneRules.Hours(Chicago, Wall(6, 1, 6, 10), Wall(6, 1, 11, 40)).ShouldBe(5.5m);
        ZoneRules.Hours(Chicago, Wall(6, 1, 11), Wall(6, 1, 6)).ShouldBe(-5m);
        // Across the night the clocks went forward, and the night they went back.
        ZoneRules.Hours(Chicago, Wall(3, 7, 23), Wall(3, 8, 4)).ShouldBe(4m);
        ZoneRules.Hours(Chicago, Wall(10, 31, 23), Wall(11, 1, 4)).ShouldBe(6m);
        ZoneRules.Hours(Phoenix, Wall(3, 7, 23), Wall(3, 8, 4)).ShouldBe(5m);
    }

    [Fact]
    public void Hours_from_inside_the_skipped_hour_are_never_negative()
    {
        ZoneRules.Hours(Chicago, Wall(3, 8, 2, 30), Wall(3, 8, 3, 30)).ShouldBe(0m);
        ZoneRules.Hours(Chicago, Wall(3, 8, 2, 30), Wall(3, 8, 4)).ShouldBe(0.5m);
        ZoneRules.Hours(Chicago, Wall(3, 8, 1), Wall(3, 8, 2, 30)).ShouldBe(1.5m);
    }

    [Fact]
    public void A_day_is_as_long_as_the_zone_makes_it()
    {
        ZoneRules.HoursIn(Chicago, new DateOnly(2026, 3, 8)).ShouldBe(23m);
        ZoneRules.HoursIn(Chicago, new DateOnly(2026, 11, 1)).ShouldBe(25m);
        ZoneRules.HoursIn(Chicago, new DateOnly(2026, 6, 1)).ShouldBe(24m);
        ZoneRules.HoursIn(Phoenix, new DateOnly(2026, 3, 8)).ShouldBe(24m);
        ZoneRules.HoursIn(Phoenix, new DateOnly(2026, 11, 1)).ShouldBe(24m);
        ZoneRules.HoursIn(Utc, new DateOnly(2026, 3, 8)).ShouldBe(24m);
    }

    [Fact]
    public void A_zone_has_a_short_name_for_a_time()
    {
        ZoneRules.ShortName(Chicago, Wall(1, 15, 12)).ShouldBe("CST");
        ZoneRules.ShortName(Chicago, Wall(7, 15, 12)).ShouldBe("CDT");
        ZoneRules.ShortName(Phoenix, Wall(7, 15, 12)).ShouldBe("MST");
        ZoneRules.ShortName(TimeZoneInfo.FindSystemTimeZoneById("America/New_York"), Wall(7, 15, 12)).ShouldBe("EDT");
        ZoneRules.ShortName(TimeZoneInfo.FindSystemTimeZoneById("America/Denver"), Wall(1, 15, 12)).ShouldBe("MST");
        ZoneRules.ShortName(TimeZoneInfo.FindSystemTimeZoneById("America/Los_Angeles"), Wall(1, 15, 12)).ShouldBe("PST");
        ZoneRules.ShortName(TimeZoneInfo.FindSystemTimeZoneById("America/Anchorage"), Wall(7, 15, 12)).ShouldBe("AKDT");
        ZoneRules.ShortName(TimeZoneInfo.FindSystemTimeZoneById("Pacific/Honolulu"), Wall(7, 15, 12)).ShouldBe("HST");
        ZoneRules.ShortName(Utc, Wall(7, 15, 12)).ShouldBe("UTC");
        // Any other zone is named by how far it is from UTC at that time.
        ZoneRules.ShortName(Halifax, Wall(1, 15, 12)).ShouldBe("UTC−04:00");
        ZoneRules.ShortName(Halifax, Wall(7, 15, 12)).ShouldBe("UTC−03:00");
        ZoneRules.ShortName(TimeZoneInfo.FindSystemTimeZoneById("Asia/Kolkata"), Wall(7, 15, 12)).ShouldBe("UTC+05:30");
    }

    [Fact]
    public void The_usual_zones_have_plain_names()
    {
        ZoneRules.DisplayName("America/Chicago").ShouldBe("Central (Chicago)");
        ZoneRules.DisplayName("America/Phoenix").ShouldBe("Mountain, no daylight saving (Phoenix)");
        ZoneRules.DisplayName("America/Halifax").ShouldBe("America/Halifax");
        ZoneRules.Usual.Select(x => x.Name).ShouldBe(new[]
        {
            "America/New_York", "America/Chicago", "America/Denver", "America/Phoenix", "America/Los_Angeles", "America/Anchorage", "Pacific/Honolulu"
        });
        ZoneRules.Usual[0].Display.ShouldBe("Eastern (New York)");
    }
}
