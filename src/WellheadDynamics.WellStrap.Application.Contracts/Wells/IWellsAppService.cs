using System;
using System.Threading.Tasks;
using Volo.Abp.Application.Dtos;
using Volo.Abp.Application.Services;

namespace WellheadDynamics.WellStrap.Wells;

public interface IWellsAppService : IApplicationService
{
    /// <summary>Creates the well, its first wellbore, its first completion and the first assignment together.</summary>
    Task<WellOverviewDto> CreateAsync(CreateWellDto input);

    /// <summary>One row per well. Filtering, sorting and paging happen on the server.</summary>
    Task<PagedResultDto<WellListItemDto>> GetListAsync(WellListInput input);

    Task<WellOverviewDto> GetAsync(Guid id);

    Task<WellOverviewDto> UpdateAsync(Guid id, UpdateWellDto input);

    /// <summary>Deletes the well with its wellbores and completions.</summary>
    Task DeleteAsync(Guid id);

    Task<WellOverviewDto> AddWellboreAsync(Guid wellId, SaveWellboreDto input);

    Task<WellOverviewDto> UpdateWellboreAsync(Guid wellId, Guid wellboreId, SaveWellboreDto input);

    Task<WellOverviewDto> DeleteWellboreAsync(Guid wellId, Guid wellboreId);

    Task<WellOverviewDto> AddCompletionAsync(Guid wellId, Guid wellboreId, SaveCompletionDto input);

    Task<WellOverviewDto> UpdateCompletionAsync(Guid wellId, Guid completionId, SaveCompletionDto input);

    Task<WellOverviewDto> DeleteCompletionAsync(Guid wellId, Guid completionId);

    /// <summary>Adds an entry to the completion's history with a new effective date.</summary>
    Task<WellOverviewDto> RecordChangeAsync(Guid wellId, Guid completionId, SaveAssignmentDto input);

    /// <summary>Changes an existing entry of the completion's history.</summary>
    Task<WellOverviewDto> CorrectAssignmentAsync(Guid wellId, Guid completionId, Guid assignmentId, SaveAssignmentDto input);

    Task<WellOverviewDto> DeleteAssignmentAsync(Guid wellId, Guid completionId, Guid assignmentId);
}
