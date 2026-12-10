using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using WellheadDynamics.WellStrap.Gauging;
using WellheadDynamics.WellStrap.Permissions;
using WellheadDynamics.WellStrap.Production;
using WellheadDynamics.WellStrap.Wells;

namespace WellheadDynamics.WellStrap.Reports.WellProduction;

/// <summary>
/// Reports on what each well tested and was credited with. A day's row belongs where the well was on
/// that day: a well that changed battery or route shows under each for the days it was there.
/// </summary>
public abstract class WellProductionReport : Report
{
    protected const string Latest = "latest";
    protected const string InRange = "range";

    public override ReportGroup Group => ReportGroup.WellProduction;
    public override string? GroupLabel => "Lease";

    /// <summary>The well within its lease: its number, with the completion added when the well has more than one.</summary>
    protected static string Short(CompletionInfo completion) =>
        completion.OnlyOne ? completion.Well.Well.WellNumber : $"{completion.Well.Well.WellNumber} · {completion.Label}";

    protected static IOrderedEnumerable<T> ByWell<T>(IEnumerable<T> items, Func<T, CompletionInfo> of) =>
        items.OrderBy(x => of(x).Well.Lease.Name, StringComparer.OrdinalIgnoreCase).ThenBy(x => of(x).Well.Well.WellNumber, WellNumberOrder.Instance)
            .ThenBy(x => of(x).Completion.Number);

    protected static async Task<List<WellTest>> TestsAsync(ReportContext context, DateOnly? from, DateOnly to)
    {
        var ids = context.World.Completions.Keys.ToList();
        return from == null
            ? await context.World.ListAsync<WellTest>(x => ids.Contains(x.CompletionId) && x.Date <= to)
            : await context.World.ListAsync<WellTest>(x => ids.Contains(x.CompletionId) && x.Date >= from && x.Date <= to);
    }

    protected static async Task<List<WellDailyAllocation>> AllocationsAsync(ReportContext context)
    {
        var ids = context.World.Completions.Keys.ToList();
        var (from, to) = (context.From, context.To);
        // Where the well was on the day decides whether the day is in the report.
        return (await context.World.ListAsync<WellDailyAllocation>(x => ids.Contains(x.CompletionId) && x.Date >= from && x.Date <= to))
            .Where(x => context.Includes(x.CompletionId, x.Date)).ToList();
    }
}

/// <summary>Well tests in a range, or each well's most recent.</summary>
public class WellTestDetailReport : WellProductionReport
{
    public override string Key => "well-test-detail";
    public override string Title => "Well test detail";
    public override string Description => "Tests in a range, or each well's most recent.";
    public override string DataPermission => WellStrapPermissions.Gauging.Default;
    public override ReportDates Dates => ReportDates.Range;
    public override string OptionLabel => "Show";

    public override IReadOnlyList<(string Value, string Label)> Options { get; } = new[] { (InRange, "Tests in the range"), (Latest, "Each well's most recent test") };

    public override ReportDates DatesFor(string? option) => option == Latest ? ReportDates.None : ReportDates.Range;

    public override IReadOnlyList<ReportColumn> Columns { get; } = new ReportColumn[]
    {
        new("well", "Well"), new("date", "Test date", ColumnType.Date), new("hours", "Hours", ColumnType.Number, 2), new("oil", "Oil (bbl/d)", ColumnType.Number, 2),
        new("water", "Water (bbl/d)", ColumnType.Number, 2), new("gas", "Gas (MCF/d)", ColumnType.Number, 2), new("used", "Used for allocation"),
        new("tubing", "Tubing (psi)", ColumnType.Integer), new("casing", "Casing (psi)", ColumnType.Integer), new("comments", "Comments")
    };

    public override async Task<IReadOnlyList<ReportRow>> RunAsync(ReportContext context)
    {
        List<WellTest> tests;
        if (context.Option == Latest)
        {
            // Of the wells that are where the filters ask today.
            tests = (await TestsAsync(context, null, context.Today)).Where(x => context.Includes(x.CompletionId, context.Today))
                .GroupBy(x => x.CompletionId).Select(x => x.OrderByDescending(t => t.Date).First()).ToList();
        }
        else
        {
            tests = (await TestsAsync(context, context.From, context.To)).Where(x => context.Includes(x.CompletionId, x.Date)).ToList();
        }

        return ByWell(tests, x => context.World.Completions[x.CompletionId]).ThenBy(x => x.Date).Select(x =>
        {
            var completion = context.World.Completions[x.CompletionId];
            return new ReportRow(
                new object?[]
                {
                    Short(completion), x.Date, x.TestHours, x.OilRate, x.WaterRate, x.GasRate, ReportText.YesNo(x.UseForAllocation), x.TubingPressure, x.CasingPressure,
                    x.Comments
                },
                WellId: completion.Well.Id, Group: completion.Well.Lease.Name);
        }).ToList();
    }
}

