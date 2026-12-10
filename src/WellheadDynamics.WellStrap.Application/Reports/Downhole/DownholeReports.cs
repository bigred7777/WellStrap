using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using Volo.Abp.Domain.Entities;
using WellheadDynamics.WellStrap.Permissions;
using WellheadDynamics.WellStrap.Wells;

namespace WellheadDynamics.WellStrap.Reports.Downhole;

/// <summary>Reports on what is in the hole. "In the hole on a date" is the records' own rule, the one the schematic draws by.</summary>
public abstract class DownholeReport : Report
{
    public override ReportGroup Group => ReportGroup.Downhole;
    public override string DataPermission => WellStrapPermissions.Wells.Default;
    public override string? GroupLabel => "Well";

    protected static readonly ReportColumn[] ComponentColumns =
    {
        new("quantity", "Qty", ColumnType.Integer), new("component", "Component"), new("size", "Size (in)", ColumnType.Number, 3),
        new("weight", "Weight (lb/ft)", ColumnType.Number, 2), new("grade", "Grade"), new("length", "Length (ft)", ColumnType.Number, 2),
        new("top", "Top (ft)", ColumnType.Number, 2), new("bottom", "Bottom (ft)", ColumnType.Number, 2)
    };

    protected static string Kind(StringKind kind) => kind switch
    {
        StringKind.Casing => "Casing", StringKind.Liner => "Liner", StringKind.Tubing => "Tubing", _ => "Rods"
    };

    /// <summary>The strings of the report's wells, with their components.</summary>
    protected static async Task<List<TubularString>> StringsAsync(ReportContext context, IReadOnlyCollection<Guid>? wellIds = null)
    {
        var ids = wellIds ?? context.WellIds.ToList();
        return await context.World.ListAsync<TubularString>(x => ids.Contains(x.WellId), includeDetails: true);
    }

    protected static string Wellbore(WellInfo well, Guid wellboreId) => ReportText.Wellbore(well.Well.GetWellbore(wellboreId));

    /// <summary>
    /// A string's rows: one per component with its depths, or a single row saying where the string
    /// starts when nothing has been entered in it yet.
    /// </summary>
    protected static IEnumerable<object?[]> ComponentCells(ReportContext context, TubularString item)
    {
        var depths = item.ComputeDepths().ToDictionary(x => x.ComponentId);
        var parts = item.Components.OrderBy(x => x.Sequence).ToList();
        if (parts.Count == 0)
        {
            yield return new object?[] { null, null, null, null, null, null, item.TopDepth, null };
        }

        foreach (var part in parts)
        {
            yield return new object?[]
            {
                part.Quantity, context.World.Name(part.ComponentTypeId), part.OutsideDiameter, part.Weight, part.Grade, part.Length, depths[part.Id].Top,
                depths[part.Id].Bottom
            };
        }
    }

    protected static IEnumerable<(WellInfo Well, TubularString String)> InOrder(ReportContext context, IEnumerable<TubularString> strings)
    {
        var byWell = strings.ToLookup(x => x.WellId);
        return context.Wells.SelectMany(well => byWell[well.Id]
            .OrderBy(x => well.Well.GetWellbore(x.WellboreId).Number).ThenBy(x => x.Kind).ThenBy(x => x.RunDate).ThenBy(x => x.TopDepth)
            .Select(x => (well, x)));
    }
}

/// <summary>Each wellbore's depths and its perforations, open and closed, as they stood on a date.</summary>
public class WellboreAndPerforationsReport : DownholeReport
{
    public override string Key => "wellbore-and-perforations";
    public override string Title => "Wellbore and perforations";
    public override string Description => "Depths and perforated intervals, open and closed.";
    public override ReportDates Dates => ReportDates.AsOf;

    public override IReadOnlyList<ReportColumn> Columns { get; } = new ReportColumn[]
    {
        new("wellbore", "Wellbore"), new("totalDepth", "Total depth (ft)", ColumnType.Number, 2), new("plugBack", "Plug-back depth (ft)", ColumnType.Number, 2),
        new("completion", "Completion"), new("top", "Top (ft)", ColumnType.Number, 2), new("bottom", "Bottom (ft)", ColumnType.Number, 2),
        new("shots", "Shots per foot", ColumnType.Integer), new("status", "Status"), new("opened", "Perforated", ColumnType.Date),
        new("closed", "Closed", ColumnType.Date)
    };

