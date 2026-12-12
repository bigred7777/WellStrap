using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Volo.Abp.Domain.Entities;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.Domain.Services;
using Volo.Abp.Users;
using WellheadDynamics.WellStrap.Operators;
using WellheadDynamics.WellStrap.Wells;
using WellheadDynamics.WellStrap.Timing;

namespace WellheadDynamics.WellStrap.Access;

/// <summary>Whether a user is limited, and to what.</summary>
public record AccessSelection(bool IsLimited, IReadOnlyDictionary<AccessKind, IReadOnlyCollection<Guid>> Assigned)
{
    public static AccessSelection Unlimited { get; } = new(false, new Dictionary<AccessKind, IReadOnlyCollection<Guid>>());

    public IReadOnlyCollection<Guid> Of(AccessKind kind) => Assigned.TryGetValue(kind, out var ids) ? ids : Array.Empty<Guid>();

    public bool IsEmpty => Assigned.Values.All(x => x.Count == 0);
}

/// <summary>
/// What the current user can see. A user is not limited unless an administrator made them so; with no
/// current user (seeding, background work) nothing is limited. A limited user sees a well when its lease
/// or its lease's operator is assigned to them, or when the assignment in force today of any of its
/// completions names an assigned route, battery, foreman or superintendent. They see a battery when it,
/// its route or its operator is assigned, or when a well they can see flows to it today.
/// Application services ask this before opening a well or a battery; outside the scope is "not found",
/// the same as an id that does not exist. Calculations in the domain do not ask.
/// </summary>
public class AccessScope : DomainService
{
    /// <summary>The time in the tenant's zone.</summary>
    private TenantClock TenantClock => LazyServiceProvider.LazyGetRequiredService<TenantClock>();

    private readonly ICurrentUser _currentUser;
    private readonly IRepository<UserAccess, Guid> _users;
    private readonly IRepository<UserAccessAssignment, Guid> _assigned;
    private readonly IRepository<Well, Guid> _wells;
    private readonly IRepository<Lease, Guid> _leases;
    private readonly IRepository<Battery, Guid> _batteries;
    private readonly IRepository<Completion, Guid> _completions;
    private readonly IRepository<CompletionAssignment, Guid> _history;

    public AccessScope(
        ICurrentUser currentUser,
        IRepository<UserAccess, Guid> users,
        IRepository<UserAccessAssignment, Guid> assigned,
        IRepository<Well, Guid> wells,
        IRepository<Lease, Guid> leases,
        IRepository<Battery, Guid> batteries,
        IRepository<Completion, Guid> completions,
        IRepository<CompletionAssignment, Guid> history)
    {
        _currentUser = currentUser;
        _users = users;
        _assigned = assigned;
        _wells = wells;
        _leases = leases;
        _batteries = batteries;
        _completions = completions;
        _history = history;
    }

    private DateOnly Today => TenantClock.Today;

    /// <summary>The current user's limit. Not limited when nobody is signed in.</summary>
    public async Task<AccessSelection> CurrentAsync()
    {
        if (_currentUser.Id == null)
        {
            return AccessSelection.Unlimited;
        }

        var selection = await OfUserAsync(_currentUser.Id.Value);
        return selection.IsLimited ? selection : AccessSelection.Unlimited;
    }

    /// <summary>A user's switch and assignments as stored, kept assignments included when the switch is off.</summary>
    public async Task<AccessSelection> OfUserAsync(Guid userId)
    {
        var access = await _users.FirstOrDefaultAsync(x => x.UserId == userId);
        var rows = await _assigned.GetListAsync(x => x.UserId == userId);
        return new AccessSelection(access?.IsLimited == true, Group(rows.Select(x => (x.Kind, x.TargetId))));
    }

    public static IReadOnlyDictionary<AccessKind, IReadOnlyCollection<Guid>> Group(IEnumerable<(AccessKind Kind, Guid Id)> assigned) =>
        assigned.GroupBy(x => x.Kind).ToDictionary(x => x.Key, x => (IReadOnlyCollection<Guid>)x.Select(a => a.Id).Distinct().ToList());

    /// <summary>The wells the selection reaches; null means every well. Without a selection, the current user's.</summary>
    public async Task<HashSet<Guid>?> VisibleWellIdsAsync(AccessSelection? selection = null)
    {
        selection ??= await CurrentAsync();
        return selection.IsLimited ? (await ReachAsync(selection)).Wells : null;
    }

    /// <summary>The batteries the selection reaches; null means every battery. Without a selection, the current user's.</summary>
    public async Task<HashSet<Guid>?> VisibleBatteryIdsAsync(AccessSelection? selection = null)
    {
        selection ??= await CurrentAsync();
        return selection.IsLimited ? (await ReachAsync(selection)).Batteries : null;
    }

    /// <summary>
    /// The leases the current user may pick from: those assigned, those of an assigned operator, and those
    /// of the wells they can see. Null means every lease.
    /// </summary>
    public async Task<HashSet<Guid>?> VisibleLeaseIdsAsync()
    {
        var selection = await CurrentAsync();
        if (!selection.IsLimited)
        {
            return null;
        }

        var leases = new HashSet<Guid>(selection.Of(AccessKind.Lease));
        var operators = selection.Of(AccessKind.Operator);
        if (operators.Count > 0)
        {
            leases.UnionWith((await _leases.GetListAsync(x => operators.Contains(x.OperatorId))).Select(x => x.Id));
        }

        var wells = (await ReachAsync(selection)).Wells;
        var query = (await _wells.GetQueryableAsync()).Where(x => wells.Contains(x.Id)).Select(x => x.LeaseId).Distinct();
        leases.UnionWith(await AsyncExecuter.ToListAsync(query));
        return leases;
    }

