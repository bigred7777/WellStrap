using System;
using System.Threading.Tasks;
using Volo.Abp.MultiTenancy;
using WellheadDynamics.WellStrap.Tenants;

namespace WellheadDynamics.WellStrap.Tenancy;

/// <summary>Creates tenants for tests of the tenant-side records.</summary>
public abstract class WellsTestBase : WellStrapTenancyTestBase
{
    private ITenantAdminAppService TenantAdmin => GetRequiredService<ITenantAdminAppService>();

    protected TestPermissions Permissions => GetRequiredService<TestPermissions>();

    protected async Task<Guid> NewTenantAsync(string name, TenantTier tier = TenantTier.Shared)
    {
        var tenant = await TenantAdmin.CreateAsync(new CreateTenantDto
        {
            Name = name,
            Tier = tier,
            ConnectionString = tier == TenantTier.Dedicated ? Databases.NewTenantConnectionString(name) : null,
            AdminEmailAddress = $"admin@{name}.test",
            AdminPassword = "1q2w3E*"
        });
        return tenant.Id;
    }

    protected async Task InTenantAsync(Guid tenantId, Func<Task> action)
    {
        using (CurrentTenant.Change(tenantId))
        {
            await WithUnitOfWorkAsync(action);
        }
    }
}
