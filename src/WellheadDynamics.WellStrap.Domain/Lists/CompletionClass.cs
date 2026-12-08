using System;
using Volo.Abp;
using Volo.Abp.Domain.Entities.Auditing;
using Volo.Abp.MultiTenancy;

namespace WellheadDynamics.WellStrap.Lists;

public class CompletionClass : AuditedAggregateRoot<Guid>, IMultiTenant
{
    public Guid? TenantId { get; private set; }

    /// <summary>A short code, unique within the tenant.</summary>
    public string Code { get; private set; } = null!;

    public string Name { get; private set; } = null!;

    public bool IsProducing { get; set; }

    public bool IsInjection { get; set; }

    public bool IsActive { get; set; }

    public int SortOrder { get; set; }

    protected CompletionClass()
    {
    }

    public CompletionClass(Guid id, string code, string name, Guid? tenantId = null)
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
