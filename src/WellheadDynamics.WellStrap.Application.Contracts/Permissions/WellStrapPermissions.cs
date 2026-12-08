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

    /// <summary>Tenant side. See operators, leases, wells, batteries and lists.</summary>
    public static class Wells
    {
        public const string Default = GroupName + ".Wells";
        public const string Edit = Default + ".Edit";
        public const string Delete = Default + ".Delete";
    }

    /// <summary>Tenant side. Manage operators, leases, batteries and lists.</summary>
    public const string Setup = GroupName + ".Setup";

    /// <summary>Tenant side. Load demo data into the tenant.</summary>
    public const string DemoData = GroupName + ".DemoData";
}
