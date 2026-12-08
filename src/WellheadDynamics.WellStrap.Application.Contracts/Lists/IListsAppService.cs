using System;
using System.Threading.Tasks;
using Volo.Abp.Application.Dtos;
using Volo.Abp.Application.Services;

namespace WellheadDynamics.WellStrap.Lists;

/// <summary>The lists each tenant manages for itself. Results are ordered by sort order, then name.</summary>
public interface IListsAppService : IApplicationService
{
    Task<ListResultDto<ListItemDto>> GetItemsAsync(ListKind kind, bool includeInactive = false);
    Task<ListItemDto> CreateItemAsync(SaveListItemDto input);
    Task<ListItemDto> UpdateItemAsync(Guid id, SaveListItemDto input);
    Task DeleteItemAsync(Guid id);

    Task<ListResultDto<CompletionStatusDto>> GetStatusesAsync(bool includeInactive = false);
    Task<CompletionStatusDto> CreateStatusAsync(SaveCompletionStatusDto input);
    Task<CompletionStatusDto> UpdateStatusAsync(Guid id, SaveCompletionStatusDto input);
    Task DeleteStatusAsync(Guid id);

    Task<ListResultDto<CompletionClassDto>> GetClassesAsync(bool includeInactive = false);
    Task<CompletionClassDto> CreateClassAsync(SaveCompletionClassDto input);
    Task<CompletionClassDto> UpdateClassAsync(Guid id, SaveCompletionClassDto input);
    Task DeleteClassAsync(Guid id);

    Task<ListResultDto<LiftTypeDto>> GetLiftTypesAsync(bool includeInactive = false);
    Task<LiftTypeDto> CreateLiftTypeAsync(SaveLiftTypeDto input);
    Task<LiftTypeDto> UpdateLiftTypeAsync(Guid id, SaveLiftTypeDto input);
    Task DeleteLiftTypeAsync(Guid id);
}
