namespace WellheadDynamics.WellStrap.Permissions;

public static class WellStrapPermissions
{
    public const string GroupName = "WellStrap";

    /// <summary>Host side only.</summary>
    public static class Tenants
    {
        public const string Default = GroupName + ".Tenants";
        public const string Manage = Default + ".Manage";
    }
}
