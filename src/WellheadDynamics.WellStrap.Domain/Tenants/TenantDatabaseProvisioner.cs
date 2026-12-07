using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Volo.Abp.Data;
using Volo.Abp.DependencyInjection;
using Volo.Abp.Identity;
using Volo.Abp.MultiTenancy;
using WellheadDynamics.WellStrap.Data;

namespace WellheadDynamics.WellStrap.Tenants;

/// <summary>
/// Prepares a new tenant's data: creates the schema in a dedicated tenant's
/// own database, then seeds the tenant's administrator and default roles.
/// </summary>
public class TenantDatabaseProvisioner : ITransientDependency
{
    private readonly ICurrentTenant _currentTenant;
    private readonly IEnumerable<IWellStrapDbSchemaMigrator> _schemaMigrators;
    private readonly IDataSeeder _dataSeeder;

    public TenantDatabaseProvisioner(
        ICurrentTenant currentTenant,
        IEnumerable<IWellStrapDbSchemaMigrator> schemaMigrators,
        IDataSeeder dataSeeder)
    {
        _currentTenant = currentTenant;
        _schemaMigrators = schemaMigrators;
        _dataSeeder = dataSeeder;
    }

    public async Task ProvisionAsync(Guid tenantId, TenantTier tier, string adminEmail, string adminPassword)
    {
        using (_currentTenant.Change(tenantId))
        {
            // A shared tenant uses the central database, whose schema the upgrade command owns.
            if (tier == TenantTier.Dedicated)
            {
                foreach (var migrator in _schemaMigrators)
                {
                    await migrator.MigrateAsync();
                }
            }

            await _dataSeeder.SeedAsync(new DataSeedContext(tenantId)
                .WithProperty(IdentityDataSeedContributor.AdminEmailPropertyName, adminEmail)
                .WithProperty(IdentityDataSeedContributor.AdminPasswordPropertyName, adminPassword));
        }
    }
}
