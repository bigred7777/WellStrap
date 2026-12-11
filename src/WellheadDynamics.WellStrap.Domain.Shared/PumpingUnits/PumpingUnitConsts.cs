using System;

namespace WellheadDynamics.WellStrap.PumpingUnits;

/// <summary>What a person saw of a part. A part nobody looked at is not checked, which is not the same as good.</summary>
public enum PartGrade
{
    NotChecked = 0,
    Good = 1,
    Fair = 2,
    Poor = 3
}

/// <summary>The twelve parts an inspection grades, in the order they are shown and stored.</summary>
public enum PumpingUnitPart
{
    Brake = 0,
    Base = 1,
    Structure = 2,
    Alignment = 3,
    Bridle = 4,
    SaddleBearing = 5,
    TailBearing = 6,
    WristPins = 7,
    GearboxSeals = 8,
    GearboxOil = 9,
    Belts = 10,
    Guards = 11
}

/// <summary>As seen with the wellhead to the right.</summary>
public enum UnitRotation
{
    Clockwise = 1,
    CounterClockwise = 2
}

public enum Counterbalance
{
    Crank = 1,
    Beam = 2,
    Air = 3
}

public enum MotorKind
{
    Electric = 1,
    GasEngine = 2
}

public enum RunningMode
{
    Hand = 1,
    Off = 2,
    Auto = 3
}

public static class PumpingUnitConsts
{
    public const int PartCount = 12;

    /// <summary>A counterweight line for each crank position: lead left, lead right, lag left, lag right.</summary>
    public const int CounterweightCount = 4;

    public const int MaxStrokes = 6;
    public const int MaxStrokeInches = 400;
    public const int MaxNameLength = 60;
    public const int MaxDesignationLength = 40;
    public const int MaxSerialLength = 40;
    public const int MaxWeightLength = 40;
    public const int MaxCommentsLength = 1000;
    public const int MinIntervalMonths = 1;
    public const int MaxIntervalMonths = 60;
    public const int DefaultIntervalMonths = 12;

    public static string PartName(PumpingUnitPart part) => part switch
    {
        PumpingUnitPart.Brake => "Brake",
        PumpingUnitPart.Base => "Base and tie-downs",
        PumpingUnitPart.Structure => "Structure and bolts",
        PumpingUnitPart.Alignment => "Alignment and level",
        PumpingUnitPart.Bridle => "Bridle and polished rod",
        PumpingUnitPart.SaddleBearing => "Saddle bearing",
        PumpingUnitPart.TailBearing => "Tail bearing",
        PumpingUnitPart.WristPins => "Wrist pins",
        PumpingUnitPart.GearboxSeals => "Gearbox seals",
        PumpingUnitPart.GearboxOil => "Gearbox oil",
        PumpingUnitPart.Belts => "Belts and sheaves",
        PumpingUnitPart.Guards => "Guards and ladder",
        _ => throw new ArgumentOutOfRangeException(nameof(part))
    };
}
