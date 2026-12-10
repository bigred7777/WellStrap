using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using WellheadDynamics.WellStrap.Wells;

namespace WellheadDynamics.WellStrap.Reports.Downhole;

/// <summary>
/// What is in one well on a date, on one sheet, for the crew about to work on it: depths, every string
/// in the hole from the outside in, the open perforations, plugs and junk, and the last fluid level.
/// It is a sheet rather than a list; its sections are also its groups, so the workbook has the same.
/// </summary>
public class PrePullReport : DownholeReport
{
    private static readonly CultureInfo Plain = CultureInfo.InvariantCulture;

    public override string Key => "pre-pull";
    public override string Title => "Pre-pull";
    public override string Description => "One page on what is in a well, for the rig crew.";
    public override ReportDates Dates => ReportDates.AsOf;
    public override ReportFilterSet Filters => ReportFilterSet.None;
    public override bool NeedsWell => true;
    public override string? GroupLabel => "Section";

    public override IReadOnlyList<ReportColumn> Columns { get; } = new ReportColumn[]
    {
        new("item", "Item"), new("quantity", "Qty", ColumnType.Integer), new("size", "Size (in)", ColumnType.Number, 3),
        new("weight", "Weight (lb/ft)", ColumnType.Number, 2), new("grade", "Grade"), new("length", "Length (ft)", ColumnType.Number, 2),
        new("top", "Top (ft)", ColumnType.Number, 2), new("bottom", "Bottom (ft)", ColumnType.Number, 2), new("date", "Date", ColumnType.Date),
        new("notes", "Notes")
    };

    private static string Feet(decimal value) => $"{value.ToString("#,##0.##", Plain)} ft";

    private static string Day(DateOnly date) => date.ToString("MMM d, yyyy", Plain);

