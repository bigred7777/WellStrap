namespace WellheadDynamics.WellStrap.Production;

/// <summary>Whether a battery's production of one product was shared among its wells on a day, or why not.</summary>
public enum AllocationStatus
{
    Allocated = 1,

    /// <summary>The battery has no production figure for the day.</summary>
    NotGauged = 2,

    /// <summary>A well that should share has no test to share by.</summary>
    NoTest = 3,

    /// <summary>The battery made something and no well on it was producing.</summary>
    NoProducingWell = 4
}
