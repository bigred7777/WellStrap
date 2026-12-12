using System;
using System.Threading.Tasks;
using Shouldly;
using Volo.Abp.SettingManagement;
using Volo.Abp.Timing;
using WellheadDynamics.WellStrap.Timing;
using Xunit;

namespace WellheadDynamics.WellStrap.Tenancy.Timing;

/// <summary>The clock is stopped at 02:30 UTC on December 12, 2026: still the 11th in Chicago, mid-afternoon of the 12th in Auckland.</summary>
public class TenantClockTests : WellsTestBase
{
    private static readonly DateTime Moment = new(2026, 12, 12, 2, 30, 0, DateTimeKind.Utc);

    private TenantClock Clock => GetRequiredService<TenantClock>();

    private async Task<Guid> TenantInAsync(string name, string? zone)
    {
        var tenant = await NewTenantAsync(name);
        if (zone != null)
        {
            await GetRequiredService<ISettingManager>().SetForTenantAsync(tenant, TimingSettingNames.TimeZone, zone);
        }

        return tenant;
    }

    [Fact]
    public async Task A_tenant_west_of_utc_is_still_in_yesterday()
    {
        var tenant = await TenantInAsync("clock-chicago", "America/Chicago");
        using (TestClock.At(Moment))
        {
            await InTenantAsync(tenant, async () =>
            {
                var now = await Clock.NowAsync();
                (now.Now, now.Today, now.Utc).ShouldBe((new DateTime(2026, 12, 11, 20, 30, 0), new DateOnly(2026, 12, 11), Moment));
                (now.IsSet, now.ZoneName, now.ShortName, now.Zone.Id).ShouldBe((true, "America/Chicago", "CST", "America/Chicago"));
                now.Now.Kind.ShouldBe(DateTimeKind.Unspecified);
                (await Clock.TodayAsync()).ShouldBe(new DateOnly(2026, 12, 11));
            });
        }
    }

    [Fact]
    public async Task A_tenant_east_of_utc_is_well_into_today()
    {
        var tenant = await TenantInAsync("clock-auckland", "Pacific/Auckland");
        using (TestClock.At(Moment))
        {
            await InTenantAsync(tenant, async () =>
            {
                var now = await Clock.NowAsync();
                (now.Now, now.Today).ShouldBe((new DateTime(2026, 12, 12, 15, 30, 0), new DateOnly(2026, 12, 12)));
            });
        }
    }

    [Fact]
    public async Task A_tenant_with_no_zone_uses_the_servers()
    {
        var tenant = await TenantInAsync("clock-unset", null);
        using (TestClock.At(Moment))
        {
            await InTenantAsync(tenant, async () =>
            {
                var now = await Clock.NowAsync();
                now.IsSet.ShouldBeFalse();
                now.ZoneName.ShouldBe(TenantClock.ServerZoneName);
                now.Now.ShouldBe(DateTime.SpecifyKind(TimeZoneInfo.ConvertTimeFromUtc(Moment, TimeZoneInfo.Local), DateTimeKind.Unspecified));
            });
        }
    }

    [Fact]
    public async Task A_zone_the_server_does_not_know_is_treated_as_none()
    {
        var tenant = await TenantInAsync("clock-typo", "America/Chicgo");
        using (TestClock.At(Moment))
        {
            await InTenantAsync(tenant, async () =>
            {
                var now = await Clock.NowAsync();
                (now.IsSet, now.ZoneName).ShouldBe((false, TenantClock.ServerZoneName));
                now.Now.ShouldBe(DateTime.SpecifyKind(TimeZoneInfo.ConvertTimeFromUtc(Moment, TimeZoneInfo.Local), DateTimeKind.Unspecified));
            });
        }
    }

    [Fact]
    public async Task The_host_side_uses_the_servers_zone()
    {
        using (TestClock.At(Moment))
        {
            var now = await Clock.NowAsync();
            (now.IsSet, now.ZoneName).ShouldBe((false, TenantClock.ServerZoneName));
            (await Clock.SetZoneNameAsync()).ShouldBeNull();
        }
    }

    [Fact]
    public async Task Two_tenants_each_have_their_own_day()
    {
        var chicago = await TenantInAsync("clock-one", "America/Chicago");
        var auckland = await TenantInAsync("clock-two", "Pacific/Auckland");
        using (TestClock.At(Moment))
        {
            await InTenantAsync(chicago, async () => (await Clock.TodayAsync()).ShouldBe(new DateOnly(2026, 12, 11)));
            await InTenantAsync(auckland, async () => (await Clock.TodayAsync()).ShouldBe(new DateOnly(2026, 12, 12)));
            await InTenantAsync(chicago, async () => (await Clock.TodayAsync()).ShouldBe(new DateOnly(2026, 12, 11)));
        }
    }

    [Fact]
    public void A_zone_is_found_by_its_name_or_not_at_all()
    {
        TenantClock.Find("America/Denver")!.Id.ShouldBe("America/Denver");
        TenantClock.Find(" America/Denver ")!.Id.ShouldBe("America/Denver");
        TenantClock.Find("America/Chicgo").ShouldBeNull();
        TenantClock.Find("").ShouldBeNull();
        TenantClock.Find(null).ShouldBeNull();
        TenantClock.Find(TenantClock.ServerZoneName).ShouldNotBeNull();
    }

    [Fact]
    public void Stamps_are_written_in_utc()
    {
        GetRequiredService<IClock>().Kind.ShouldBe(DateTimeKind.Utc);
    }
}
