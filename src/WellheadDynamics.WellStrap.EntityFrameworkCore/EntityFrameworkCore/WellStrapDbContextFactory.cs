using System;
using System.IO;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using Microsoft.Extensions.Configuration;

namespace WellheadDynamics.WellStrap.EntityFrameworkCore;

/* This class is needed for EF Core console commands
 * (like Add-Migration and Update-Database commands) */
public class WellStrapDbContextFactory : IDesignTimeDbContextFactory<WellStrapDbContext>
{
    public WellStrapDbContext CreateDbContext(string[] args)
    {
        var configuration = BuildConfiguration();
        
        WellStrapEfCoreEntityExtensionMappings.Configure();

        var builder = new DbContextOptionsBuilder<WellStrapDbContext>()
            .UseSqlServer(configuration.GetConnectionString("Default"));
        
        return new WellStrapDbContext(builder.Options);
    }

    private static IConfigurationRoot BuildConfiguration()
    {
        var builder = new ConfigurationBuilder()
            .SetBasePath(Path.Combine(Directory.GetCurrentDirectory(), "../WellheadDynamics.WellStrap.DbMigrator/"))
            .AddJsonFile("appsettings.json", optional: false)
            .AddEnvironmentVariables();

        return builder.Build();
    }
}
