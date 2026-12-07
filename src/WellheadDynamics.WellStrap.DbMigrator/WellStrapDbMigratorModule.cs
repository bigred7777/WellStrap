using WellheadDynamics.WellStrap.EntityFrameworkCore;
using Volo.Abp.Autofac;
using Volo.Abp.Modularity;

namespace WellheadDynamics.WellStrap.DbMigrator;

[DependsOn(
    typeof(AbpAutofacModule),
    typeof(WellStrapEntityFrameworkCoreModule),
    typeof(WellStrapApplicationContractsModule)
)]
public class WellStrapDbMigratorModule : AbpModule
{
}
