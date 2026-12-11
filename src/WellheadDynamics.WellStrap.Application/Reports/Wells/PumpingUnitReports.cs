using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using WellheadDynamics.WellStrap.Permissions;
using WellheadDynamics.WellStrap.PumpingUnits;

namespace WellheadDynamics.WellStrap.Reports.Wells;

/// <summary>
/// Reports on pumping units. What is worked out (expected speed, due date, worst grade) comes from
/// <see cref="PumpingUnitRules"/>, as it does on the well's page.
/// </summary>
public abstract class PumpingUnitReport : Report
{
    private readonly PumpingUnitInterval _interval;

    protected PumpingUnitReport(PumpingUnitInterval interval)
    {
        _interval = interval;
    }

    public override ReportGroup Group => ReportGroup.Wells;
    public override string DataPermission => WellStrapPermissions.Wells.Default;

    protected static string UnitName(PumpingUnit unit) => string.Join(" ", new[] { unit.Maker, unit.Designation }.Where(x => x != null)) is { Length: > 0 } name ? name : "Unit";

    protected static string? Motor(PumpingUnit unit)
    {
        var parts = new[]
        {
            unit.MotorMaker, unit.MotorKind == MotorKind.GasEngine ? "gas engine" : null,
            unit.Horsepower == null ? null : $"{unit.Horsepower.Value.ToString("0.##", CultureInfo.InvariantCulture)} hp"
        }.Where(x => x != null).ToList();
        return parts.Count == 0 ? null : string.Join(" ", parts);
    }

    protected static string? Grade(PartGrade? grade) => grade?.ToString();

    /// <summary>The units of the report's wells, with each one's inspections up to a date, oldest first.</summary>
    protected static async Task<List<(PumpingUnit Unit, List<PumpingUnitInspection> Inspections)>> UnitsAsync(ReportContext context, DateOnly upTo)
    {
        var wellIds = context.WellIds.ToList();
        var units = await context.World.ListAsync<PumpingUnit>(x => wellIds.Contains(x.WellId));
        var inspections = (await context.World.ListAsync<PumpingUnitInspection>(x => wellIds.Contains(x.WellId) && x.Date <= upTo)).ToLookup(x => x.UnitId);
        return units.Select(x => (x, inspections[x.Id].OrderBy(i => i.Date).ToList())).ToList();
    }

    protected Task<int> IntervalAsync() => _interval.GetAsync();
}

/// <summary>The unit standing on each well on a date.</summary>
public class PumpingUnitsReport : PumpingUnitReport
{
    public PumpingUnitsReport(PumpingUnitInterval interval)
        : base(interval)
    {
    }

    public override string Key => "pumping-units";
    public override string Title => "Pumping units";
    public override string Description => "The pumping unit and motor standing on each well on a date, with its expected speed, its last inspection and when it is due.";
    public override ReportDates Dates => ReportDates.AsOf;

    public override IReadOnlyList<ReportColumn> Columns { get; } = new ReportColumn[]
    {
        new("well", "Well"), new("unit", "Unit"), new("stroke", "Stroke (in)", ColumnType.Number, 1), new("ratio", "Gear ratio", ColumnType.Number, 3),
        new("motor", "Motor"), new("expected", "Expected spm", ColumnType.Number, 1), new("inspected", "Last inspected", ColumnType.Date), new("worst", "Worst"),
        new("due", "Due", ColumnType.Date)
    };

    public override async Task<IReadOnlyList<ReportRow>> RunAsync(ReportContext context)
    {
        var date = context.To;
        var interval = await IntervalAsync();
        var standing = (await UnitsAsync(context, date)).Where(x => PumpingUnitRules.Stood(x.Unit.SetOn, x.Unit.TakenOff, date)).ToLookup(x => x.Unit.WellId);
        return context.Wells.SelectMany(well => standing[well.Id].OrderBy(x => context.World.Completions.GetValueOrDefault(x.Unit.CompletionId)?.Completion.Number).Select(x =>
        {
            var last = x.Inspections.LastOrDefault();
            // As it stood on the date: a unit taken off later was still standing, and so still due.
            return new ReportRow(
                new object?[]
                {
                    Name(context, well, x.Unit), UnitName(x.Unit), x.Unit.StrokeInUse, x.Unit.GearRatio, Motor(x.Unit), x.Unit.ExpectedSpm, last?.Date,
                    last == null ? null : Grade(PumpingUnitRules.Worst(last.Grades)), PumpingUnitRules.Due(x.Unit.SetOn, null, last?.Date, interval)
                },
                WellId: well.Id);
        })).ToList();
    }

    /// <summary>The well, and the completion too when the well has more than one.</summary>
    internal static string Name(ReportContext context, WellInfo well, PumpingUnit unit) =>
        context.World.Completions.TryGetValue(unit.CompletionId, out var completion) ? completion.Name : well.Name;
}

/// <summary>Inspections in a range of dates.</summary>
public class PumpingUnitInspectionsReport : PumpingUnitReport
{
    public PumpingUnitInspectionsReport(PumpingUnitInterval interval)
        : base(interval)
    {
    }

