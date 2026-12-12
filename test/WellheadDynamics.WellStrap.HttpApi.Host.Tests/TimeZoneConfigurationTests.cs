using System;
using System.Security.Claims;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;
using Volo.Abp.AspNetCore.Mvc.ApplicationConfigurations;
using Volo.Abp.Data;
using Volo.Abp.MultiTenancy;
using Volo.Abp.Security.Claims;
using Volo.Abp.SettingManagement;
using Volo.Abp.Timing;
using WellheadDynamics.WellStrap.Tenants;
using WellheadDynamics.WellStrap.Timing;
using Xunit;

namespace WellheadDynamics.WellStrap.Host;

/// <summary>The app learns the tenant's time zone from the configuration it loads at sign-in.</summary>
public class TimeZoneConfigurationTests : WellStrapHostTestBase
{
    private async Task<ApplicationConfigurationDto> ContributeAsync(Guid? tenantId, bool signedIn)
    {
        using var scope = Factory.Services.CreateScope();
        var services = scope.ServiceProvider;
        var identity = signedIn
            ? new ClaimsIdentity(new[] { new Claim(AbpClaimTypes.UserId, Guid.NewGuid().ToString()), new Claim(AbpClaimTypes.UserName, "pumper") }, "test")
            : new ClaimsIdentity();
        using (services.GetRequiredService<ICurrentPrincipalAccessor>().Change(new ClaimsPrincipal(identity)))
        using (services.GetRequiredService<ICurrentTenant>().Change(tenantId))
        {
            var configuration = new ApplicationConfigurationDto();
            await new TimeZoneConfigurationContributor().ContributeAsync(new ApplicationConfigurationContributorContext(services, configuration));
            return configuration;
        }
    }

    [Fact]
    public async Task A_signed_in_user_is_sent_their_tenants_zone()
    {
        var tenant = await CreateAsync("zoned", TenantTier.Shared);
        await GetRequiredService<ISettingManager>().SetForTenantAsync(tenant.Id, TimingSettingNames.TimeZone, "America/Denver");

        (await ContributeAsync(tenant.Id, signedIn: true)).GetProperty<string>(TimeZoneConfigurationContributor.PropertyName).ShouldBe("America/Denver");
    }

    [Fact]
    public async Task A_tenant_with_none_set_and_the_host_side_are_sent_the_servers()
    {
        var tenant = await CreateAsync("unzoned", TenantTier.Shared);

        (await ContributeAsync(tenant.Id, signedIn: true)).GetProperty<string>(TimeZoneConfigurationContributor.PropertyName).ShouldBe(TenantClock.ServerZoneName);
        (await ContributeAsync(null, signedIn: true)).GetProperty<string>(TimeZoneConfigurationContributor.PropertyName).ShouldBe(TenantClock.ServerZoneName);
    }

    [Fact]
    public async Task Nobody_signed_in_is_sent_nothing()
    {
        (await ContributeAsync(null, signedIn: false)).HasProperty(TimeZoneConfigurationContributor.PropertyName).ShouldBeFalse();
    }
}
