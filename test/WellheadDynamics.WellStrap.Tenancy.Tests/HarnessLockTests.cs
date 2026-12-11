using System;
using System.Threading.Tasks;
using Microsoft.Data.Sqlite;
using Shouldly;
using WellheadDynamics.WellStrap.Operators;
using Xunit;

namespace WellheadDynamics.WellStrap.Tenancy;

/// <summary>
/// The test databases are files that several connections share. A save that meets
/// another connection reading the file has to wait for it, not be dropped.
/// </summary>
public class HarnessLockTests : WellsTestBase
{
    [Fact]
    public async Task A_save_waits_for_another_connection_that_is_reading()
    {
        var tenant = await NewTenantAsync("lock-wait");
        var operators = GetRequiredService<IOperatorsAppService>();

        await using var other = new SqliteConnection(Databases.HostConnectionString);
        await other.OpenAsync();
        var command = other.CreateCommand();
        command.CommandText = "SELECT name FROM sqlite_master";
        var reading = await command.ExecuteReaderAsync();
        (await reading.ReadAsync()).ShouldBeTrue();

        // The other connection is part-way through its rows, so it holds the file for reading.
        var release = Task.Run(async () =>
        {
            await Task.Delay(500);
            await reading.DisposeAsync();
        });

        var id = Guid.Empty;
        await InTenantAsync(tenant, async () =>
        {
            id = (await operators.CreateAsync(new SaveOperatorDto { Name = "Juniper Basin Oil" })).Id;
        });
        await release;

        await InTenantAsync(tenant, async () =>
        {
            (await operators.GetAsync(id)).Name.ShouldBe("Juniper Basin Oil");
        });
    }
}
