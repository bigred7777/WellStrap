using System;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using WellheadDynamics.WellStrap.Data;
using Volo.Abp.DependencyInjection;

namespace WellheadDynamics.WellStrap.EntityFrameworkCore;

public class EntityFrameworkCoreWellStrapDbSchemaMigrator
    : IWellStrapDbSchemaMigrator, ITransientDependency
{
    private readonly IServiceProvider _serviceProvider;

    public EntityFrameworkCoreWellStrapDbSchemaMigrator(IServiceProvider serviceProvider)
    {
        _serviceProvider = serviceProvider;
    }

    public async Task MigrateAsync()
    {
        /* We intentionally resolving the WellStrapDbContext
         * from IServiceProvider (instead of directly injecting it)
         * to properly get the connection string of the current tenant in the
         * current scope.
         */

        await _serviceProvider
            .GetRequiredService<WellStrapDbContext>()
            .Database
            .MigrateAsync();
    }
}
