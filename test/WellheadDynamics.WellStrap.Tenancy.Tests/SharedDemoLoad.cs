using System;
using System.IO;
using System.Threading;
using Microsoft.Data.Sqlite;

namespace WellheadDynamics.WellStrap.Tenancy;

/// <summary>
/// One full demo load per test run, kept as a database file. The first test that asks
/// makes it; every later one copies it into its own host database.
/// </summary>
internal static class SharedDemoLoad
{
    /// <summary>
    /// Tests that use the shared load get the same tenant ID, and the product's "a load is
    /// already running" lock is held per tenant ID for the whole process. So these tests
    /// run one after another, in this collection.
    /// </summary>
    public const string Collection = "Shared demo load";

    public static readonly SemaphoreSlim Gate = new(1, 1);

    private static int _loads;

    /// <summary>How many times a load was run to make the file. One, unless a run crosses midnight.</summary>
    public static int Loads => _loads;

    public static string? Path { get; private set; }

    public static Guid TenantId { get; private set; }

    /// <summary>The demo data is dated from the day it is loaded, so the file is only good for that day.</summary>
    public static DateOnly Day { get; private set; }

    public static bool IsReadyFor(DateOnly day) => Path != null && Day == day;

    public static void Keep(string hostConnectionString, Guid tenantId, DateOnly day)
    {
        var directory = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "wellstrap-tests");
        Directory.CreateDirectory(directory);
        var path = System.IO.Path.Combine(directory, $"demo-load-{Guid.NewGuid():N}.db");
        Copy(hostConnectionString, $"Data Source={path};Pooling=False");

        Path = path;
        TenantId = tenantId;
        Day = day;
        Interlocked.Increment(ref _loads);
        AppDomain.CurrentDomain.ProcessExit += (_, _) =>
        {
            try
            {
                File.Delete(path);
            }
            catch (IOException)
            {
                // Left for the OS temp cleanup.
            }
        };
    }

    public static void CopyInto(string hostConnectionString) =>
        Copy($"Data Source={Path};Mode=ReadOnly;Pooling=False", hostConnectionString);

    /// <summary>Copies a whole database with SQLite's own backup, which takes the locks it needs.</summary>
    private static void Copy(string from, string to)
    {
        using var source = new SqliteConnection(from);
        using var destination = new SqliteConnection(to);
        source.Open();
        destination.Open();
        source.BackupDatabase(destination);
    }
}
