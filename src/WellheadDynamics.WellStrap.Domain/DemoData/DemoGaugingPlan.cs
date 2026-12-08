using System;
using System.Collections.Generic;
using WellheadDynamics.WellStrap.Gauging;

namespace WellheadDynamics.WellStrap.DemoData;

/// <summary>What the gauging plan needs to know of a demo battery: its name and how many wells flow to it.</summary>
public record DemoBatteryInfo(string Name, int ActiveOilWells, int ActiveGasWells);

/// <summary>Tanks, meters and ninety days of entries for the demo batteries.</summary>
public record DemoGaugingPlan(List<string> MeterTypes, List<string> Haulers, List<DemoBatteryGauging> Batteries);

public record DemoBatteryGauging(
    string Name, List<DemoTank> Tanks, List<DemoMeter> Meters, List<DemoDirect> Directs, DateOnly? ClosedThrough);

public record DemoTank(
    string Name, TankProduct Product, decimal Capacity, decimal HeightInches, decimal BarrelsPerInch,
    List<DemoStrapTable> StrapTables, List<DemoGauge> Gauges, List<DemoTicket> Tickets);

public record DemoStrapTable(DateOnly EffectiveDate, List<StrapRow> Rows);

public record DemoGauge(DateOnly Date, decimal Height, decimal WaterInOil);

/// <summary>A load hauled: by opening and closing gauges, or by barrels.</summary>
public record DemoTicket(
    DateOnly Date, string Number, decimal? OpeningHeight, decimal? ClosingHeight, decimal? Barrels, string Disposition,
    string Hauler, decimal? BsAndW, decimal? Gravity, decimal? Temperature);

public record DemoMeter(string Name, MeterProduct Product, MeterCounts Counts, string Type, List<DemoReading> Readings);

public record DemoReading(DateOnly Date, decimal Reading, decimal Adjustment, string? Comments);

public record DemoDirect(DateOnly Date, decimal Oil, decimal Water, decimal Gas);
