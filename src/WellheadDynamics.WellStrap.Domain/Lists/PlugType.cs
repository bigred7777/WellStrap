using System;
using Volo.Abp;
using Volo.Abp.Domain.Entities.Auditing;
using Volo.Abp.MultiTenancy;

namespace WellheadDynamics.WellStrap.Lists;

public class PlugType : AuditedAggregateRoot<Guid>, IMultiTenant
{
    public Guid? TenantId { get; private set; }

    public string Name { get; private set; } = null!;

    /// <summary>How the schematic draws it.</summary>
    public WellheadDynamics.WellStrap.Wells.PlugSymbol Symbol { get; set; }

    public bool IsActive { get; set; }

    public int SortOrder { get; set; }

    protected PlugType()
    {
    }

    public PlugType(Guid id, string name, Guid? tenantId = null)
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
