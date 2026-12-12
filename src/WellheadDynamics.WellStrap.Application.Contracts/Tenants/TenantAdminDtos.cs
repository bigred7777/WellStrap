using System;
using System.ComponentModel.DataAnnotations;

namespace WellheadDynamics.WellStrap.Tenants;

public class TenantAdminDto
{
    public Guid Id { get; set; }
    public string Name { get; set; } = "";
    public TenantTier Tier { get; set; }
    public bool IsActive { get; set; }

    /// <summary>The dedicated tenant's connection string with its password hidden. Empty for shared tenants.</summary>
    public string MaskedConnectionString { get; set; } = "";

    /// <summary>The tenant's time zone by IANA name; null when it has set none and runs on the server's.</summary>
    public string? TimeZone { get; set; }

    /// <summary>"Central (Chicago)" for a usual zone, otherwise the name; null with <see cref="TimeZone"/>.</summary>
    public string? TimeZoneDisplay { get; set; }

    /// <summary>The server's zone, which a tenant with none set runs on.</summary>
    public string ServerTimeZone { get; set; } = "";
}

public class CreateTenantDto
{
    /// <summary>Also the tenant's subdomain, so only lowercase letters, digits and hyphens are allowed.</summary>
    [Required]
    [StringLength(63)]
    [RegularExpression("^[a-z0-9]([a-z0-9-]*[a-z0-9])?$",
        ErrorMessage = "The name is also the tenant's web address, so use only lowercase letters, digits and hyphens.")]
    public string Name { get; set; } = "";

    public TenantTier Tier { get; set; }

    [Required]
    [EmailAddress]
    [StringLength(256)]
    public string AdminEmailAddress { get; set; } = "";

    [Required]
    [StringLength(128)]
    public string AdminPassword { get; set; } = "";

    [StringLength(1024)]
    public string? ConnectionString { get; set; }

    /// <summary>The tenant's time zone by IANA name. Left out, the tenant runs on the server's until one is set.</summary>
    [StringLength(64)]
    public string? TimeZone { get; set; }
}

public class TestConnectionDto
{
    [Required]
    [StringLength(1024)]
    public string ConnectionString { get; set; } = "";
}

public class UpdateConnectionStringDto
{
    [Required]
    [StringLength(1024)]
    public string ConnectionString { get; set; } = "";
}

public class ConnectionTestResultDto
{
    public bool Succeeded { get; set; }
    public string? Error { get; set; }
}
