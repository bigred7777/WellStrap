using WellheadDynamics.WellStrap.Localization;
using Volo.Abp.Application.Services;

namespace WellheadDynamics.WellStrap;

/* Inherit your application services from this class.
 */
public abstract class WellStrapAppService : ApplicationService
{
    protected WellStrapAppService()
    {
        LocalizationResource = typeof(WellStrapResource);
    }
}
