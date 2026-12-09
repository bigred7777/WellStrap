using System;
using System.Collections.Generic;
using System.Linq;
using WellheadDynamics.WellStrap.Gauging;

namespace WellheadDynamics.WellStrap.DemoData;

/// <summary>
/// Plans a year of well tests for the demo completions that produce, and ninety days of injection
/// readings for those that inject, ending the day before the load. Numbers are drawn from a generator
/// seeded by the completion's lease, well, wellbore and number, so a completion always gets the same plan
/// whichever completions are beside it.
/// </summary>
public static class DemoTestPlanBuilder
{
    public const int Months = 12;
    public const int InjectionDays = 90;

    // Wells of the case lease whose plan shows one particular case each.
    public const string SixHourCase = "5";
    public const string DayLongCase = "7";
    public const string NotForAllocationCase = "1";
    public const string TwiceInAWeekCase = "8";
    public const string InjectionCase = "4";

    /// <summary>How long before the load the newly opened zone of <see cref="DemoDataPlanBuilder.NewZoneCase"/> got its first test.</summary>
    public const int FirstTestDaysAgo = 15;

    /// <summary>Days into the injection period (0 is the first) on which the cases happen.</summary>
    public static readonly int[] MissedWeek = { 20, 21, 22, 23, 24, 25, 26 };

    public const int AdjustedReplacementDay = 45;
    public const int PlainReplacementDay = 70;

    /// <summary>How much more a well made each month further back.</summary>
    private const decimal MonthlyDecline = 0.02m;

    private static readonly decimal[] StrokeLengths = { 64, 74, 86, 100, 120 };

    public static DemoTestPlan Build(IReadOnlyList<DemoCompletionInfo> completions, DateOnly today)
    {
        return new DemoTestPlan(completions.Select(x => BuildCompletion(x, today)).ToList());
    }

    private static DemoCompletionEntries BuildCompletion(DemoCompletionInfo info, DateOnly today)
    {
        var random = new Random(SeedFor($"{info.LeaseName}|{info.WellNumber}|{info.Wellbore}|{info.Number}"));
        var producing = info.Producing
                        ?? (info.IsActive && info.Produces ? new[] { new DemoPeriod(info.Since, DateOnly.MaxValue) } : Array.Empty<DemoPeriod>());
        var tests = producing.Count > 0 ? Tests(info, producing, random, today) : new List<DemoTest>();
        var meters = info.IsActive && info.Injects ? Meters(info, random, today) : new List<DemoInjectionMeter>();
        return new DemoCompletionEntries(info.LeaseName, info.WellNumber, info.Wellbore, info.Number, tests, meters);
    }

    private static bool IsCase(DemoCompletionInfo info, string wellNumber) =>
        info.LeaseName == DemoDataPlanBuilder.CaseLease && info.WellNumber == wellNumber;

