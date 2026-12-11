using System;
using System.Collections.Generic;
using System.Linq;
using WellheadDynamics.WellStrap.Wells;

namespace WellheadDynamics.WellStrap.Reports;

/// <summary>
/// What a report run is about: the days, the choices made, and the wells and batteries left after the
/// user's access and the filters. A report lists from <see cref="WellIds"/>, <see cref="BatteryIds"/> or
/// <see cref="Includes"/>, and so cannot list what the user may not see.
/// </summary>
public class ReportContext
{
    private readonly RunReportDto _filters;

    public ReportContext(ReportWorld world, RunReportDto filters, DateOnly from, DateOnly to, DateOnly today, string? option)
    {
        World = world;
        _filters = filters;
        From = from;
        To = to;
        Today = today;
        Option = option;

        WellIds = world.Wells.Values.Where(MeetsWellFilters)
            .Where(x => !HasCompletionFilters || world.CompletionsOf(x.Id).Any(c => MeetsCompletionFilters(c.On(to))))
            .Select(x => x.Id).ToHashSet();

        var flowing = world.Completions.Values.Select(x => x.On(to)).Where(x => x?.BatteryId != null).ToLookup(x => x!.BatteryId!.Value);
        BatteryIds = world.Batteries.Values
            .Where(x => filters.OperatorId == null || x.OperatorId == filters.OperatorId)
            .Where(x => filters.BatteryId == null || x.Id == filters.BatteryId)
            .Where(x => filters.RouteId == null || x.RouteId == filters.RouteId)
            // A battery has no foreman of its own: it is a foreman's when a well of theirs flows to it.
            .Where(x => filters.ForemanId == null || flowing[x.Id].Any(a => a!.ForemanId == filters.ForemanId))
            .Where(x => filters.SuperintendentId == null || flowing[x.Id].Any(a => a!.SuperintendentId == filters.SuperintendentId))
            .Select(x => x.Id).ToHashSet();
    }

    public ReportWorld World { get; }

    /// <summary>The first day covered. For a report with one date, the same as <see cref="To"/>.</summary>
    public DateOnly From { get; }

    public DateOnly To { get; }
    public DateOnly Today { get; }

    /// <summary>The report's own choice, already checked to be one it offers.</summary>
    public string? Option { get; }

    /// <summary>The one well the report is about, when it is about one.</summary>
    public Guid? WellId => _filters.WellId;

    public Guid? RecordId => _filters.RecordId;

    /// <summary>The operator asked for, for a report that reads further than the batteries the user can see and holds itself to their wells.</summary>
    public Guid? OperatorId => _filters.OperatorId;

    /// <summary>Set by a report about one record to say which, in words, beside the well's name.</summary>
    public string? About { get; set; }

    /// <summary>Set by a report whose choice decides what its rows are grouped by, to head that column.</summary>
    public string? GroupLabel { get; set; }

    /// <summary>Set by a report that is a sheet about one thing rather than a list.</summary>
    public ReportSheetDto? Sheet { get; set; }

    /// <summary>Sentences shown under the report, printed with it and written into its workbook.</summary>
    public List<string> Notes { get; } = new();

    /// <summary>Wells the user can see that meet the filters as things stood on <see cref="To"/>.</summary>
    public IReadOnlySet<Guid> WellIds { get; }

    /// <summary>Batteries the user can see that meet the filters.</summary>
    public IReadOnlySet<Guid> BatteryIds { get; }

    public IEnumerable<WellInfo> Wells => World.Wells.Values.Where(x => WellIds.Contains(x.Id)).OrderBy(x => x.Lease.Name).ThenBy(x => x.Well.WellNumber, WellNumberOrder.Instance);

    /// <summary>The completions of <see cref="WellIds"/>, in the order wells are listed.</summary>
    public IEnumerable<CompletionInfo> Completions => Wells.SelectMany(x => World.CompletionsOf(x.Id));

    private bool HasCompletionFilters => _filters.BatteryId != null || _filters.RouteId != null || _filters.ForemanId != null || _filters.SuperintendentId != null;

    private bool MeetsWellFilters(WellInfo well) =>
        (_filters.OperatorId == null || well.Lease.OperatorId == _filters.OperatorId) && (_filters.LeaseId == null || well.Lease.Id == _filters.LeaseId);

    private bool MeetsCompletionFilters(CompletionAssignment? assignment) =>
        !HasCompletionFilters ||
        (assignment != null
         && (_filters.BatteryId == null || assignment.BatteryId == _filters.BatteryId)
         && (_filters.RouteId == null || assignment.RouteId == _filters.RouteId)
         && (_filters.ForemanId == null || assignment.ForemanId == _filters.ForemanId)
         && (_filters.SuperintendentId == null || assignment.SuperintendentId == _filters.SuperintendentId));

    /// <summary>
    /// Whether a completion's row for a day belongs in the report: the user can see its well, and on
    /// that day, not today, it was where the filters ask. A well that moved shows under each place for
    /// the days it was there.
    /// </summary>
    public bool Includes(Guid completionId, DateOnly date) =>
        World.Completions.TryGetValue(completionId, out var completion) && MeetsWellFilters(completion.Well) && MeetsCompletionFilters(completion.On(date));
}

/// <summary>Orders well numbers as people read them: 2 before 10, 10 before 10H.</summary>
public class WellNumberOrder : IComparer<string>
{
    public static readonly WellNumberOrder Instance = new();

    public int Compare(string? x, string? y)
    {
        static (long Number, string Tail) Split(string? text)
        {
            text ??= "";
            var digits = new string(text.TakeWhile(char.IsDigit).ToArray());
            return (digits.Length is > 0 and < 18 ? long.Parse(digits) : long.MaxValue, text[digits.Length..]);
        }

        var (a, b) = (Split(x), Split(y));
        var byNumber = a.Number.CompareTo(b.Number);
        return byNumber != 0 ? byNumber : string.Compare(a.Tail, b.Tail, StringComparison.OrdinalIgnoreCase);
    }
}
