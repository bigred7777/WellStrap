using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Microsoft.Data.SqlClient;
using Volo.Abp.DependencyInjection;

namespace WellheadDynamics.WellStrap.Tenants;

public class SqlServerTenantDatabaseConnectionTester : ITenantDatabaseConnectionTester, ITransientDependency
{
    private const int TimeoutSeconds = 5;
    private const int CannotOpenDatabase = 4060;

    public async Task<ConnectionTestResult> TestAsync(string connectionString)
    {
        SqlConnectionStringBuilder builder;
        try
        {
            builder = new SqlConnectionStringBuilder(connectionString) { ConnectTimeout = TimeoutSeconds };
        }
        catch (Exception ex) when (ex is ArgumentException or FormatException or KeyNotFoundException)
        {
            return new ConnectionTestResult(false, "The connection string is not valid.");
        }

        try
        {
            await OpenAsync(builder);
            return new ConnectionTestResult(true, null);
        }
        catch (SqlException ex) when (ex.Number == CannotOpenDatabase)
        {
            // The database does not exist yet. Provisioning creates it, so the
            // test passes if the server accepts the login.
            try
            {
                builder.InitialCatalog = "master";
                await OpenAsync(builder);
                return new ConnectionTestResult(true, null);
            }
            catch (SqlException inner)
            {
                return Failed(inner, connectionString);
            }
        }
        catch (SqlException ex)
        {
            return Failed(ex, connectionString);
        }
    }

    private static async Task OpenAsync(SqlConnectionStringBuilder builder)
    {
        await using var connection = new SqlConnection(builder.ConnectionString);
        await connection.OpenAsync();
    }

    private static ConnectionTestResult Failed(SqlException ex, string connectionString)
    {
        var message = ex.Message.Replace(connectionString, ConnectionStringMasker.Mask(connectionString));
        return new ConnectionTestResult(false, message);
    }
}
