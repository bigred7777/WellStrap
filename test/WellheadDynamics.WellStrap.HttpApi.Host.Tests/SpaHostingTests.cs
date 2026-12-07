using System;
using System.IO;
using System.Net;
using System.Threading.Tasks;
using Shouldly;
using Xunit;

namespace WellheadDynamics.WellStrap.Host;

/// <summary>
/// The React app is built into the host's wwwroot/app. Its index page carries
/// the marker "ws-spa". If the app has not been built on this machine, these
/// tests put a stand-in index page there and remove it afterwards.
/// </summary>
public class SpaHostingTests : WellStrapHostTestBase, IDisposable
{
    private readonly string? _standInIndex;

    public SpaHostingTests()
    {
        var appDirectory = Path.Combine(HostProject.FindDirectory(), "wwwroot", "app");
        var index = Path.Combine(appDirectory, "index.html");
        if (!File.Exists(index))
        {
            Directory.CreateDirectory(appDirectory);
            File.WriteAllText(index, "<!doctype html><html><head><meta name=\"ws-spa\" content=\"stand-in\"></head><body></body></html>");
            _standInIndex = index;
        }
    }

    public new void Dispose()
    {
        if (_standInIndex != null)
        {
            File.Delete(_standInIndex);
        }

        base.Dispose();
    }

    [Theory]
    [InlineData("/app/")]
    [InlineData("/app")]
    [InlineData("/app/users")]
    [InlineData("/app/tenants/123")]
    [InlineData("/app/auth/callback?code=abc&state=xyz")]
    public async Task Spa_routes_return_the_index_page(string path)
    {
        var res = await ClientFor("wellstrap.test").GetAsync(path);

        res.StatusCode.ShouldBe(HttpStatusCode.OK);
        res.Content.Headers.ContentType!.MediaType.ShouldBe("text/html");
        (await res.Content.ReadAsStringAsync()).ShouldContain("ws-spa");
    }

    [Fact]
    public async Task Index_page_is_never_cached_so_a_new_release_is_picked_up()
    {
        var res = await ClientFor("wellstrap.test").GetAsync("/app/");

        res.Headers.CacheControl!.NoCache.ShouldBeTrue();
    }

    [Fact]
    public async Task Root_redirects_to_the_app()
    {
        var res = await NoRedirectClientFor("wellstrap.test").GetAsync("/");

        res.StatusCode.ShouldBe(HttpStatusCode.Redirect);
        res.Headers.Location!.ToString().ShouldBe("/app/");
    }

    [Fact]
    public async Task Unknown_api_path_is_not_served_the_index_page()
    {
        var res = await ClientFor("wellstrap.test").GetAsync("/api/does-not-exist");

        res.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await res.Content.ReadAsStringAsync()).ShouldNotContain("ws-spa");
    }

    [Fact]
    public async Task Paths_outside_the_app_are_not_served_the_index_page()
    {
        var res = await ClientFor("wellstrap.test").GetAsync("/some/other/page");

        res.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Tenant_subdomain_serves_the_app_too()
    {
        await CreateAsync("spa-t", Tenants.TenantTier.Shared);

        var html = await ClientFor("spa-t.wellstrap.test").GetStringAsync("/app/");

        html.ShouldContain("ws-spa");
    }

    [Fact]
    public async Task Built_app_files_are_served_when_the_app_has_been_built()
    {
        var assets = Path.Combine(HostProject.FindDirectory(), "wwwroot", "app", "assets");
        if (!Directory.Exists(assets))
        {
            return; // The app has not been built on this machine; the stand-in index has no files.
        }

        var script = Path.GetFileName(Directory.GetFiles(assets, "*.js")[0]);

        var res = await ClientFor("wellstrap.test").GetAsync($"/app/assets/{script}");

        res.StatusCode.ShouldBe(HttpStatusCode.OK);
        res.Content.Headers.ContentType!.MediaType!.ShouldEndWith("javascript");
    }
}
