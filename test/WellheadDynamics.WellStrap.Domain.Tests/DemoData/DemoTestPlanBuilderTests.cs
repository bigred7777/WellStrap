using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using Shouldly;
using WellheadDynamics.WellStrap.DemoData;
using WellheadDynamics.WellStrap.Gauging;
using Xunit;

namespace WellheadDynamics.WellStrap.DemoData;

public class DemoTestPlanBuilderTests
{
    private static readonly DateOnly Today = new(2026, 12, 8);
    private static readonly DateOnly LongAgo = new(2015, 1, 1);
    private const string Case = DemoDataPlanBuilder.CaseLease;

    /// <summary>The named wells, and a spread of others: every lift type, injectors, and wells that are not active.</summary>
    private static List<DemoCompletionInfo> Completions(DateOnly? today = null)
    {
        var list = new List<DemoCompletionInfo>
        {
            new(Case, "1", 1, 1, true, true, false, "OIL", "ROD", LongAgo),
            new(Case, "1", 1, 2, true, true, false, "OIL", "ROD", (today ?? Today).AddDays(-DemoDataPlanBuilder.NewZoneDaysAgo)),
            new(Case, "2H", 1, 1, false, true, false, "OIL", null, LongAgo),
            new(Case, "2H", 2, 1, true, true, false, "OIL", "ESP", LongAgo),
            new(Case, "3", 1, 1, false, true, false, "OIL", null, LongAgo),
            new(Case, "4", 1, 1, true, false, true, "WIW", null, LongAgo),
            new(Case, "5", 1, 1, true, true, false, "OIL", "ROD", LongAgo),
            new(Case, "7", 1, 1, true, true, false, "OIL", "ROD", LongAgo),
            new(Case, "8", 1, 1, true, true, false, "OIL", "ROD", LongAgo),
            new("Dry Fork State", "1", 1, 1, true, true, false, "OIL", "GL", LongAgo),
            new("Dry Fork State", "2", 1, 1, true, true, false, "OIL", "FLOW", LongAgo),
            new("Dry Fork State", "3", 1, 1, true, true, false, "GAS", "PL", LongAgo),
            new("Dry Fork State", "4", 1, 1, true, false, true, "WDW", null, LongAgo),
            new("Dry Fork State", "5", 1, 1, true, false, false, "WSW", null, LongAgo),
            new("Dry Fork State", "6", 1, 1, true, true, false, "OIL", "ROD", (today ?? Today).AddDays(-100)),
            new("Dry Fork State", "7", 1, 1, true, false, true, "WIW", null, (today ?? Today).AddDays(-30))
        };
        for (var i = 10; i < 40; i++)
        {
            list.Add(new("Sand Creek Fee", i.ToString(), 1, 1, true, i % 4 != 0, i % 4 == 0, i % 4 == 0 ? "WIW" : "OIL", i % 4 == 0 ? null : "ROD", LongAgo));
        }

        return list;
    }

    private static DemoTestPlan Plan(DateOnly? today = null) => DemoTestPlanBuilder.Build(Completions(today), today ?? Today);

    private static DemoCompletionEntries Of(DemoTestPlan plan, string lease, string well, int number = 1, int wellbore = 1) =>
        plan.Completions.Single(x => x.LeaseName == lease && x.WellNumber == well && x.Wellbore == wellbore && x.Number == number);

    private static DateOnly Day(int day, DateOnly? today = null) => (today ?? Today).AddDays(-DemoTestPlanBuilder.InjectionDays + day);

    public static TheoryData<DateOnly> Dates => new()
    {
        new DateOnly(2026, 12, 8), new DateOnly(2027, 1, 1), new DateOnly(2027, 3, 1), new DateOnly(2028, 2, 29),
        new DateOnly(2027, 7, 15), new DateOnly(2027, 12, 31), new DateOnly(2030, 5, 31)
    };

    [Fact]
    public void Two_builds_are_identical()
    {
        JsonSerializer.Serialize(Plan()).ShouldBe(JsonSerializer.Serialize(Plan()));
    }

    [Fact]
    public void A_completions_plan_does_not_depend_on_the_others()
    {
        var all = Plan();
        foreach (var info in Completions())
        {
            var alone = DemoTestPlanBuilder.Build(new[] { info }, Today).Completions.Single();
            JsonSerializer.Serialize(alone).ShouldBe(
                JsonSerializer.Serialize(Of(all, info.LeaseName, info.WellNumber, info.Number, info.Wellbore)), $"{info.LeaseName} {info.WellNumber}");
        }
    }