    private static List<DemoTest> Tests(DemoCompletionInfo info, IReadOnlyList<DemoPeriod> producing, Random random, DateOnly today)
    {
        var isGas = info.ClassCode == "GAS";
        var lift = info.LiftCode;

        // What the well makes in a day, and how it is set up; a test wanders a little around these.
        var oil = isGas ? random.Next(0, 5) * 0.5m : 2 + random.Next(0, 11) * 0.5m;
        var water = isGas ? random.Next(1, 7) * 0.5m : oil * (0.5m + random.Next(0, 6) * 0.25m);
        var gas = isGas ? 150 + random.Next(0, 151) : 10 + random.Next(0, 21);
        var injected = 80 + random.Next(0, 41);
        var (tubing, casing) = lift switch
        {
            "ROD" => (30 + random.Next(0, 31), 30 + random.Next(0, 51)),
            "ESP" => (150 + random.Next(0, 101), 50 + random.Next(0, 51)),
            "FLOW" => (300 + random.Next(0, 601), 400 + random.Next(0, 601)),
            "GL" => (120 + random.Next(0, 81), 600 + random.Next(0, 301)),
            _ => (100 + random.Next(0, 101), 150 + random.Next(0, 151))
        };
        var line = isGas ? 60 + random.Next(0, 61) : 25 + random.Next(0, 21);
        var choke = lift == "FLOW" ? $"{16 + random.Next(0, 9) * 2}/64" : null;
        var strokeLength = StrokeLengths[random.Next(0, StrokeLengths.Length)];
        var strokes = 6 + random.Next(0, 9) * 0.5m;

        // About monthly, the latest within the last four weeks.
        var last = today.AddDays(-(1 + random.Next(0, 28)));
        var dates = Enumerable.Range(0, Months).Select(k => last.AddDays(-30 * k - random.Next(0, 3))).ToList();
        if (IsCase(info, TwiceInAWeekCase))
        {
            dates.Insert(1, dates[1].AddDays(3));
        }

        // A well is tested the day it starts or comes back, so that its battery never waits for a test. The
        // one exception is the zone that shows what waiting looks like: its first test comes days later.
        var newZone = IsCase(info, DemoDataPlanBuilder.NewZoneCase) && info.Number == 2;
        var firstTest = today.AddDays(-FirstTestDaysAgo);
        var starts = newZone
            ? new List<DateOnly> { firstTest }
            : producing.Select(x => x.From).Where(x => x > dates[^1] && x < today).ToList();

        var hours = IsCase(info, SixHourCase) ? 6 : IsCase(info, DayLongCase) || lift == "GL" ? 24 : (decimal?)null;
        var skipped = IsCase(info, NotForAllocationCase) && info.Number == 1 ? dates[2] : (DateOnly?)null;
        var retest = IsCase(info, TwiceInAWeekCase) ? dates[1] : (DateOnly?)null;

        var tests = new List<DemoTest>();
        foreach (var date in dates.Concat(starts.Where(x => !dates.Contains(x))).ToList())
        {
            // Wells decline: a year ago this one made about a fifth more than it does now.
            var decline = 1 + MonthlyDecline * (last.DayNumber - date.DayNumber) / 30m;
            decimal Noise() => (0.85m + random.Next(0, 31) / 100m) * decline;
            int Near(int value) => Math.Max(value + random.Next(-5, 6), 1);
            var (dayOil, dayWater, dayGas) = (GaugingMath.Round(oil * Noise()), GaugingMath.Round(water * Noise()), Math.Round(gas * Noise()));
            var dayInjected = lift == "GL" ? Math.Round(injected * Noise()) : (decimal?)null;
            var (tubingNow, casingNow, lineNow) = (Near(tubing), Near(casing), Near(line));
            var strokesNow = strokes + random.Next(-1, 2) * 0.5m;
            if (dayOil + dayWater + dayGas == 0)
            {
                dayGas = 1;
            }

            // With hours, what was measured in that time; the gas measured on gas lift includes the gas put in.
            var share = (hours ?? 24) / 24;
            var test = new DemoTest(
                date, hours,
                hours == null ? dayOil : GaugingMath.Round(dayOil * share),
                hours == null ? dayWater : GaugingMath.Round(dayWater * share),
                hours == null ? dayGas : GaugingMath.Round((dayGas + (dayInjected ?? 0)) * share),
                dayInjected, date != skipped, tubingNow, casingNow, lineNow, choke,
                lift == "ROD" ? strokesNow : null, lift == "ROD" ? strokeLength : null,
                date == skipped ? "Tested while the pump was being changed. Not used for allocation."
                : date == retest ? "Retested after a hot oil treatment."
                : null);
            if (producing.Any(x => x.From <= date && date <= x.To) && (!newZone || date >= firstTest))
            {
                tests.Add(test);
            }
        }

        return tests.OrderBy(x => x.Date).ToList();
    }

    private static List<DemoInjectionMeter> Meters(DemoCompletionInfo info, Random random, DateOnly today)
    {
        var named = IsCase(info, InjectionCase);
        var meters = new List<DemoInjectionMeter> { Meter(info, random, today, InjectionProduct.Water, named, 150, 600) };
        if (named)
        {
            meters.Add(Meter(info, random, today, InjectionProduct.CarbonDioxide, false, 300, 600, neverMissed: true));
        }

        return meters;
    }

    private static DemoInjectionMeter Meter(
        DemoCompletionInfo info, Random random, DateOnly today, InjectionProduct product, bool named, int least, int most,
        bool neverMissed = false)
    {
        var start = today.AddDays(-InjectionDays);
        var perDay = least + random.Next(0, (most - least) / 10 + 1) * 10;
        var total = (decimal)random.Next(1000, 500000);
        var tubing = 600 + random.Next(0, 81) * 10;
        var readings = new List<DemoInjectionReading>();
        var missedYesterday = true;
        for (var day = 0; day < InjectionDays; day++)
        {
            var date = start.AddDays(day);
            var volume = Math.Round(perDay * (0.9m + random.Next(0, 21) / 100m));
            var pressure = tubing + random.Next(-20, 21);
            var casing = random.Next(0, 51);
            var roll = random.Next(0, 100);
            total += volume;

            // Now and then nobody comes: never two days running, and never the first or last day.
            var missed = named ? MissedWeek.Contains(day)
                : !neverMissed && roll < 3 && !missedYesterday && day < InjectionDays - 1 && date > info.Since;
            missedYesterday = missed || day == 0;
            if (missed || date < info.Since)
            {
                continue;
            }

            if (named && day == AdjustedReplacementDay)
            {
                // The old meter came out after yesterday's reading; the new one started at zero and shows
                // today's volume. The adjustment adds back the old meter's last reading.
                var lastReading = readings[^1].Reading;
                total = volume;
                readings.Add(new DemoInjectionReading(
                    date, total, lastReading, pressure, casing, "Meter replaced. Adjustment is the old meter's last reading."));
            }
            else if (named && day == PlainReplacementDay)
            {
                total = volume;
                readings.Add(new DemoInjectionReading(date, total, 0, pressure, casing, "Meter replaced. No adjustment entered yet."));
            }
            else
            {
                readings.Add(new DemoInjectionReading(date, total, 0, pressure, casing, null));
            }
        }

        return new DemoInjectionMeter(product, readings);
    }

    private static int SeedFor(string key)
    {
        unchecked
        {
            var hash = (uint)2166136261;
            foreach (var c in key)
            {
                hash = (hash ^ c) * 16777619;
            }

            return (int)(hash & 0x7fffffff);
        }
    }
}
