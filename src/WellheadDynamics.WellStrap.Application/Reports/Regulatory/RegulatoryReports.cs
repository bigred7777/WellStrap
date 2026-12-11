using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using WellheadDynamics.WellStrap.Operators;
using WellheadDynamics.WellStrap.Permissions;
using WellheadDynamics.WellStrap.Regulatory;

namespace WellheadDynamics.WellStrap.Reports.Regulatory;

/// <summary>
/// The monthly statement as reports: a statement for each month asked for, under the month's name.
/// They are the month page's own lines (the same builder makes both), so a report cannot differ from
/// the page or the file. A line adds up several wells, so no row names one; the statement holds itself
/// to the wells the user can see.
/// </summary>
public abstract class RegulatoryReport : Report
{
    private readonly RegulatoryStatement _statement;

    protected RegulatoryReport(RegulatoryStatement statement)
    {
        _statement = statement;
    }

    public override ReportGroup Group => ReportGroup.Regulatory;
    public override string DataPermission => WellStrapPermissions.Production.Default;
    public override ReportDates Dates => ReportDates.MonthRange;
    public override ReportFilterSet Filters => ReportFilterSet.Operator;
    public override string GroupLabel => "Month";
    public override bool IsAggregate => true;

    protected static string MonthName(RegulatoryMonthDto month) => new DateOnly(month.Year, month.Month, 1).ToString("MMMM yyyy", CultureInfo.InvariantCulture);

    protected static string? Id(RegulatoryLineDto line) =>
        line.Kind switch { LineKind.NoId => RegulatoryStatement.NoId, LineKind.NotAllocated => RegulatoryStatement.NotAllocated, _ => line.RegulatoryId };

    protected abstract IEnumerable<object?[]> Rows(RegulatoryMonthDto month, RegulatoryLineDto line);

    public override async Task<IReadOnlyList<ReportRow>> RunAsync(ReportContext context)
    {
        // Every battery of the operator, seen or not: a well the user can see may flow to one they cannot.
        var batteries = (await context.World.AllAsync<Battery>()).Where(x => context.OperatorId == null || x.OperatorId == context.OperatorId).Select(x => x.Id).ToList();
        var limited = context.World.Limited;
        var completions = limited ? context.World.Completions.Keys.ToHashSet() : null;
        var seen = limited ? context.World.Batteries.Keys.ToHashSet() : null;

        var rows = new List<ReportRow>();
        for (var first = ReportDatesRule.MonthStart(context.From); first <= context.To; first = first.AddMonths(1))
        {
            var month = await _statement.BuildAsync(first.Year, first.Month, batteries, completions, seen);
            var name = MonthName(month);
            rows.AddRange(month.Lines.SelectMany(line => Rows(month, line)).Select(cells => new ReportRow(cells, Group: name)));
            context.Notes.AddRange(Notes(month).Select(x => $"{name}: {x}"));
        }

        return rows;
    }

    /// <summary>What is not ready in the month, a sentence for each kind. None of it stops the statement.</summary>
    public static IEnumerable<string> Notes(RegulatoryMonthDto month)
    {
        static string Counts(IEnumerable<RegulatoryDaysDto> days) => string.Join(", ", days.Select(x => $"{x.BatteryName} ({x.Dates.Count})"));

        if (month.IsPartial)
        {
            yield return "this statement is partial. It holds only the wells you can see.";
        }

        if (month.Checks.DaysNotClosed.Count > 0)
        {
            yield return $"days not closed: {Counts(month.Checks.DaysNotClosed)}.";
        }

        foreach (var (product, word, unit) in new[] { (DispositionProduct.Oil, "oil", "bbl"), (DispositionProduct.Gas, "gas", "MCF") })
        {
            var loose = month.Checks.NoCode.Where(x => x.Product == product).ToList();
            if (loose.Count > 0)
            {
                yield return $"{word} with no code: {string.Join("; ", loose.Select(x => $"{x.BatteryName}, {x.Label}, {x.Volume.ToString("#,0", CultureInfo.InvariantCulture)} {unit}"))}.";
            }
        }

        if (month.Checks.NoId.Count > 0)
        {
            yield return $"production with no regulatory ID: {string.Join(", ", month.Checks.NoId.Select(x => x.WellName))}.";
        }

        if (month.Checks.DaysNotAllocated.Count > 0)
        {
            yield return $"battery days not allocated: {Counts(month.Checks.DaysNotAllocated)}.";
        }
    }
}

/// <summary>Oil by regulatory ID and battery: stock, production and where it went.</summary>
public class RegulatoryOilReport : RegulatoryReport
{
    public RegulatoryOilReport(RegulatoryStatement statement)
        : base(statement)
    {
    }

