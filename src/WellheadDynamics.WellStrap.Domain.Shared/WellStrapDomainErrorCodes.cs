namespace WellheadDynamics.WellStrap;

public static class WellStrapDomainErrorCodes
{
    public static class Tenant
    {
        public const string ConnectionStringRequired = "WellStrap:Tenant:ConnectionStringRequired";
        public const string ConnectionStringNotAllowed = "WellStrap:Tenant:ConnectionStringNotAllowed";
        public const string ConnectionFailed = "WellStrap:Tenant:ConnectionFailed";
        public const string ProvisioningFailed = "WellStrap:Tenant:ProvisioningFailed";
    }

    public static class Lists
    {
        public const string DuplicateName = "WellStrap:Lists:DuplicateName";
        public const string DuplicateCode = "WellStrap:Lists:DuplicateCode";
        public const string InUse = "WellStrap:Lists:InUse";
    }

    public static class Operators
    {
        public const string DuplicateName = "WellStrap:Operators:DuplicateName";
        public const string HasLeasesOrBatteries = "WellStrap:Operators:HasLeasesOrBatteries";
    }

    public static class Leases
    {
        public const string DuplicateName = "WellStrap:Leases:DuplicateName";
        public const string HasWells = "WellStrap:Leases:HasWells";
    }

    public static class Batteries
    {
        public const string DuplicateName = "WellStrap:Batteries:DuplicateName";
        public const string InUse = "WellStrap:Batteries:InUse";
    }
}