    public override async Task<IReadOnlyList<ReportRow>> RunAsync(ReportContext context)
    {
        var ids = context.WellIds.ToList();
        var day = context.To;
        // What had been perforated by the date; whether it has been closed since is not that day's business.
        var perforations = (await context.World.ListAsync<Perforation>(x => ids.Contains(x.WellId)))
            .Where(x => x.OpenedDate == null || x.OpenedDate <= day).ToLookup(x => x.WellboreId);

        var rows = new List<ReportRow>();
        foreach (var well in context.Wells)
        {
            foreach (var bore in well.Well.Wellbores.OrderBy(x => x.Number))
            {
                var here = perforations[bore.Id].OrderBy(x => x.Top).ToList();
                var head = new object?[] { ReportText.Wellbore(bore), bore.TotalDepth, bore.PlugBackDepth };
                if (here.Count == 0)
                {
                    rows.Add(new ReportRow(head.Concat(new object?[7]).ToArray(), WellId: well.Id, Group: well.Name));
                }

                foreach (var perforation in here)
                {
                    var closed = perforation.ClosedDate != null && perforation.ClosedDate <= day;
                    rows.Add(new ReportRow(
                        head.Concat(new object?[]
                        {
                            context.World.Completions.GetValueOrDefault(perforation.CompletionId)?.Label, perforation.Top, perforation.Bottom, perforation.ShotsPerFoot,
                            perforation.IsOpenOn(day) ? "Open" : "Closed", perforation.OpenedDate, closed ? perforation.ClosedDate : null
                        }).ToArray(),
                        WellId: well.Id, Group: well.Name));
                }
            }
        }

        return rows;
    }
}

/// <summary>The casing and liners in the hole on a date, component by component.</summary>
public class CasingReport : DownholeReport
{
    public override string Key => "casing";
    public override string Title => "Casing";
    public override string Description => "Casing and liners in the hole, with components.";
    public override ReportDates Dates => ReportDates.AsOf;

    public override IReadOnlyList<ReportColumn> Columns { get; } =
        new ReportColumn[] { new("wellbore", "Wellbore"), new("string", "String"), new("run", "Run", ColumnType.Date) }.Concat(ComponentColumns).ToArray();

    public override async Task<IReadOnlyList<ReportRow>> RunAsync(ReportContext context)
    {
        var strings = (await StringsAsync(context)).Where(x => x.Kind is StringKind.Casing or StringKind.Liner && x.IsInHoleOn(context.To));
        return InOrder(context, strings).SelectMany(x => ComponentCells(context, x.String).Select(cells => new ReportRow(
            new object?[] { Wellbore(x.Well, x.String.WellboreId), context.World.Name(x.String.StringTypeId), x.String.RunDate }.Concat(cells).ToArray(),
            WellId: x.Well.Id, Group: x.Well.Name))).ToList();
    }
}

/// <summary>Tubing and rods: what is in the hole on a date, or everything run within a range, pulled since or not.</summary>
public class RodsAndTubingReport : DownholeReport
{
    private const string InHole = "in-hole";
    private const string RunInRange = "run-in-range";

    public override string Key => "rods-and-tubing";
    public override string Title => "Rods and tubing";
    public override string Description => "Tubing and rods in the hole, or run within a range.";
    public override ReportDates Dates => ReportDates.AsOf;
    public override string OptionLabel => "Show";

    public override IReadOnlyList<(string Value, string Label)> Options { get; } =
        new[] { (InHole, "In the hole on the date"), (RunInRange, "Run within the dates") };

    public override ReportDates DatesFor(string? option) => option == RunInRange ? ReportDates.Range : ReportDates.AsOf;

    public override IReadOnlyList<ReportColumn> Columns { get; } =
        new ReportColumn[]
        {
            new("wellbore", "Wellbore"), new("kind", "Kind"), new("string", "String"), new("run", "Run", ColumnType.Date),
            new("pulled", "Pulled", ColumnType.Date)
        }.Concat(ComponentColumns).ToArray();

    public override async Task<IReadOnlyList<ReportRow>> RunAsync(ReportContext context)
    {
        var strings = (await StringsAsync(context)).Where(x => x.Kind is StringKind.Tubing or StringKind.Rods)
            .Where(x => context.Option == RunInRange ? x.RunDate >= context.From && x.RunDate <= context.To : x.IsInHoleOn(context.To));
        return InOrder(context, strings).SelectMany(x => ComponentCells(context, x.String).Select(cells => new ReportRow(
            new object?[]
            {
                Wellbore(x.Well, x.String.WellboreId), Kind(x.String.Kind), context.World.Name(x.String.StringTypeId), x.String.RunDate, x.String.PulledDate
            }.Concat(cells).ToArray(),
            WellId: x.Well.Id, Group: x.Well.Name))).ToList();
    }
}

