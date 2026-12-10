using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Volo.Abp;
using Volo.Abp.Application.Dtos;
using Volo.Abp.Domain.Repositories;
using WellheadDynamics.WellStrap.Permissions;

namespace WellheadDynamics.WellStrap.Drilling;

[Authorize(WellStrapPermissions.Wells.Default)]
public class DrillingOperationsAppService : WellStrapAppService, IDrillingOperationsAppService
{
    private readonly IRepository<DrillingOperation, Guid> _operations;

    public DrillingOperationsAppService(IRepository<DrillingOperation, Guid> operations)
    {
        _operations = operations;
    }

    public async Task<ListResultDto<DrillingOperationDto>> GetListAsync()
    {
        var used = await UsedAsync();
        var items = await _operations.GetListAsync();
        return new ListResultDto<DrillingOperationDto>(items
            .OrderBy(x => x.SortOrder).ThenBy(x => x.Name, StringComparer.OrdinalIgnoreCase)
            .Select(x => Map(x, used.Contains(x.Id))).ToList());
    }

    [Authorize(WellStrapPermissions.Setup)]
    public async Task<DrillingOperationDto> CreateAsync(SaveDrillingOperationDto input)
    {
        await CheckNameAsync(input.Name, null);
        var item = new DrillingOperation(GuidGenerator.Create(), input.Name, input.Code, CurrentTenant.Id) { IsActive = input.IsActive, SortOrder = input.SortOrder };
        await _operations.InsertAsync(item, autoSave: true);
        return Map(item, false);
    }

    [Authorize(WellStrapPermissions.Setup)]
    public async Task<DrillingOperationDto> UpdateAsync(Guid id, SaveDrillingOperationDto input)
    {
        var item = await _operations.GetAsync(id);
        await CheckNameAsync(input.Name, id);
        item.Set(input.Name, input.Code);
        item.IsActive = input.IsActive;
        item.SortOrder = input.SortOrder;
        await _operations.UpdateAsync(item, autoSave: true);
        return Map(item, (await UsedAsync()).Contains(id));
    }

    [Authorize(WellStrapPermissions.Setup)]
    public async Task DeleteAsync(Guid id)
    {
        var item = await _operations.GetAsync(id);
        if ((await UsedAsync()).Contains(id))
        {
            throw new BusinessException(WellStrapDomainErrorCodes.Drilling.OperationInUse);
        }

        await _operations.DeleteAsync(item, autoSave: true);
    }

    /// <summary>The operations on any time-log line.</summary>
    private async Task<HashSet<Guid>> UsedAsync()
    {
        var lines = await LazyServiceProvider.LazyGetRequiredService<IRepository<DrillingTimeLine, Guid>>().GetQueryableAsync();
        return (await AsyncExecuter.ToListAsync(lines.Select(x => x.DrillingOperationId).Distinct())).ToHashSet();
    }

    private async Task CheckNameAsync(string name, Guid? exceptId)
    {
        var wanted = name.Trim();
        if ((await _operations.GetListAsync()).Any(x => x.Id != exceptId && string.Equals(x.Name, wanted, StringComparison.OrdinalIgnoreCase)))
        {
            throw new BusinessException(WellStrapDomainErrorCodes.Drilling.DuplicateOperationName).WithData("Name", wanted);
        }
    }

    private static DrillingOperationDto Map(DrillingOperation x, bool inUse) =>
        new() { Id = x.Id, Name = x.Name, Code = x.Code, IsActive = x.IsActive, SortOrder = x.SortOrder, InUse = inUse };
}
