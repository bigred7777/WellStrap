using System;
using System.Linq;
using Shouldly;
using Xunit;

namespace WellheadDynamics.WellStrap.Drilling;

public class DrillingRulesTests
{
    private static readonly TimeOnly Six = new(6, 0);

    private static TimeOnly T(string clock) => TimeOnly.Parse(clock);

    [Fact]
    public void Hours_run_from_the_start_through_midnight()
    {
        var ends = new[] { "14:30", "15:00", "23:00", "23:30", "05:30", "06:00" }
            .Select(c => DrillingRules.EndMinutes(Six, T(c))).ToList();

        ends.ShouldBe(new[] { 510, 540, 1020, 1050, 1410, 1440 });
        DrillingRules.Hours(ends).ShouldBe(new[] { 8.5m, 0.5m, 8m, 0.5m, 6m, 0.5m });
        DrillingRules.DayHours(ends).ShouldBe(24.0m);
        DrillingRules.DayHours(Array.Empty<int>()).ShouldBeNull();

        ends.Select(e => DrillingRules.IsNextDay(Six, e)).ShouldBe(new[] { false, false, false, false, true, true });
        DrillingRules.Clock(Six, 1410).ShouldBe(T("05:30"));
        DrillingRules.Clock(Six, 1440).ShouldBe(Six);
    }

    [Fact]
    public void A_clock_time_equal_to_the_start_is_the_end_of_the_day()
    {
        DrillingRules.EndMinutes(Six, Six).ShouldBe(1440);
        DrillingRules.EndMinutes(T("00:00"), T("00:00")).ShouldBe(1440);
        DrillingRules.IsNextDay(T("00:00"), 1440).ShouldBeTrue();
        DrillingRules.IsNextDay(T("00:00"), 1425).ShouldBeFalse();
    }

    [Fact]
    public void Made_today_is_the_step_from_the_day_before()
    {
        var days = new decimal?[] { 420, 1850, 1850, null, 5120 }
            .Select((d, i) => new DayDepth(new DateOnly(2026, 3, 2).AddDays(i), d)).ToList();

        DrillingRules.Made(days, 0).ShouldBe(new decimal?[] { 420, 1430, 0, null, null });
    }

    [Fact]
    public void Made_today_keeps_a_negative_step()
    {
        var days = new[] { new DayDepth(new DateOnly(2026, 3, 2), 5000), new DayDepth(new DateOnly(2026, 3, 3), 4600) };

        DrillingRules.Made(days, null)[1].ShouldBe(-400);
    }

    [Fact]
    public void The_first_day_is_blank_without_a_bit()
    {
        DrillingRules.Made(new[] { new DayDepth(new DateOnly(2026, 3, 2), 420) }, null).ShouldBe(new decimal?[] { null });
    }

    [Fact]
    public void Days_from_spud_uses_the_first_day_without_a_spud_date()
    {
        var first = new DateOnly(2026, 3, 2);

        DrillingRules.DaysFromSpud(new DateOnly(2026, 3, 6), null, first).ShouldBe(4);
        DrillingRules.DaysFromSpud(new DateOnly(2026, 3, 6), new DateOnly(2026, 3, 1), first).ShouldBe(5);
    }

    [Fact]
    public void Bit_totals_sum_runs_and_have_no_rate_at_zero_hours()
    {
        DrillingRules.Bit(new (decimal?, decimal?)[] { (22.5m, 1660), (21m, 1610), (null, null) })
            .ShouldBe(new BitTotals(43.5m, 3270, 75.2m));
        DrillingRules.Bit(new (decimal?, decimal?)[] { (0, 120) }).ShouldBe(new BitTotals(0, 120, null));
        DrillingRules.Bit(Array.Empty<(decimal?, decimal?)>()).ShouldBe(new BitTotals(0, 0, null));
    }

    [Fact]
    public void Mismatch_is_blank_when_feet_agree_or_a_depth_is_missing()
    {
        DrillingRules.Mismatch(1850, 7390, 5540).ShouldBeNull();
        DrillingRules.Mismatch(1850, null, 5540).ShouldBeNull();
        DrillingRules.Mismatch(1850, 7390, 5500).ShouldBe(40);
    }

    [Fact]
    public void A_start_change_that_strands_a_line_does_not_fit()
    {
        // A line ending 6:30 AM, half an hour into a day that starts at 6:00, would end before a 7:00 start.
        DrillingRules.StartChangeFits(Six, T("07:00"), new[] { 30, 510 }).ShouldBeFalse();
        // A line ending 5:30 the next morning would end after a day that starts at 5:00.
        DrillingRules.StartChangeFits(Six, T("05:00"), new[] { 510, 1410 }).ShouldBeFalse();

        DrillingRules.StartChangeFits(Six, T("07:00"), new[] { 510, 1020 }).ShouldBeTrue();
        DrillingRules.StartChangeFits(Six, T("05:00"), new[] { 510, 1380 }).ShouldBeTrue();
        DrillingRules.StartChangeFits(Six, Six, new[] { 1440 }).ShouldBeTrue();
        DrillingRules.Shift(Six, T("07:00")).ShouldBe(60);
        DrillingRules.Shift(Six, T("05:00")).ShouldBe(-60);
    }
}
