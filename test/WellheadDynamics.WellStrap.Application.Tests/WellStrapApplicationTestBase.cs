using Volo.Abp.Modularity;

namespace WellheadDynamics.WellStrap;

public abstract class WellStrapApplicationTestBase<TStartupModule> : WellStrapTestBase<TStartupModule>
    where TStartupModule : IAbpModule
{

}