    [Theory]
    [MemberData(nameof(Dates))]
    public void Active_producers_are_tested_about_monthly_for_a_year_and_nothing_is_in_the_future(DateOnly today)
    {
        var plan = Plan(today);
        plan.Completions.Count.ShouldBe(Completions(today).Count);
        foreach (var info in Completions(today))
        {
            var entries = Of(plan, info.LeaseName, info.WellNumber, info.Number, info.Wellbore);
            var label = $"{info.LeaseName} {info.WellNumber}/{info.Number} on {today}";
            if (!info.IsActive || !info.Produces)
            {
                entries.Tests.ShouldBeEmpty(label);
                continue;
            }

            entries.Meters.ShouldBeEmpty(label);
            entries.Tests.Select(x => x.Date).ShouldBeUnique(label);
            entries.Tests.ShouldAllBe(x => x.Date < today && x.Date >= info.Since && x.Date >= today.AddDays(-400), label);
            entries.Tests.ShouldAllBe(x => x.Oil >= 0 && x.Water >= 0 && x.Gas >= 0 && (x.GasInjected ?? 0) >= 0, label);
            entries.Tests.ShouldAllBe(x => x.Hours == null || (x.Hours > 0 && x.Hours <= 24), label);
            entries.Tests.ShouldAllBe(x => x.Oil + x.Water + x.Gas > 0, label);
            if (info.Since == LongAgo)
            {
                entries.Tests.Count.ShouldBeInRange(DemoTestPlanBuilder.Months, DemoTestPlanBuilder.Months + 1, label);
                entries.Tests.Max(x => x.Date).ShouldBeGreaterThan(today.AddDays(-31), label);
            }
        }

        // A well that came on a hundred days ago has only the tests since.
        Of(plan, "Dry Fork State", "6").Tests.Count.ShouldBeInRange(3, 5);
    }

    [Theory]
    [MemberData(nameof(Dates))]
    public void Every_named_test_case_is_present(DateOnly today)
    {
        var plan = Plan(today);

        // Measured over six hours, and over a full day.
        Of(plan, Case, DemoTestPlanBuilder.SixHourCase).Tests.ShouldAllBe(x => x.Hours == 6 && x.GasInjected == null);
        Of(plan, Case, DemoTestPlanBuilder.DayLongCase).Tests.ShouldAllBe(x => x.Hours == 24 && x.GasInjected == null);

        // Gas lift: the gas measured includes the gas put in.
        var gasLift = Of(plan, "Dry Fork State", "1").Tests;
        gasLift.ShouldAllBe(x => x.Hours == 24 && x.GasInjected > 0 && x.Gas > x.GasInjected);

        // Everyone else types rates.
        Of(plan, Case, "2H", 1, 2).Tests.ShouldAllBe(x => x.Hours == null && x.GasInjected == null);

        // One test that was not good enough to allocate by, with the reason.
        var lower = Of(plan, Case, DemoTestPlanBuilder.NotForAllocationCase).Tests;
        var skipped = lower.Single(x => !x.UseForAllocation);
        skipped.Comments.ShouldNotBeNullOrWhiteSpace();
        lower.Max(x => x.Date).ShouldBeGreaterThan(skipped.Date);
        plan.Completions.SelectMany(x => x.Tests).Count(x => !x.UseForAllocation).ShouldBe(1);

        // Tested twice in a week.
        var twice = Of(plan, Case, DemoTestPlanBuilder.TwiceInAWeekCase).Tests.Select(x => x.Date).OrderBy(x => x).ToList();
        twice.Zip(twice.Skip(1), (a, b) => b.DayNumber - a.DayNumber).Count(x => x <= 7).ShouldBe(1);
        var ordinary = Of(plan, Case, "2H", 1, 2).Tests.Select(x => x.Date).OrderBy(x => x).ToList();
        ordinary.Zip(ordinary.Skip(1), (a, b) => b.DayNumber - a.DayNumber).ShouldAllBe(x => x >= 25 && x <= 35);
    }

    private static readonly DateOnly Forever = DateOnly.MaxValue;

    [Fact]
    public void A_well_is_tested_only_on_days_it_was_producing_and_on_the_day_it_came_back()
    {
        // Producing until 200 days ago, down for 140 days, producing again since.
        var info = new DemoCompletionInfo("Dry Fork State", "8", 1, 1, true, true, false, "OIL", "ROD", Today.AddDays(-60),
            new[] { new DemoPeriod(LongAgo, Today.AddDays(-200)), new DemoPeriod(Today.AddDays(-60), Forever) });

        var tests = DemoTestPlanBuilder.Build(new[] { info }, Today).Completions.Single().Tests.Select(x => x.Date).ToList();

        tests.ShouldAllBe(x => x <= Today.AddDays(-200) || x >= Today.AddDays(-60));
        tests.Count(x => x <= Today.AddDays(-200)).ShouldBeGreaterThan(3);
        // A test on the day it came back, so its battery never waits for one.
        tests.ShouldContain(Today.AddDays(-60));
        tests.ShouldBeUnique();
    }

