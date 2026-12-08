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
}
