using System.Collections.Generic;

namespace WellheadDynamics.WellStrap.Host;

/// <summary>Configuration the host runs with under test.</summary>
public static class TestSettings
{
    public const string ProductDomain = "wellstrap.test";

    public static readonly Dictionary<string, string?> Values = new()
    {
        ["App:SelfUrl"] = "https://" + ProductDomain,
        ["App:TenantDomainFormat"] = "{0}." + ProductDomain,
        ["AuthServer:Authority"] = "https://" + ProductDomain,
        ["OpenIddict:Applications:WellStrap_React:ClientId"] = "WellStrap_React",
        ["OpenIddict:Applications:WellStrap_React:RootUrl"] = "https://" + ProductDomain
    };
}
