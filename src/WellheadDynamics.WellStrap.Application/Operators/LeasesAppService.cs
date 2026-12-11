using Volo.Abp.Authorization.Permissions;
using WellheadDynamics.WellStrap.Access;
using Microsoft.Extensions.DependencyInjection;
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
public class LeasesAppService : WellStrapAppService, ILeasesAppService
{
    private readonly IRepository<Lease, Guid> _leases;
    private readonly IRepository<Operator, Guid> _operators;
    private readonly ILeaseWellCounter _wellCounter;

    public LeasesAppService(
        IRepository<Lease, Guid> leases,
        IRepository<Operator, Guid> operators,
        ILeaseWellCounter wellCounter)
    {
        _leases = leases;
        _operators = operators;
        _wellCounter = wellCounter;
    }

    public async Task<ListResultDto<LeaseDto>> GetListAsync(Guid? operatorId = null)
    {
        var leases = operatorId == null
            ? await _leases.GetListAsync()
            : await _leases.GetListAsync(x => x.OperatorId == operatorId);
        var only = await PickableAsync();
        var dtos = await MapAsync(leases.Where(x => only == null || only.Contains(x.Id)).ToList());
        return new ListResultDto<LeaseDto>(dtos.OrderBy(x => x.OperatorName).ThenBy(x => x.Name).ToList());
    }

    public async Task<LeaseDto> GetAsync(Guid id)
    {
        var only = await PickableAsync();
        if (only != null && !only.Contains(id))
        {
            throw new Volo.Abp.Domain.Entities.EntityNotFoundException(typeof(Lease), id);
        }

        return (await MapAsync(new[] { await _leases.GetAsync(id) })).Single();
    }

    /// <summary>
    /// The leases someone limited may see here; null is all of them. Holding Setup means managing every
    /// lease, so the list is whole for them.
    /// </summary>
    private async Task<HashSet<Guid>?> PickableAsync() =>
        await LazyServiceProvider.GetRequiredService<IPermissionChecker>().IsGrantedAsync(WellStrapPermissions.Setup)
            ? null
            : await Scope.VisibleLeaseIdsAsync();

    [Authorize(WellStrapPermissions.Setup)]
    public async Task<LeaseDto> CreateAsync(SaveLeaseDto input)
    {
        await _operators.GetAsync(input.OperatorId);
        await CheckNameAsync(input.OperatorId, input.Name, null);
        var entity = new Lease(GuidGenerator.Create(), input.OperatorId, input.Name, CurrentTenant.Id);
        Apply(entity, input);
        await _leases.InsertAsync(entity);
        return (await MapAsync(new[] { entity })).Single();
    }

    [Authorize(WellStrapPermissions.Setup)]
    public async Task<LeaseDto> UpdateAsync(Guid id, SaveLeaseDto input)
    {
        var entity = await _leases.GetAsync(id);
        await _operators.GetAsync(input.OperatorId);
        await CheckNameAsync(input.OperatorId, input.Name, id);
        entity.MoveTo(input.OperatorId);
        entity.SetName(input.Name);
        Apply(entity, input);
        await _leases.UpdateAsync(entity);
        return (await MapAsync(new[] { entity })).Single();
    }

    [Authorize(WellStrapPermissions.Setup)]
    public async Task DeleteAsync(Guid id)
    {
        var counts = await _wellCounter.CountAsync(new[] { id });
        if (counts.GetValueOrDefault(id) > 0)
        {
            throw new BusinessException(WellStrapDomainErrorCodes.Leases.HasWells);
        }

        await _leases.DeleteAsync(id);
        await LazyServiceProvider.GetRequiredService<AccessCleaner>().RemoveAsync(AccessKind.Lease, id);
    }

    private async Task CheckNameAsync(Guid operatorId, string name, Guid? exceptId)
    {
        var trimmed = name.Trim();
        var siblings = await _leases.GetListAsync(x => x.OperatorId == operatorId);
        if (siblings.Any(x => x.Id != exceptId && string.Equals(x.Name, trimmed, StringComparison.OrdinalIgnoreCase)))
        {
            throw new BusinessException(WellStrapDomainErrorCodes.Leases.DuplicateName).WithData("Name", trimmed);
        }
    }

    private static void Apply(Lease entity, SaveLeaseDto input)
    {
        entity.OfficialName = Clean(input.OfficialName);
        entity.RegulatoryId = Clean(input.RegulatoryId);
        entity.RegulatoryDistrict = Clean(input.RegulatoryDistrict);
        entity.CompanyLeaseId = Clean(input.CompanyLeaseId);
        entity.Comments = Clean(input.Comments);
    }

    private static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private async Task<List<LeaseDto>> MapAsync(IReadOnlyCollection<Lease> leases)
    {
        var operatorIds = leases.Select(x => x.OperatorId).Distinct().ToList();
        var names = (await _operators.GetListAsync(x => operatorIds.Contains(x.Id))).ToDictionary(x => x.Id, x => x.Name);
        // Someone limited is told how many of a lease's wells are theirs; with Setup, how many it has.
        var counts = await _wellCounter.CountAsync(leases.Select(x => x.Id), await PickableAsync() == null ? null : await Scope.VisibleWellIdsAsync());
        return leases.Select(x => new LeaseDto
        {
            Id = x.Id,
            OperatorId = x.OperatorId,
            OperatorName = names.GetValueOrDefault(x.OperatorId) ?? "",
            Name = x.Name,
            OfficialName = x.OfficialName,
            RegulatoryId = x.RegulatoryId,
            RegulatoryDistrict = x.RegulatoryDistrict,
            CompanyLeaseId = x.CompanyLeaseId,
            Comments = x.Comments,
            WellCount = counts.GetValueOrDefault(x.Id)
        }).ToList();
    }
}
