using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using Volo.Abp.AspNetCore.Mvc.ApplicationConfigurations;
using Volo.Abp.Data;
using Volo.Abp.Users;

namespace WellheadDynamics.WellStrap.Timing;

/// <summary>
/// Sends the caller's time zone with the application configuration the app loads at sign-in, so the
/// browser can work out today and now in the tenant's zone and not from the device's clock.
/// </summary>
public class TimeZoneConfigurationContributor : IApplicationConfigurationContributor
{
    public const string PropertyName = "timeZone";

    public async Task ContributeAsync(ApplicationConfigurationContributorContext context)
    {
        if (!context.ServiceProvider.GetRequiredService<ICurrentUser>().IsAuthenticated)
        {
            return;
        }

        var zone = await context.ServiceProvider.GetRequiredService<ITimeZoneAppService>().GetAsync();
        context.ApplicationConfiguration.SetProperty(PropertyName, zone.Zone);
    }
}
