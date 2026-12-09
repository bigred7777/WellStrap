namespace WellheadDynamics.WellStrap.Wells;

/// <summary>What kind of directional survey it is. An inclination-only survey measures no direction; a plan is not a measurement at all.</summary>
public enum SurveyType
{
    Mwd = 1,
    Gyro = 2,
    InclinationOnly = 3,
    Plan = 4,
    Other = 5
}

/// <summary>Which north a survey's azimuths are measured from. Kept as a label; nothing is converted.</summary>
public enum AzimuthReference
{
    Unknown = 0,
    TrueNorth = 1,
    GridNorth = 2,
    MagneticNorth = 3
}

public static class SurveyConsts
{
    public const int MaxCompanyLength = 100;
}
