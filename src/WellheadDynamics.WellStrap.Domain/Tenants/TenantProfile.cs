using System;
using Volo.Abp.Domain.Entities;

namespace WellheadDynamics.WellStrap.Tenants;

/// <summary>
/// WellStrap's own record about a tenant: its tier and whether it is active.
/// It lives in the central database only, so it is not a multi-tenant entity.
/// Its Id is the tenant's Id.
/// </summary>
public class TenantProfile : AggregateRoot<Guid>
{
    public TenantTier Tier { get; private set; }

    public bool IsActive { get; private set; }

    protected TenantProfile()
    {
    }

    public TenantProfile(Guid tenantId, TenantTier tier)
        : base(tenantId)
    {
        Tier = tier;
        IsActive = true;
    }

    public void Activate() => IsActive = true;

    public void Deactivate() => IsActive = false;
}
