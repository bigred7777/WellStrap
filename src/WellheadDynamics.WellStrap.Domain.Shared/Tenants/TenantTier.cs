namespace WellheadDynamics.WellStrap.Tenants;

/// <summary>Where a tenant's data lives. Fixed when the tenant is created.</summary>
public enum TenantTier
{
    /// <summary>The tenant's data is in the central database beside other tenants.</summary>
    Shared = 0,

    /// <summary>The tenant's data is in its own database.</summary>
    Dedicated = 1
}
