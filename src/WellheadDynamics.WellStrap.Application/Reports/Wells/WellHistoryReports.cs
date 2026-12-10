using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using WellheadDynamics.WellStrap.Permissions;
using WellheadDynamics.WellStrap.Wells;

namespace WellheadDynamics.WellStrap.Reports.Wells;

/// <summary>Reports on wells themselves: what they are, how they stand and how that has changed.</summary>
public abstract class WellsReport : Report
{
    public override ReportGroup Group => ReportGroup.Wells;
    public override string DataPermission => WellStrapPermissions.Wells.Default;

    protected static IReadOnlyList<ReportRow> Done(IEnumerable<ReportRow> rows) => rows.ToList();

    /// <summary>A completion's history rows, oldest first.</summary>
    protected static List<CompletionAssignment> History(CompletionInfo completion) =>
        completion.Completion.Assignments.OrderBy(x => x.EffectiveDate).ThenBy(x => x.CreationTime).ToList();
}

/// <summary>Every history row of every completion, newest first within the well.</summary>
public class WellStatusHistoryReport : WellsReport
{
    public override string Key => "well-status-history";
    public override string Title => "Well status history";
    public override string Description => "Every status and assignment row of each well.";
    public override ReportDates Dates => ReportDates.None;
    public override string GroupLabel => "Well";

    public override IReadOnlyList<ReportColumn> Columns { get; } = new ReportColumn[]
    {
        new("date", "Effective", ColumnType.Date), new("completion", "Completion"), new("status", "Status"), new("class", "Class"),
        new("lift", "Lift type"), new("battery", "Battery"), new("route", "Route"), new("foreman", "Foreman"),
        new("superintendent", "Superintendent"), new("engineer", "Engineer"), new("comments", "Comments")
    };

    public override Task<IReadOnlyList<ReportRow>> RunAsync(ReportContext context)
    {
        var name = context.World.Name;
        return Task.FromResult(Done(context.Wells.SelectMany(well =>
            context.World.CompletionsOf(well.Id)
                .SelectMany(c => c.Completion.Assignments.Select(a => (Completion: c, Row: a)))
                .OrderByDescending(x => x.Row.EffectiveDate).ThenBy(x => x.Completion.Completion.Number)
                .Select(x => new ReportRow(
                    new object?[]
                    {
                        x.Row.EffectiveDate, x.Completion.Label, name(x.Row.StatusId), name(x.Row.ClassId), name(x.Row.LiftTypeId), name(x.Row.BatteryId),
                        name(x.Row.RouteId), name(x.Row.ForemanId), name(x.Row.SuperintendentId), name(x.Row.EngineerId), x.Row.Comments
                    },
                    WellId: well.Id, Group: well.Name)))));
    }
}

/// <summary>Where a completion's status differs from the row before it, inside the range.</summary>
public class WellStatusChangesReport : WellsReport
{
    public override string Key => "well-status-changes";
    public override string Title => "Well status changes";
    public override string Description => "Status changes in a range, old beside new.";
    public override ReportDates Dates => ReportDates.Range;

    public override IReadOnlyList<ReportColumn> Columns { get; } = new ReportColumn[]
    {
        new("date", "Date", ColumnType.Date), new("lease", "Lease"), new("well", "Well"), new("completion", "Completion"),
        new("oldStatus", "Old status"), new("newStatus", "New status"), new("oldLift", "Old lift type"), new("newLift", "New lift type"),
        new("comments", "Comments")
    };

    public override Task<IReadOnlyList<ReportRow>> RunAsync(ReportContext context)
    {
        var name = context.World.Name;
        var rows = new List<(DateOnly Date, WellInfo Well, ReportRow Row)>();
        foreach (var completion in context.World.Completions.Values)
        {
            CompletionAssignment? before = null;
            foreach (var row in History(completion))
            {
                // A completion's first row is a change from nothing. The well is listed where it was on the day.
                if (row.StatusId != before?.StatusId && row.EffectiveDate >= context.From && row.EffectiveDate <= context.To
                    && context.Includes(completion.Id, row.EffectiveDate))
                {
                    rows.Add((row.EffectiveDate, completion.Well, new ReportRow(
                        new object?[]
                        {
                            row.EffectiveDate, completion.Well.Lease.Name, completion.Well.Well.WellNumber, completion.Label, name(before?.StatusId),
                            name(row.StatusId), name(before?.LiftTypeId), name(row.LiftTypeId), row.Comments
                        },
                        WellId: completion.Well.Id)));
                }

                before = row;
            }
        }

        return Task.FromResult(Done(rows.OrderBy(x => x.Date).ThenBy(x => x.Well.Lease.Name).ThenBy(x => x.Well.Well.WellNumber, WellNumberOrder.Instance).Select(x => x.Row)));
    }
}

/// <summary>Where a completion's battery, route or people differ from the row before it, inside the range.</summary>
public class AssignmentChangesReport : WellsReport
{
    public override string Key => "assignment-changes";
    public override string Title => "Assignment changes";
    public override string Description => "Wells that changed battery, route, foreman, superintendent or engineer.";
    public override ReportDates Dates => ReportDates.Range;

    public override IReadOnlyList<ReportColumn> Columns { get; } = new ReportColumn[]
    {
        new("date", "Date", ColumnType.Date), new("lease", "Lease"), new("well", "Well"), new("completion", "Completion"),
        new("what", "What changed"), new("from", "From"), new("to", "To")
    };

