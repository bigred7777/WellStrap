using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using WellheadDynamics.WellStrap.Drilling;
using WellheadDynamics.WellStrap.Permissions;

namespace WellheadDynamics.WellStrap.Reports.Drilling;

/// <summary>
/// What the drilling reports share: the drilling jobs of the wells the run is about that have a day in
/// its range, read whole so that a day's number and what it made count the days outside the range too.
/// None of them carries an amount; the job cost reports do that for those who may see amounts.
/// </summary>
public abstract class DrillingReport : Report
{
    private readonly DrillingReader _reader;

    protected DrillingReport(DrillingReader reader)
    {
        _reader = reader;
    }

    public override ReportGroup Group => ReportGroup.Drilling;
    public override string DataPermission => WellStrapPermissions.Wells.Default;
    public override ReportDates Dates => ReportDates.Range;

    protected record Job(DrillingJobData Data, WellInfo Well)
    {
        public string Name => $"{Well.Name} · {Data.Event.Summary}";
    }

    /// <summary>The jobs in the order the wells are listed, a well's jobs oldest first.</summary>
    protected async Task<List<Job>> JobsAsync(ReportContext context)
    {
        var jobs = (await _reader.OfWellsAsync(context.WellIds.ToList(), context.From, context.To)).ToLookup(x => x.Event.WellId);
        return context.Wells.SelectMany(well => jobs[well.Id].Select(x => new Job(x, well))).ToList();
    }

    protected static bool InRange(ReportContext context, DrillingDayData day) => day.Day.WorkDate >= context.From && day.Day.WorkDate <= context.To;
}

/// <summary>A line for each day of each drilling job: how deep, how far that day, and the mud.</summary>
public class DrillingDaysReport : DrillingReport
{
    public DrillingDaysReport(DrillingReader reader)
        : base(reader)
    {
    }

    public override string Key => "drilling-days";
    public override string Title => "Drilling days";
    public override string Description => "Each day of each drilling job: depth, what the day made, hours and mud. The figures behind a job's depth against days chart.";
    public override string GroupLabel => "Lease";

    public override IReadOnlyList<ReportColumn> Columns { get; } = new ReportColumn[]
    {
        new("well", "Well"), new("job", "Job"), new("day", "Day", ColumnType.Integer), new("date", "Date", ColumnType.Date),
        new("fromSpud", "From spud", ColumnType.Integer), new("depth", "Depth", ColumnType.Number, 1), new("tvd", "TVD", ColumnType.Number, 1),
        new("made", "Made", ColumnType.Number, 1), new("hours", "Hours", ColumnType.Number, 2), new("mudWeight", "Mud wt", ColumnType.Number, 2),
        new("viscosity", "Viscosity", ColumnType.Number), new("present", "Present operations")
    };

    public override async Task<IReadOnlyList<ReportRow>> RunAsync(ReportContext context) =>
        (await JobsAsync(context)).SelectMany(job => job.Data.Days.Where(x => InRange(context, x)).Select(x => new ReportRow(
            new object?[]
            {
                job.Well.Well.WellNumber, job.Data.Event.Summary, x.Number, x.Day.WorkDate, x.DaysFromSpud, x.Figures?.Depth, x.Figures?.TrueVerticalDepth, x.Made,
                x.Day.Hours, x.Figures?.MudWeight, x.Figures?.Viscosity, x.Figures?.PresentOperations
            },
            WellId: job.Well.Id, Group: job.Well.Lease.Name))).ToList();
}

/// <summary>Where a job's hours went: each operation's hours and its share of what was logged.</summary>
public class DrillingTimeByOperationReport : DrillingReport
{
    public const string ByJob = "job";
    public const string AllJobs = "all";

    public DrillingTimeByOperationReport(DrillingReader reader)
        : base(reader)
    {
    }

    public override string Key => "drilling-time-by-operation";
    public override string Title => "Drilling time by operation";
    public override string Description => "The hours each operation took and its share of the hours logged, for each drilling job or across them all.";
    public override string? GroupLabel => null;
    public override string OptionLabel => "Show";

    // Across jobs a line is a sum over wells, so the report answers for its own figures: only the user's wells are in them.
    public override bool IsAggregate => true;

    public override IReadOnlyList<(string Value, string Label)> Options { get; } = new[] { (ByJob, "Each job"), (AllJobs, "All jobs together") };

