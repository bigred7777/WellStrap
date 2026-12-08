using System;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.Data.Sqlite;
using Shouldly;
using Volo.Abp.Domain.Entities;
using WellheadDynamics.WellStrap.Tenants;
using WellheadDynamics.WellStrap.Wells;
using Xunit;

namespace WellheadDynamics.WellStrap.Tenancy.Wells;

public class WellDetailIsolationTests : WellDetailTestBase
{
    private IWellDetailAppService Service => GetRequiredService<IWellDetailAppService>();

    private async Task<(Guid wellId, Guid stringId)> AddStringAsync(Guid tenant)
    {
        Guid wellId = default, stringId = default;
        await InTenantAsync(tenant, async () =>
        {
            var d = await SeedDetailAsync();
            wellId = d.Well.Id;
            var detail = await Service.RunStringAsync(wellId, new RunStringDto
            {
                WellboreId = d.WellboreId, StringTypeId = d.Surface, RunDate = new DateOnly(2012, 3, 1)
            });
            stringId = detail.Wellbores[0].Strings.Single().Id;
        });
        return (wellId, stringId);
    }

    [Fact]
    public async Task Shared_tenant_cannot_read_or_change_another_tenants_well_detail()
    {
        var a = await NewTenantAsync("wdi-a");
        var b = await NewTenantAsync("wdi-b");
        var (wellId, stringId) = await AddStringAsync(a);

        await InTenantAsync(b, async () =>
        {
            await Should.ThrowAsync<EntityNotFoundException>(() => Service.GetAsync(wellId));
            await Should.ThrowAsync<EntityNotFoundException>(() =>
                Service.PullStringAsync(wellId, stringId, new PullStringDto { PulledDate = new DateOnly(2020, 1, 1) }));
            await Should.ThrowAsync<EntityNotFoundException>(() => Service.DeleteStringAsync(wellId, stringId));
        });
        await InTenantAsync(a, async () =>
            (await Service.GetAsync(wellId)).Wellbores[0].Strings.Single().PulledDate.ShouldBeNull());
    }

    [Fact]
    public async Task Dedicated_tenants_strings_are_stored_in_its_own_database()
    {
        var dedicated = await NewTenantAsync("wdi-ded", TenantTier.Dedicated);
        await AddStringAsync(dedicated);

        (await CountAsync($"Data Source={Databases.PathFor("wdi-ded")};Mode=ReadOnly")).ShouldBe(1);
        (await CountAsync(Databases.HostConnectionString)).ShouldBe(0);
    }

    private static async Task<long> CountAsync(string connectionString)
    {
        await using var connection = new SqliteConnection(connectionString);
        await connection.OpenAsync();
        await using var command = connection.CreateCommand();
        command.CommandText = "SELECT COUNT(*) FROM WsStrings";
        return (long)(await command.ExecuteScalarAsync())!;
    }
}
