using System.Threading.Tasks;
using Volo.Abp.DependencyInjection;

namespace WellheadDynamics.WellStrap.Data;

/* This is used if database provider does't define
 * IWellStrapDbSchemaMigrator implementation.
 */
public class NullWellStrapDbSchemaMigrator : IWellStrapDbSchemaMigrator, ITransientDependency
{
    public Task MigrateAsync()
    {
        return Task.CompletedTask;
    }
}
