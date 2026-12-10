using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using WellheadDynamics.WellStrap.Permissions;
using WellheadDynamics.WellStrap.Wells;

namespace WellheadDynamics.WellStrap.Reports.Wells;

/// <summary>Every well with where it is and what it is, as the well list shows it, lease by lease.</summary>
public class WellListReport : Report
{
    public override string Key => "well-list";
    public override ReportGroup Group => ReportGroup.Wells;
    public override string Title => "Well list";
    public override string Description => "Wells with lease, operator, status, lift and identifiers.";
    public override string DataPermission => WellStrapPermissions.Wells.Default;
    public override ReportDates Dates => ReportDates.None;
    public override string GroupLabel => "Lease";

    public override IReadOnlyList<ReportColumn> Columns { get; } = new ReportColumn[]
    {
        new("well", "Well"), new("operator", "Operator"), new("status", "Status"), new("class", "Class"), new("lift", "Lift type"),
        new("api", "API number"), new("county", "County"), new("state", "State"), new("battery", "Battery"), new("route", "Route"),
        new("foreman", "Foreman"), new("completions", "Completions", ColumnType.Integer)
    };

    public override Task<IReadOnlyList<ReportRow>> RunAsync(ReportContext context)
    {
        var rows = context.Wells.Select(well =>
        {
            // As on the well list: the well's first completion speaks for it.
            var completions = context.World.CompletionsOf(well.Id).ToList();
            var now = completions.FirstOrDefault()?.On(context.Today);
            var name = context.World.Name;
            return new ReportRow(
                new object?[]
                {
                    well.Well.WellNumber, well.OperatorName, name(now?.StatusId), name(now?.ClassId), name(now?.LiftTypeId),
                    ReportText.Api(well.Well.ApiNumber), well.Well.County, well.Well.State, name(now?.BatteryId), name(now?.RouteId),
                    name(now?.ForemanId), completions.Count
                },
                WellId: well.Id,
                Group: well.Lease.Name);
        }).ToList();
        return Task.FromResult<IReadOnlyList<ReportRow>>(rows);
    }
}
