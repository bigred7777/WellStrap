using WellheadDynamics.WellStrap.Localization;
using WellheadDynamics.WellStrap.Timing;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using Volo.Abp.Authorization;
using Volo.Abp.Authorization.Permissions;
using Volo.Abp.Application.Services;
using WellheadDynamics.WellStrap.Access;

namespace WellheadDynamics.WellStrap;

/* Inherit your application services from this class.
 */
public abstract class WellStrapAppService : ApplicationService
{
    protected WellStrapAppService()
    {
        LocalizationResource = typeof(WellStrapResource);
    }

    /// <summary>
    /// What the current user can see. A service asks it for every well or battery it opens, so that a
    /// limited user gets "not found" outside their access.
    /// </summary>
    protected AccessScope Scope => LazyServiceProvider.GetRequiredService<AccessScope>();

    /// <summary>The time in the tenant's zone. Nothing here reads the server's clock for today or now.</summary>
    protected TenantClock TenantClock => LazyServiceProvider.GetRequiredService<TenantClock>();

    /// <summary>
    /// Passes when the caller holds any one of the permissions, and refuses otherwise as an [Authorize]
    /// attribute would. For an action a narrower permission allows as well as a wider one.
    /// </summary>
    protected async Task CheckAnyAsync(params string[] permissions)
    {
        var checker = LazyServiceProvider.GetRequiredService<IPermissionChecker>();
        foreach (var permission in permissions)
        {
            if (await checker.IsGrantedAsync(permission))
            {
                return;
            }
        }

        throw new AbpAuthorizationException(code: AbpAuthorizationErrorCodes.GivenPolicyHasNotGrantedWithPolicyName)
            .WithData("PolicyName", permissions[0]);
    }
}
