using System;
using System.Collections.Generic;

namespace WellheadDynamics.WellStrap.DemoData;

/// <summary>A demo well as the tenant has it, for planning a drilling job: its first wellbore, how deep that is, and when the well first had a status.</summary>
public record DemoDrillingWell(Guid WellId, Guid WellboreId, string LeaseName, string WellNumber, decimal? TotalDepth, int Wellbores, DateOnly FirstProduction);

public record DemoDrillingPlan(List<DemoDrillingJob> Jobs);

public record DemoDrillingJob(
    Guid WellId, Guid WellboreId, string Summary, string Contractor, string Rig, string Supervisor, decimal ProposedDepth, string AfeNumber, decimal AfeAmount,
    DateOnly Spud, DateOnly TotalDepthDate, List<DemoDrillingDay> Days, List<DemoDrillingBit> Bits);

public record DemoDrillingDay(
    DateOnly Date, decimal Depth, string PresentOperations, string Summary, string MudType, decimal MudWeight, int Viscosity,
    List<DemoLogLine> Lines, List<DemoBitRun> Runs, List<DemoDrillingCost> Costs);

/// <summary>A line of a day's time log: when it ended, on a day that starts at 6:00.</summary>
public record DemoLogLine(TimeOnly To, string Operation, string Description, decimal? Depth = null);

public record DemoDrillingBit(int Number, decimal Size, string Make, string Type, string SerialNumber, decimal DepthIn, decimal DepthOut);

public record DemoBitRun(int BitNumber, decimal Hours, decimal Feet, decimal WeightOnBit, int RotaryRpm);

/// <summary>A cost line. <paramref name="FromContractor"/> marks the rig contractor's own charge.</summary>
public record DemoDrillingCost(string Item, decimal Amount, bool FromContractor = false);
