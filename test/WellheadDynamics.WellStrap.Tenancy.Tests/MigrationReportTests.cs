using System.Linq;
using System.Threading.Tasks;
using Shouldly;
using WellheadDynamics.WellStrap.Data;
using WellheadDynamics.WellStrap.Tenants;
using Xunit;

namespace WellheadDynamics.WellStrap.Tenancy;

public class MigrationReportTests : WellStrapTenancyTestBase
{
    private ITenantAdminAppService TenantAdmin => GetRequiredService<ITenantAdminAppService>();
    private WellStrapDbMigrationService MigrationService => GetRequiredService<WellStrapDbMigrationService>();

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

    [Fact]
    public async Task Report_lists_host_and_each_dedicated_tenant_and_continues_after_a_failure()
    {
        await CreateAsync("up-ok", TenantTier.Dedicated);
        await CreateAsync("up-bad", TenantTier.Dedicated);
        await CreateAsync("up-shared", TenantTier.Shared);
        FailMigrationsFor("up-bad");

        var report = await MigrationService.MigrateDatabasesAsync();

        report.HasFailures.ShouldBeTrue();
        report.Results.Select(r => r.Database).ShouldBe(new[] { "Host", "up-bad", "up-ok" }, ignoreOrder: true);
        report.Results.Single(r => r.Database == "up-bad").Succeeded.ShouldBeFalse();
        report.Results.Single(r => r.Database == "up-bad").Error.ShouldNotBeNullOrWhiteSpace();
        report.Results.Single(r => r.Database == "up-ok").Succeeded.ShouldBeTrue();
        report.Results.Single(r => r.Database == "Host").Succeeded.ShouldBeTrue();
    }

    [Fact]
    public async Task Report_has_no_failures_when_every_database_upgrades()
    {
        await CreateAsync("fine", TenantTier.Dedicated);

        var report = await MigrationService.MigrateDatabasesAsync();

        report.HasFailures.ShouldBeFalse();
        report.Results.Select(r => r.Database).ShouldBe(new[] { "Host", "fine" }, ignoreOrder: true);
    }

    [Fact]
    public async Task Host_failure_stops_the_run_before_any_tenant()
    {
        await CreateAsync("after-host", TenantTier.Dedicated);
        FailMigrationsFor("host");

        var report = await MigrationService.MigrateDatabasesAsync();

        report.HasFailures.ShouldBeTrue();
        report.Results.Select(r => r.Database).ShouldBe(new[] { "Host" });
    }
}
