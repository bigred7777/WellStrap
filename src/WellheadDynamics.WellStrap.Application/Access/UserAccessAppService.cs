using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Volo.Abp;
using Volo.Abp.Application.Dtos;
using Volo.Abp.Domain.Entities;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.Identity;
using WellheadDynamics.WellStrap.Lists;
using WellheadDynamics.WellStrap.Operators;
using WellheadDynamics.WellStrap.Wells;

namespace WellheadDynamics.WellStrap.Access;

/// <summary>Limits users to part of the tenant. Managing it needs the permission to edit users.</summary>
[Authorize]
public class UserAccessAppService : WellStrapAppService, IUserAccessAppService
{
    private static readonly AccessKind[] Kinds =
    {
        AccessKind.Operator, AccessKind.Lease, AccessKind.Route, AccessKind.Battery, AccessKind.Foreman, AccessKind.Superintendent
    };

    private readonly IRepository<UserAccess, Guid> _users;
    private readonly IRepository<UserAccessAssignment, Guid> _assigned;
    private readonly IIdentityUserRepository _identityUsers;
    private readonly IRepository<Operator, Guid> _operators;
    private readonly IRepository<Lease, Guid> _leases;
    private readonly IRepository<Battery, Guid> _batteries;
    private readonly IRepository<ListItem, Guid> _items;
    private readonly IRepository<Well, Guid> _wells;
    private readonly AccessScope _scope;

    public UserAccessAppService(
        IRepository<UserAccess, Guid> users,
        IRepository<UserAccessAssignment, Guid> assigned,
        IIdentityUserRepository identityUsers,
        IRepository<Operator, Guid> operators,
        IRepository<Lease, Guid> leases,
        IRepository<Battery, Guid> batteries,
        IRepository<ListItem, Guid> items,
        IRepository<Well, Guid> wells,
        AccessScope scope)
    {
        _users = users;
        _assigned = assigned;
        _identityUsers = identityUsers;
        _operators = operators;
        _leases = leases;
        _batteries = batteries;
        _items = items;
        _wells = wells;
        _scope = scope;
    }

    [Authorize(IdentityPermissions.Users.Update)]
    public async Task<ListResultDto<UserAccessSummaryDto>> GetListAsync()
    {
        var limited = (await _users.GetListAsync(x => x.IsLimited)).Select(x => x.UserId).ToList();
        var counts = (await _assigned.GetListAsync(x => limited.Contains(x.UserId)))
            .GroupBy(x => x.UserId).ToDictionary(x => x.Key, x => x.GroupBy(a => a.Kind).ToDictionary(k => k.Key, k => k.Count()));
        int Count(Guid userId, AccessKind kind) => counts.TryGetValue(userId, out var by) && by.TryGetValue(kind, out var n) ? n : 0;
        return new ListResultDto<UserAccessSummaryDto>(limited.Select(x => new UserAccessSummaryDto
        {
            UserId = x,
            IsLimited = true,
            Operators = Count(x, AccessKind.Operator),
            Leases = Count(x, AccessKind.Lease),
            Routes = Count(x, AccessKind.Route),
            Batteries = Count(x, AccessKind.Battery),
            Foremen = Count(x, AccessKind.Foreman),
            Superintendents = Count(x, AccessKind.Superintendent)
        }).ToList());
    }

    [Authorize(IdentityPermissions.Users.Update)]
    public async Task<UserAccessDto> GetAsync(Guid id)
    {
        await CheckUserAsync(id);
        var selection = await _scope.OfUserAsync(id);
        return new UserAccessDto
        {
            UserId = id,
            IsLimited = selection.IsLimited,
            OperatorIds = selection.Of(AccessKind.Operator).ToList(),
            LeaseIds = selection.Of(AccessKind.Lease).ToList(),
            RouteIds = selection.Of(AccessKind.Route).ToList(),
            BatteryIds = selection.Of(AccessKind.Battery).ToList(),
            ForemanIds = selection.Of(AccessKind.Foreman).ToList(),
            SuperintendentIds = selection.Of(AccessKind.Superintendent).ToList()
        };
    }