    public override string Key => "pumping-unit-inspections";
    public override string Title => "Pumping unit inspections";
    public override string Description => "Inspections of pumping units in a range of months: what was measured, how the unit was running and which parts were found Fair or Poor.";
    // Inspections are a year or more apart, so the range is whole months, of which a report may span five years.
    public override ReportDates Dates => ReportDates.MonthRange;
    public override string? OptionLabel => "Show";
    public override IReadOnlyList<(string Value, string Label)> Options { get; } = new[] { ("all", "Every inspection"), ("poor", "Only those with a Poor part") };

    public override IReadOnlyList<ReportColumn> Columns { get; } = new ReportColumn[]
    {
        new("date", "Date", ColumnType.Date), new("well", "Well"), new("unit", "Unit"), new("by", "By"), new("spm", "spm", ColumnType.Number, 1),
        new("stroke", "Stroke (in)", ColumnType.Number, 1), new("running", "Running"), new("worst", "Worst"), new("found", "Found Fair or Poor"), new("comments", "Comments")
    };

    public override async Task<IReadOnlyList<ReportRow>> RunAsync(ReportContext context)
    {
        var poorOnly = context.Option == "poor";
        var wells = context.Wells.ToDictionary(x => x.Id);
        return (await UnitsAsync(context, context.To))
            .SelectMany(x => x.Inspections.Select(i => (x.Unit, Inspection: i, Worst: PumpingUnitRules.Worst(i.Grades))))
            .Where(x => x.Inspection.Date >= context.From && (!poorOnly || x.Worst == PartGrade.Poor) && wells.ContainsKey(x.Unit.WellId))
            .Select(x => (x.Unit, x.Inspection, x.Worst, Name: PumpingUnitsReport.Name(context, wells[x.Unit.WellId], x.Unit)))
            .OrderByDescending(x => x.Inspection.Date).ThenBy(x => x.Name, StringComparer.OrdinalIgnoreCase)
            .Select(x => new ReportRow(
                new object?[]
                {
                    x.Inspection.Date, x.Name, UnitName(x.Unit), By(x.Inspection), x.Inspection.StrokesPerMinute, x.Inspection.StrokeLength, Running(x.Inspection),
                    Grade(x.Worst), PumpingUnitRules.Found(x.Inspection.Grades), x.Inspection.Comments
                },
                WellId: x.Unit.WellId))
            .ToList();
    }

    private static string? By(PumpingUnitInspection x) => string.Join(", ", new[] { x.InspectedBy, x.Company }.Where(p => p != null)) is { Length: > 0 } by ? by : null;

    private static string? Running(PumpingUnitInspection x) => x.Running == null
        ? null
        : x.RunTimePercent == null ? x.Running.ToString() : $"{x.Running}, {x.RunTimePercent.Value.ToString("0.#", CultureInfo.InvariantCulture)}%";
}

/// <summary>Units due an inspection on or before a date.</summary>
public class PumpingUnitsDueReport : PumpingUnitReport
{
    public PumpingUnitsDueReport(PumpingUnitInterval interval)
        : base(interval)
    {
    }

    public override string Key => "pumping-units-due";
    public override string Title => "Pumping units due";
    public override string Description => "Pumping units due an inspection on or before a date, most overdue first, by the interval set under Setup.";
    public override ReportDates Dates => ReportDates.AsOf;

    public override IReadOnlyList<ReportColumn> Columns { get; } = new ReportColumn[]
    {
        new("well", "Well"), new("unit", "Unit"), new("set", "Set on", ColumnType.Date), new("inspected", "Last inspected", ColumnType.Date),
        new("due", "Due", ColumnType.Date), new("overdue", "Days overdue", ColumnType.Integer), new("worst", "Last worst")
    };

    public override async Task<IReadOnlyList<ReportRow>> RunAsync(ReportContext context)
    {
        var date = context.To;
        var interval = await IntervalAsync();
        var wells = context.Wells.ToDictionary(x => x.Id);
        // As it stood on the date: a unit taken off since was still due then. On the day it leaves it is not.
        return (await UnitsAsync(context, date))
            .Where(x => wells.ContainsKey(x.Unit.WellId) && PumpingUnitRules.Stood(x.Unit.SetOn, x.Unit.TakenOff, date) && x.Unit.TakenOff != date)
            .Select(x => (x.Unit, Last: x.Inspections.LastOrDefault(), Due: PumpingUnitRules.Due(x.Unit.SetOn, null, x.Inspections.LastOrDefault()?.Date, interval)!.Value))
            .Where(x => x.Due <= date)
            .Select(x => (x.Unit, x.Last, x.Due, Name: PumpingUnitsReport.Name(context, wells[x.Unit.WellId], x.Unit)))
            .OrderBy(x => x.Due).ThenBy(x => x.Name, StringComparer.OrdinalIgnoreCase)
            .Select(x => new ReportRow(
                new object?[]
                {
                    x.Name, UnitName(x.Unit), x.Unit.SetOn, x.Last?.Date, x.Due, (long)(date.DayNumber - x.Due.DayNumber),
                    x.Last == null ? "Never inspected" : Grade(PumpingUnitRules.Worst(x.Last.Grades))
                },
                WellId: x.Unit.WellId))
            .ToList();
    }
}
