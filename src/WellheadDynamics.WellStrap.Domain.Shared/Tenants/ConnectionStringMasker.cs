using System;
using System.Data.Common;

namespace WellheadDynamics.WellStrap.Tenants;

/// <summary>
/// Removes the password from a connection string. Use it before a connection
/// string is returned to a client or written to a log.
/// </summary>
public static class ConnectionStringMasker
{
    public const string Masked = "****";

    private static readonly string[] SecretKeys = { "password", "pwd" };

    public static string Mask(string? connectionString)
    {
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            return "";
        }

        try
        {
            var builder = new DbConnectionStringBuilder { ConnectionString = connectionString };
            foreach (var key in SecretKeys)
            {
                if (builder.ContainsKey(key))
                {
                    builder[key] = Masked;
                }
            }

            return builder.ConnectionString;
        }
        catch (ArgumentException)
        {
            // Unparseable text could hold anything, so none of it is shown.
            return Masked;
        }
    }
}
