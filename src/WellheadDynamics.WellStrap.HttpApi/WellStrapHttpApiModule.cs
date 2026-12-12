using Localization.Resources.AbpUi;
using WellheadDynamics.WellStrap.Localization;
using Volo.Abp.Account;
using Volo.Abp.SettingManagement;
using Volo.Abp.FeatureManagement;
using Volo.Abp.Identity;
using Volo.Abp.Modularity;
using Volo.Abp.PermissionManagement.HttpApi;
using Volo.Abp.Localization;
using Volo.Abp.AspNetCore.Mvc.ApplicationConfigurations;
using WellheadDynamics.WellStrap.Timing;

namespace WellheadDynamics.WellStrap;

 [DependsOn(
    typeof(WellStrapApplicationContractsModule),
    typeof(AbpPermissionManagementHttpApiModule),
    typeof(AbpSettingManagementHttpApiModule),
    typeof(AbpAccountHttpApiModule),
    typeof(AbpIdentityHttpApiModule),
    typeof(AbpFeatureManagementHttpApiModule)
    )]
public class WellStrapHttpApiModule : AbpModule
{
    public override void ConfigureServices(ServiceConfigurationContext context)
    {
        Configure<AbpApplicationConfigurationOptions>(options =>
        {
            options.Contributors.Add(new TimeZoneConfigurationContributor());
        });

        ConfigureLocalization();
    }

    private void ConfigureLocalization()
    {
        Configure<AbpLocalizationOptions>(options =>
        {
            options.Resources
                .Get<WellStrapResource>()
                .AddBaseTypes(
                    typeof(AbpUiResource)
                );
        });
    }
}
