using System;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.Data.Sqlite;
using Shouldly;
using Volo.Abp.Data;
using Volo.Abp.Identity;
using Volo.Abp.MultiTenancy;
using Volo.Abp.OpenIddict.Applications;
using WellheadDynamics.WellStrap.Tenants;
using Xunit;

namespace WellheadDynamics.WellStrap.Tenancy;

public class TenantIsolationTests : WellStrapTenancyTestBase
{
    private ITenantAdminAppService TenantAdmin => GetRequiredService<ITenantAdminAppService>();
    private IIdentityUserRepository Users => GetRequiredService<IIdentityUserRepository>();
    private IDataFilter DataFilter => GetRequiredService<IDataFilter>();
    private IOpenIddictApplicationRepository OpenIddictApps => GetRequiredService<IOpenIddictApplicationRepository>();

    private Task<TenantAdminDto> CreateAsync(string name, TenantTier tier)
    {
        return TenantAdmin.CreateAsync(new CreateTenantDto
        {
            Name = name,
            Tier = tier,
            ConnectionString = tier == TenantTier.Dedicated ? Databases.NewTenantConnectionString(name) : null,
            AdminEmailAddress = $"admin@{name}.test",
            AdminPassword = "1q2w3E*"
        });
    }

    private async Task<long> CountUsersInFileAsync(string name)
    {
        await using var connection = new SqliteConnection($"Data Source={Databases.PathFor(name)};Mode=ReadOnly");
        await connection.OpenAsync();
        await using var command = connection.CreateCommand();
        command.CommandText = "SELECT COUNT(*) FROM AbpUsers";
        return (long)(await command.ExecuteScalarAsync())!;
    }

    [Fact]
    public async Task Shared_tenants_cannot_see_each_others_users()
    {
        var a = await CreateAsync("iso-a", TenantTier.Shared);
        await CreateAsync("iso-b", TenantTier.Shared);

        using (CurrentTenant.Change(a.Id))
        {
            var emails = (await Users.GetListAsync()).Select(u => u.Email).ToList();
            emails.ShouldContain("admin@iso-a.test");
            emails.ShouldNotContain("admin@iso-b.test");
        }
    }

    [Fact]
    public async Task Shared_tenant_cannot_load_another_tenants_user_by_id()
    {
        var a = await CreateAsync("upd-a", TenantTier.Shared);
        var b = await CreateAsync("upd-b", TenantTier.Shared);
        Guid bAdminId;
        using (CurrentTenant.Change(b.Id))
        {
            bAdminId = (await Users.FindByNormalizedEmailAsync("ADMIN@UPD-B.TEST"))!.Id;
        }

        using (CurrentTenant.Change(a.Id))
        {
            (await Users.FindAsync(bAdminId)).ShouldBeNull();
        }
    }

    [Fact]
    public async Task Host_side_does_not_see_shared_tenant_users()
    {
        await CreateAsync("hidden", TenantTier.Shared);

        using (CurrentTenant.Change(null))
        {
            (await Users.GetListAsync()).Select(u => u.Email).ShouldNotContain("admin@hidden.test");
        }
    }

    [Fact]
    public async Task Dedicated_tenant_users_live_only_in_its_own_database()
    {
        var d = await CreateAsync("iso-d", TenantTier.Dedicated);

        (await CountUsersInFileAsync("iso-d")).ShouldBe(1);
        using (DataFilter.Disable<IMultiTenant>())
        using (CurrentTenant.Change(null))
        {
            (await Users.GetListAsync()).ShouldNotContain(u => u.TenantId == d.Id);
        }
    }

    [Fact]
    public async Task Dedicated_tenant_cannot_see_shared_tenant_users()
    {
        await CreateAsync("mix-s", TenantTier.Shared);
        var d = await CreateAsync("mix-d", TenantTier.Dedicated);

        using (CurrentTenant.Change(d.Id))
        {
            (await Users.GetListAsync()).Select(u => u.Email).ShouldBe(new[] { "admin@mix-d.test" });
        }
    }

    [Fact]
    public async Task Two_dedicated_tenants_are_in_different_databases()
    {
        var one = await CreateAsync("ded-one", TenantTier.Dedicated);
        await CreateAsync("ded-two", TenantTier.Dedicated);

        (await CountUsersInFileAsync("ded-one")).ShouldBe(1);
        (await CountUsersInFileAsync("ded-two")).ShouldBe(1);
        using (CurrentTenant.Change(one.Id))
        {
            (await Users.GetListAsync()).Select(u => u.Email).ShouldBe(new[] { "admin@ded-one.test" });
        }
    }

    [Fact(Skip = "enabled in Task 8")] // Review Focus 5
    public async Task Dedicated_tenant_database_has_the_react_sign_in_client()
    {
        var d = await CreateAsync("oidc-d", TenantTier.Dedicated);

        using (CurrentTenant.Change(d.Id))
        {
            (await OpenIddictApps.FindByClientIdAsync("WellStrap_React")).ShouldNotBeNull();
        }
    }
}
