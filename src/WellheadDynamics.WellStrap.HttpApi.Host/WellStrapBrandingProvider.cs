using Microsoft.Extensions.Localization;
using WellheadDynamics.WellStrap.Localization;
using Volo.Abp.DependencyInjection;
using Volo.Abp.Ui.Branding;

namespace WellheadDynamics.WellStrap;

[Dependency(ReplaceServices = true)]
public class WellStrapBrandingProvider : DefaultBrandingProvider
{
    private IStringLocalizer<WellStrapResource> _localizer;

    public WellStrapBrandingProvider(IStringLocalizer<WellStrapResource> localizer)
    {
        _localizer = localizer;
    }

    public override string AppName => _localizer["AppName"];
}
