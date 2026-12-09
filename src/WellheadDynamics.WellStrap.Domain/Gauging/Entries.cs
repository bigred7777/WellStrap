using System;
using Volo.Abp.Domain.Entities.Auditing;
using Volo.Abp.MultiTenancy;

namespace WellheadDynamics.WellStrap.Gauging;

public record GaugeValues(
    decimal Height, decimal WaterInOil = 0, string? SealOff = null, string? SealOn = null, string? Comments = null);

/// <summary>The height of what is in a tank, read once on a day.</summary>
public class TankGauge : AuditedAggregateRoot<Guid>, IMultiTenant
{
    public Guid? TenantId { get; private set; }
    public Guid TankId { get; private set; }
    public Guid BatteryId { get; private set; }
    public DateOnly Date { get; private set; }

    /// <summary>Inches, to the quarter inch.</summary>
    public decimal Height { get; internal set; }

    /// <summary>Barrels of water lying under the oil. Oil tanks only.</summary>
    public decimal WaterInOil { get; internal set; }

    public string? SealOff { get; internal set; }
    public string? SealOn { get; internal set; }
    public string? Comments { get; internal set; }

    protected TankGauge()
    {
    }

    internal TankGauge(Guid id, Guid tankId, Guid batteryId, DateOnly date, Guid? tenantId)
        : base(id)
    {
        TenantId = tenantId;
        TankId = tankId;
        BatteryId = batteryId;
        Date = date;
    }
}

public record ReadingValues(decimal Reading, decimal Adjustment = 0, string? Comments = null);

/// <summary>The running total shown by a meter, read once on a day.</summary>
public class MeterReading : AuditedAggregateRoot<Guid>, IMultiTenant
{
    public Guid? TenantId { get; private set; }
    public Guid MeterId { get; private set; }
    public Guid BatteryId { get; private set; }
    public DateOnly Date { get; private set; }
    public decimal Reading { get; internal set; }

    /// <summary>Added to the day's volume: a correction, or the make-good when a meter is replaced or rolls over.</summary>
    public decimal Adjustment { get; internal set; }

    public string? Comments { get; internal set; }

    protected MeterReading()
    {
    }

    internal MeterReading(Guid id, Guid meterId, Guid batteryId, DateOnly date, Guid? tenantId)
        : base(id)
    {
        TenantId = tenantId;
        MeterId = meterId;
        BatteryId = batteryId;
        Date = date;
    }
}

public record TicketValues(
    string TicketNumber,
    decimal? OpeningHeight = null,
    decimal? ClosingHeight = null,
    decimal? Barrels = null,
    Guid? DispositionId = null,
    Guid? PurchaserTransporterId = null,
    decimal? BsAndW = null,
    decimal? Gravity = null,
    decimal? Temperature = null,
    string? SealOff = null,
    string? SealOn = null,
    TimeOnly? Time = null,
    string? Comments = null);

/// <summary>A load hauled from a tank, measured by gauging before and after or by the barrels on the ticket.</summary>
public class RunTicket : AuditedAggregateRoot<Guid>, IMultiTenant
{
    public Guid? TenantId { get; private set; }
    public Guid TankId { get; internal set; }
    public Guid BatteryId { get; private set; }
    public DateOnly Date { get; private set; }
    public string TicketNumber { get; internal set; } = null!;

    /// <summary>Inches, before the load.</summary>
    public decimal? OpeningHeight { get; internal set; }

    /// <summary>Inches, after the load.</summary>
    public decimal? ClosingHeight { get; internal set; }

    /// <summary>Gross barrels, when the ticket gives them instead of gauges.</summary>
    public decimal? Barrels { get; internal set; }

    public Guid? DispositionId { get; internal set; }
    public Guid? PurchaserTransporterId { get; internal set; }

    /// <summary>Basic sediment and water, percent.</summary>
    public decimal? BsAndW { get; internal set; }

    public decimal? Gravity { get; internal set; }

    /// <summary>Degrees Fahrenheit.</summary>
    public decimal? Temperature { get; internal set; }

    public string? SealOff { get; internal set; }
    public string? SealOn { get; internal set; }
    public TimeOnly? Time { get; internal set; }
    public string? Comments { get; internal set; }

    protected RunTicket()
    {
    }

    internal RunTicket(Guid id, Guid tankId, Guid batteryId, DateOnly date, Guid? tenantId)
        : base(id)
    {
        TenantId = tenantId;
        TankId = tankId;
        BatteryId = batteryId;
        Date = date;
    }
}

public record DirectValues(decimal Oil, decimal Water, decimal Gas, string? Comments = null);

/// <summary>
/// A day's oil, water and gas typed in for a battery: the whole figure for a battery with no tanks,
/// or a correction for one that has them.
/// </summary>
public class DirectEntry : AuditedAggregateRoot<Guid>, IMultiTenant
{
    public Guid? TenantId { get; private set; }
    public Guid BatteryId { get; private set; }
    public DateOnly Date { get; private set; }
    public decimal Oil { get; internal set; }
    public decimal Water { get; internal set; }
    public decimal Gas { get; internal set; }
    public string? Comments { get; internal set; }

    protected DirectEntry()
    {
    }

    internal DirectEntry(Guid id, Guid batteryId, DateOnly date, Guid? tenantId)
        : base(id)
    {
        TenantId = tenantId;
        BatteryId = batteryId;
        Date = date;
    }
}