    public override Task<IReadOnlyList<ReportRow>> RunAsync(ReportContext context)
    {
        var name = context.World.Name;
        var things = new (string Label, Func<CompletionAssignment, Guid?> Of)[]
        {
            ("Battery", x => x.BatteryId), ("Route", x => x.RouteId), ("Foreman", x => x.ForemanId),
            ("Superintendent", x => x.SuperintendentId), ("Engineer", x => x.EngineerId)
        };

        var rows = new List<(DateOnly Date, WellInfo Well, int Order, ReportRow Row)>();
        foreach (var completion in context.World.Completions.Values)
        {
            var history = History(completion);
            for (var i = 1; i < history.Count; i++)
            {
                var (before, row) = (history[i - 1], history[i]);
                // Someone watching a route sees a well arrive on it and sees one leave it.
                if (row.EffectiveDate < context.From || row.EffectiveDate > context.To
                    || !(context.Includes(completion.Id, row.EffectiveDate) || context.Includes(completion.Id, before.EffectiveDate)))
                {
                    continue;
                }

                for (var t = 0; t < things.Length; t++)
                {
                    if (things[t].Of(before) != things[t].Of(row))
                    {
                        rows.Add((row.EffectiveDate, completion.Well, t, new ReportRow(
                            new object?[]
                            {
                                row.EffectiveDate, completion.Well.Lease.Name, completion.Well.Well.WellNumber, completion.Label, things[t].Label,
                                name(things[t].Of(before)), name(things[t].Of(row))
                            },
                            WellId: completion.Well.Id)));
                    }
                }
            }
        }

        return Task.FromResult(Done(rows.OrderBy(x => x.Date).ThenBy(x => x.Well.Lease.Name).ThenBy(x => x.Well.Well.WellNumber, WellNumberOrder.Instance)
            .ThenBy(x => x.Order).Select(x => x.Row)));
    }
}

/// <summary>
/// How many wells were in a producing status at the end of each month, and how many came on or went
/// off during it. The counts are of the wells the user can see and the filters leave, as each well
/// stood at that month's end.
/// </summary>
public class ActiveWellsByMonthReport : WellsReport
{
    public override string Key => "active-wells-by-month";
    public override string Title => "Active wells by month";
    public override string Description => "Count of wells in a producing status at each month end.";
    public override ReportDates Dates => ReportDates.MonthRange;
    public override bool IsAggregate => true;

    public override IReadOnlyList<ReportColumn> Columns { get; } = new ReportColumn[]
    {
        new("month", "Month", ColumnType.Month), new("active", "Active at month end", ColumnType.Integer),
        new("on", "Became active", ColumnType.Integer), new("off", "Became inactive", ColumnType.Integer)
    };

    public override Task<IReadOnlyList<ReportRow>> RunAsync(ReportContext context)
    {
        var producing = context.World.Statuses.Values.Where(x => x.IsProducing).Select(x => x.Id).ToHashSet();
        var byWell = context.World.Completions.Values.ToLookup(x => x.Well.Id);

        // A well is active when any of its completions is, where the filters ask, on that day.
        HashSet<Guid> ActiveOn(DateOnly day) => byWell
            .Where(well => well.Any(c => context.Includes(c.Id, day) && c.On(day) is { } row && producing.Contains(row.StatusId)))
            .Select(x => x.Key).ToHashSet();

        var rows = new List<ReportRow>();
        var before = ActiveOn(context.From.AddDays(-1));
        for (var month = context.From; month <= context.To; month = month.AddMonths(1))
        {
            // A month still running is counted as it stands today.
            var end = ReportDatesRule.MonthEnd(month);
            var active = ActiveOn(end > context.Today ? context.Today : end);
            rows.Add(new ReportRow(new object?[] { month, active.Count, active.Count(x => !before.Contains(x)), before.Count(x => !active.Contains(x)) }));
            before = active;
        }

        return Task.FromResult<IReadOnlyList<ReportRow>>(rows);
    }
}

/// <summary>How to find each wellbore.</summary>
public class DrivingDirectionsReport : WellsReport
{
    public override string Key => "driving-directions";
    public override string Title => "Driving directions";
    public override string Description => "Location and directions for each wellbore.";
    public override ReportDates Dates => ReportDates.None;
    public override string GroupLabel => "Lease";

    public override IReadOnlyList<ReportColumn> Columns { get; } = new ReportColumn[]
    {
        new("well", "Well"), new("wellbore", "Wellbore"), new("county", "County"), new("state", "State"),
        new("latitude", "Latitude", ColumnType.Number, 5), new("longitude", "Longitude", ColumnType.Number, 5),
        new("location", "General location"), new("directions", "Driving directions")
    };

    public override Task<IReadOnlyList<ReportRow>> RunAsync(ReportContext context) =>
        Task.FromResult(Done(context.Wells.SelectMany(well => well.Well.Wellbores.OrderBy(x => x.Number).Select(bore => new ReportRow(
            new object?[]
            {
                well.Well.WellNumber, ReportText.Wellbore(bore), well.Well.County, well.Well.State, bore.Latitude, bore.Longitude, bore.GeneralLocation,
                bore.DrivingDirections
            },
            WellId: well.Id, Group: well.Lease.Name)))));
}
