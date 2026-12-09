namespace WellheadDynamics.WellStrap.Access;

/// <summary>What a limited user can be assigned: each reaches the wells and batteries that belong to it today.</summary>
public enum AccessKind
{
    Operator = 1,
    Lease = 2,
    Route = 3,
    Battery = 4,
    Foreman = 5,
    Superintendent = 6
}