    public override async Task<IReadOnlyList<ReportRow>> RunAsync(ReportContext context)
    {
        var well = context.World.Wells[context.WellId!.Value];
        var day = context.To;
        var only = new[] { well.Id };
        var strings = (await StringsAsync(context, only)).Where(x => x.IsInHoleOn(day)).ToList();
        var perforations = (await context.World.ListAsync<Perforation>(x => x.WellId == well.Id)).Where(x => x.IsOpenOn(day)).ToList();
        var plugs = (await context.World.ListAsync<Plug>(x => x.WellId == well.Id)).Where(x => x.IsInHoleOn(day)).ToList();
        var levels = (await context.World.ListAsync<FluidLevel>(x => x.WellId == well.Id)).Where(x => x.Date <= day).ToList();

        var bores = well.Well.Wellbores.OrderBy(x => x.Number).ToList();
        var several = bores.Count > 1;
        var sheet = new ReportSheetDto { Heading = well.Name, Subheading = $"As of {Day(day)}" };
        var rows = new List<ReportRow>();

        void Fact(string label, string? value)
        {
            if (!value.IsNullOrWhiteSpace())
            {
                sheet.Facts.Add(new ReportFactDto { Label = label, Value = value });
            }
        }

        void Row(string section, params object?[] cells) => rows.Add(new ReportRow(cells, WellId: well.Id, Group: section));

        foreach (var bore in bores)
        {
            var of = several ? $" (wellbore {bore.Number})" : "";
            Fact($"Total depth{of}", bore.TotalDepth == null ? null : Feet(bore.TotalDepth.Value));
            Fact($"Plug-back depth{of}", bore.PlugBackDepth == null ? null : Feet(bore.PlugBackDepth.Value));
            Fact($"Kelly bushing above ground{of}", bore.KellyBushingHeight == null ? null : Feet(bore.KellyBushingHeight.Value));
            Fact($"Depths measured from{of}", bore.DepthReference switch
            {
                DepthReference.KellyBushing => "Kelly bushing", DepthReference.GroundLevel => "Ground level", DepthReference.DerrickFloor => "Derrick floor", _ => null
            });
        }

        var now = context.World.CompletionsOf(well.Id).FirstOrDefault()?.On(day);
        Fact("Status", context.World.Name(now?.StatusId));
        Fact("Lift type", context.World.Name(now?.LiftTypeId));
        Fact("Battery", context.World.Name(now?.BatteryId));
        Fact("Route", context.World.Name(now?.RouteId));
        Fact("Foreman", context.World.Name(now?.ForemanId));

        foreach (var bore in bores)
        {
            var prefix = several ? $"{ReportText.Wellbore(bore)} · " : "";
            void Section(string title, string? empty) => sheet.Sections.Add(new ReportSectionDto { Title = title, EmptyText = empty });

            // From the outside in: casing and liners, then tubing, then rods.
            foreach (var (name, kinds) in new[]
                     {
                         ("Casing", new[] { StringKind.Casing, StringKind.Liner }), ("Tubing", new[] { StringKind.Tubing }), ("Rods", new[] { StringKind.Rods })
                     })
            {
                var here = strings.Where(x => x.WellboreId == bore.Id && kinds.Contains(x.Kind)).OrderBy(x => x.Kind).ThenBy(x => x.RunDate).ThenBy(x => x.TopDepth).ToList();
                if (here.Count == 0)
                {
                    Section($"{prefix}{name}", "None in the hole.");
                }

                foreach (var item in here)
                {
                    var title = $"{prefix}{context.World.Name(item.StringTypeId)} · run {Day(item.RunDate)}";
                    Section(title, item.Components.Count == 0 ? $"Nothing entered for this string yet. It starts at {Feet(item.TopDepth)}." : null);
                    var depths = item.ComputeDepths().ToDictionary(x => x.ComponentId);
                    foreach (var part in item.Components.OrderBy(x => x.Sequence))
                    {
                        Row(title, context.World.Name(part.ComponentTypeId), part.Quantity, part.OutsideDiameter, part.Weight, part.Grade, part.Length, depths[part.Id].Top,
                            depths[part.Id].Bottom, null, part.Comments);
                    }
                }
            }

            var open = perforations.Where(x => x.WellboreId == bore.Id).OrderBy(x => x.Top).ToList();
            Section($"{prefix}Open perforations", open.Count == 0 ? "None." : null);
            foreach (var perforation in open)
            {
                var notes = new[] { perforation.IsOpenHole ? "Open hole" : null, perforation.ShotsPerFoot == null ? null : $"{perforation.ShotsPerFoot} shots per foot", perforation.Comments };
                Row($"{prefix}Open perforations", context.World.Completions.GetValueOrDefault(perforation.CompletionId)?.Label, null, null, null, null, null, perforation.Top,
                    perforation.Bottom, perforation.OpenedDate, string.Join("; ", notes.Where(x => !x.IsNullOrWhiteSpace())).NullIfEmpty());
            }

            var inHole = plugs.Where(x => x.WellboreId == bore.Id).OrderBy(x => x.Top).ToList();
            Section($"{prefix}Plugs and junk", inHole.Count == 0 ? "None in the hole." : null);
            foreach (var plug in inHole)
            {
                Row($"{prefix}Plugs and junk", context.World.Name(plug.PlugTypeId), null, plug.Diameter, null, null, null, plug.Top, plug.Bottom, plug.SetDate, plug.Comments);
            }
        }

        // The latest shot of each completion, deepest knowledge the crew has of where the fluid stands.
        var last = levels.GroupBy(x => x.CompletionId).Select(x => x.OrderByDescending(l => l.Date).First()).OrderByDescending(x => x.Date).ToList();
        sheet.Sections.Add(new ReportSectionDto { Title = "Last fluid level", EmptyText = last.Count == 0 ? "None recorded." : null });
        var manyCompletions = context.World.CompletionsOf(well.Id).Count() > 1;
        foreach (var level in last)
        {
            var kind = level.Kind == FluidLevelKind.Static ? "Static" : "Producing";
            var whose = manyCompletions ? $"{context.World.Completions.GetValueOrDefault(level.CompletionId)?.Label}: " : "";
            Row("Last fluid level", $"{whose}{kind}", null, null, null, null, null, level.Depth, null, level.Date,
                string.Join("; ", new[] { level.IsStable ? null : "Not stable", level.Comments }.Where(x => !x.IsNullOrWhiteSpace())).NullIfEmpty());
        }

        context.Sheet = sheet;
        return rows;
    }
}

internal static class PrePullText
{
    public static string? NullIfEmpty(this string text) => text.Length == 0 ? null : text;
}
