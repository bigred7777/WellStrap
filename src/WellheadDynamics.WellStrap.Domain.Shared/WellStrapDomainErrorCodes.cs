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
}
