using WellheadDynamics.WellStrap.Access;
using Microsoft.Extensions.DependencyInjection;
using System;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Volo.Abp;
using Volo.Abp.Application.Dtos;
using Volo.Abp.Domain.Repositories;
using WellheadDynamics.WellStrap.Permissions;

namespace WellheadDynamics.WellStrap.Operators;

[Authorize(WellStrapPermissions.Wells.Default)]
public class OperatorsAppService : WellStrapAppService, IOperatorsAppService
{
    private readonly IRepository<Operator, Guid> _operators;
    private readonly IRepository<Lease, Guid> _leases;
    private readonly IRepository<Battery, Guid> _batteries;

    public OperatorsAppService(
        IRepository<Operator, Guid> operators,
        IRepository<Lease, Guid> leases,
        IRepository<Battery, Guid> batteries)
    {
        _operators = operators;
        _leases = leases;
        _batteries = batteries;
    }

    public async Task<ListResultDto<OperatorDto>> GetListAsync()
    {
        var list = await _operators.GetListAsync();
        return new ListResultDto<OperatorDto>(list.OrderBy(x => x.Name).Select(Map).ToList());
    }

    public async Task<OperatorDto> GetAsync(Guid id) => Map(await _operators.GetAsync(id));

    [Authorize(WellStrapPermissions.Setup)]
    public async Task<OperatorDto> CreateAsync(SaveOperatorDto input)
    {
        await CheckNameAsync(input.Name, null);
        var entity = new Operator(GuidGenerator.Create(), input.Name, CurrentTenant.Id);
        Apply(entity, input);
        await _operators.InsertAsync(entity);
        return Map(entity);
    }

    [Authorize(WellStrapPermissions.Setup)]
    public async Task<OperatorDto> UpdateAsync(Guid id, SaveOperatorDto input)
    {
        var entity = await _operators.GetAsync(id);
        await CheckNameAsync(input.Name, id);
        entity.SetName(input.Name);
        Apply(entity, input);
        await _operators.UpdateAsync(entity);
        return Map(entity);
    }

    [Authorize(WellStrapPermissions.Setup)]
    public async Task DeleteAsync(Guid id)
    {
        if (await _leases.AnyAsync(x => x.OperatorId == id) || await _batteries.AnyAsync(x => x.OperatorId == id))
        {
            throw new BusinessException(WellStrapDomainErrorCodes.Operators.HasLeasesOrBatteries);
        }

        await _operators.DeleteAsync(id);
        await LazyServiceProvider.GetRequiredService<AccessCleaner>().RemoveAsync(AccessKind.Operator, id);
    }

    private async Task CheckNameAsync(string name, Guid? exceptId)
    {
        var trimmed = name.Trim();
        var all = await _operators.GetListAsync();
        if (all.Any(x => x.Id != exceptId && string.Equals(x.Name, trimmed, StringComparison.OrdinalIgnoreCase)))
        {
            throw new BusinessException(WellStrapDomainErrorCodes.Operators.DuplicateName).WithData("Name", trimmed);
        }
    }

    private static void Apply(Operator entity, SaveOperatorDto input)
    {
        entity.LeaseIdLabel = Clean(input.LeaseIdLabel);
        entity.WellIdLabel = Clean(input.WellIdLabel);
        entity.AuxId1Label = Clean(input.AuxId1Label);
        entity.AuxId2Label = Clean(input.AuxId2Label);
        entity.IsActive = input.IsActive;
    }

    private static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static OperatorDto Map(Operator x) => new()
    {
        Id = x.Id, Name = x.Name, LeaseIdLabel = x.LeaseIdLabel, WellIdLabel = x.WellIdLabel,
        AuxId1Label = x.AuxId1Label, AuxId2Label = x.AuxId2Label, IsActive = x.IsActive
    };
}
