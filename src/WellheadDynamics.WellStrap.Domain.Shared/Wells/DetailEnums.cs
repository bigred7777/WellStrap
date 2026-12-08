namespace WellheadDynamics.WellStrap.Wells;

public enum CementStageKind
{
    Lead = 1,
    Tail = 2
}

public enum FluidLevelKind
{
    /// <summary>Measured while the well was producing.</summary>
    Producing = 1,

    /// <summary>Measured with the well shut in.</summary>
    Static = 2
}
