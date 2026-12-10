using System;
using Volo.Abp.Domain.Entities;
using Volo.Abp.MultiTenancy;

namespace WellheadDynamics.WellStrap.Production;

/// <summary>What one completion was allocated on one day, as a value.</summary>
public record WellDay(
    Guid CompletionId, Guid BatteryId, DateOnly Date, decimal? Oil, decimal? Water, decimal? Gas,
    decimal? OilShare, decimal? WaterShare, decimal? GasShare,
    DateOnly? TestDate, decimal? TestOilRate, decimal? TestWaterRate, decimal? TestGasRate, bool IsProducing, decimal HoursDown = 0);

/// <summary>How one battery's day was allocated, as a value.</summary>
public record BatteryAllocation(
    DateOnly Date, decimal Oil, decimal Water, decimal Gas, AllocationStatus OilStatus, AllocationStatus WaterStatus, AllocationStatus GasStatus,
    int Participants, int Producing, int LackingTest, decimal OilTestTotal, decimal WaterTestTotal, decimal GasTestTotal);

/// <summary>
/// A completion's share of its battery's production on one day. Worked out by the allocation
/// calculator and never edited. A volume is empty when that product could not be allocated that day.
/// </summary>
public class WellDailyAllocation : BasicAggregateRoot<Guid>, IMultiTenant
{
    public Guid? TenantId { get; private set; }
    public Guid CompletionId { get; private set; }

    /// <summary>The battery the completion flowed to on the day.</summary>
    public Guid BatteryId { get; private set; }

    public DateOnly Date { get; private set; }
    public decimal? Oil { get; private set; }
    public decimal? Water { get; private set; }
    public decimal? Gas { get; private set; }
    public decimal? OilShare { get; private set; }
    public decimal? WaterShare { get; private set; }
    public decimal? GasShare { get; private set; }

    /// <summary>The test the completion shared by, when it had one.</summary>
    public DateOnly? TestDate { get; private set; }

    public decimal? TestOilRate { get; private set; }
    public decimal? TestWaterRate { get; private set; }
    public decimal? TestGasRate { get; private set; }

    /// <summary>Whether its status on the day was a producing one.</summary>
    public bool IsProducing { get; private set; }

    /// <summary>How much of the day the well was down, from its events: 0 to 24, to the hundredth of an hour.</summary>
    public decimal HoursDown { get; private set; }

    protected WellDailyAllocation()
    {
    }

    internal WellDailyAllocation(Guid id, WellDay day, Guid? tenantId)
        : base(id)
    {
        TenantId = tenantId;
        CompletionId = day.CompletionId;
        Date = day.Date;
        Set(day);
    }

    internal WellDay ToDay() => new(
        CompletionId, BatteryId, Date, Oil, Water, Gas, OilShare, WaterShare, GasShare, TestDate, TestOilRate, TestWaterRate,
        TestGasRate, IsProducing, HoursDown);

    internal void Set(WellDay day)
    {
        BatteryId = day.BatteryId;
        Oil = day.Oil;
        Water = day.Water;
        Gas = day.Gas;
        OilShare = day.OilShare;
        WaterShare = day.WaterShare;
        GasShare = day.GasShare;
        TestDate = day.TestDate;
        TestOilRate = day.TestOilRate;
        TestWaterRate = day.TestWaterRate;
        TestGasRate = day.TestGasRate;
        IsProducing = day.IsProducing;
        HoursDown = day.HoursDown;
    }
}

/// <summary>
/// How a battery's day was allocated: for each product whether it was, or why not, and the figures
/// behind that. One for every day the battery has a production figure.
/// </summary>
public class BatteryAllocationDay : BasicAggregateRoot<Guid>, IMultiTenant
{
    public Guid? TenantId { get; private set; }
    public Guid BatteryId { get; private set; }
    public DateOnly Date { get; private set; }

    /// <summary>The battery's figures the day was shared out of, so a later change to them can be told.</summary>
    public decimal Oil { get; private set; }

    public decimal Water { get; private set; }
    public decimal Gas { get; private set; }
    public AllocationStatus OilStatus { get; private set; }
    public AllocationStatus WaterStatus { get; private set; }
    public AllocationStatus GasStatus { get; private set; }

    /// <summary>Completions taking part that day.</summary>
    public int Participants { get; private set; }

    /// <summary>How many of them were producing.</summary>
    public int Producing { get; private set; }

    /// <summary>How many had no test, when that stopped a product being allocated.</summary>
    public int LackingTest { get; private set; }

    /// <summary>The sum of the rates the wells shared by, to set beside what the battery made.</summary>
    public decimal OilTestTotal { get; private set; }

    public decimal WaterTestTotal { get; private set; }
    public decimal GasTestTotal { get; private set; }

    protected BatteryAllocationDay()
    {
    }

    internal BatteryAllocationDay(Guid id, Guid batteryId, BatteryAllocation day, Guid? tenantId)
        : base(id)
    {
        TenantId = tenantId;
        BatteryId = batteryId;
        Date = day.Date;
        Set(day);
    }

    internal BatteryAllocation ToDay() => new(
        Date, Oil, Water, Gas, OilStatus, WaterStatus, GasStatus, Participants, Producing, LackingTest, OilTestTotal, WaterTestTotal,
        GasTestTotal);

    internal void Set(BatteryAllocation day)
    {
        Oil = day.Oil;
        Water = day.Water;
        Gas = day.Gas;
        OilStatus = day.OilStatus;
        WaterStatus = day.WaterStatus;
        GasStatus = day.GasStatus;
        Participants = day.Participants;
        Producing = day.Producing;
        LackingTest = day.LackingTest;
        OilTestTotal = day.OilTestTotal;
        WaterTestTotal = day.WaterTestTotal;
        GasTestTotal = day.GasTestTotal;
    }
}
