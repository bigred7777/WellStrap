namespace WellheadDynamics.WellStrap.Regulatory;

public enum DispositionProduct
{
    Oil = 1,
    Gas = 2
}

public static class RegulatoryConsts
{
    public const int MaxCodeLength = 4;
    public const int MaxCodeNameLength = 60;
    public const int MaxDistrictLength = 10;
    public const int MaxPermitLength = 20;
}
