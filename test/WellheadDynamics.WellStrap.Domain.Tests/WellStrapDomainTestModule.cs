using Volo.Abp.Modularity;

namespace WellheadDynamics.WellStrap;

[DependsOn(
    typeof(WellStrapDomainModule),
    typeof(WellStrapTestBaseModule)
)]
public class WellStrapDomainTestModule : AbpModule
{

}
