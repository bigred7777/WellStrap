using System;
using Volo.Abp;
using Volo.Abp.Domain.Entities.Auditing;
using Volo.Abp.MultiTenancy;

namespace WellheadDynamics.WellStrap.Operators;

/// <summary>A company that operates leases. A tenant may keep several.</summary>
public class Operator : FullAuditedAggregateRoot<Guid>, IMultiTenant
{
    public Guid? TenantId { get; private set; }

    public string Name { get; private set; } = null!;

    /// <summary>What this operator calls its own lease identifier, shown as the field's label.</summary>
    public string? LeaseIdLabel { get; set; }

    public string? WellIdLabel { get; set; }

    public string? AuxId1Label { get; set; }

    public string? AuxId2Label { get; set; }

    public bool IsActive { get; set; }

    protected Operator()
    {
    }

    public Operator(Guid id, string name, Guid? tenantId = null)
        : base(id)
    {
        TenantId = tenantId;
        SetName(name);
        IsActive = true;
    }

    public void SetName(string name)
    {
        Name = Check.NotNullOrWhiteSpace(name, nameof(name), OperatorConsts.MaxNameLength).Trim();
    }
}