/// <summary>For each month, the test each well was being allocated by when the month ended.</summary>
public class LastTestOfMonthReport : WellProductionReport
{
    public override string Key => "last-test-of-month";
    public override string Title => "Last test of month";
    public override string Description => "The test in use for allocation at each month end.";
    public override string DataPermission => WellStrapPermissions.Gauging.Default;
    public override ReportDates Dates => ReportDates.MonthRange;
    public override string? GroupLabel => null;

    public override IReadOnlyList<ReportColumn> Columns { get; } = new ReportColumn[]
    {
        new("month", "Month", ColumnType.Month), new("lease", "Lease"), new("well", "Well"), new("date", "Test date", ColumnType.Date),
        new("oil", "Oil (bbl/d)", ColumnType.Number, 2), new("water", "Water (bbl/d)", ColumnType.Number, 2), new("gas", "Gas (MCF/d)", ColumnType.Number, 2)
    };

    public override async Task<IReadOnlyList<ReportRow>> RunAsync(ReportContext context)
    {
        // Only tests marked for allocation are ever "in use"; a later one not so marked does not displace one that is.
        var tests = (await TestsAsync(context, null, context.To)).Where(x => x.UseForAllocation).ToLookup(x => x.CompletionId);
        var completions = ByWell(context.World.Completions.Values, x => x).ToList();

        var rows = new List<ReportRow>();
        for (var month = context.From; month <= context.To; month = month.AddMonths(1))
        {
            var end = ReportDatesRule.MonthEnd(month);
            var asOf = end > context.Today ? context.Today : end;
            foreach (var completion in completions.Where(x => context.Includes(x.Id, asOf)))
            {
                var test = tests[completion.Id].Where(x => x.Date <= end).OrderByDescending(x => x.Date).FirstOrDefault();
                if (test != null)
                {
                    rows.Add(new ReportRow(
                        new object?[] { month, completion.Well.Lease.Name, Short(completion), test.Date, test.OilRate, test.WaterRate, test.GasRate },
                        WellId: completion.Well.Id));
                }
            }
        }

        return rows;
    }
}

/// <summary>What each well was credited with each day, by lease or by the battery it flowed to.</summary>
public class DailyWellProductionReport : WellProductionReport
{
    private const string ByLease = "lease";
    private const string ByBattery = "battery";

    public override string Key => "daily-well-production";
    public override string Title => "Daily well production";
    public override string Description => "Allocated volumes per well per day.";
    public override string DataPermission => WellStrapPermissions.Production.Default;
    public override ReportDates Dates => ReportDates.Range;
    public override string OptionLabel => "Group by";

    public override IReadOnlyList<(string Value, string Label)> Options { get; } = new[] { (ByLease, "By lease"), (ByBattery, "By battery") };

    public override IReadOnlyList<ReportColumn> Columns { get; } = new ReportColumn[]
    {
        new("date", "Date", ColumnType.Date), new("well", "Well"), new("oil", "Oil (bbl)", ColumnType.Number, 2, Total: true),
        new("water", "Water (bbl)", ColumnType.Number, 2, Total: true), new("gas", "Gas (MCF)", ColumnType.Number, 2, Total: true)
    };

