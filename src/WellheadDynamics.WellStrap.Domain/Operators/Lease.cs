using System;
using Volo.Abp;
using Volo.Abp.Domain.Entities.Auditing;
using Volo.Abp.MultiTenancy;

namespace WellheadDynamics.WellStrap.Operators;

public class Lease : FullAuditedAggregateRoot<Guid>, IMultiTenant
{
    public Guid? TenantId { get; private set; }

    public Guid OperatorId { get; private set; }

    public string Name { get; private set; } = null!;

    public string? OfficialName { get; set; }

    public string? RegulatoryId { get; set; }

    /// <summary>The regulator's district the lease is in, as the monthly statement groups leases.</summary>
    public string? RegulatoryDistrict { get; set; }

    public string? CompanyLeaseId { get; set; }

    public string? Comments { get; set; }

    protected Lease()
    {
    }

    public Lease(Guid id, Guid operatorId, string name, Guid? tenantId = null)
        : base(id)
    {
        TenantId = tenantId;
        OperatorId = operatorId;
        SetName(name);
    }

    public void SetName(string name)
    {
        Name = Check.NotNullOrWhiteSpace(name, nameof(name), OperatorConsts.MaxNameLength).Trim();
    }

    public void MoveTo(Guid operatorId)
    {
        OperatorId = operatorId;
    }
}
