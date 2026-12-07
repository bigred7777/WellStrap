using System;
using System.Net.Http;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using WellheadDynamics.WellStrap.Tenancy;
using WellheadDynamics.WellStrap.Tenants;

namespace WellheadDynamics.WellStrap.Host;

/// <summary>
/// Runs the real host in memory. Each test gets its own host and its own
/// database files, so tests cannot affect one another.
/// </summary>
public abstract class WellStrapHostTestBase : IDisposable
{
    protected WebApplicationFactory<global::Program> Factory { get; } = new();

    protected T GetRequiredService<T>() where T : notnull => Factory.Services.GetRequiredService<T>();

    protected ITenantAdminAppService TenantAdmin => GetRequiredService<ITenantAdminAppService>();

    protected TestDatabases Databases => GetRequiredService<TestDatabases>();

    /// <summary>A client whose requests arrive with the given host name, over HTTPS.</summary>
    protected HttpClient ClientFor(string host) => Factory.CreateClient(new WebApplicationFactoryClientOptions
    {
        BaseAddress = new Uri($"https://{host}"),
        AllowAutoRedirect = true
    });

    protected HttpClient NoRedirectClientFor(string host) => Factory.CreateClient(new WebApplicationFactoryClientOptions
    {
        BaseAddress = new Uri($"https://{host}"),
        AllowAutoRedirect = false
    });

    protected Task<TenantAdminDto> CreateAsync(string name, TenantTier tier)
    {
        return TenantAdmin.CreateAsync(new CreateTenantDto
        {
            Name = name,
            Tier = tier,
            ConnectionString = tier == TenantTier.Dedicated ? Databases.NewTenantConnectionString(name) : null,
            AdminEmailAddress = $"admin@{name}.test",
            AdminPassword = "1q2w3E*"
        });
    }

    public void Dispose()
    {
        Factory.Dispose();
        GC.SuppressFinalize(this);
    }
}