    public override IReadOnlyList<ReportColumn> Columns { get; } = new ReportColumn[]
    {
        new("operation", "Operation"), new("hours", "Hours", ColumnType.Number, 2, Total: true), new("share", "% of logged hours", ColumnType.Number, 1)
    };

    private record Line(Job Job, string Operation, decimal Hours);

    public override async Task<IReadOnlyList<ReportRow>> RunAsync(ReportContext context)
    {
        var together = context.Option == AllJobs;
        context.GroupLabel = together ? null : "Job";
        var lines = (await JobsAsync(context)).SelectMany(job => job.Data.Days.Where(x => InRange(context, x))
            .SelectMany(day => day.Lines.Select((line, i) => new Line(job, job.Data.OperationName(line.DrillingOperationId), day.LineHours[i])))).ToList();

        // Largest first, so the first line of a job says what most of its time went on.
        static IEnumerable<(string Operation, decimal Hours, decimal? Share)> Shares(IEnumerable<Line> of)
        {
            var list = of.ToList();
            var all = list.Sum(x => x.Hours);
            return list.GroupBy(x => x.Operation).Select(x => (Operation: x.Key, Hours: x.Sum(l => l.Hours)))
                .OrderByDescending(x => x.Hours).ThenBy(x => x.Operation, StringComparer.OrdinalIgnoreCase)
                .Select(x => (x.Operation, x.Hours, all == 0 ? (decimal?)null : Math.Round(x.Hours / all * 100, 1, MidpointRounding.AwayFromZero)));
        }

        if (together)
        {
            return Shares(lines).Select(x => new ReportRow(new object?[] { x.Operation, x.Hours, x.Share })).ToList();
        }

        return lines.GroupBy(x => x.Job).SelectMany(job => Shares(job).Select(x => new ReportRow(
            new object?[] { x.Operation, x.Hours, x.Share }, WellId: job.Key.Well.Id, Group: job.Key.Name))).ToList();
    }
}

/// <summary>Every bit of every drilling job with what it did, summed from its daily runs.</summary>
public class BitRecordReport : DrillingReport
{
    public BitRecordReport(DrillingReader reader)
        : base(reader)
    {
    }

    public override string Key => "bit-record";
    public override string Title => "Bit record";
    public override string Description => "Each bit of each drilling job: where it went in and came out, its feet, hours and feet per hour, and the weight and speed it ran at.";
    public override string GroupLabel => "Lease";

    public override IReadOnlyList<ReportColumn> Columns { get; } = new ReportColumn[]
    {
        new("well", "Well"), new("job", "Job"), new("number", "No.", ColumnType.Integer), new("size", "Size, in", ColumnType.Number, 3), new("make", "Make"),
        new("type", "Type"), new("serial", "Serial number"), new("in", "In", ColumnType.Number, 1), new("out", "Out", ColumnType.Number, 1),
        new("feet", "Feet", ColumnType.Number, 1, Total: true), new("hours", "Hours", ColumnType.Number, 1, Total: true),
        new("rate", "ft/h", ColumnType.Number, 1), new("wob", "WOB, klb", ColumnType.Number, 1), new("rpm", "Rotary RPM", ColumnType.Number)
    };

    public override async Task<IReadOnlyList<ReportRow>> RunAsync(ReportContext context) =>
        (await JobsAsync(context)).SelectMany(job => job.Data.Bits.Select(bit =>
        {
            var runs = job.Data.RunsOf(bit.Id).ToList();
            var totals = job.Data.TotalsOf(bit);
            return new ReportRow(
                new object?[]
                {
                    job.Well.Well.WellNumber, job.Data.Event.Summary, bit.Number, bit.Size, bit.Make, bit.Type, bit.SerialNumber, bit.DepthIn, bit.DepthOut,
                    totals.Feet, totals.Hours, totals.FeetPerHour, Average(runs.Select(x => x.WeightOnBit), 1), Average(runs.Select(x => (decimal?)x.RotaryRpm), 0)
                },
                WellId: job.Well.Id, Group: job.Well.Lease.Name);
        })).ToList();

    /// <summary>The average of the runs that have the figure; nothing when none has.</summary>
    private static decimal? Average(IEnumerable<decimal?> values, int decimals)
    {
        var known = values.Where(x => x != null).Select(x => x!.Value).ToList();
        return known.Count == 0 ? null : Math.Round(known.Average(), decimals, MidpointRounding.AwayFromZero);
    }
}
