using System;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.Data.Sqlite;
using Shouldly;
using Volo.Abp.Domain.Entities;
using Volo.Abp.Domain.Repositories;
using WellheadDynamics.WellStrap.Tenants;
using WellheadDynamics.WellStrap.Wells;
using Xunit;

namespace WellheadDynamics.WellStrap.Tenancy.Wells;

public class WellIsolationTests : WellsTestBase
{
    private IWellsAppService Wells => GetRequiredService<IWellsAppService>();
    private IRepository<Well, Guid> WellRepository => GetRequiredService<IRepository<Well, Guid>>();

    private async Task<Guid> AddOneWellAsync(Guid tenant, string api)
    {
        Guid id = default;
        await InTenantAsync(tenant, async () =>
        {
            var b = await SeedBasicsAsync();
            id = (await AddWellAsync(b, "1", api: api)).well.Id;
        });
        return id;
    }

    private async Task<long> CountWellsInFileAsync(string connectionStringOrName, bool isName)
    {
        var source = isName ? $"Data Source={Databases.PathFor(connectionStringOrName)};Mode=ReadOnly" : connectionStringOrName;
        await using var connection = new SqliteConnection(source);
        await connection.OpenAsync();
        await using var command = connection.CreateCommand();
        command.CommandText = "SELECT COUNT(*) FROM WsWells";
        return (long)(await command.ExecuteScalarAsync())!;
    }

    [Fact]
    public async Task Shared_tenants_cannot_see_each_others_wells()
    {
        var a = await NewTenantAsync("wiso-a");
        var b = await NewTenantAsync("wiso-b");
        await AddOneWellAsync(a, "3001591234");

        await InTenantAsync(b, async () => (await WellRepository.GetCountAsync()).ShouldBe(0));
        await InTenantAsync(a, async () => (await WellRepository.GetCountAsync()).ShouldBe(1));
    }

    [Fact]
    public async Task Shared_tenant_cannot_load_or_change_another_tenants_well_by_id()
    {
        var a = await NewTenantAsync("wiso-id-a");
        var b = await NewTenantAsync("wiso-id-b");
        var wellId = await AddOneWellAsync(a, "3001591234");

        await InTenantAsync(b, async () =>
        {
            await Should.ThrowAsync<EntityNotFoundException>(() => Wells.GetAsync(wellId));
            await Should.ThrowAsync<EntityNotFoundException>(() => Wells.DeleteAsync(wellId));
            await Should.ThrowAsync<EntityNotFoundException>(() => Wells.AddWellboreAsync(wellId, new SaveWellboreDto()));
        });
        await InTenantAsync(a, async () => (await Wells.GetAsync(wellId)).Wellbores.Count.ShouldBe(1));
    }

    [Fact]
    public async Task Dedicated_tenants_wells_are_stored_in_its_own_database()
    {
        var dedicated = await NewTenantAsync("wiso-ded", TenantTier.Dedicated);
        await AddOneWellAsync(dedicated, "3001591234");

        (await CountWellsInFileAsync("wiso-ded", isName: true)).ShouldBe(1);
        (await CountWellsInFileAsync(Databases.HostConnectionString, isName: false)).ShouldBe(0);
    }

    [Fact]
    public async Task Same_api_number_may_exist_in_two_tenants()
    {
        var a = await NewTenantAsync("wiso-api-a");
        var b = await NewTenantAsync("wiso-api-b");
        await AddOneWellAsync(a, "3001591234");
        await AddOneWellAsync(b, "3001591234");

        await InTenantAsync(b, async () => (await WellRepository.GetCountAsync()).ShouldBe(1));
    }
}
