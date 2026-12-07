using System.Threading.Tasks;

namespace WellheadDynamics.WellStrap.Data;

public interface IWellStrapDbSchemaMigrator
{
    Task MigrateAsync();
}