    public override string Key => "regulatory-oil";
    public override string Title => "Monthly oil statement";
    public override string Description => "Oil for each regulatory ID and battery: opening stock, production, dispositions and closing stock, in whole barrels.";

    // Stock is a level, not a flow: it is not added up down the page, where months and batteries would be added together.
    public override IReadOnlyList<ReportColumn> Columns { get; } = new ReportColumn[]
    {
        new("district", "District"), new("id", "Regulatory ID"), new("lease", "Lease or well"), new("class", "Class"), new("battery", "Battery"),
        new("permit", "Commingle permit"), new("opening", "Opening stock", ColumnType.Integer), new("production", "Production", ColumnType.Integer, Total: true),
        new("dispositions", "Dispositions", ColumnType.Integer, Total: true), new("noCode", "No code", ColumnType.Integer, Total: true),
        new("closing", "Closing stock", ColumnType.Integer)
    };

    protected override IEnumerable<object?[]> Rows(RegulatoryMonthDto month, RegulatoryLineDto line)
    {
        if (line.OilOpening != 0 || line.OilProduction != 0 || line.OilDispositions != 0 || line.OilNoCode != 0 || line.OilClosing != 0)
        {
            yield return new object?[]
            {
                line.District, Id(line), line.Label, line.ClassName, line.BatteryName, line.ComminglePermit, (long)line.OilOpening, (long)line.OilProduction,
                (long)line.OilDispositions, (long)line.OilNoCode, (long)line.OilClosing
            };
        }
    }
}

/// <summary>Gas by regulatory ID and battery: production and where it went.</summary>
public class RegulatoryGasReport : RegulatoryReport
{
    public RegulatoryGasReport(RegulatoryStatement statement)
        : base(statement)
    {
    }

    public override string Key => "regulatory-gas";
    public override string Title => "Monthly gas statement";
    public override string Description => "Gas for each regulatory ID and battery: production and dispositions, in whole MCF.";

    public override IReadOnlyList<ReportColumn> Columns { get; } = new ReportColumn[]
    {
        new("district", "District"), new("id", "Regulatory ID"), new("lease", "Lease or well"), new("class", "Class"), new("battery", "Battery"),
        new("production", "Production", ColumnType.Integer, Total: true), new("dispositions", "Dispositions", ColumnType.Integer, Total: true),
        new("noCode", "No code", ColumnType.Integer, Total: true)
    };

    protected override IEnumerable<object?[]> Rows(RegulatoryMonthDto month, RegulatoryLineDto line)
    {
        if (line.GasProduction != 0 || line.GasDispositions != 0 || line.GasNoCode != 0)
        {
            yield return new object?[]
            {
                line.District, Id(line), line.Label, line.ClassName, line.BatteryName, (long)line.GasProduction, (long)line.GasDispositions, (long)line.GasNoCode
            };
        }
    }
}

/// <summary>Where each line's oil and gas went, code by code, and what it was entered as.</summary>
public class RegulatoryDispositionsReport : RegulatoryReport
{
    public RegulatoryDispositionsReport(RegulatoryStatement statement)
        : base(statement)
    {
    }

    public override string Key => "regulatory-dispositions";
    public override string Title => "Dispositions by code";
    public override string Description => "Each regulatory ID's oil and gas by disposition code, from meters, run tickets and direct entry, with a line for what has no code.";

    // Barrels and MCF share the columns, so nothing is added up down the page.
    public override IReadOnlyList<ReportColumn> Columns { get; } = new ReportColumn[]
    {
        new("id", "Regulatory ID"), new("battery", "Battery"), new("product", "Product"), new("code", "Code"), new("name", "Name"),
        new("meters", "From meters", ColumnType.Integer), new("tickets", "From tickets", ColumnType.Integer), new("direct", "From direct entry", ColumnType.Integer),
        new("total", "Total", ColumnType.Integer)
    };

    protected override IEnumerable<object?[]> Rows(RegulatoryMonthDto month, RegulatoryLineDto line)
    {
        var codes = month.Codes.Select((code, index) => (code, index)).ToDictionary(x => x.code.Id, x => x);
        return line.Dispositions
            .Where(x => x.Meters != 0 || x.Tickets != 0 || x.Direct != 0 || x.Total != 0)
            .OrderBy(x => x.Product).ThenBy(x => x.CodeId != null && codes.TryGetValue(x.CodeId.Value, out var found) ? found.index : int.MaxValue)
            .Select(x =>
            {
                var code = x.CodeId != null && codes.TryGetValue(x.CodeId.Value, out var found) ? found.code : null;
                return new object?[]
                {
                    Id(line), line.BatteryName, x.Product == DispositionProduct.Oil ? "Oil" : "Gas", code?.Code, code?.Name ?? "No code", (long)x.Meters, (long)x.Tickets,
                    (long)x.Direct, (long)x.Total
                };
            });
    }
}
