namespace WellheadDynamics.WellStrap.Gauging;

/// <summary>What a tank holds. Other (chemical and the like) is gauged but counts toward nothing.</summary>
public enum TankProduct
{
    Oil = 1,
    Water = 2,
    Other = 3
}

/// <summary>What a meter measures. Other (CO2, power) is read but counts toward nothing.</summary>
public enum MeterProduct
{
    Oil = 1,
    Water = 2,
    Gas = 3,
    Other = 4
}

/// <summary>How a meter's volume enters its battery's daily production.</summary>
public enum MeterCounts
{
    /// <summary>Added to the battery's production.</summary>
    Counted = 1,

    /// <summary>Taken off the battery's production.</summary>
    Deducted = 2,

    NotCounted = 3
}

/// <summary>How far a battery's entries for a day have got.</summary>
public enum DayState
{
    NotStarted = 0,
    Partial = 1,
    Done = 2
}

/// <summary>What is put into an injection well. Water and other are measured in barrels, gas and CO2 in MCF.</summary>
public enum InjectionProduct
{
    Water = 1,
    Gas = 2,
    CarbonDioxide = 3,
    Other = 4
}