    [Authorize(IdentityPermissions.Users.Update)]
    public async Task<UserAccessDto> UpdateAsync(Guid id, UserAccessDto input)
    {
        await CheckUserAsync(id);
        if (CurrentUser.Id == id)
        {
            throw new BusinessException(WellStrapDomainErrorCodes.Access.NotYourOwn);
        }

        var wanted = Pairs(input);
        await CheckTargetsAsync(wanted);

        var access = await _users.FirstOrDefaultAsync(x => x.UserId == id);
        if (access == null)
        {
            await _users.InsertAsync(new UserAccess(GuidGenerator.Create(), id, CurrentTenant.Id) { IsLimited = input.IsLimited }, autoSave: true);
        }
        else
        {
            access.IsLimited = input.IsLimited;
            await _users.UpdateAsync(access, autoSave: true);
        }

        var stored = await _assigned.GetListAsync(x => x.UserId == id);
        var gone = stored.Where(x => !wanted.Contains((x.Kind, x.TargetId))).ToList();
        var have = stored.Select(x => (x.Kind, x.TargetId)).ToHashSet();
        if (gone.Count > 0)
        {
            await _assigned.DeleteManyAsync(gone, autoSave: true);
        }

        var added = wanted.Where(x => !have.Contains(x))
            .Select(x => new UserAccessAssignment(GuidGenerator.Create(), id, x.Kind, x.Id, CurrentTenant.Id)).ToList();
        if (added.Count > 0)
        {
            await _assigned.InsertManyAsync(added, autoSave: true);
        }

        return await GetAsync(id);
    }

    [Authorize(IdentityPermissions.Users.Update)]
    public async Task<AccessPreviewDto> PreviewAsync(UserAccessDto input)
    {
        var selection = new AccessSelection(input.IsLimited, AccessScope.Group(Pairs(input)));
        var wells = await _scope.VisibleWellIdsAsync(selection);
        var batteries = await _scope.VisibleBatteryIdsAsync(selection);
        return new AccessPreviewDto
        {
            Wells = wells?.Count ?? (int)await _wells.GetCountAsync(),
            Batteries = batteries?.Count ?? (int)await _batteries.GetCountAsync()
        };
    }

    public async Task<MyAccessDto> GetMineAsync()
    {
        var selection = await _scope.CurrentAsync();
        var result = new MyAccessDto { IsLimited = selection.IsLimited };
        if (!selection.IsLimited)
        {
            return result;
        }

        foreach (var kind in Kinds)
        {
            var ids = selection.Of(kind);
            if (ids.Count == 0)
            {
                continue;
            }

            var names = kind switch
            {
                AccessKind.Operator => (await _operators.GetListAsync(x => ids.Contains(x.Id))).Select(x => x.Name),
                AccessKind.Lease => (await _leases.GetListAsync(x => ids.Contains(x.Id))).Select(x => x.Name),
                AccessKind.Battery => (await _batteries.GetListAsync(x => ids.Contains(x.Id))).Select(x => x.Name),
                _ => (await _items.GetListAsync(x => ids.Contains(x.Id))).Select(x => x.Name)
            };
            result.Assigned.AddRange(names.OrderBy(x => x, StringComparer.OrdinalIgnoreCase).Select(x => new AccessNameDto { Kind = kind, Name = x }));
        }

        return result;
    }

    private async Task CheckUserAsync(Guid id)
    {
        if (await _identityUsers.FindAsync(id) == null)
        {
            throw new EntityNotFoundException(typeof(IdentityUser), id);
        }
    }

    private static HashSet<(AccessKind Kind, Guid Id)> Pairs(UserAccessDto input)
    {
        var pairs = new HashSet<(AccessKind, Guid)>();
        void Add(AccessKind kind, List<Guid>? ids) => pairs.UnionWith((ids ?? new List<Guid>()).Select(x => (kind, x)));
        Add(AccessKind.Operator, input.OperatorIds);
        Add(AccessKind.Lease, input.LeaseIds);
        Add(AccessKind.Route, input.RouteIds);
        Add(AccessKind.Battery, input.BatteryIds);
        Add(AccessKind.Foreman, input.ForemanIds);
        Add(AccessKind.Superintendent, input.SuperintendentIds);
        return pairs;
    }

    /// <summary>Everything assigned must be a record of this tenant, of the kind it is assigned as.</summary>
    private async Task CheckTargetsAsync(HashSet<(AccessKind Kind, Guid Id)> wanted)
    {
        foreach (var kind in Kinds)
        {
            var ids = wanted.Where(x => x.Kind == kind).Select(x => x.Id).ToList();
            if (ids.Count == 0)
            {
                continue;
            }

            var found = kind switch
            {
                AccessKind.Operator => await _operators.CountAsync(x => ids.Contains(x.Id)),
                AccessKind.Lease => await _leases.CountAsync(x => ids.Contains(x.Id)),
                AccessKind.Battery => await _batteries.CountAsync(x => ids.Contains(x.Id)),
                AccessKind.Route => await _items.CountAsync(x => ids.Contains(x.Id) && x.Kind == ListKind.Route),
                AccessKind.Foreman => await _items.CountAsync(x => ids.Contains(x.Id) && x.Kind == ListKind.Foreman),
                _ => await _items.CountAsync(x => ids.Contains(x.Id) && x.Kind == ListKind.Superintendent)
            };
            if (found != ids.Count)
            {
                throw new BusinessException(WellStrapDomainErrorCodes.Access.UnknownAssignment);
            }
        }
    }
}
