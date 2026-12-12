using System;
using System.Linq;
using System.Threading.Tasks;
using Shouldly;
using Volo.Abp;
using Volo.Abp.Authorization;
using Volo.Abp.Domain.Repositories;
using WellheadDynamics.WellStrap.Permissions;
using WellheadDynamics.WellStrap.Reports;
using WellheadDynamics.WellStrap.Tenancy.Wells.Events;
using WellheadDynamics.WellStrap.Tenants;
using WellheadDynamics.WellStrap.Timing;
using WellheadDynamics.WellStrap.Wells;
using Xunit;

namespace WellheadDynamics.WellStrap.Tenancy.Timing;

public class TimeZoneAppServiceTests : WellEventTestBase
{
    // 03:12 UTC on December 12, 2026: 9:12 PM on the 11th in Chicago, 8:12 PM in Denver.
    private static readonly DateTime Moment = new(2026, 12, 12, 3, 12, 0, DateTimeKind.Utc);

    private ITimeZoneAppService Zones => GetRequiredService<ITimeZoneAppService>();

    [Fact]
    public async Task A_tenant_with_no_zone_is_shown_the_servers_and_told_so()
    {
        var tenant = await NewTenantAsync("zone-unset");
        await InTenantAsync(tenant, async () =>
        {
            var zone = await Zones.GetAsync();
            (zone.IsSet, zone.Zone, zone.Display).ShouldBe((false, TenantClock.ServerZoneName, ZoneRules.DisplayName(TenantClock.ServerZoneName)));
        });
    }

    [Fact]
    public async Task Setting_a_zone_changes_what_time_it_is()
    {
        var tenant = await NewTenantAsync("zone-set");
        using (TestClock.At(Moment))
        {
            await InTenantAsync(tenant, async () =>
            {
                var set = await Zones.UpdateAsync(new SetTimeZoneDto { Zone = " America/Denver " });
                (set.IsSet, set.Zone, set.Display, set.ShortName).ShouldBe((true, "America/Denver", "Mountain (Denver)", "MST"));
                (set.Now, set.Today).ShouldBe((new DateTime(2026, 12, 11, 20, 12, 0), new DateOnly(2026, 12, 11)));
            });

            // And it is still so on the next request.
            await InTenantAsync(tenant, async () =>
            {
                var read = await Zones.GetAsync();
                (read.IsSet, read.Zone, read.Now).ShouldBe((true, "America/Denver", new DateTime(2026, 12, 11, 20, 12, 0)));

                (await Zones.UpdateAsync(new SetTimeZoneDto { Zone = "Pacific/Auckland" })).Today.ShouldBe(new DateOnly(2026, 12, 12));
                (await GetRequiredService<TenantClock>().TodayAsync()).ShouldBe(new DateOnly(2026, 12, 12));
            });
        }
    }

    [Fact]
    public async Task A_name_that_is_not_a_zone_is_refused()
    {
        var tenant = await NewTenantAsync("zone-typo");
        await InTenantAsync(tenant, async () =>
        {
            var refused = await Should.ThrowAsync<BusinessException>(() => Zones.UpdateAsync(new SetTimeZoneDto { Zone = "America/Chicgo" }));
            refused.Code.ShouldBe(WellStrapDomainErrorCodes.TimeZone.Unknown);
            refused.Data["Zone"].ShouldBe("America/Chicgo");
            (await Zones.GetAsync()).IsSet.ShouldBeFalse();
        });
    }

    [Fact]
    public async Task Changing_the_zone_needs_setup_and_a_tenant()
    {
        var tenant = await NewTenantAsync("zone-permission");
        await InTenantAsync(tenant, async () =>
        {
            using (Permissions.Deny(WellStrapPermissions.Setup))
            {
                await Should.ThrowAsync<AbpAuthorizationException>(() => Zones.UpdateAsync(new SetTimeZoneDto { Zone = "America/Denver" }));
                // Anyone may read it: every page that offers "today" needs it.
                (await Zones.GetAsync()).IsSet.ShouldBeFalse();
                (await Zones.GetChoicesAsync()).Usual.Count.ShouldBe(7);
            }
        });

        // The host side has no field day and no zone of its own.
        (await Should.ThrowAsync<BusinessException>(() => Zones.UpdateAsync(new SetTimeZoneDto { Zone = "America/Denver" }))).Code
            .ShouldBe(WellStrapDomainErrorCodes.TimeZone.HostHasNone);
        (await Zones.GetAsync()).IsSet.ShouldBeFalse();
    }

