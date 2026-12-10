namespace WellheadDynamics.WellStrap.JobCosts;

public static class JobCostConsts
{
    public const int MaxNameLength = 80;
    public const int MaxCodeLength = 20;
    public const int MaxShortLength = 30;
    public const int MaxAfeNumberLength = 30;

    /// <summary>The largest amount a cost line or an AFE may be, either way.</summary>
    public const decimal MaxAmount = 9_999_999.99m;
}
