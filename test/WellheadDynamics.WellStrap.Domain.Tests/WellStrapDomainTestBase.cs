using Volo.Abp.Modularity;

namespace WellheadDynamics.WellStrap;

/* Inherit from this class for your domain layer tests. */
public abstract class WellStrapDomainTestBase<TStartupModule> : WellStrapTestBase<TStartupModule>
    where TStartupModule : IAbpModule
{

}