    [Fact]
    public async Task Changing_the_zone_moves_no_time_that_was_typed()
    {
        var tenant = await NewTenantAsync("zone-keeps");
        var typed = new DateTime(2026, 12, 10, 6, 30, 0);
        var id = Guid.Empty;
        using (TestClock.At(Moment))
        {
            await InTenantAsync(tenant, async () =>
            {
                await Zones.UpdateAsync(new SetTimeZoneDto { Zone = "America/Chicago" });
                var b = await SeedBasicsAsync();
                var (well, _) = await AddWellAsync(b, "1");
                var marked = await Events.MarkDownAsync(well, typed, null, null);
                await Events.MarkBackOnAsync(marked, typed.AddHours(4), null);
                id = marked.Id;
            });
            await InTenantAsync(tenant, async () =>
            {
                await Zones.UpdateAsync(new SetTimeZoneDto { Zone = "Pacific/Auckland" });
            });
            await InTenantAsync(tenant, async () =>
            {
                var stored = await GetRequiredService<IRepository<WellEvent, Guid>>().GetAsync(id);
                (stored.DownFrom, stored.BackOn, stored.Date).ShouldBe((typed, typed.AddHours(4), new DateOnly(2026, 12, 10)));
            });
        }
    }

    [Fact]
    public async Task The_choices_are_the_usual_zones_then_every_zone()
    {
        var choices = await Zones.GetChoicesAsync();
        choices.Usual.Select(x => x.Name).ShouldBe(ZoneRules.Usual.Select(x => x.Name));
        choices.Usual[1].Display.ShouldBe("Central (Chicago)");
        choices.All.ShouldContain("America/Halifax");
        choices.All.ShouldContain("America/Chicago");
        choices.All.ShouldBe(choices.All.OrderBy(x => x, StringComparer.Ordinal).ToList());
        choices.All.ShouldAllBe(x => TenantClock.Find(x) != null);
        choices.Server.ShouldBe(TenantClock.ServerZoneName);
    }

    [Fact]
    public async Task One_tenants_zone_is_not_anothers()
    {
        var one = await NewTenantAsync("zone-one");
        var two = await NewTenantAsync("zone-two");
        await InTenantAsync(one, async () => await Zones.UpdateAsync(new SetTimeZoneDto { Zone = "America/Denver" }));
        await InTenantAsync(two, async () => (await Zones.GetAsync()).IsSet.ShouldBeFalse());
        await InTenantAsync(one, async () => (await Zones.GetAsync()).Zone.ShouldBe("America/Denver"));
    }

    [Fact]
    public async Task A_tenant_is_created_with_its_zone()
    {
        var admin = GetRequiredService<ITenantAdminAppService>();
        CreateTenantDto New(string name, string? zone) => new() { Name = name, Tier = TenantTier.Shared, AdminEmailAddress = $"admin@{name}.test", AdminPassword = "1q2w3E*", TimeZone = zone };

        var made = await admin.CreateAsync(New("zone-made", "America/Chicago"));
        (made.TimeZone, made.TimeZoneDisplay).ShouldBe(("America/Chicago", "Central (Chicago)"));
        var none = await admin.CreateAsync(New("zone-none", null));
        (none.TimeZone, none.TimeZoneDisplay).ShouldBe((null, null));

        using (TestClock.At(Moment))
        {
            await InTenantAsync(made.Id, async () => (await GetRequiredService<TenantClock>().NowAsync()).Now.ShouldBe(new DateTime(2026, 12, 11, 21, 12, 0)));
        }

        var listed = (await admin.GetListAsync()).Items;
        listed.Single(x => x.Name == "zone-made").TimeZoneDisplay.ShouldBe("Central (Chicago)");
        listed.Single(x => x.Name == "zone-none").TimeZone.ShouldBeNull();

        // A bad name is refused before anything is made.
        var refused = await Should.ThrowAsync<BusinessException>(() => admin.CreateAsync(New("zone-bad", "America/Chicgo")));
        refused.Code.ShouldBe(WellStrapDomainErrorCodes.TimeZone.Unknown);
        (await admin.GetListAsync()).Items.ShouldNotContain(x => x.Name == "zone-bad");
    }

    [Fact]
    public async Task A_report_says_when_it_ran_in_the_tenants_zone()
    {
        var tenant = await NewTenantAsync("zone-report");
        using (TestClock.At(Moment))
        {
            await InTenantAsync(tenant, async () =>
            {
                await Zones.UpdateAsync(new SetTimeZoneDto { Zone = "America/Chicago" });
                await SeedBasicsAsync();
                var reports = GetRequiredService<IReportsAppService>();

                var result = await reports.RunAsync(new RunReportDto { Key = "well-status-history" });
                (result.RanAt, result.RanAtText, result.Zone).ShouldBe((Moment, "Dec 11, 2026 9:12 PM CST", "America/Chicago"));
                result.RanAt.Kind.ShouldBe(DateTimeKind.Utc);
            });
        }
    }
}
