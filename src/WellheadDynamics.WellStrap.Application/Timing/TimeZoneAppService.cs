using System;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Volo.Abp;
using Volo.Abp.Timing;
using WellheadDynamics.WellStrap.Permissions;

namespace WellheadDynamics.WellStrap.Timing;

/// <summary>
/// A tenant's time zone. Anyone signed in may read it, since every page that offers "today" needs it.
/// Changing it is Setup's, and changes no date or time already entered.
/// </summary>
[Authorize]
public class TimeZoneAppService : WellStrapAppService, ITimeZoneAppService
{
    private readonly ITimezoneProvider _zones;

    public TimeZoneAppService(ITimezoneProvider zones)
    {
        _zones = zones;
    }

    public async Task<TimeZoneDto> GetAsync() => ToDto(await TenantClock.NowAsync());

    public Task<TimeZoneChoicesDto> GetChoicesAsync() => Task.FromResult(new TimeZoneChoicesDto
    {
        Usual = ZoneRules.Usual.Select(x => new ZoneChoiceDto { Name = x.Name, Display = x.Display }).ToList(),
        // Only the names this server can turn into a zone: a name it could not use must not be offered.
        All = _zones.GetIanaTimezones().Select(x => x.Value).Concat(ZoneRules.Usual.Select(x => x.Name))
            .Where(x => TenantClock.Find(x) != null).Distinct().OrderBy(x => x, StringComparer.Ordinal).ToList(),
        Server = TenantClock.ServerZoneName
    });

    [Authorize(WellStrapPermissions.Setup)]
    public async Task<TimeZoneDto> UpdateAsync(SetTimeZoneDto input)
    {
        if (CurrentTenant.Id == null)
        {
            throw new BusinessException(WellStrapDomainErrorCodes.TimeZone.HostHasNone);
        }

        await TenantClock.SetZoneAsync(Known(input.Zone));
        return ToDto(await TenantClock.NowAsync());
    }

    /// <summary>The name, trimmed, when it is a zone the server knows; refused in words otherwise.</summary>
    public static string Known(string zone)
    {
        var name = zone.Trim();
        if (TenantClock.Find(name) == null)
        {
            throw new BusinessException(WellStrapDomainErrorCodes.TimeZone.Unknown).WithData("Zone", name);
        }

        return name;
    }

    private static TimeZoneDto ToDto(TenantNow now) => new()
    {
        Zone = now.ZoneName, Display = ZoneRules.DisplayName(now.ZoneName), IsSet = now.IsSet, Now = now.Now, Today = now.Today, ShortName = now.ShortName
    };
}
