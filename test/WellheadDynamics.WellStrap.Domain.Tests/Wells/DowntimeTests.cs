using System;
using Shouldly;
using Xunit;

namespace WellheadDynamics.WellStrap.Wells;

public class DowntimeTests
{
    /// <summary>A zone whose clocks never change, for the cases that are not about that.</summary>
    private static readonly TimeZoneInfo Zone = TimeZoneInfo.Utc;
    private static readonly TimeZoneInfo Chicago = TimeZoneInfo.FindSystemTimeZoneById("America/Chicago");
    private static readonly DateOnly Day = new(2026, 9, 19);
    private static DateTime At(int day, int hour, int minute = 0) => new(2026, 9, day, hour, minute, 0);
    private static DownInterval Down(DateTime from, DateTime? to = null) => new(from, to);

    [Fact]
    public void An_interval_inside_the_day_is_its_own_length()
    {
        Downtime.HoursDown(new[] { Down(At(19, 6, 10), At(19, 11, 40)) }, Day, Zone).ShouldBe(5.5m);
    }

    [Fact]
    public void An_interval_over_midnight_gives_each_day_its_part()
    {
        var intervals = new[] { Down(At(18, 14, 30), At(19, 9, 15)) };
        Downtime.HoursDown(intervals, Day.AddDays(-1), Zone).ShouldBe(9.5m);
        Downtime.HoursDown(intervals, Day, Zone).ShouldBe(9.25m);
        Downtime.HoursDown(intervals, Day.AddDays(1), Zone).ShouldBe(0);
        Downtime.HoursDown(intervals, Day.AddDays(-2), Zone).ShouldBe(0);
    }

    [Fact]
    public void A_day_wholly_inside_is_twenty_four_hours()
    {
        Downtime.HoursDown(new[] { Down(At(17, 8), At(21, 8)) }, Day, Zone).ShouldBe(24);
    }

    [Fact]
    public void Overlapping_intervals_are_counted_once_and_separate_ones_are_added()
    {
        Downtime.HoursDown(new[] { Down(At(19, 6), At(19, 10)), Down(At(19, 8), At(19, 12)) }, Day, Zone).ShouldBe(6);
        Downtime.HoursDown(new[] { Down(At(19, 6), At(19, 10)), Down(At(19, 7), At(19, 8)) }, Day, Zone).ShouldBe(4);
        Downtime.HoursDown(new[] { Down(At(19, 1), At(19, 2)), Down(At(19, 20), At(19, 23)) }, Day, Zone).ShouldBe(4);
    }

    [Fact]
    public void An_open_interval_runs_to_the_end_of_the_day()
    {
        var open = new[] { Down(At(19, 18)) };
        Downtime.HoursDown(open, Day, Zone).ShouldBe(6);
        Downtime.HoursDown(open, Day.AddDays(40), Zone).ShouldBe(24);
        Downtime.HoursDown(open, Day.AddDays(-1), Zone).ShouldBe(0);
    }

    [Fact]
    public void The_edges_of_a_day_belong_to_the_right_day()
    {
        // Back on at midnight: nothing of the new day. Down at 23:59: one minute of the old one.
        Downtime.HoursDown(new[] { Down(At(18, 12), At(19, 0)) }, Day, Zone).ShouldBe(0);
        Downtime.HoursDown(new[] { Down(At(19, 23, 59), At(20, 0)) }, Day, Zone).ShouldBe(1m / 60);
        Downtime.HoursDown(Array.Empty<DownInterval>(), Day, Zone).ShouldBe(0);
    }

    [Fact]
    public void Hours_in_a_range_stop_at_now_for_a_well_still_down()
    {
        var intervals = new[] { Down(At(10, 12), At(11, 12)), Down(At(19, 18)) };
        // Sep 11 00:00 to Sep 21 00:00, asked at Sep 20 06:00: 12 hours of the first, 12 hours of the open one.
        Downtime.HoursDown(intervals, At(11, 0), At(21, 0), now: At(20, 6), Zone).ShouldBe(24);
        // Asked long afterwards, the open one runs to the end of the range.
        Downtime.HoursDown(intervals, At(11, 0), At(21, 0), now: At(30, 0), Zone).ShouldBe(12 + 30);
    }

    [Fact]
    public void The_days_touched_run_from_the_first_down_to_the_last_back_on()
    {
        Downtime.DaysTouched(Array.Empty<DownInterval>(), Day).ShouldBeNull();
        Downtime.DaysTouched(new[] { Down(At(18, 14), At(19, 9)), Down(At(3, 1), At(3, 2)) }, Day.AddDays(30)).ShouldBe((new DateOnly(2026, 9, 3), Day));
        // Still down: through the day asked for.
        Downtime.DaysTouched(new[] { Down(At(18, 14)) }, Day.AddDays(5)).ShouldBe((Day.AddDays(-1), Day.AddDays(5)));
        // Back on at midnight does not touch the new day.
        Downtime.DaysTouched(new[] { Down(At(18, 14), At(19, 0)) }, Day.AddDays(5)).ShouldBe((Day.AddDays(-1), Day.AddDays(-1)));
    }

    [Fact]
    public void A_night_the_clocks_go_forward_is_an_hour_short()
    {
        // Chicago, March 8, 2026: 02:00 becomes 03:00. Down 11 PM to 4 AM is four hours, one of them on the 7th.
        var night = new[] { Down(new DateTime(2026, 3, 7, 23, 0, 0), new DateTime(2026, 3, 8, 4, 0, 0)) };
        Downtime.HoursDown(night, new DateOnly(2026, 3, 7), Chicago).ShouldBe(1);
        Downtime.HoursDown(night, new DateOnly(2026, 3, 8), Chicago).ShouldBe(3);
        Downtime.HoursDown(night, new DateOnly(2026, 3, 8), Zone).ShouldBe(4);

        var allDay = new[] { Down(new DateTime(2026, 3, 1, 0, 0, 0), new DateTime(2026, 3, 20, 0, 0, 0)) };
        Downtime.HoursDown(allDay, new DateOnly(2026, 3, 8), Chicago).ShouldBe(23);
        Downtime.HoursDown(allDay, new DateOnly(2026, 3, 9), Chicago).ShouldBe(24);
    }

    [Fact]
    public void A_night_the_clocks_go_back_is_an_hour_long()
    {
        var night = new[] { Down(new DateTime(2026, 10, 31, 23, 0, 0), new DateTime(2026, 11, 1, 4, 0, 0)) };
        Downtime.HoursDown(night, new DateOnly(2026, 11, 1), Chicago).ShouldBe(5);

        var allDay = new[] { Down(new DateTime(2026, 10, 20, 0, 0, 0)) };
        Downtime.HoursDown(allDay, new DateOnly(2026, 11, 1), Chicago).ShouldBe(25);
    }

    [Fact]
    public void A_range_is_counted_in_real_hours_up_to_now()
    {
        var open = new[] { Down(new DateTime(2026, 3, 7, 23, 0, 0)) };
        Downtime.HoursDown(open, new DateTime(2026, 3, 7, 0, 0, 0), new DateTime(2026, 3, 9, 0, 0, 0), now: new DateTime(2026, 3, 8, 4, 0, 0), Chicago).ShouldBe(4);
    }
}
