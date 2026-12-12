using System;
using System.Threading.Tasks;
using Microsoft.Extensions.Caching.Memory;
using Volo.Abp.DependencyInjection;
using Volo.Abp.MultiTenancy;
using Volo.Abp.SettingManagement;
using Volo.Abp.Threading;
using Volo.Abp.Timing;

namespace WellheadDynamics.WellStrap.Timing;

/// <summary>The moment, as the tenant's time zone has it. Now is a wall-clock time with no zone, like the times people type.</summary>
public sealed record TenantNow(TimeZoneInfo Zone, string ZoneName, bool IsSet, DateTime Utc, DateTime Now)
{
    public DateOnly Today => DateOnly.FromDateTime(Now);

    public string ShortName => ZoneRules.ShortName(Zone, Now);

    /// <summary>The real hours from one wall-clock time to another in this zone.</summary>
    public decimal Hours(DateTime wallFrom, DateTime wallTo) => ZoneRules.Hours(Zone, wallFrom, wallTo);

    public decimal HoursIn(DateOnly day) => ZoneRules.HoursIn(Zone, day);
}

/// <summary>
/// The one place the product asks the time. Each tenant has a time zone, and that zone's clock decides
/// what counts as today and now for everyone in it, whatever zone the server or a browser is in.
/// A tenant with no zone set, and the host side, use the server's zone.
/// </summary>
public class TenantClock : ITransientDependency
{
    /// <summary>How long a tenant's zone is remembered here before the setting is read again.</summary>
    public static readonly TimeSpan Remembered = TimeSpan.FromMinutes(1);

    private readonly IClock _clock;
    private readonly ICurrentTenant _tenant;
    private readonly ISettingManager _settings;
    private readonly IMemoryCache _cache;

    public TenantClock(IClock clock, ICurrentTenant tenant, ISettingManager settings, IMemoryCache cache)
    {
        _clock = clock;
        _tenant = tenant;
        _settings = settings;
        _cache = cache;
    }

    /// <summary>The server's zone by its IANA name; "UTC" when it has none.</summary>
    public static string ServerZoneName
    {
        get
        {
            var local = TimeZoneInfo.Local;
            if (local.HasIanaId)
            {
                return local.Id;
            }

            return TimeZoneInfo.TryConvertWindowsIdToIanaId(local.Id, out var iana) ? iana : "UTC";
        }
    }

    /// <summary>The zone of that name, or null when the name is empty or not one the server knows.</summary>
    public static TimeZoneInfo? Find(string? ianaName) =>
        !string.IsNullOrWhiteSpace(ianaName) && TimeZoneInfo.TryFindSystemTimeZoneById(ianaName.Trim(), out var zone) ? zone : null;

    private static string Key(Guid tenantId) => $"WellStrap.TimeZone:{tenantId:N}";

    /// <summary>The zone the current tenant has set, by name; null on the host side or when it has set none.</summary>
    public virtual async Task<string?> SetZoneNameAsync()
    {
        if (_tenant.Id == null)
        {
            return null;
        }

        if (_cache.TryGetValue(Key(_tenant.Id.Value), out string? remembered))
        {
            return remembered;
        }

        var name = await _settings.GetOrNullForTenantAsync(TimingSettingNames.TimeZone, _tenant.Id.Value, fallback: false);
        name = string.IsNullOrWhiteSpace(name) ? null : name.Trim();
        _cache.Set(Key(_tenant.Id.Value), name, Remembered);
        return name;
    }

    /// <summary>Sets the current tenant's zone. The name must be one <see cref="Find"/> knows.</summary>
    public virtual async Task SetZoneAsync(string ianaName)
    {
        var tenantId = _tenant.Id ?? throw new InvalidOperationException("A time zone is a tenant's.");
        await _settings.SetForTenantAsync(tenantId, TimingSettingNames.TimeZone, ianaName.Trim());
        _cache.Remove(Key(tenantId));
    }

    public virtual async Task<TenantNow> NowAsync() => At(await SetZoneNameAsync());

    public virtual async Task<DateOnly> TodayAsync() => (await NowAsync()).Today;

    /// <summary>
    /// The moment, for code that cannot wait. The tenant's zone is remembered for a minute, so this
    /// reads the setting, and blocks on it, at most that often.
    /// </summary>
    public virtual TenantNow Now
    {
        get
        {
            if (_tenant.Id == null)
            {
                return At(null);
            }

            return _cache.TryGetValue(Key(_tenant.Id.Value), out string? remembered) ? At(remembered) : At(AsyncHelper.RunSync(SetZoneNameAsync));
        }
    }

    public virtual DateOnly Today => Now.Today;

    private TenantNow At(string? name)
    {
        var zone = Find(name);
        // A name the server does not know is treated as none: the clock must never be what stops the work.
        var isSet = zone != null;
        zone ??= Find(ServerZoneName) ?? TimeZoneInfo.Utc;
        var utc = _clock.Kind == DateTimeKind.Utc ? DateTime.SpecifyKind(_clock.Now, DateTimeKind.Utc) : _clock.Now.ToUniversalTime();
        return new TenantNow(zone, isSet ? name!.Trim() : ServerZoneName, isSet, utc, ZoneRules.ToWall(zone, utc));
    }
}
