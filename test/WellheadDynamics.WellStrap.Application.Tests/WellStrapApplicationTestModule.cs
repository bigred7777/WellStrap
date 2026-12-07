using Volo.Abp.Modularity;

namespace WellheadDynamics.WellStrap;

[DependsOn(
    typeof(WellStrapApplicationModule),
    typeof(WellStrapDomainTestModule)
)]
public class WellStrapApplicationTestModule : AbpModule
{

}
