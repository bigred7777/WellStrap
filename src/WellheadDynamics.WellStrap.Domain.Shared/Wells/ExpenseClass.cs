namespace WellheadDynamics.WellStrap.Wells;

/// <summary>How the cost of an event is budgeted.</summary>
public enum ExpenseClass
{
    /// <summary>Lease operating expense: keeping a well producing.</summary>
    LeaseOperating = 1,
    Workover = 2,
    Capital = 3
}
