namespace WellheadDynamics.WellStrap.Drilling;

/// <summary>How a drilling job's costs are grouped: what is used up or kept, while drilling or completing.</summary>
public enum DrillingClass
{
    IntangibleDrilling = 1,
    TangibleDrilling = 2,
    IntangibleCompletion = 3,
    TangibleCompletion = 4
}

public static class DrillingConsts
{
    public const int MaxOperationNameLength = 60;
    public const int MaxOperationCodeLength = 10;
    public const int MaxRigLength = 40;
    public const int MaxSupervisorLength = 80;
    public const int MaxPresentOperationsLength = 255;
    public const int MaxMudTypeLength = 40;
    public const int MaxCommentsLength = 4000;
    public const int MaxDescriptionLength = 255;
    public const int MaxBitTextLength = 40;
    public const int MaxBitCommentsLength = 255;

    public const decimal MaxDepth = 40000m;
    public const decimal MaxMudWeight = 25m;
    public const decimal MaxViscosity = 300m;
    public const decimal MaxRheology = 200m;
    public const decimal MaxWaterLoss = 100m;
    public const decimal MaxChlorides = 300000m;
    public const decimal MaxSolids = 100m;
    public const int MaxBitNumber = 99;
    public const decimal MaxBitSize = 40m;
    public const decimal MaxRunHours = 24m;
    public const decimal MaxRunFeet = 10000m;
    public const decimal MaxWeightOnBit = 200m;
    public const int MaxRpm = 1000;
}
