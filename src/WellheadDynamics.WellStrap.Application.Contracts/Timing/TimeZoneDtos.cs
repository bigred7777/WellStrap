using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Threading.Tasks;
using Volo.Abp.Application.Services;
using Volo.Abp.Timing;

namespace WellheadDynamics.WellStrap.Timing;

/// <summary>A tenant's time zone and what its clock says. On the host side, and for a tenant with none set, the server's.</summary>
public class TimeZoneDto
{
    /// <summary>The zone's IANA name, such as "America/Chicago".</summary>
    public string Zone { get; set; } = "";

    /// <summary>"Central (Chicago)" for a usual zone; otherwise the name.</summary>
    public string Display { get; set; } = "";

    /// <summary>False when the tenant has set none and runs on the server's.</summary>
    public bool IsSet { get; set; }

    /// <summary>The wall-clock time there now, with no zone.</summary>
    [DisableDateTimeNormalization]
    public DateTime Now { get; set; }

    public DateOnly Today { get; set; }

    /// <summary>"CST" or "CDT"; for a zone that is not a usual one, its distance from UTC.</summary>
    public string ShortName { get; set; } = "";
}

public class ZoneChoiceDto
{
    public string Name { get; set; } = "";
    public string Display { get; set; } = "";
}

public class TimeZoneChoicesDto
{
    /// <summary>The zones offered by name, in the order they are offered.</summary>
    public List<ZoneChoiceDto> Usual { get; set; } = new();

    /// <summary>Every zone the server knows, by IANA name, in order.</summary>
    public List<string> All { get; set; } = new();

    /// <summary>The server's own zone, which a tenant with none set runs on.</summary>
    public string Server { get; set; } = "";
}

public class SetTimeZoneDto
{
    [Required]
    [StringLength(64)]
    public string Zone { get; set; } = "";
}

public interface ITimeZoneAppService : IApplicationService
{
    Task<TimeZoneDto> GetAsync();

    Task<TimeZoneChoicesDto> GetChoicesAsync();

    /// <summary>Sets the tenant's zone. No date or time already entered is changed by it.</summary>
    Task<TimeZoneDto> UpdateAsync(SetTimeZoneDto input);
}
