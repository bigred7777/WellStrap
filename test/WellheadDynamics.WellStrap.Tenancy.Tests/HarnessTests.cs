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
    public void Tenant_connection_strings_point_at_distinct_files()
    {
        Databases.NewTenantConnectionString("a")
            .ShouldNotBe(Databases.NewTenantConnectionString("b"));
    }
}
