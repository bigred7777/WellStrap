namespace WellheadDynamics.WellStrap.Settings;

public static class WellStrapSettings
{
    private const string Prefix = "WellStrap";

    /// <summary>"true" once a tenant has been given its starter roles, so they are offered only once.</summary>
    public const string StarterRolesOffered = Prefix + ".StarterRolesOffered";

    /// <summary>"true" once a tenant has been given its starting event reasons and statuses, so they are offered only once.</summary>
    public const string EventListsOffered = Prefix + ".EventListsOffered";

    /// <summary>"true" once a tenant has been given its starting expense items, so they are offered only once.</summary>
    public const string ExpenseItemsOffered = Prefix + ".ExpenseItemsOffered";

    /// <summary>"true" once a tenant has been given its starting drilling operations.</summary>
    public const string DrillingOperationsOffered = Prefix + ".DrillingOperationsOffered";
}
