namespace WellheadDynamics.WellStrap.Wells;

/// <summary>Where on a well an event happened.</summary>
public enum WellEventCategory
{
    Subsurface = 1,
    Surface = 2,
    Other = 3,

    /// <summary>A drilling job: no down time, and a daily drilling report for each day.</summary>
    Drilling = 4
}

public static class WellEventConsts
{
    public const int MaxSummaryLength = 120;
    public const int MaxContractorLength = 80;
    public const int MaxFailureLength = 120;
}
