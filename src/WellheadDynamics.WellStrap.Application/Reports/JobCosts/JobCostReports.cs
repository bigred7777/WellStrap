using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using WellheadDynamics.WellStrap.JobCosts;
using WellheadDynamics.WellStrap.Permissions;
using WellheadDynamics.WellStrap.Wells;

namespace WellheadDynamics.WellStrap.Reports.JobCosts;

/// <summary>
/// Reports on what jobs cost. All of them need the Job costs permission beside Reports, and start from
/// the wells the user may see: a cost on any other well is never read.
/// </summary>
public abstract class JobCostsReport : Report
{
    public override ReportGroup Group => ReportGroup.JobCosts;
    public override string DataPermission => WellStrapPermissions.JobCosts.Default;
    public override ReportDates Dates => ReportDates.Range;
    public override string? GroupLabel => "Lease";

    /// <summary>Whether any completion of the well was, on the day, where the filters ask.</summary>
    protected static bool Includes(ReportContext context, Guid wellId, DateOnly day) =>
        context.World.CompletionsOf(wellId).Any(x => context.Includes(x.Id, day));

    /// <summary>A cost line with the event and the day of its log it was entered against.</summary>
    protected record Line(EventCost Cost, WellEvent Event, DateOnly WorkDate, WellInfo Well);

    /// <summary>Every cost line on the wells the user may see, of events that are still there.</summary>
    protected static async Task<List<Line>> LinesAsync(ReportContext context)
    {
        var ids = context.World.Wells.Keys.ToList();
        var costs = await context.World.ListAsync<EventCost>(x => ids.Contains(x.WellId));
        var eventIds = costs.Select(x => x.WellEventId).Distinct().ToList();
        var events = (await context.World.ListAsync<WellEvent>(x => eventIds.Contains(x.Id), includeDetails: true)).ToDictionary(x => x.Id);
        var lines = new List<Line>();
        foreach (var cost in costs)
        {
            var e = events.GetValueOrDefault(cost.WellEventId);
            var day = e?.Days.FirstOrDefault(x => x.Id == cost.WellEventDayId);
            if (e != null && day != null)
            {
                lines.Add(new Line(cost, e, day.WorkDate, context.World.Wells[cost.WellId]));
            }
        }

        return lines;
    }

    protected static string? Short(ExpenseClass? expenseClass) => expenseClass switch
    {
        ExpenseClass.LeaseOperating => "LOE",
        ExpenseClass.Workover => "Workover",
        ExpenseClass.Capital => "Capital",
        _ => null
    };
}

/// <summary>Each job with costs or an AFE: what was approved, what was spent and what is left.</summary>
public class JobCostSummaryReport : JobCostsReport
{
    public override string Key => "job-cost-summary";
    public override string Title => "Job cost summary";
    public override string Description => "Each job's AFE, what it has cost and what remains.";

    // AFE amounts and what remains are not totalled: one AFE typed on several events is one budget.
    public override IReadOnlyList<ReportColumn> Columns { get; } = new ReportColumn[]
    {
        new("date", "Date", ColumnType.Date), new("well", "Well"), new("summary", "Summary"), new("class", "Class"), new("afe", "AFE"),
        new("afeAmount", "AFE amount", ColumnType.Number, 2), new("spent", "Spent", ColumnType.Number, 2, Total: true),
        new("remaining", "Remaining", ColumnType.Number, 2), new("daysWorked", "Days worked", ColumnType.Integer)
    };

    public override async Task<IReadOnlyList<ReportRow>> RunAsync(ReportContext context)
    {
        var ids = context.World.Wells.Keys.ToList();
        var (from, to) = (context.From, context.To);
        var events = (await context.World.ListAsync<WellEvent>(x => ids.Contains(x.WellId) && x.Date >= from && x.Date <= to, includeDetails: true))
            .Where(x => Includes(context, x.WellId, x.Date)).ToList();
        var eventIds = events.Select(x => x.Id).ToList();
        var spent = (await context.World.ListAsync<EventCost>(x => eventIds.Contains(x.WellEventId)))
            .GroupBy(x => x.WellEventId).ToDictionary(x => x.Key, x => JobCostTotals.Sum(x.Select(c => c.Amount)));

        return events
            .Where(x => spent.ContainsKey(x.Id) || x.AfeNumber != null)
            .Select(x => (Event: x, Well: context.World.Wells[x.WellId], Spent: spent.GetValueOrDefault(x.Id)))
            .OrderBy(x => x.Well.Lease.Name, StringComparer.OrdinalIgnoreCase).ThenBy(x => x.Event.Date).ThenBy(x => x.Well.Well.WellNumber, WellNumberOrder.Instance)
            .ThenBy(x => x.Event.Summary).ThenBy(x => x.Event.Id)
            .Select(x => new ReportRow(
                new object?[]
                {
                    x.Event.Date, x.Well.Well.WellNumber, x.Event.Summary, Short(x.Event.ExpenseClass), x.Event.AfeNumber, x.Event.AfeAmount, x.Spent,
                    JobCostTotals.Against(x.Spent, x.Event.AfeAmount).Remaining, x.Event.Days.Count
                },
                WellId: x.Well.Id, Group: x.Well.Lease.Name))
            .ToList();
    }
}