    [Fact]
    public void A_well_that_stopped_producing_keeps_the_tests_of_when_it_did()
    {
        var info = new DemoCompletionInfo("Dry Fork State", "9", 1, 1, false, true, false, "OIL", null, Today.AddDays(-30),
            new[] { new DemoPeriod(LongAgo, Today.AddDays(-31)) });

        var tests = DemoTestPlanBuilder.Build(new[] { info }, Today).Completions.Single().Tests;

        tests.Count.ShouldBeGreaterThan(8);
        tests.ShouldAllBe(x => x.Date <= Today.AddDays(-31));
    }

    [Theory]
    [MemberData(nameof(Dates))]
    public void The_new_zone_waits_some_days_for_its_first_test(DateOnly today)
    {
        var opened = today.AddDays(-DemoDataPlanBuilder.NewZoneDaysAgo);
        var info = new DemoCompletionInfo(Case, DemoDataPlanBuilder.NewZoneCase, 1, 2, true, true, false, "OIL", "ROD", opened,
            new[] { new DemoPeriod(opened, Forever) });

        var tests = DemoTestPlanBuilder.Build(new[] { info }, today).Completions.Single().Tests.Select(x => x.Date).ToList();

        tests.Min().ShouldBe(today.AddDays(-DemoTestPlanBuilder.FirstTestDaysAgo));
        tests.ShouldAllBe(x => x < today);
        DemoTestPlanBuilder.FirstTestDaysAgo.ShouldBeLessThan(DemoDataPlanBuilder.NewZoneDaysAgo - 5);
    }

    [Fact]
    public void Rates_fall_gently_over_the_year()
    {
        // Any one well wanders, so the wells are taken together: a year ago they made more than they do now.
        var tested = Plan().Completions.Where(x => x.Tests.Count >= DemoTestPlanBuilder.Months && x.Tests.All(t => t.Hours == null)).ToList();
        tested.Count.ShouldBeGreaterThan(15);
        var then = tested.Sum(x => x.Tests.Take(3).Sum(t => t.Oil));
        var now = tested.Sum(x => x.Tests.TakeLast(3).Sum(t => t.Oil));
        (then / now).ShouldBeInRange(1.10m, 1.35m);
    }

    [Fact]
    public void Readings_suit_the_way_the_well_is_lifted()
    {
        var plan = Plan();
        Of(plan, Case, "5").Tests.ShouldAllBe(x => x.StrokesPerMinute > 0 && x.StrokeLength > 0 && x.Choke == null);
        Of(plan, Case, "5").Tests.Select(x => x.StrokeLength).Distinct().Count().ShouldBe(1);
        Of(plan, "Dry Fork State", "2").Tests.ShouldAllBe(x => x.Choke != null && x.StrokesPerMinute == null && x.TubingPressure >= 300);
        Of(plan, Case, "2H", 1, 2).Tests.ShouldAllBe(x => x.StrokesPerMinute == null && x.Choke == null && x.TubingPressure > 0);
        var gasWell = Of(plan, "Dry Fork State", "3").Tests;
        gasWell.ShouldAllBe(x => x.Gas >= 100 && x.Oil <= 3);
        plan.Completions.SelectMany(x => x.Tests).ShouldAllBe(x => x.TubingPressure > 0 && x.CasingPressure >= 0 && x.LinePressure > 0);
    }

    [Theory]
    [MemberData(nameof(Dates))]
    public void Active_injectors_are_read_daily_for_ninety_days_ending_yesterday(DateOnly today)
    {
        var plan = Plan(today);
        foreach (var info in Completions(today))
        {
            var entries = Of(plan, info.LeaseName, info.WellNumber, info.Number, info.Wellbore);
            var label = $"{info.LeaseName} {info.WellNumber} on {today}";
            if (!info.IsActive || !info.Injects)
            {
                entries.Meters.ShouldBeEmpty(label);
                continue;
            }

            entries.Tests.ShouldBeEmpty(label);
            entries.Meters[0].Product.ShouldBe(InjectionProduct.Water, label);
            foreach (var meter in entries.Meters)
            {
                var from = info.Since > Day(0, today) ? info.Since : Day(0, today);
                meter.Readings.Select(x => x.Date).ShouldBeUnique(label);
                meter.Readings.Select(x => x.Date).ShouldBe(meter.Readings.Select(x => x.Date).OrderBy(x => x), label);
                meter.Readings[0].Date.ShouldBe(from, label);
                meter.Readings[^1].Date.ShouldBe(today.AddDays(-1), label);
                meter.Readings.ShouldAllBe(x => x.Reading >= 0 && x.Adjustment >= 0 && x.TubingPressure > 0, label);
            }
        }

        Of(plan, "Dry Fork State", "7").Meters.Single().Readings.Count.ShouldBeInRange(27, 30);
    }

