using System;
using Volo.Abp;
using Volo.Abp.Domain.Entities.Auditing;
using Volo.Abp.MultiTenancy;

namespace WellheadDynamics.WellStrap.Lists;

public class CementTopMethod : AuditedAggregateRoot<Guid>, IMultiTenant
{
    public Guid? TenantId { get; private set; }

    public string Name { get; private set; } = null!;

    public bool IsActive { get; set; }

    public int SortOrder { get; set; }

    protected CementTopMethod()
    {
    }

    public CementTopMethod(Guid id, string name, Guid? tenantId = null)
        : base(id)
    {
        TenantId = tenantId;
        SetName(name);
        IsActive = true;
    }

    public void SetName(string name)
    {
        Name = Check.NotNullOrWhiteSpace(name, nameof(name), ListConsts.MaxNameLength).Trim();
    }
}
