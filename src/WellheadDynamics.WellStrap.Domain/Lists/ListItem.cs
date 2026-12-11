using System;
using Volo.Abp;
using Volo.Abp.Domain.Entities.Auditing;
using Volo.Abp.MultiTenancy;

namespace WellheadDynamics.WellStrap.Lists;

/// <summary>One entry of a name-only list (a field, a foreman, a route and so on).</summary>
public class ListItem : AuditedAggregateRoot<Guid>, IMultiTenant
{
    public Guid? TenantId { get; private set; }

    public ListKind Kind { get; private set; }

    public string Name { get; private set; } = null!;

    public bool IsActive { get; set; }

    public int SortOrder { get; set; }

    /// <summary>The disposition code oil is reported under: for a meter type's oil meters, or a run ticket disposition's tickets.</summary>
    public Guid? OilDispositionCodeId { get; set; }

    /// <summary>The disposition code a meter type's gas meters are reported under.</summary>
    public Guid? GasDispositionCodeId { get; set; }

    protected ListItem()
    {
    }

    public ListItem(Guid id, ListKind kind, string name, Guid? tenantId = null)
        : base(id)
    {
        TenantId = tenantId;
        Kind = kind;
        SetName(name);
        IsActive = true;
    }

    public void SetName(string name)
    {
        Name = Check.NotNullOrWhiteSpace(name, nameof(name), ListConsts.MaxNameLength).Trim();
    }
}
