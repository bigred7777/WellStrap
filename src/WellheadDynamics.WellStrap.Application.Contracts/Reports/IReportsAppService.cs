using System.Collections.Generic;
using System.Threading.Tasks;
using Volo.Abp.Application.Services;
using Volo.Abp.Content;

namespace WellheadDynamics.WellStrap.Reports;

/// <summary>Reports over what WellStrap holds. Everything here reads; nothing changes data.</summary>
public interface IReportsAppService : IApplicationService
{
    /// <summary>The reports the caller may run.</summary>
    Task<List<ReportInfoDto>> GetListAsync();

    /// <summary>What the caller may narrow a report by.</summary>
    Task<ReportChoicesDto> GetChoicesAsync();

    /// <summary>Runs a report for the screen.</summary>
    Task<ReportResultDto> RunAsync(RunReportDto input);

    /// <summary>Runs a report into an Excel workbook.</summary>
    Task<IRemoteStreamContent> DownloadAsync(RunReportDto input);
}
