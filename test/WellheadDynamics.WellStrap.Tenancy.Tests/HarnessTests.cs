using System.Threading.Tasks;
using Shouldly;
using Volo.Abp.Identity;
using Xunit;

namespace WellheadDynamics.WellStrap.Tenancy;

public class HarnessTests : WellStrapTenancyTestBase
{
    [Fact]
    public async Task Host_database_is_a_file_and_has_identity_tables()
    {
        var users = GetRequiredService<IIdentityUserRepository>();
        (await users.GetCountAsync()).ShouldBeGreaterThanOrEqualTo(0);
        Databases.FileExists("host").ShouldBeTrue();
    }

    [Fact]
    public async Task Nothing_writes_to_the_host_database_behind_a_test()
    {
        // ABP can save its setting definitions on a background task at start-up. Tests keep that off.
        await Task.Delay(1500);
        (await GetRequiredService<Volo.Abp.SettingManagement.ISettingDefinitionRecordRepository>().GetCountAsync()).ShouldBe(0);
    }

    [Fact]
    public void Tenant_connection_strings_point_at_distinct_files()
    {
        Databases.NewTenantConnectionString("a")
            .ShouldNotBe(Databases.NewTenantConnectionString("b"));
    }
}
