using System.Collections.Generic;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Volo.Abp.MultiTenancy;

namespace WellheadDynamics.WellStrap.Tenancy;

public abstract class WellStrapTenancyTestBase : WellStrapTestBase<WellStrapTenancyTestModule>
{
    protected ICurrentTenant CurrentTenant => GetRequiredService<ICurrentTenant>();

    protected TestDatabases Databases => GetRequiredService<TestDatabases>();

    /// <summary>Makes the next schema migration throw once.</summary>
    protected void FailNextMigration() => GetRequiredService<TestMigrationFaults>().FailNext = true;

    /// <summary>Makes every schema migration against the named database file throw.</summary>
    protected void FailMigrationsFor(string name) =>
        GetRequiredService<TestMigrationFaults>().FailingDatabases.Add(name);

    protected override void BeforeAddApplication(IServiceCollection services)
    {
        // The sign-in client is seeded from configuration, as it is when the site provisions a tenant.
        var builder = new ConfigurationBuilder();
        builder.AddJsonFile("appsettings.json", false);
        builder.AddJsonFile("appsettings.secrets.json", true);
        builder.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["OpenIddict:Applications:WellStrap_React:ClientId"] = "WellStrap_React",
            ["OpenIddict:Applications:WellStrap_React:RootUrl"] = "https://wellstrap.test"
        });
        services.ReplaceConfiguration(builder.Build());
    }
}
