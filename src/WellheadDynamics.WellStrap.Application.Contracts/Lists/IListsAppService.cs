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

    Task<ListResultDto<StringTypeDto>> GetStringTypesAsync(bool includeInactive = false);
    Task<StringTypeDto> CreateStringTypeAsync(SaveStringTypeDto input);
    Task<StringTypeDto> UpdateStringTypeAsync(Guid id, SaveStringTypeDto input);
    Task DeleteStringTypeAsync(Guid id);

    Task<ListResultDto<ComponentTypeDto>> GetComponentTypesAsync(WellheadDynamics.WellStrap.Wells.StringKind? kind = null, bool includeInactive = false);
    Task<ComponentTypeDto> CreateComponentTypeAsync(SaveComponentTypeDto input);
    Task<ComponentTypeDto> UpdateComponentTypeAsync(Guid id, SaveComponentTypeDto input);
    Task DeleteComponentTypeAsync(Guid id);

    Task<ListResultDto<SimpleEntryDto>> GetPlugTypesAsync(bool includeInactive = false);
    Task<SimpleEntryDto> CreatePlugTypeAsync(SaveSimpleEntryDto input);
    Task<SimpleEntryDto> UpdatePlugTypeAsync(Guid id, SaveSimpleEntryDto input);
    Task DeletePlugTypeAsync(Guid id);

    Task<ListResultDto<SimpleEntryDto>> GetCementTopMethodsAsync(bool includeInactive = false);
    Task<SimpleEntryDto> CreateCementTopMethodAsync(SaveSimpleEntryDto input);
    Task<SimpleEntryDto> UpdateCementTopMethodAsync(Guid id, SaveSimpleEntryDto input);
    Task DeleteCementTopMethodAsync(Guid id);
}
