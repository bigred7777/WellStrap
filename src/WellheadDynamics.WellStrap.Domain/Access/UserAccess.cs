using System;
using Volo.Abp.Domain.Entities.Auditing;
using Volo.Abp.MultiTenancy;

namespace WellheadDynamics.WellStrap.Access;

/// <summary>
/// Whether a user is limited to what is assigned to them. A user without a row is not limited.
/// Switching the limit off keeps the row and the assignments, so switching it on again restores them.
/// </summary>
public class UserAccess : AuditedAggregateRoot<Guid>, IMultiTenant
{
    public Guid? TenantId { get; private set; }
    public Guid UserId { get; private set; }
    public bool IsLimited { get; set; }

    protected UserAccess()
    {
    }

    public UserAccess(Guid id, Guid userId, Guid? tenantId = null)
        : base(id)
    {
        UserId = userId;
        TenantId = tenantId;
    }
}

/// <summary>One thing assigned to a limited user: an operator, lease, route, battery, foreman or superintendent.</summary>
public class UserAccessAssignment : CreationAuditedAggregateRoot<Guid>, IMultiTenant
{
    public Guid? TenantId { get; private set; }
    public Guid UserId { get; private set; }
    public AccessKind Kind { get; private set; }
    public Guid TargetId { get; private set; }

    protected UserAccessAssignment()
    {
    }

    public UserAccessAssignment(Guid id, Guid userId, AccessKind kind, Guid targetId, Guid? tenantId = null)
        : base(id)
    {
        UserId = userId;
        Kind = kind;
        TargetId = targetId;
        TenantId = tenantId;
    }
}