    public override async Task<IReadOnlyList<ReportRow>> RunAsync(ReportContext context)
    {
        var byBattery = context.Option == ByBattery;
        context.GroupLabel = byBattery ? "Battery" : "Lease";
        var days = (await AllocationsAsync(context)).Select(x => (Day: x, Completion: context.World.Completions[x.CompletionId])).ToList();

        // Under a battery a well is named in full; under its own lease its number is enough.
        var ordered = byBattery
            ? days.OrderBy(x => context.World.Name(x.Day.BatteryId), StringComparer.OrdinalIgnoreCase).ThenBy(x => x.Day.Date)
                .ThenBy(x => x.Completion.Well.Lease.Name).ThenBy(x => x.Completion.Well.Well.WellNumber, WellNumberOrder.Instance)
            : days.OrderBy(x => x.Completion.Well.Lease.Name, StringComparer.OrdinalIgnoreCase).ThenBy(x => x.Day.Date)
                .ThenBy(x => x.Completion.Well.Well.WellNumber, WellNumberOrder.Instance);
        return ordered.ThenBy(x => x.Completion.Completion.Number).Select(x => new ReportRow(
            new object?[] { x.Day.Date, byBattery ? x.Completion.Name : Short(x.Completion), x.Day.Oil, x.Day.Water, x.Day.Gas },
            WellId: x.Completion.Well.Id, Group: byBattery ? context.World.Name(x.Day.BatteryId) ?? "No battery" : x.Completion.Well.Lease.Name)).ToList();
    }
}

/// <summary>Each well day with the test it was shared by, how old that test was, and the share it gave.</summary>
public class WellAllocationsDailyReport : WellProductionReport
{
    public override string Key => "well-allocations-daily";
    public override string Title => "Well allocations, daily";
    public override string Description => "Each day with the test used, the well's share and its hours down.";
    public override string DataPermission => WellStrapPermissions.Production.Default;
    public override ReportDates Dates => ReportDates.Range;
    public override string? GroupLabel => "Battery";

    public override IReadOnlyList<ReportColumn> Columns { get; } = new ReportColumn[]
    {
        new("date", "Date", ColumnType.Date), new("well", "Well"), new("oil", "Oil (bbl)", ColumnType.Number, 2, Total: true),
        new("water", "Water (bbl)", ColumnType.Number, 2, Total: true), new("gas", "Gas (MCF)", ColumnType.Number, 2, Total: true),
        new("testDate", "Test date", ColumnType.Date), new("testAge", "Test age (days)", ColumnType.Integer), new("oilShare", "Oil share %", ColumnType.Number, 2),
        new("waterShare", "Water share %", ColumnType.Number, 2), new("gasShare", "Gas share %", ColumnType.Number, 2), new("producing", "Producing"),
        new("hoursDown", "Hours down", ColumnType.Number, 2)
    };

    public override async Task<IReadOnlyList<ReportRow>> RunAsync(ReportContext context)
    {
        static decimal? Percent(decimal? share) => share == null ? null : Math.Round(share.Value * 100, 2);
        return (await AllocationsAsync(context)).Select(x => (Day: x, Completion: context.World.Completions[x.CompletionId]))
            .OrderBy(x => context.World.Name(x.Day.BatteryId), StringComparer.OrdinalIgnoreCase).ThenBy(x => x.Day.Date).ThenBy(x => x.Completion.Well.Lease.Name)
            .ThenBy(x => x.Completion.Well.Well.WellNumber, WellNumberOrder.Instance).ThenBy(x => x.Completion.Completion.Number)
            .Select(x => new ReportRow(
                new object?[]
                {
                    x.Day.Date, x.Completion.Name, x.Day.Oil, x.Day.Water, x.Day.Gas, x.Day.TestDate,
                    x.Day.TestDate == null ? null : x.Day.Date.DayNumber - x.Day.TestDate.Value.DayNumber, Percent(x.Day.OilShare), Percent(x.Day.WaterShare),
                    Percent(x.Day.GasShare), ReportText.YesNo(x.Day.IsProducing), x.Day.HoursDown
                },
                WellId: x.Completion.Well.Id, Group: context.World.Name(x.Day.BatteryId) ?? "No battery")).ToList();
    }
}

/// <summary>One line per well per month: what it was credited with, and on how many of the month's days.</summary>
public class WellAllocationsMonthlyReport : WellProductionReport
{
    public override string Key => "well-allocations-monthly";
    public override string Title => "Well allocations, monthly";
    public override string Description => "Volumes and days allocated per well per month.";
    public override string DataPermission => WellStrapPermissions.Production.Default;
    public override ReportDates Dates => ReportDates.MonthRange;

    public override IReadOnlyList<ReportColumn> Columns { get; } = new ReportColumn[]
    {
        new("month", "Month", ColumnType.Month), new("well", "Well"), new("oil", "Oil (bbl)", ColumnType.Number, 2, Total: true),
        new("water", "Water (bbl)", ColumnType.Number, 2, Total: true), new("gas", "Gas (MCF)", ColumnType.Number, 2, Total: true),
        new("daysAllocated", "Days allocated", ColumnType.Integer), new("daysInMonth", "Days in month", ColumnType.Integer)
    };

