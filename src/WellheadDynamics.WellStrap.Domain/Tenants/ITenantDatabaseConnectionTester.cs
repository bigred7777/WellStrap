using System.Threading.Tasks;

namespace WellheadDynamics.WellStrap.Tenants;

public record ConnectionTestResult(bool Succeeded, string? Error);

/// <summary>Checks that a dedicated tenant's database server can be reached with a connection string.</summary>
public interface ITenantDatabaseConnectionTester
{
    Task<ConnectionTestResult> TestAsync(string connectionString);
}
