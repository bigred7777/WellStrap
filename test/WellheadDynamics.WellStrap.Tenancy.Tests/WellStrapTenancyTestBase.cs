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
}
