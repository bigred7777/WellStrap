using WellheadDynamics.WellStrap.Localization;
using Microsoft.Extensions.DependencyInjection;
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
}
