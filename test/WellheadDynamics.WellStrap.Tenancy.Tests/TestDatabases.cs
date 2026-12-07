using System;
using System.IO;
using Microsoft.Data.Sqlite;

namespace WellheadDynamics.WellStrap.Tenancy;

/// <summary>
/// Gives each connection string its own SQLite file in a temporary directory,
/// so dedicated-tier tenants really are in separate databases.
/// </summary>
public class TestDatabases : IDisposable
{
    private readonly string _directory;

    public TestDatabases()
    {
        _directory = Path.Combine(Path.GetTempPath(), "wellstrap-tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_directory);
    }

    public string HostConnectionString => ConnectionStringFor("host");

    public string UnreachableConnectionString => "Data Source=/nonexistent-dir/unreachable.db;Mode=ReadWrite";

    public string NewTenantConnectionString(string name) => ConnectionStringFor(name);

    public bool FileExists(string name) => File.Exists(PathFor(name));

    public string PathFor(string name) => Path.Combine(_directory, name + ".db");

    private string ConnectionStringFor(string name) => $"Data Source={PathFor(name)}";

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        try
        {
            Directory.Delete(_directory, recursive: true);
        }
        catch (IOException)
        {
            // A file still held open is left for the OS temp cleanup.
        }
    }
}
