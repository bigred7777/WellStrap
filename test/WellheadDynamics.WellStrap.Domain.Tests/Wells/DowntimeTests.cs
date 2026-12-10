using System;
using Shouldly;
using Xunit;

namespace WellheadDynamics.WellStrap.Wells;

public class DowntimeTests
{
    private static readonly DateOnly Day = new(2026, 9, 19);
    private static DateTime At(int day, int hour, int minute = 0) => new(2026, 9, day, hour, minute, 0);
    private static DownInterval Down(DateTime from, DateTime? to = null) => new(from, to);

    [Fact]
    public void An_interval_inside_the_day_is_its_own_length()
    {
        Downtime.HoursDown(new[] { Down(At(19, 6, 10), At(19, 11, 40)) }, Day).ShouldBe(5.5m);
    }

    [Fact]
    public void An_interval_over_midnight_gives_each_day_its_part()
    {
        var intervals = new[] { Down(At(18, 14, 30), At(19, 9, 15)) };
        Downtime.HoursDown(intervals, Day.AddDays(-1)).ShouldBe(9.5m);
        Downtime.HoursDown(intervals, Day).ShouldBe(9.25m);
        Downtime.HoursDown(intervals, Day.AddDays(1)).ShouldBe(0);
        Downtime.HoursDown(intervals, Day.AddDays(-2)).ShouldBe(0);
    }

    [Fact]
    public void A_day_wholly_inside_is_twenty_four_hours()
    {
        Downtime.HoursDown(new[] { Down(At(17, 8), At(21, 8)) }, Day).ShouldBe(24);
    }

    [Fact]
    public void Overlapping_intervals_are_counted_once_and_separate_ones_are_added()
    {
        Downtime.HoursDown(new[] { Down(At(19, 6), At(19, 10)), Down(At(19, 8), At(19, 12)) }, Day).ShouldBe(6);
        Downtime.HoursDown(new[] { Down(At(19, 6), At(19, 10)), Down(At(19, 7), At(19, 8)) }, Day).ShouldBe(4);
        Downtime.HoursDown(new[] { Down(At(19, 1), At(19, 2)), Down(At(19, 20), At(19, 23)) }, Day).ShouldBe(4);
    }

    [Fact]
    public void An_open_interval_runs_to_the_end_of_the_day()
    {
        var open = new[] { Down(At(19, 18)) };
        Downtime.HoursDown(open, Day).ShouldBe(6);
        Downtime.HoursDown(open, Day.AddDays(40)).ShouldBe(24);
        Downtime.HoursDown(open, Day.AddDays(-1)).ShouldBe(0);
    }

    [Fact]
    public void The_edges_of_a_day_belong_to_the_right_day()
    {
        // Back on at midnight: nothing of the new day. Down at 23:59: one minute of the old one.
        Downtime.HoursDown(new[] { Down(At(18, 12), At(19, 0)) }, Day).ShouldBe(0);
        Downtime.HoursDown(new[] { Down(At(19, 23, 59), At(20, 0)) }, Day).ShouldBe(1m / 60);
        Downtime.HoursDown(Array.Empty<DownInterval>(), Day).ShouldBe(0);
    }

    [Fact]
    public void Hours_in_a_range_stop_at_now_for_a_well_still_down()
    {
        var intervals = new[] { Down(At(10, 12), At(11, 12)), Down(At(19, 18)) };
        // Sep 11 00:00 to Sep 21 00:00, asked at Sep 20 06:00: 12 hours of the first, 12 hours of the open one.
        Downtime.HoursDown(intervals, At(11, 0), At(21, 0), now: At(20, 6)).ShouldBe(24);
        // Asked long afterwards, the open one runs to the end of the range.
        Downtime.HoursDown(intervals, At(11, 0), At(21, 0), now: At(30, 0)).ShouldBe(12 + 30);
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
}
