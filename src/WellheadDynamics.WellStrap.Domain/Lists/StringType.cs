using System;
using Volo.Abp;
using Volo.Abp.Domain.Entities.Auditing;
using Volo.Abp.MultiTenancy;
using WellheadDynamics.WellStrap.Wells;

namespace WellheadDynamics.WellStrap.Lists;

/// <summary>A named kind of string, such as "Surface casing" or "Tubing".</summary>
public class StringType : AuditedAggregateRoot<Guid>, IMultiTenant
{
    public Guid? TenantId { get; private set; }

    public string Code { get; private set; } = null!;

    public string Name { get; private set; } = null!;

    public StringKind Kind { get; set; }

    public bool IsActive { get; set; }

    /// <summary>Outermost first: conductor before surface before production.</summary>
    public int SortOrder { get; set; }

    protected StringType()
    {
    }

    public StringType(Guid id, string code, string name, StringKind kind, Guid? tenantId = null)
        : base(id)
    {
        TenantId = tenantId;
        SetCode(code);
        SetName(name);
        Kind = kind;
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
