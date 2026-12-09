using System;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.Data.Sqlite;
using Shouldly;
using Volo.Abp;
using Volo.Abp.Authorization;
using WellheadDynamics.WellStrap.DemoData;
using WellheadDynamics.WellStrap.Permissions;
using WellheadDynamics.WellStrap.Tenants;
using WellheadDynamics.WellStrap.Wells;
using Xunit;

namespace WellheadDynamics.WellStrap.Tenancy.DemoData;

public class DemoDataAppServiceTests : WellsTestBase
{
    private IDemoDataAppService Demo => GetRequiredService<IDemoDataAppService>();
    private IWellsAppService Wells => GetRequiredService<IWellsAppService>();

    [Fact]
    public async Task Load_fills_an_empty_tenant_and_the_well_list_shows_300()
    {
        var tenant = await NewTenantAsync("demo-load");
        await InTenantAsync(tenant, async () =>
        {
            (await Demo.GetStatusAsync()).CanLoad.ShouldBeTrue();
            await Demo.LoadAsync();
        });
        await InTenantAsync(tenant, async () =>
        {
            var status = await Demo.GetStatusAsync();
            status.CanLoad.ShouldBeFalse();
            status.WellCount.ShouldBe(300);

            var page = await Wells.GetListAsync(new WellListInput { Filter = "Mesa Verde", Sorting = "wellNumber", MaxResultCount = 100 });
            page.TotalCount.ShouldBe(20);
            var sidetracked = page.Items.Single(x => x.WellNumber == "2H");
            sidetracked.CompletionCount.ShouldBe(2);
            sidetracked.StatusCode.ShouldBe("PA");
            sidetracked.OperatorName.ShouldBe("Caprock Ridge Energy");

            var overview = await Wells.GetAsync(sidetracked.Id);
            overview.Wellbores.Select(x => x.Name).ShouldBe(new[] { "Original hole", "Sidetrack 1" });
            overview.Wellbores[1].Completions.Single().Current.LiftType!.Code.ShouldBe("ESP");
            overview.Comments!.ShouldStartWith("Demo data.");

            (await Wells.GetListAsync(new WellListInput())).TotalCount.ShouldBe(300);
        });
    }

    [Fact]
    public async Task Load_is_refused_when_the_tenant_has_a_well()
    {
        var tenant = await NewTenantAsync("demo-notempty");
        await InTenantAsync(tenant, async () =>
        {
            var b = await SeedBasicsAsync();
            await AddWellAsync(b, "1");
            (await Should.ThrowAsync<BusinessException>(() => Demo.LoadAsync()))
                .Code.ShouldBe("WellStrap:DemoData:TenantNotEmpty");
            (await Demo.GetStatusAsync()).WellCount.ShouldBe(1);
        });
    }

    [Fact]
    public async Task Second_load_while_the_first_runs_is_refused_and_leaves_300_wells()
    {
        var tenant = await NewTenantAsync("demo-twice");

        Task RunAsync() => Task.Run(() => InTenantAsync(tenant, () => Demo.LoadAsync()));
        var first = RunAsync();
        var second = RunAsync();

        var outcomes = await Task.WhenAll(Capture(first), Capture(second));
        // Says what each load ended with, so a failure here names its cause.
        outcomes.Count(x => x == null).ShouldBe(1, customMessage: string.Join(" | ", outcomes.Select(x => x?.ToString() ?? "loaded")));
        var refusal = outcomes.Single(x => x != null).ShouldBeOfType<BusinessException>();
        new[] { "WellStrap:DemoData:AlreadyRunning", "WellStrap:DemoData:TenantNotEmpty" }.ShouldContain(refusal.Code);

        await InTenantAsync(tenant, async () => (await Demo.GetStatusAsync()).WellCount.ShouldBe(300));
    }

    [Fact]
    public async Task Load_into_a_dedicated_tenant_writes_only_to_its_database()
    {
        var tenant = await NewTenantAsync("demo-ded", TenantTier.Dedicated);
        await InTenantAsync(tenant, () => Demo.LoadAsync());

        (await CountAsync($"Data Source={Databases.PathFor("demo-ded")};Mode=ReadOnly")).ShouldBe(300);
        (await CountAsync(Databases.HostConnectionString)).ShouldBe(0);
    }

    [Fact]
    public async Task Load_without_the_permission_is_refused()
    {
        var tenant = await NewTenantAsync("demo-perm");
        using (Permissions.Deny(WellStrapPermissions.DemoData))
        {
            await InTenantAsync(tenant, () => Should.ThrowAsync<AbpAuthorizationException>(() => Demo.LoadAsync()));
        }
    }

    private static async Task<Exception?> Capture(Task task)
    {
        try
        {
            await task;
            return null;
        }
        catch (Exception ex)
        {
            return ex;
        }
    }

    private static async Task<long> CountAsync(string connectionString)
    {
        await using var connection = new SqliteConnection(connectionString);
        await connection.OpenAsync();
        await using var command = connection.CreateCommand();
        command.CommandText = "SELECT COUNT(*) FROM WsWells";
        return (long)(await command.ExecuteScalarAsync())!;
    }
}
