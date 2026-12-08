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
        public const string KindNotAllowed = "WellStrap:Lists:KindNotAllowed";
        public const string KindInUse = "WellStrap:Lists:KindInUse";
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

    public static class Wells
    {
        public const string InvalidApiNumber = "WellStrap:Wells:InvalidApiNumber";
        public const string InvalidState = "WellStrap:Wells:InvalidState";
        public const string DuplicateWellNumber = "WellStrap:Wells:DuplicateWellNumber";
        public const string DuplicateApiNumber = "WellStrap:Wells:DuplicateApiNumber";
        public const string LeaseNotFound = "WellStrap:Wells:LeaseNotFound";
        public const string LastWellbore = "WellStrap:Wells:LastWellbore";
        public const string CoordinatesIncomplete = "WellStrap:Wells:CoordinatesIncomplete";
        public const string CoordinatesOutOfRange = "WellStrap:Wells:CoordinatesOutOfRange";
        public const string PlugBackBelowTotalDepth = "WellStrap:Wells:PlugBackBelowTotalDepth";
        public const string UnknownSortField = "WellStrap:Wells:UnknownSortField";
        public const string UnknownWellGroup = "WellStrap:Wells:UnknownWellGroup";
    }

    public static class Completions
    {
        public const string DuplicateEffectiveDate = "WellStrap:Completions:DuplicateEffectiveDate";
        public const string FutureEffectiveDate = "WellStrap:Completions:FutureEffectiveDate";
        public const string LastAssignment = "WellStrap:Completions:LastAssignment";
        public const string LastCompletion = "WellStrap:Completions:LastCompletion";
        public const string UnknownReference = "WellStrap:Completions:UnknownReference";
        public const string InactiveReference = "WellStrap:Completions:InactiveReference";
        public const string WrongListKind = "WellStrap:Completions:WrongListKind";
        public const string InterestOutOfRange = "WellStrap:Completions:InterestOutOfRange";
    }

    public static class DemoData
    {
        public const string TenantNotEmpty = "WellStrap:DemoData:TenantNotEmpty";
        public const string AlreadyRunning = "WellStrap:DemoData:AlreadyRunning";
    }
}
