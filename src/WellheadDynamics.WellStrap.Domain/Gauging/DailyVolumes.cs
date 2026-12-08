using System;
using Volo.Abp.Domain.Entities;
using Volo.Abp.MultiTenancy;

namespace WellheadDynamics.WellStrap.Gauging;

// The stored results of gauging. Nobody types these: GaugingCalculator writes them from the entries,
// and rebuilding them from the entries must always give the same rows.

/// <summary>What a tank held at the end of a day: measured on a gauged day, estimated on a day missed between two gauges.</summary>
public class TankDailyVolume : BasicAggregateRoot<Guid>, IMultiTenant
{
    public Guid? TenantId { get; private set; }
    public Guid TankId { get; private set; }
    public Guid BatteryId { get; private set; }
    public DateOnly Date { get; private set; }

    /// <summary>Barrels in the tank, water in the oil included.</summary>
    public decimal Volume { get; private set; }

    public decimal WaterInOil { get; private set; }
    public bool IsEstimated { get; private set; }

    /// <summary>On a gauged day, how many days the gauge spans since the gauge before it.</summary>
    public int DaysCovered { get; private set; }

    protected TankDailyVolume()
    {
    }

    internal TankDailyVolume(Guid id, Guid batteryId, TankDay day, Guid? tenantId)
        : base(id)
    {
        TenantId = tenantId;
        TankId = day.TankId;
        BatteryId = batteryId;
        Date = day.Date;
        Set(day);
    }

    internal TankDay ToDay() => new(TankId, Date, Volume, WaterInOil, IsEstimated, DaysCovered);

    internal void Set(TankDay day)
    {
        Volume = day.Volume;
        WaterInOil = day.WaterInOil;
        IsEstimated = day.IsEstimated;
        DaysCovered = day.DaysCovered;
    }
}

/// <summary>What passed through a meter on a day.</summary>
public class MeterDailyVolume : BasicAggregateRoot<Guid>, IMultiTenant
{
    public Guid? TenantId { get; private set; }
    public Guid MeterId { get; private set; }
    public Guid BatteryId { get; private set; }
    public DateOnly Date { get; private set; }
    public decimal Volume { get; private set; }
    public bool IsEstimated { get; private set; }

    /// <summary>On a read day, how many days the reading spans since the reading before it.</summary>
    public int DaysCovered { get; private set; }

    protected MeterDailyVolume()
    {
    }

    internal MeterDailyVolume(Guid id, Guid batteryId, MeterDay day, Guid? tenantId)
        : base(id)
    {
        TenantId = tenantId;
        MeterId = day.MeterId;
        BatteryId = batteryId;
        Date = day.Date;
        Set(day);
    }

    internal MeterDay ToDay() => new(MeterId, Date, Volume, IsEstimated, DaysCovered);

    internal void Set(MeterDay day)
    {
        Volume = day.Volume;
        IsEstimated = day.IsEstimated;
        DaysCovered = day.DaysCovered;
    }
}

/// <summary>A battery's oil, water and gas for a day, each kept with the parts it is the sum of.</summary>
public class BatteryDailyProduction : BasicAggregateRoot<Guid>, IMultiTenant
{
    public Guid? TenantId { get; private set; }
    public Guid BatteryId { get; private set; }
    public DateOnly Date { get; private set; }

    public decimal Oil { get; private set; }
    public decimal Water { get; private set; }
    public decimal Gas { get; private set; }

    public decimal OilStock { get; private set; }
    public decimal OilPreviousStock { get; private set; }
    public decimal OilMeters { get; private set; }
    public decimal OilTickets { get; private set; }
    public decimal OilDirect { get; private set; }

    public decimal WaterStock { get; private set; }
    public decimal WaterPreviousStock { get; private set; }
    public decimal WaterMeters { get; private set; }
    public decimal WaterTickets { get; private set; }
    public decimal WaterDirect { get; private set; }

    public decimal GasMeters { get; private set; }
    public decimal GasDirect { get; private set; }

    public bool IsOilEstimated { get; private set; }
    public bool IsWaterEstimated { get; private set; }
    public bool IsGasEstimated { get; private set; }

    protected BatteryDailyProduction()
    {
    }

    internal BatteryDailyProduction(Guid id, Guid batteryId, BatteryDay day, Guid? tenantId)
        : base(id)
    {
        TenantId = tenantId;
        BatteryId = batteryId;
        Date = day.Date;
        Set(day);
    }

    internal BatteryDay ToDay() => new(
        Date,
        new ProductParts(OilStock, OilPreviousStock, OilMeters, OilTickets, OilDirect),
        new ProductParts(WaterStock, WaterPreviousStock, WaterMeters, WaterTickets, WaterDirect),
        GasMeters, GasDirect, IsOilEstimated, IsWaterEstimated, IsGasEstimated);

    internal void Set(BatteryDay day)
    {
        Oil = day.Oil.Total;
        Water = day.Water.Total;
        Gas = day.GasMeters + day.GasDirect;
        OilStock = day.Oil.Stock;
        OilPreviousStock = day.Oil.PreviousStock;
        OilMeters = day.Oil.Meters;
        OilTickets = day.Oil.Tickets;
        OilDirect = day.Oil.Direct;
        WaterStock = day.Water.Stock;
        WaterPreviousStock = day.Water.PreviousStock;
        WaterMeters = day.Water.Meters;
        WaterTickets = day.Water.Tickets;
        WaterDirect = day.Water.Direct;
        GasMeters = day.GasMeters;
        GasDirect = day.GasDirect;
        IsOilEstimated = day.IsOilEstimated;
        IsWaterEstimated = day.IsWaterEstimated;
        IsGasEstimated = day.IsGasEstimated;
    }
}

/// <summary>A tank's day as the calculator works it out, before it is stored.</summary>
public record TankDay(Guid TankId, DateOnly Date, decimal Volume, decimal WaterInOil, bool IsEstimated, int DaysCovered);

/// <summary>A meter's day as the calculator works it out, before it is stored.</summary>
public record MeterDay(Guid MeterId, DateOnly Date, decimal Volume, bool IsEstimated, int DaysCovered);

/// <summary>A battery's day as the calculator works it out, before it is stored.</summary>
public record BatteryDay(
    DateOnly Date, ProductParts Oil, ProductParts Water, decimal GasMeters, decimal GasDirect,
    bool IsOilEstimated, bool IsWaterEstimated, bool IsGasEstimated);
