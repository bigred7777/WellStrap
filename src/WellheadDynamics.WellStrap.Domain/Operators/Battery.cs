using System;
using Volo.Abp;
using Volo.Abp.Domain.Entities.Auditing;
using Volo.Abp.MultiTenancy;

namespace WellheadDynamics.WellStrap.Operators;

/// <summary>
/// A tank battery, as far as a completion needs one to point at.
/// Tanks, meters and gauging are added in the gauging stage.
/// </summary>
public class Battery : FullAuditedAggregateRoot<Guid>, IMultiTenant
{
    public Guid? TenantId { get; private set; }

    public Guid OperatorId { get; set; }

    public string Name { get; private set; } = null!;

    public bool IsActive { get; set; }

    protected Battery()
    {
    }

    public Battery(Guid id, Guid operatorId, string name, Guid? tenantId = null)
        : base(id)
    {
        TenantId = tenantId;
        OperatorId = operatorId;
        SetName(name);
        IsActive = true;
    }

    public void SetName(string name)
    {
        Name = Check.NotNullOrWhiteSpace(name, nameof(name), OperatorConsts.MaxNameLength).Trim();
    }
}
