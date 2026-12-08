using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Volo.Abp;
using Volo.Abp.Application.Dtos;
using Volo.Abp.Domain.Repositories;
using WellheadDynamics.WellStrap.Permissions;

namespace WellheadDynamics.WellStrap.Operators;

[Authorize(WellStrapPermissions.Wells.Default)]
public class BatteriesAppService : WellStrapAppService, IBatteriesAppService
{
    private readonly IRepository<Battery, Guid> _batteries;
    private readonly IRepository<Operator, Guid> _operators;
    private readonly IBatteryUsageChecker _usage;

    public BatteriesAppService(
        IRepository<Battery, Guid> batteries,
        IRepository<Operator, Guid> operators,
        IBatteryUsageChecker usage)
    {
        _batteries = batteries;
        _operators = operators;
        _usage = usage;
    }

    public async Task<ListResultDto<BatteryDto>> GetListAsync(bool includeInactive = false)
    {
        var list = await _batteries.GetListAsync(x => includeInactive || x.IsActive);
        return new ListResultDto<BatteryDto>((await MapAsync(list)).OrderBy(x => x.Name).ToList());
    }

    public async Task<BatteryDto> GetAsync(Guid id)
    {
        return (await MapAsync(new[] { await _batteries.GetAsync(id) })).Single();
    }

    [Authorize(WellStrapPermissions.Setup)]
    public async Task<BatteryDto> CreateAsync(SaveBatteryDto input)
    {
        await _operators.GetAsync(input.OperatorId);
        await CheckNameAsync(input.Name, null);
        var entity = new Battery(GuidGenerator.Create(), input.OperatorId, input.Name, CurrentTenant.Id)
        {
            IsActive = input.IsActive
        };
        await _batteries.InsertAsync(entity);
        return (await MapAsync(new[] { entity })).Single();
    }

    [Authorize(WellStrapPermissions.Setup)]
    public async Task<BatteryDto> UpdateAsync(Guid id, SaveBatteryDto input)
    {
        var entity = await _batteries.GetAsync(id);
        await _operators.GetAsync(input.OperatorId);
        await CheckNameAsync(input.Name, id);
        entity.OperatorId = input.OperatorId;
        entity.SetName(input.Name);
        entity.IsActive = input.IsActive;
        await _batteries.UpdateAsync(entity);
        return (await MapAsync(new[] { entity })).Single();
    }

    [Authorize(WellStrapPermissions.Setup)]
    public async Task DeleteAsync(Guid id)
    {
        if (await _usage.IsInUseAsync(id))
        {
            throw new BusinessException(WellStrapDomainErrorCodes.Batteries.InUse);
        }

        await _batteries.DeleteAsync(id);
    }

    private async Task CheckNameAsync(string name, Guid? exceptId)
    {
        var trimmed = name.Trim();
        var all = await _batteries.GetListAsync();
        if (all.Any(x => x.Id != exceptId && string.Equals(x.Name, trimmed, StringComparison.OrdinalIgnoreCase)))
        {
            throw new BusinessException(WellStrapDomainErrorCodes.Batteries.DuplicateName).WithData("Name", trimmed);
        }
    }

    private async Task<List<BatteryDto>> MapAsync(IReadOnlyCollection<Battery> batteries)
    {
        var operatorIds = batteries.Select(x => x.OperatorId).Distinct().ToList();
        var names = (await _operators.GetListAsync(x => operatorIds.Contains(x.Id))).ToDictionary(x => x.Id, x => x.Name);
        return batteries.Select(x => new BatteryDto
        {
            Id = x.Id,
            OperatorId = x.OperatorId,
            OperatorName = names.GetValueOrDefault(x.OperatorId) ?? "",
            Name = x.Name,
            IsActive = x.IsActive
        }).ToList();
    }
}
