using System;
using Volo.Abp;
using Volo.Abp.Domain.Entities.Auditing;
using Volo.Abp.MultiTenancy;

namespace WellheadDynamics.WellStrap.Drilling;

/// <summary>What a rig's hours go on: one entry of the list a time-log line chooses from.</summary>
public class DrillingOperation : AuditedAggregateRoot<Guid>, IMultiTenant
{
    public Guid? TenantId { get; private set; }
    public string Name { get; private set; } = null!;
    public string? Code { get; private set; }
    public bool IsActive { get; set; }
    public int SortOrder { get; set; }

    protected DrillingOperation()
    {
    }

    public DrillingOperation(Guid id, string name, string? code, Guid? tenantId)
        : base(id)
    {
        TenantId = tenantId;
        IsActive = true;
        Set(name, code);
    }

    public void Set(string name, string? code)
    {
        Name = Check.NotNullOrWhiteSpace(name?.Trim(), nameof(name), DrillingConsts.MaxOperationNameLength);
        Code = code.IsNullOrWhiteSpace() ? null : Check.Length(code!.Trim(), nameof(code), DrillingConsts.MaxOperationCodeLength);
    }
}
