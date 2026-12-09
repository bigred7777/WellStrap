namespace WellheadDynamics.WellStrap.Gauging;

public static class GaugingConsts
{
    public const int MaxNameLength = 64;
    public const int MaxCommentsLength = 2000;
    public const int MaxTicketNumberLength = 32;
    public const int MaxSealLength = 32;
    public const int MaxChokeLength = 16;

    /// <summary>The largest barrels or MCF a single figure can hold.</summary>
    public const decimal MaxVolume = 9_999_999_999.99m;

    /// <summary>The largest running total a meter can show.</summary>
    public const decimal MaxReading = 99_999_999_999_999.99m;

    public const decimal MaxBarrelsPerInch = 99_999.9999m;
}