    public override async Task<IReadOnlyList<ReportRow>> RunAsync(ReportContext context)
    {
        var months = (await AllocationsAsync(context)).GroupBy(x => (x.CompletionId, Month: ReportDatesRule.MonthStart(x.Date)))
            .Select(x => (x.Key.Month, Completion: context.World.Completions[x.Key.CompletionId], Days: x.ToList()));
        return ByWell(months, x => x.Completion).ThenBy(x => x.Month).Select(x => new ReportRow(
            new object?[]
            {
                x.Month, Short(x.Completion), x.Days.Sum(d => d.Oil ?? 0), x.Days.Sum(d => d.Water ?? 0), x.Days.Sum(d => d.Gas ?? 0),
                // A day counts when anything could be credited to the well on it.
                x.Days.Count(d => d.Oil != null || d.Water != null || d.Gas != null), DateTime.DaysInMonth(x.Month.Year, x.Month.Month)
            },
            WellId: x.Completion.Well.Id, Group: x.Completion.Well.Lease.Name)).ToList();
    }
}

/// <summary>Fluid levels in a range, or each well's latest, with the test the well was on when it was shot.</summary>
public class FluidLevelsReport : WellProductionReport
{
    public override string Key => "fluid-levels";
    public override string Title => "Fluid levels";
    public override string Description => "Fluid levels with the well's last test beside them.";
    public override string DataPermission => WellStrapPermissions.Gauging.Default;
    public override ReportDates Dates => ReportDates.Range;
    public override string OptionLabel => "Show";

    public override IReadOnlyList<(string Value, string Label)> Options { get; } = new[] { (InRange, "Fluid levels in the range"), (Latest, "Each well's latest fluid level") };

    public override ReportDates DatesFor(string? option) => option == Latest ? ReportDates.None : ReportDates.Range;

    public override IReadOnlyList<ReportColumn> Columns { get; } = new ReportColumn[]
    {
        new("well", "Well"), new("date", "Date", ColumnType.Date), new("kind", "Kind"), new("depth", "Depth to fluid (ft)", ColumnType.Number, 2),
        new("stable", "Stable"), new("comments", "Comments"), new("testDate", "Last test", ColumnType.Date), new("oil", "Oil (bbl/d)", ColumnType.Number, 2),
        new("water", "Water (bbl/d)", ColumnType.Number, 2), new("gas", "Gas (MCF/d)", ColumnType.Number, 2)
    };

    public override async Task<IReadOnlyList<ReportRow>> RunAsync(ReportContext context)
    {
        var ids = context.World.Completions.Keys.ToList();
        var latest = context.Option == Latest;
        var (from, to) = (context.From, context.To);
        var levels = latest
            ? (await context.World.ListAsync<FluidLevel>(x => ids.Contains(x.CompletionId) && x.Date <= context.Today)).Where(x => context.Includes(x.CompletionId, context.Today))
                .GroupBy(x => x.CompletionId).Select(x => x.OrderByDescending(l => l.Date).First()).ToList()
            : (await context.World.ListAsync<FluidLevel>(x => ids.Contains(x.CompletionId) && x.Date >= from && x.Date <= to)).Where(x => context.Includes(x.CompletionId, x.Date)).ToList();
        var tests = (await TestsAsync(context, null, latest ? context.Today : to)).ToLookup(x => x.CompletionId);

        return ByWell(levels, x => context.World.Completions[x.CompletionId]).ThenBy(x => x.Date).Select(x =>
        {
            var completion = context.World.Completions[x.CompletionId];
            var test = tests[x.CompletionId].Where(t => t.Date <= x.Date).OrderByDescending(t => t.Date).FirstOrDefault();
            return new ReportRow(
                new object?[]
                {
                    Short(completion), x.Date, x.Kind == FluidLevelKind.Static ? "Static" : "Producing", x.Depth, ReportText.YesNo(x.IsStable), x.Comments, test?.Date,
                    test?.OilRate, test?.WaterRate, test?.GasRate
                },
                WellId: completion.Well.Id, Group: completion.Well.Lease.Name);
        }).ToList();
    }
}