    public async Task<bool> CanSeeWellAsync(Guid id)
    {
        var visible = await VisibleWellIdsAsync();
        return visible == null || visible.Contains(id);
    }

    public async Task<bool> CanSeeBatteryAsync(Guid id)
    {
        var visible = await VisibleBatteryIdsAsync();
        return visible == null || visible.Contains(id);
    }

    /// <summary>The well, for someone who can see it. Otherwise it is not found, whether or not it exists.</summary>
    public async Task<Well> WellAsync(Guid id)
    {
        if (!await CanSeeWellAsync(id))
        {
            throw new EntityNotFoundException(typeof(Well), id);
        }

        return await _wells.GetAsync(id);
    }

    /// <summary>The battery, for someone who can see it. Otherwise it is not found, whether or not it exists.</summary>
    public async Task<Battery> BatteryAsync(Guid id)
    {
        if (!await CanSeeBatteryAsync(id))
        {
            throw new EntityNotFoundException(typeof(Battery), id);
        }

        return await _batteries.GetAsync(id);
    }

    /// <summary>
    /// Whether the current user would see the well as it stands in memory, with these completions: used
    /// before saving something new or changed, when the stored rows cannot answer yet.
    /// </summary>
    public async Task<bool> WouldSeeAsync(Well well, IEnumerable<Completion> completions)
    {
        var selection = await CurrentAsync();
        if (!selection.IsLimited)
        {
            return true;
        }

        if (selection.Of(AccessKind.Lease).Contains(well.LeaseId))
        {
            return true;
        }

        var operators = selection.Of(AccessKind.Operator);
        if (operators.Count > 0 && await _leases.AnyAsync(x => x.Id == well.LeaseId && operators.Contains(x.OperatorId)))
        {
            return true;
        }

        var today = Today;
        return completions
            .Select(x => x.Assignments.Where(a => a.EffectiveDate <= today).OrderByDescending(a => a.EffectiveDate).FirstOrDefault())
            .Any(x => x != null && Names(selection, x.RouteId, x.BatteryId, x.ForemanId, x.SuperintendentId));
    }

    private static bool Names(AccessSelection selection, Guid? routeId, Guid? batteryId, Guid? foremanId, Guid? superintendentId) =>
        (routeId != null && selection.Of(AccessKind.Route).Contains(routeId.Value))
        || (batteryId != null && selection.Of(AccessKind.Battery).Contains(batteryId.Value))
        || (foremanId != null && selection.Of(AccessKind.Foreman).Contains(foremanId.Value))
        || (superintendentId != null && selection.Of(AccessKind.Superintendent).Contains(superintendentId.Value));

    private async Task<(HashSet<Guid> Wells, HashSet<Guid> Batteries)> ReachAsync(AccessSelection selection)
    {
        var wells = new HashSet<Guid>();
        var batteries = new HashSet<Guid>(selection.Of(AccessKind.Battery));
        if (selection.IsEmpty)
        {
            return (wells, batteries);
        }

        var today = Today;
        var operators = selection.Of(AccessKind.Operator);
        var routes = selection.Of(AccessKind.Route);

        // Through the lease: leases assigned, and every lease of an assigned operator.
        var leases = new HashSet<Guid>(selection.Of(AccessKind.Lease));
        if (operators.Count > 0)
        {
            leases.UnionWith((await _leases.GetListAsync(x => operators.Contains(x.OperatorId))).Select(x => x.Id));
        }

        if (leases.Count > 0)
        {
            var query = (await _wells.GetQueryableAsync()).Where(x => leases.Contains(x.LeaseId)).Select(x => x.Id);
            wells.UnionWith(await AsyncExecuter.ToListAsync(query));
        }

        // Through where each completion stands today: its latest history row dated today or earlier.
        var history = (await _history.GetQueryableAsync()).Where(x => x.EffectiveDate <= today)
            .Select(x => new { x.CompletionId, x.EffectiveDate, x.RouteId, x.BatteryId, x.ForemanId, x.SuperintendentId });
        var current = (await AsyncExecuter.ToListAsync(history))
            .GroupBy(x => x.CompletionId).ToDictionary(x => x.Key, x => x.OrderByDescending(a => a.EffectiveDate).First());
        var wellOf = (await AsyncExecuter.ToListAsync((await _completions.GetQueryableAsync()).Select(x => new { x.Id, x.WellId })))
            .ToDictionary(x => x.Id, x => x.WellId);
        foreach (var (completionId, now) in current)
        {
            if (Names(selection, now.RouteId, now.BatteryId, now.ForemanId, now.SuperintendentId) && wellOf.TryGetValue(completionId, out var wellId))
            {
                wells.Add(wellId);
            }
        }

        // Batteries: assigned, on an assigned route, of an assigned operator, or fed today by a well that is seen.
        if (routes.Count > 0 || operators.Count > 0)
        {
            var own = (await _batteries.GetQueryableAsync())
                .Where(x => (x.RouteId != null && routes.Contains(x.RouteId.Value)) || operators.Contains(x.OperatorId)).Select(x => x.Id);
            batteries.UnionWith(await AsyncExecuter.ToListAsync(own));
        }

        foreach (var (completionId, now) in current)
        {
            if (now.BatteryId != null && wellOf.TryGetValue(completionId, out var wellId) && wells.Contains(wellId))
            {
                batteries.Add(now.BatteryId.Value);
            }
        }

        return (wells, batteries);
    }
}
