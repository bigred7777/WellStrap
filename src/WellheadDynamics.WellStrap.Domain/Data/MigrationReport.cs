using System.Collections.Generic;
using System.Linq;

namespace WellheadDynamics.WellStrap.Data;

/// <summary>The outcome of upgrading one database. Database is "Host" for the central database, otherwise the tenant's name.</summary>
public record MigrationResult(string Database, bool Succeeded, string? Error);

/// <summary>The outcome of one run of the upgrade command across the central database and every dedicated tenant database.</summary>
public class MigrationReport
{
    public const string HostDatabaseName = "Host";

    private readonly List<MigrationResult> _results = new();

    public IReadOnlyList<MigrationResult> Results => _results;

    public bool HasFailures => _results.Any(r => !r.Succeeded);

    public void Add(MigrationResult result) => _results.Add(result);
}
