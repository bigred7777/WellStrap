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
using WellheadDynamics.WellStrap.Gauging;
using WellheadDynamics.WellStrap.Lists;
using WellheadDynamics.WellStrap.Permissions;

namespace WellheadDynamics.WellStrap.Operators;

[Authorize(WellStrapPermissions.Wells.Default)]
public class BatteriesAppService : WellStrapAppService, IBatteriesAppService
{
    private readonly IRepository<Battery, Guid> _batteries;
    private readonly IRepository<Operator, Guid> _operators;
    private readonly IBatteryUsageChecker _usage;
    private readonly IRepository<ListItem, Guid> _items;
    private readonly EquipmentManager _equipment;

    public BatteriesAppService(
        IRepository<Battery, Guid> batteries,
        IRepository<Operator, Guid> operators,
        IBatteryUsageChecker usage,
        IRepository<ListItem, Guid> items,
        EquipmentManager equipment)
    {
        _items = items;
        _equipment = equipment;
        _batteries = batteries;
        _operators = operators;
        _usage = usage;
    }

    public async Task<ListResultDto<BatteryDto>> GetListAsync(bool includeInactive = false)
    {
        var only = await PickableAsync();
        var list = (await _batteries.GetListAsync(x => includeInactive || x.IsActive)).Where(x => only == null || only.Contains(x.Id)).ToList();
        return new ListResultDto<BatteryDto>((await MapAsync(list)).OrderBy(x => x.Name).ToList());
    }

    public async Task<BatteryDto> GetAsync(Guid id)
    {
        var only = await PickableAsync();
        if (only != null && !only.Contains(id))
        {
            throw new Volo.Abp.Domain.Entities.EntityNotFoundException(typeof(Battery), id);
        }

        return (await MapAsync(new[] { await _batteries.GetAsync(id) })).Single();
    }

    /// <summary>
    /// The batteries someone limited may see here; null is all of them. Holding Setup means managing every
    /// battery, so the list is whole for them.
    /// </summary>
    private async Task<HashSet<Guid>?> PickableAsync() =>
        await LazyServiceProvider.GetRequiredService<IPermissionChecker>().IsGrantedAsync(WellStrapPermissions.Setup)
            ? null
            : await Scope.VisibleBatteryIdsAsync();

    [Authorize(WellStrapPermissions.Setup)]
    public async Task<BatteryDto> CreateAsync(SaveBatteryDto input)
    {
        await _operators.GetAsync(input.OperatorId);
        await CheckNameAsync(input.Name, null);
        var entity = new Battery(GuidGenerator.Create(), input.OperatorId, input.Name, CurrentTenant.Id)
        {
            IsActive = input.IsActive
        };
        await ApplyAsync(entity, input);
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
        await ApplyAsync(entity, input);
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
        await LazyServiceProvider.GetRequiredService<AccessCleaner>().RemoveAsync(AccessKind.Battery, id);
    }

    private async Task ApplyAsync(Battery entity, SaveBatteryDto input)
    {
        await _equipment.CheckItemAsync(input.RouteId, ListKind.Route, "route", entity.RouteId);
        entity.RouteId = input.RouteId;
        entity.SetLocation(input.Latitude, input.Longitude);
        entity.ComminglePermit = input.ComminglePermit.IsNullOrWhiteSpace() ? null : input.ComminglePermit!.Trim();
        entity.Comments = input.Comments.IsNullOrWhiteSpace() ? null : input.Comments!.Trim();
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
        var routeIds = batteries.Select(x => x.RouteId).Where(x => x != null).Distinct().ToList();
        var routes = (await _items.GetListAsync(x => routeIds.Contains(x.Id))).ToDictionary(x => x.Id, x => x.Name);
        return batteries.Select(x => new BatteryDto
        {
            Id = x.Id,
            OperatorId = x.OperatorId,
            OperatorName = names.GetValueOrDefault(x.OperatorId) ?? "",
            Name = x.Name,
            IsActive = x.IsActive,
            RouteId = x.RouteId,
            RouteName = x.RouteId == null ? null : routes.GetValueOrDefault(x.RouteId.Value),
            ClosedThrough = x.ClosedThrough,
            Latitude = x.Latitude,
            Longitude = x.Longitude,
            ComminglePermit = x.ComminglePermit,
            Comments = x.Comments
        }).ToList();
    }
}
