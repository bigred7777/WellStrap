using System;
using System.Threading.Tasks;
using Volo.Abp.Domain.Repositories;
using Volo.Abp.Domain.Services;

namespace WellheadDynamics.WellStrap.Access;

/// <summary>
/// Removes the assignments that point at something being deleted. The users stay limited: losing an
/// assignment never widens what someone sees.
/// </summary>
public class AccessCleaner : DomainService
{
    private readonly IRepository<UserAccessAssignment, Guid> _assigned;

    public AccessCleaner(IRepository<UserAccessAssignment, Guid> assigned)
    {
        _assigned = assigned;
    }

    public Task RemoveAsync(AccessKind kind, Guid targetId) =>
        _assigned.DeleteAsync(x => x.Kind == kind && x.TargetId == targetId, autoSave: true);

    public Task RemoveUserAsync(Guid userId) => _assigned.DeleteAsync(x => x.UserId == userId, autoSave: true);
}
