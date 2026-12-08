using System;
using Volo.Abp;
using Volo.Abp.Domain.Entities.Auditing;
using Volo.Abp.MultiTenancy;

namespace WellheadDynamics.WellStrap.Gauging;

public record MeterValues(
    string Name,
    MeterProduct Product,
    MeterCounts Counts,
    Guid? MeterTypeId = null,
    bool IsActive = true,
    int SortOrder = 0,
    string? Comments = null);

/// <summary>A meter of a battery that holds a running total, read once a day.</summary>
public class Meter : FullAuditedAggregateRoot<Guid>, IMultiTenant
{
    public Guid? TenantId { get; private set; }

    public Guid BatteryId { get; private set; }

    public string Name { get; private set; } = null!;

    public MeterProduct Product { get; private set; }

    /// <summary>Whether the meter's volume is added to the battery's production, taken from it, or neither.</summary>
    public MeterCounts Counts { get; private set; }

    public Guid? MeterTypeId { get; private set; }

    /// <summary>An inactive meter is left off new entry sheets.</summary>
    public bool IsActive { get; private set; }

    public int SortOrder { get; private set; }

    public string? Comments { get; private set; }

    protected Meter()
    {
    }

    public Meter(Guid id, Guid batteryId, MeterValues values, Guid? tenantId = null)
        : base(id)
    {
        TenantId = tenantId;
        BatteryId = batteryId;
        Apply(values);
    }

    public void Apply(MeterValues values)
    {
        Name = Check.NotNullOrWhiteSpace(values.Name, nameof(values.Name), GaugingConsts.MaxNameLength).Trim();
        Product = values.Product;
        Counts = values.Counts;
        MeterTypeId = values.MeterTypeId;
        IsActive = values.IsActive;
        SortOrder = values.SortOrder;
        Comments = values.Comments.IsNullOrWhiteSpace() ? null : values.Comments!.Trim();
    }
}