    [Fact]
    public void Injection_readings_never_decrease_except_at_the_two_replacements()
    {
        var plan = Plan();
        foreach (var entries in plan.Completions)
        {
            foreach (var meter in entries.Meters)
            {
                var named = entries.LeaseName == Case && entries.WellNumber == DemoTestPlanBuilder.InjectionCase
                                                      && meter.Product == InjectionProduct.Water;
                var drops = meter.Readings.Zip(meter.Readings.Skip(1), (a, b) => (a, b)).Where(x => x.b.Reading < x.a.Reading)
                    .Select(x => x.b.Date).ToList();
                var expected = named
                    ? new List<DateOnly> { Day(DemoTestPlanBuilder.AdjustedReplacementDay), Day(DemoTestPlanBuilder.PlainReplacementDay) }
                    : new List<DateOnly>();
                drops.ShouldBe(expected, customMessage: $"{entries.LeaseName} {entries.WellNumber} {meter.Product}");
            }
        }
    }

    [Theory]
    [MemberData(nameof(Dates))]
    public void Every_named_injection_case_is_present(DateOnly today)
    {
        var plan = Plan(today);
        var named = Of(plan, Case, DemoTestPlanBuilder.InjectionCase);
        named.Meters.Select(x => x.Product).ShouldBe(new[] { InjectionProduct.Water, InjectionProduct.CarbonDioxide });
        var water = named.Meters[0].Readings;
        var dates = water.Select(x => x.Date).ToHashSet();

        // A week nobody read it, and no other day missed.
        var missed = Enumerable.Range(0, DemoTestPlanBuilder.InjectionDays).Where(x => !dates.Contains(Day(x, today))).ToList();
        missed.ShouldBe(DemoTestPlanBuilder.MissedWeek);
        missed.Count.ShouldBe(7);

        // Replaced with the old meter's last reading as the adjustment: the day comes out as an ordinary day.
        var adjusted = water.Single(x => x.Date == Day(DemoTestPlanBuilder.AdjustedReplacementDay, today));
        var before = water.Single(x => x.Date == Day(DemoTestPlanBuilder.AdjustedReplacementDay - 1, today));
        adjusted.Adjustment.ShouldBe(before.Reading);
        adjusted.Reading.ShouldBeInRange(50, 1000);
        adjusted.Comments.ShouldNotBeNullOrWhiteSpace();

        // Replaced and nobody adjusted: the day comes out negative until someone does.
        var plain = water.Single(x => x.Date == Day(DemoTestPlanBuilder.PlainReplacementDay, today));
        var beforePlain = water.Single(x => x.Date == Day(DemoTestPlanBuilder.PlainReplacementDay - 1, today));
        plain.Adjustment.ShouldBe(0);
        plain.Reading.ShouldBeLessThan(beforePlain.Reading);
        plain.Comments.ShouldNotBeNullOrWhiteSpace();
        water.Count(x => x.Adjustment != 0).ShouldBe(1);

        // The CO2 meter is read every day and nothing happens to it.
        named.Meters[1].Readings.Count.ShouldBe(DemoTestPlanBuilder.InjectionDays);
        named.Meters[1].Readings.ShouldAllBe(x => x.Adjustment == 0 && x.Comments == null);

        // Only the named well has a second meter or an adjustment.
        plan.Completions.Where(x => x != named).ShouldAllBe(x => x.Meters.Count <= 1 && x.Meters.All(m => m.Readings.All(r => r.Adjustment == 0)));
    }

    [Fact]
    public void A_few_ordinary_readings_are_missed_but_never_two_days_in_a_row()
    {
        var plan = Plan();
        var others = plan.Completions.Where(x => x.Meters.Count == 1 && x.Meters[0].Readings.Count > 60).ToList();
        others.Count.ShouldBeGreaterThan(5);
        var gaps = others.SelectMany(x => x.Meters[0].Readings.Zip(x.Meters[0].Readings.Skip(1), (a, b) => b.Date.DayNumber - a.Date.DayNumber)).ToList();
        gaps.ShouldAllBe(x => x == 1 || x == 2);
        gaps.Count(x => x == 2).ShouldBeGreaterThan(0);
    }
}
