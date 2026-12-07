using System.Threading.Tasks;
using WellheadDynamics.WellStrap.Tenants;

namespace WellheadDynamics.WellStrap.Tenancy;

/// <summary>Stands in for the SQL Server connection test. Only the known unreachable string fails.</summary>
public class FakeConnectionTester : ITenantDatabaseConnectionTester
{
    private readonly TestDatabases _databases;

    public FakeConnectionTester(TestDatabases databases)
    {
        _databases = databases;
    }

    public Task<ConnectionTestResult> TestAsync(string connectionString)
    {
        return Task.FromResult(connectionString == _databases.UnreachableConnectionString
            ? new ConnectionTestResult(false, "cannot open")
            : new ConnectionTestResult(true, null));
    }
}