/// <summary>One string, component by component from the top, with the length run so far and each depth.</summary>
public class StringTallyReport : DownholeReport
{
    public override string Key => "string-tally";
    public override string Title => "String tally";
    public override string Description => "One string, joint by joint, with running depths.";
    public override ReportDates Dates => ReportDates.None;
    public override ReportFilterSet Filters => ReportFilterSet.None;
    public override bool NeedsWell => true;
    public override string NeedsRecord => "string";
    public override string? GroupLabel => null;

    public override IReadOnlyList<ReportColumn> Columns { get; } = new ReportColumn[]
    {
        new("position", "#", ColumnType.Integer), new("quantity", "Qty", ColumnType.Integer), new("component", "Component"),
        new("size", "Size (in)", ColumnType.Number, 3), new("weight", "Weight (lb/ft)", ColumnType.Number, 2), new("grade", "Grade"),
        new("length", "Length (ft)", ColumnType.Number, 2, Total: true), new("running", "Running length (ft)", ColumnType.Number, 2),
        new("top", "Top (ft)", ColumnType.Number, 2), new("bottom", "Bottom (ft)", ColumnType.Number, 2)
    };

    public override async Task<IReadOnlyList<ReportRow>> RunAsync(ReportContext context)
    {
        var wellId = context.WellId!.Value;
        // A string of another well is not this well's string, whoever asks.
        var item = (await StringsAsync(context, new[] { wellId })).FirstOrDefault(x => x.Id == context.RecordId)
                   ?? throw new EntityNotFoundException(typeof(TubularString), context.RecordId);
        context.About = $"{context.World.Name(item.StringTypeId)} run {item.RunDate.ToString("MMM d, yyyy", CultureInfo.InvariantCulture)}";

        var depths = item.ComputeDepths().ToDictionary(x => x.ComponentId);
        var rows = new List<ReportRow>();
        decimal running = 0;
        foreach (var part in item.Components.OrderBy(x => x.Sequence))
        {
            running += part.Length;
            rows.Add(new ReportRow(
                new object?[]
                {
                    rows.Count + 1, part.Quantity, context.World.Name(part.ComponentTypeId), part.OutsideDiameter, part.Weight, part.Grade, part.Length, running,
                    depths[part.Id].Top, depths[part.Id].Bottom
                },
                WellId: wellId));
        }

        return rows;
    }
}

/// <summary>Cement jobs: what was cemented, over what interval, with how much, and how its top was found.</summary>
public class CementReport : DownholeReport
{
    public override string Key => "cement";
    public override string Title => "Cement";
    public override string Description => "Cement jobs per wellbore.";
    public override ReportDates Dates => ReportDates.None;

    public override IReadOnlyList<ReportColumn> Columns { get; } = new ReportColumn[]
    {
        new("wellbore", "Wellbore"), new("string", "String"), new("top", "Top (ft)", ColumnType.Number, 2), new("bottom", "Bottom (ft)", ColumnType.Number, 2),
        new("sacks", "Sacks", ColumnType.Integer), new("stages", "Stages"), new("method", "Top found by"), new("date", "Date", ColumnType.Date),
        new("comments", "Comments")
    };

    public override async Task<IReadOnlyList<ReportRow>> RunAsync(ReportContext context)
    {
        var ids = context.WellIds.ToList();
        var jobs = (await context.World.ListAsync<CementJob>(x => ids.Contains(x.WellId), includeDetails: true)).ToLookup(x => x.WellId);
        var strings = (await StringsAsync(context)).ToDictionary(x => x.Id);

        return context.Wells.SelectMany(well => jobs[well.Id]
            .OrderBy(x => well.Well.GetWellbore(x.WellboreId).Number).ThenBy(x => x.Top).ThenBy(x => x.Bottom)
            .Select(job =>
            {
                var stages = job.Stages.OrderBy(x => x.Sequence).ToList();
                return new ReportRow(
                    new object?[]
                    {
                        Wellbore(well, job.WellboreId), job.StringId != null && strings.TryGetValue(job.StringId.Value, out var on) ? context.World.Name(on.StringTypeId) : null,
                        job.Top, job.Bottom, stages.Any(x => x.Sacks != null) ? stages.Sum(x => x.Sacks ?? 0) : null,
                        stages.Count == 0 ? null : string.Join("; ", stages.Select(x => string.Join(" ", new[] { x.Kind.ToString(), x.Sacks == null ? null : $"{x.Sacks} sx", x.CementClass }.Where(p => !p.IsNullOrWhiteSpace())))),
                        context.World.Name(job.TopMethodId), job.JobDate, job.Comments
                    },
                    WellId: well.Id, Group: well.Name);
            })).ToList();
    }
}
