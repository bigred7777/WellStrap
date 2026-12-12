using System;
using Volo.Abp;
using Volo.Abp.Domain.Entities.Auditing;
using Volo.Abp.MultiTenancy;

namespace WellheadDynamics.WellStrap.Lists;

public class CompletionStatus : AuditedAggregateRoot<Guid>, IMultiTenant
{
    public Guid? TenantId { get; private set; }

    /// <summary>A short code, unique within the tenant.</summary>
    public string Code { get; private set; } = null!;

    public string Name { get; private set; } = null!;

    /// <summary>Wells in this status are expected to produce.</summary>
    public bool IsProducing { get; set; }

    public bool IncludeInAllocation { get; set; }

    public bool InjectionReportingRequired { get; set; }

    /// <summary>
    /// Whether someone who may only change a well's status, and not edit the well, may put a well in
    /// this status. On unless an administrator turns it off.
    /// </summary>
    public bool StatusOnlyMaySet { get; set; } = true;

    public bool IsActive { get; set; }

    public int SortOrder { get; set; }

    protected CompletionStatus()
    {
    }

    public CompletionStatus(Guid id, string code, string name, Guid? tenantId = null)
        : base(id)
    {
        TenantId = tenantId;
        SetCode(code);
        SetName(name);
        IsActive = true;
    }

    public void SetCode(string code)
    {
        Code = Check.NotNullOrWhiteSpace(code, nameof(code), ListConsts.MaxCodeLength).Trim().ToUpperInvariant();
    }

    public void SetName(string name)
    {
        Name = Check.NotNullOrWhiteSpace(name, nameof(name), ListConsts.MaxNameLength).Trim();
    }
}
