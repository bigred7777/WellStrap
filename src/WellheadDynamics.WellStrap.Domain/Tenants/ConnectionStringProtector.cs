using System;
using Volo.Abp.DependencyInjection;
using Volo.Abp.Security.Encryption;

namespace WellheadDynamics.WellStrap.Tenants;

/// <summary>
/// Encrypts tenant connection strings before they are stored, and decrypts
/// them when they are needed to open a connection.
/// </summary>
public class ConnectionStringProtector : ITransientDependency
{
    public const string Prefix = "enc:";

    private readonly IStringEncryptionService _encryption;

    public ConnectionStringProtector(IStringEncryptionService encryption)
    {
        _encryption = encryption;
    }

    public string Protect(string plain)
    {
        return Prefix + _encryption.Encrypt(plain);
    }

    /// <summary>Values without the prefix were stored unencrypted and are returned as they are.</summary>
    public string Unprotect(string stored)
    {
        if (!stored.StartsWith(Prefix, StringComparison.Ordinal))
        {
            return stored;
        }

        return _encryption.Decrypt(stored.Substring(Prefix.Length))!;
    }
}
