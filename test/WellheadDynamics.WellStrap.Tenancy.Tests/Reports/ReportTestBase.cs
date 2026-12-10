using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Shouldly;
using WellheadDynamics.WellStrap.Reports;
using WellheadDynamics.WellStrap.Tenancy.Access;
using WellheadDynamics.WellStrap.Wells;

namespace WellheadDynamics.WellStrap.Tenancy.Reports;

public abstract class ReportTestBase : AccessTestBase
{
    protected IReportsAppService Reports => GetRequiredService<IReportsAppService>();

    protected Task<ReportResultDto> RunAsync(string key, Action<RunReportDto>? set = null)
    {
        var input = new RunReportDto { Key = key };
        set?.Invoke(input);
        return Reports.RunAsync(input);
    }

    /// <summary>Every row shown, with its group's heading in front, each cell as text.</summary>
    protected static List<string> Lines(ReportResultDto result) =>
        result.Groups.SelectMany(g => g.Rows.Select(r => string.Join(" | ", new[] { g.Heading }.Where(x => x != null).Concat(r.Cells.Select(Text))))).ToList();

    protected static string Text(object? cell) => cell switch
    {
        null => "",
        DateOnly date => date.ToString("yyyy-MM-dd"),
        decimal number => number.ToString(System.Globalization.CultureInfo.InvariantCulture),
        _ => cell.ToString() ?? ""
    };

    /// <summary>The cells of one column, by its key, over every row shown.</summary>
    protected static List<object?> Column(ReportResultDto result, string key)
    {
        var index = result.Info.Columns.FindIndex(x => x.Key == key);
        index.ShouldBeGreaterThanOrEqualTo(0, $"no column '{key}'");
        return result.Groups.SelectMany(g => g.Rows.Select(r => r.Cells[index])).ToList();
    }

    /// <summary>
    /// A tenant with something for every report: wells on two routes flowing to two batteries, one of
    /// each a user limited to the first route can see and one they cannot.
    /// </summary>
    protected record World(Basics Basics, Guid WellId, Guid CompletionId, Guid OtherWellId)
    {
        /// <summary>What a report is asked for here: its default dates, and the first route's well when it is about one.</summary>
        public RunReportDto InputFor(Report report) => new()
        {
            Key = report.Key,
            WellId = report.NeedsWell ? WellId : null,
            RecordId = report.NeedsRecord == null ? null : Records.GetValueOrDefault(report.NeedsRecord)
        };

        /// <summary>A record of the first route's well for each kind a report may be about.</summary>
        public Dictionary<string, Guid> Records { get; } = new();
    }

    protected async Task<World> SeedEverythingAsync()
    {
        var b = await SeedBasicsAsync();
        var (well, completion) = await AddWellAsync(b, "1");
        await AddWellAsync(b, "2");
        var (other, _) = await AddWellAsync(b, "1", new AssignmentValues(b.Active, b.Oil, b.Rod, b.Battery2Id, ForemanId: b.Foreman2Id, RouteId: b.Route2Id), leaseId: b.Lease2Id);
        return new World(b, well.Id, completion.Id, other.Id);
    }
}
