using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Volo.Abp.Content;
using WellheadDynamics.WellStrap.Lists;
using WellheadDynamics.WellStrap.Permissions;
using WellheadDynamics.WellStrap.Timing;

namespace WellheadDynamics.WellStrap.Reports;

[Authorize(WellStrapPermissions.Reports)]
public class ReportsAppService : WellStrapAppService, IReportsAppService
{
    private readonly ReportRunner _runner;
    private readonly ReportWorld _world;

    public ReportsAppService(ReportRunner runner, ReportWorld world)
    {
        _runner = runner;
        _world = world;
    }

    public async Task<List<ReportInfoDto>> GetListAsync() => (await _runner.AllowedAsync()).Select(ReportRunner.Describe).ToList();

    public async Task<ReportChoicesDto> GetChoicesAsync()
    {
        var wells = await Scope.VisibleWellIdsAsync();
        var batteries = await Scope.VisibleBatteryIdsAsync();
        await _world.LoadAsync(wells, batteries);

        var limited = wells != null;
        var today = TenantClock.Today;
        var current = _world.Completions.Values.Select(x => x.On(today)).Where(x => x != null).ToList();

        // Someone who is limited is offered what their wells and batteries are under today, and no more.
        var leaseIds = _world.Wells.Values.Select(x => x.Lease.Id).ToHashSet();
        var operatorIds = _world.Wells.Values.Select(x => x.Lease.OperatorId).Concat(_world.Batteries.Values.Select(x => x.OperatorId)).ToHashSet();
        var listIds = current.SelectMany(x => new[] { x!.RouteId, x.ForemanId, x.SuperintendentId })
            .Concat(_world.Batteries.Values.Select(x => x.RouteId)).Where(x => x != null).Select(x => x!.Value).ToHashSet();

        List<ReportChoiceDto> Items(ListKind kind) => _world.ListItems
            .Where(x => x.Kind == kind && (limited ? listIds.Contains(x.Id) : x.IsActive || listIds.Contains(x.Id)))
            .OrderBy(x => x.Name, StringComparer.OrdinalIgnoreCase).Select(x => new ReportChoiceDto { Id = x.Id, Name = x.Name }).ToList();

        static List<ReportChoiceDto> Named<T>(IEnumerable<T> things, Func<T, Guid> id, Func<T, string> name) =>
            things.OrderBy(name, StringComparer.OrdinalIgnoreCase).Select(x => new ReportChoiceDto { Id = id(x), Name = name(x) }).ToList();

        return new ReportChoicesDto
        {
            Operators = Named(_world.Operators.Values.Where(x => !limited || operatorIds.Contains(x.Id)), x => x.Id, x => x.Name),
            Leases = Named(_world.Leases.Values.Where(x => !limited || leaseIds.Contains(x.Id)), x => x.Id, x => x.Name),
            Batteries = Named(_world.Batteries.Values, x => x.Id, x => x.Name),
            Routes = Items(ListKind.Route),
            Foremen = Items(ListKind.Foreman),
            Superintendents = Items(ListKind.Superintendent)
        };
    }

    public Task<ReportResultDto> RunAsync(RunReportDto input) => _runner.RunAsync(input, ReportConsts.ScreenRows);

    public async Task<IRemoteStreamContent> DownloadAsync(RunReportDto input)
    {
        var result = await _runner.RunAsync(input, ReportConsts.WorkbookRows);
        var bytes = ReportWorkbook.Write(result, CurrentTenant.Name, CurrentUser.UserName);
        return new RemoteStreamContent(
            new MemoryStream(bytes), ReportWorkbook.FileName(result.Info.Title, result.Dates, result.From, result.To), ReportWorkbook.ContentType);
    }
}
