using System.Threading.Tasks;
using Shouldly;
using Volo.Abp.MultiTenancy;
using Volo.Abp.TenantManagement;
using WellheadDynamics.WellStrap.Tenants;
using Xunit;

namespace WellheadDynamics.WellStrap.Tenancy;

public class TenantStoreTests : WellStrapTenancyTestBase
{
    private ConnectionStringProtector Protector => GetRequiredService<ConnectionStringProtector>();
    private ITenantStore TenantStore => GetRequiredService<ITenantStore>();
    private ITenantRepository TenantRepository => GetRequiredService<ITenantRepository>();
    private ITenantProfileRepository Profiles => GetRequiredService<ITenantProfileRepository>();

    private Task<Tenant> CreateTenantEntityAsync(string name, string? storedConnectionString)
    {
        return WithUnitOfWorkAsync(async () =>
        {
            var tenant = await GetRequiredService<ITenantManager>().CreateAsync(name);
            if (storedConnectionString != null)
            {
                tenant.SetDefaultConnectionString(storedConnectionString);
            }

            return await TenantRepository.InsertAsync(tenant, autoSave: true);
        });
    }

    [Fact]
    public async Task Stored_connection_string_is_encrypted_and_resolved_plain()
    {
        var plain = Databases.NewTenantConnectionString("acme");
        var tenant = await CreateTenantEntityAsync("acme", Protector.Protect(plain));

        var stored = await WithUnitOfWorkAsync(async () =>
            (await TenantRepository.GetAsync(tenant.Id)).FindDefaultConnectionString());
        stored.ShouldNotBeNull();
        stored.ShouldStartWith("enc:");
        stored.ShouldNotContain("acme.db");

        (await TenantStore.FindAsync(tenant.Id))!.ConnectionStrings!.Default.ShouldBe(plain);
    }

    [Fact]
    public async Task Deactivated_profile_makes_the_configuration_inactive()
    {
        var tenant = await CreateTenantEntityAsync("beta", null);
        var profile = new TenantProfile(tenant.Id, TenantTier.Shared);
        profile.Deactivate();
        await Profiles.InsertAsync(profile, autoSave: true);

        (await TenantStore.FindAsync("BETA"))!.IsActive.ShouldBeFalse();
    }

    [Fact]
    public async Task Tenant_without_a_profile_is_active()
    {
        var tenant = await CreateTenantEntityAsync("gamma", null);

        (await TenantStore.FindAsync(tenant.Id))!.IsActive.ShouldBeTrue();
    }

    [Fact]
    public void Unprotect_leaves_plain_values_alone()
        => Protector.Unprotect("Data Source=x.db").ShouldBe("Data Source=x.db");

    [Fact]
    public void Protect_then_unprotect_round_trips()
        => Protector.Unprotect(Protector.Protect("Server=db1;Password=s3cret")).ShouldBe("Server=db1;Password=s3cret");
}
