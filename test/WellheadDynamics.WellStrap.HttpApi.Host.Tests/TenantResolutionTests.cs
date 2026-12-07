using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Threading.Tasks;
using Shouldly;
using WellheadDynamics.WellStrap.Tenants;
using Xunit;

namespace WellheadDynamics.WellStrap.Host;

public class TenantResolutionTests : WellStrapHostTestBase
{
    private const string ConfigUrl = "/api/abp/application-configuration";

    [Fact]
    public async Task Subdomain_resolves_its_tenant()
    {
        var t = await CreateAsync("acme", TenantTier.Shared);

        var json = await ClientFor("acme.wellstrap.test").GetFromJsonAsync<JsonElement>(ConfigUrl);

        json.GetProperty("currentTenant").GetProperty("id").GetGuid().ShouldBe(t.Id);
        json.GetProperty("currentTenant").GetProperty("name").GetString().ShouldBe("acme");
    }

    [Fact]
    public async Task Subdomain_resolves_a_dedicated_tenant()
    {
        var t = await CreateAsync("ded", TenantTier.Dedicated);

        var json = await ClientFor("ded.wellstrap.test").GetFromJsonAsync<JsonElement>(ConfigUrl);

        json.GetProperty("currentTenant").GetProperty("id").GetGuid().ShouldBe(t.Id);
    }

    [Fact]
    public async Task Bare_domain_is_the_host_side()
    {
        var json = await ClientFor("wellstrap.test").GetFromJsonAsync<JsonElement>(ConfigUrl);

        json.GetProperty("currentTenant").GetProperty("isAvailable").GetBoolean().ShouldBeFalse();
    }

    [Fact] // Review Focus 2
    public async Task Unknown_subdomain_is_a_404_tenant_not_found_page()
    {
        var res = await ClientFor("nobody.wellstrap.test").GetAsync(ConfigUrl);

        res.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await res.Content.ReadAsStringAsync()).ShouldContain("Tenant not found");
    }

    [Fact] // Review Focus 3
    public async Task Deactivated_tenant_requests_are_refused()
    {
        var t = await CreateAsync("closed", TenantTier.Shared);
        await TenantAdmin.DeactivateAsync(t.Id);

        var res = await ClientFor("closed.wellstrap.test").GetAsync(ConfigUrl);

        res.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await res.Content.ReadAsStringAsync()).ShouldContain("deactivated");
    }

    [Fact]
    public async Task Reactivated_tenant_is_served_again()
    {
        var t = await CreateAsync("reopen", TenantTier.Shared);
        await TenantAdmin.DeactivateAsync(t.Id);
        await TenantAdmin.ActivateAsync(t.Id);

        var res = await ClientFor("reopen.wellstrap.test").GetAsync(ConfigUrl);

        res.StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Theory]
    [InlineData("?__tenant={0}")]
    public async Task Query_string_cannot_override_the_subdomain_tenant(string suffix)
    {
        var a = await CreateAsync("qa", TenantTier.Shared);
        var b = await CreateAsync("qb", TenantTier.Shared);

        var json = await ClientFor("qa.wellstrap.test")
            .GetFromJsonAsync<JsonElement>(ConfigUrl + string.Format(suffix, b.Id));

        json.GetProperty("currentTenant").GetProperty("id").GetGuid().ShouldBe(a.Id);
    }

    [Fact]
    public async Task Header_and_cookie_cannot_select_a_tenant_on_the_host_side()
    {
        var b = await CreateAsync("hb", TenantTier.Shared);
        var client = ClientFor("wellstrap.test");
        client.DefaultRequestHeaders.Add("__tenant", b.Id.ToString());
        client.DefaultRequestHeaders.Add("Cookie", $"__tenant={b.Id}");

        var json = await client.GetFromJsonAsync<JsonElement>(ConfigUrl);

        json.GetProperty("currentTenant").GetProperty("isAvailable").GetBoolean().ShouldBeFalse();
    }

    [Fact]
    public async Task Abp_tenant_management_api_is_not_exposed()
    {
        var res = await ClientFor("wellstrap.test").GetAsync("/api/multi-tenancy/tenants");

        res.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Theory]
    [InlineData("wellstrap.test")]
    [InlineData("acme2.wellstrap.test")]
    public async Task React_client_can_start_sign_in_from_the_host_and_from_a_tenant_subdomain(string host)
    {
        await CreateAsync("acme2", TenantTier.Shared);
        var url = "/connect/authorize?client_id=WellStrap_React&response_type=code&scope=openid%20profile%20email%20roles%20offline_access%20WellStrap"
                  + $"&redirect_uri=https%3A%2F%2F{host}%2Fapp%2Fauth%2Fcallback"
                  + "&code_challenge=E9Melhoa2OwvFrEMTJguCHaoeK1t8URWbuGJSstw-cM&code_challenge_method=S256&state=x";

        var res = await NoRedirectClientFor(host).GetAsync(url);

        // A valid request is sent on to the sign-in page. An unknown client or redirect address is a 400.
        res.StatusCode.ShouldBe(HttpStatusCode.Redirect);
        res.Headers.Location!.ToString().ShouldContain("/Account/Login");
    }

    [Fact]
    public async Task React_client_cannot_redirect_to_another_site()
    {
        var url = "/connect/authorize?client_id=WellStrap_React&response_type=code&scope=openid"
                  + "&redirect_uri=https%3A%2F%2Fevil.example%2Fapp%2Fauth%2Fcallback"
                  + "&code_challenge=E9Melhoa2OwvFrEMTJguCHaoeK1t8URWbuGJSstw-cM&code_challenge_method=S256&state=x";

        var res = await NoRedirectClientFor("wellstrap.test").GetAsync(url);

        res.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Fact] // Review Focus 5
    public async Task React_client_can_start_sign_in_on_a_dedicated_tenant_subdomain()
    {
        await CreateAsync("ded5", TenantTier.Dedicated);
        var url = "/connect/authorize?client_id=WellStrap_React&response_type=code&scope=openid%20profile%20email%20roles%20offline_access%20WellStrap"
                  + "&redirect_uri=https%3A%2F%2Fded5.wellstrap.test%2Fapp%2Fauth%2Fcallback"
                  + "&code_challenge=E9Melhoa2OwvFrEMTJguCHaoeK1t8URWbuGJSstw-cM&code_challenge_method=S256&state=x";

        var res = await NoRedirectClientFor("ded5.wellstrap.test").GetAsync(url);

        res.StatusCode.ShouldBe(HttpStatusCode.Redirect);
        res.Headers.Location!.ToString().ShouldContain("/Account/Login");
    }
}
