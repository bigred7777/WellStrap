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

    /// <summary>Records a change of assignment from a given date on.</summary>
    protected async Task ChangeOnAsync(Completion completion, DateOnly date, AssignmentValues values)
    {
        await GetRequiredService<CompletionManager>().RecordChangeAsync(completion, date, values);
        await GetRequiredService<Volo.Abp.Domain.Repositories.IRepository<Completion, Guid>>().UpdateAsync(completion, autoSave: true);
    }

    protected static AssignmentValues On(Basics b, Guid status, int place = 1, Guid? lift = null, Guid? superintendent = null, Guid? engineer = null) => new(
        status, b.Oil, lift ?? b.Rod, place == 1 ? b.BatteryId : b.Battery2Id, SuperintendentId: superintendent,
        ForemanId: place == 1 ? b.ForemanId : b.Foreman2Id, EngineerId: engineer, RouteId: place == 1 ? b.RouteId : b.Route2Id);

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
        var (other, _) = await AddWellAsync(b, "1", On(b, b.Active, place: 2), leaseId: b.Lease2Id);

        // A well on each route whose status and foreman change today, the one day sure to be in any report's default dates.
        var (_, changed) = await AddWellAsync(b, "2");
        await ChangeOnAsync(changed, Today, On(b, b.ShutIn) with { ForemanId = b.Foreman2Id });
        var (_, changedElsewhere) = await AddWellAsync(b, "2", On(b, b.Active, place: 2), leaseId: b.Lease2Id);
        await ChangeOnAsync(changedElsewhere, Today, On(b, b.ShutIn, place: 2) with { ForemanId = b.ForemanId });

        return new World(b, well.Id, completion.Id, other.Id);
    }
}
