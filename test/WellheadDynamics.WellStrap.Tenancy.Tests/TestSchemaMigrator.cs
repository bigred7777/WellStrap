using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.DependencyInjection;
using WellheadDynamics.WellStrap.Data;
using WellheadDynamics.WellStrap.EntityFrameworkCore;

namespace WellheadDynamics.WellStrap.Tenancy;

/// <summary>Failures a test asks the migrator to simulate.</summary>
public class TestMigrationFaults
{
    public bool FailNext { get; set; }
    public HashSet<string> FailingDatabases { get; } = new();
}

/// <summary>
/// Creates the tables for whichever database the current tenant resolves to.
/// SQL Server migrations cannot run on SQLite, so tests create tables from the model.
/// </summary>
public class TestSchemaMigrator : IWellStrapDbSchemaMigrator
{
    private readonly IServiceProvider _serviceProvider;
    private readonly TestMigrationFaults _faults;

    public TestSchemaMigrator(IServiceProvider serviceProvider, TestMigrationFaults faults)
    {
        _serviceProvider = serviceProvider;
        _faults = faults;
    }

    public async Task MigrateAsync()
    {
        var dbContext = _serviceProvider.GetRequiredService<WellStrapDbContext>();
        var connectionString = dbContext.Database.GetConnectionString() ?? "";

        if (_faults.FailNext)
        {
            _faults.FailNext = false;
            throw new InvalidOperationException("Simulated migration failure.");
        }

        foreach (var name in _faults.FailingDatabases)
        {
            if (connectionString.Contains(name + ".db", StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidOperationException($"Simulated migration failure for {name}.");
            }
        }

        var creator = dbContext.GetService<IRelationalDatabaseCreator>();
        if (!await creator.HasTablesAsync())
        {
            await creator.CreateTablesAsync();
        }
    }
}