/// <summary>
/// What was spent on each expense item, by the date of the work. Its rows add up several wells and so
/// name none; they are sums over the wells the user may see and nothing else.
/// </summary>
public class CostsByExpenseItemReport : JobCostsReport
{
    public const string Plain = "none";
    public const string ByLease = "lease";
    public const string ByClass = "class";

    public override string Key => "costs-by-expense-item";
    public override string Title => "Costs by expense item";
    public override string Description => "What was spent on each expense item, with a choice of subtotals.";
    public override string? GroupLabel => null;
    public override bool IsAggregate => true;
    public override string OptionLabel => "Subtotals";

    public override IReadOnlyList<(string Value, string Label)> Options { get; } =
        new[] { (Plain, "No subtotals"), (ByLease, "By lease"), (ByClass, "By expense class") };

    public override IReadOnlyList<ReportColumn> Columns { get; } = new ReportColumn[]
    {
        new("item", "Expense item"), new("code", "Code"), new("lines", "Lines", ColumnType.Integer, Total: true),
        new("amount", "Amount", ColumnType.Number, 2, Total: true)
    };

    private static readonly (ExpenseClass? Class, string Label)[] Classes =
    {
        (ExpenseClass.LeaseOperating, "Lease operating expense"), (ExpenseClass.Workover, "Workover"), (ExpenseClass.Capital, "Capital"), (null, "No class")
    };

    public override async Task<IReadOnlyList<ReportRow>> RunAsync(ReportContext context)
    {
        context.GroupLabel = context.Option switch { ByLease => "Lease", ByClass => "Expense class", _ => null };
        var lines = (await LinesAsync(context))
            .Where(x => x.WorkDate >= context.From && x.WorkDate <= context.To && Includes(context, x.Cost.WellId, x.WorkDate)).ToList();
        var items = (await context.World.AllAsync<ExpenseItem>()).ToDictionary(x => x.Id);

        // The groups in the order they are read: leases by name, classes as the event's dialog lists them.
        string? GroupOf(Line x) => context.Option switch
        {
            ByLease => x.Well.Lease.Name,
            ByClass => Classes.First(c => c.Class == x.Event.ExpenseClass).Label,
            _ => null
        };
        int OrderOf(string? group) => context.Option == ByClass ? Array.FindIndex(Classes, c => c.Label == group) : 0;

        return lines.GroupBy(x => (Group: GroupOf(x), x.Cost.ExpenseItemId))
            .Select(x => (x.Key.Group, Item: items.GetValueOrDefault(x.Key.ExpenseItemId), Lines: x.Count(), Amount: JobCostTotals.Sum(x.Select(l => l.Cost.Amount))))
            .OrderBy(x => OrderOf(x.Group)).ThenBy(x => x.Group, StringComparer.OrdinalIgnoreCase).ThenByDescending(x => x.Amount).ThenBy(x => x.Item?.Name)
            .Select(x => new ReportRow(new object?[] { x.Item?.Name, x.Item?.Code, x.Lines, x.Amount }, Group: x.Group))
            .ToList();
    }
}

/// <summary>Each job's cost on each day worked in the range, with the job's total so far.</summary>
public class DailyJobCostsReport : JobCostsReport
{
    public override string Key => "daily-job-costs";
    public override string Title => "Daily job costs";
    public override string Description => "Each job's cost by work date, with its running total.";

    public override IReadOnlyList<ReportColumn> Columns { get; } = new ReportColumn[]
    {
        new("date", "Date", ColumnType.Date), new("well", "Well"), new("event", "Event"), new("cost", "Day's cost", ColumnType.Number, 2, Total: true),
        new("running", "Running total", ColumnType.Number, 2)
    };

    public override async Task<IReadOnlyList<ReportRow>> RunAsync(ReportContext context)
    {
        var rows = new List<(Line First, decimal Cost, decimal Running)>();
        foreach (var job in (await LinesAsync(context)).GroupBy(x => x.Event.Id))
        {
            // The running total is the job's own, so it counts days before the range that are not listed.
            decimal running = 0;
            foreach (var day in job.GroupBy(x => x.WorkDate).OrderBy(x => x.Key))
            {
                var cost = JobCostTotals.Sum(day.Select(x => x.Cost.Amount));
                running += cost;
                if (day.Key >= context.From && day.Key <= context.To && Includes(context, day.First().Cost.WellId, day.Key))
                {
                    rows.Add((day.First(), cost, running));
                }
            }
        }

        return rows
            .OrderBy(x => x.First.Well.Lease.Name, StringComparer.OrdinalIgnoreCase).ThenBy(x => x.First.Well.Well.WellNumber, WellNumberOrder.Instance)
            .ThenBy(x => x.First.Event.Date).ThenBy(x => x.First.Event.Summary).ThenBy(x => x.First.Event.Id).ThenBy(x => x.First.WorkDate)
            .Select(x => new ReportRow(
                new object?[] { x.First.WorkDate, x.First.Well.Well.WellNumber, x.First.Event.Summary, x.Cost, x.Running },
                WellId: x.First.Well.Id, Group: x.First.Well.Lease.Name))
            .ToList();
    }
}
