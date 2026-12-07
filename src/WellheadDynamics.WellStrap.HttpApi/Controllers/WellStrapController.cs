using WellheadDynamics.WellStrap.Localization;
using Volo.Abp.AspNetCore.Mvc;

namespace WellheadDynamics.WellStrap.Controllers;

/* Inherit your controllers from this class.
 */
public abstract class WellStrapController : AbpControllerBase
{
    protected WellStrapController()
    {
        LocalizationResource = typeof(WellStrapResource);
    }
}
