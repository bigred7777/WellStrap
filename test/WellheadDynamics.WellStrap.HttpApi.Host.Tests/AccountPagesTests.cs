using System.Net;
using System.Threading.Tasks;
using Shouldly;
using WellheadDynamics.WellStrap.Tenants;
using Xunit;

namespace WellheadDynamics.WellStrap.Host;

public class AccountPagesTests : WellStrapHostTestBase
{
    [Theory]
    [InlineData("/Account/Login", "login")]
    [InlineData("/Account/ForgotPassword", "forgot-password")]
    public async Task Account_page_is_ours(string path, string marker)
    {
        await CreateAsync("pages", TenantTier.Shared);

        var html = await ClientFor("pages.wellstrap.test").GetStringAsync(path);

        html.ShouldContain($"data-ws-page=\"{marker}\"");
        // The site adds a content fingerprint to the file name for caching.
        html.ShouldMatch(@"href=""/css/account(\.[a-z0-9]+)?\.css""");
        html.ShouldNotContain("bootstrap", Case.Insensitive);
        html.ShouldNotContain("lepton", Case.Insensitive);
        html.ShouldNotContain("/libs/", Case.Insensitive);
    }

    [Fact]
    public async Task Reset_password_page_is_ours_even_with_a_bad_link()
    {
        await CreateAsync("pages4", TenantTier.Shared);

        var res = await ClientFor("pages4.wellstrap.test").GetAsync(
            "/Account/ResetPassword?userId=3fa85f64-5717-4562-b3fc-2c963f66afa6&resetToken=not-a-real-token");
        var html = await res.Content.ReadAsStringAsync();

        html.ShouldContain("data-ws-page=\"reset-password\"");
        html.ShouldContain("data-ws-error");
        html.ShouldNotContain("name=\"Password\"");
        html.ShouldNotContain("bootstrap", Case.Insensitive);
        html.ShouldNotContain("Exception");
    }

    [Fact]
    public async Task Reset_password_page_without_a_link_is_an_invalid_link_page()
    {
        await CreateAsync("pages7", TenantTier.Shared);

        var html = await ClientFor("pages7.wellstrap.test").GetStringAsync("/Account/ResetPassword");

        html.ShouldContain("data-ws-page=\"reset-password\"");
        html.ShouldContain("data-ws-error");
    }

    [Fact]
    public async Task Login_page_names_the_tenant()
    {
        await CreateAsync("permian-oil", TenantTier.Shared);

        var html = await ClientFor("permian-oil.wellstrap.test").GetStringAsync("/Account/Login");

        html.ShouldContain("permian-oil");
    }

    [Fact]
    public async Task Login_page_on_the_host_side_says_so()
    {
        var html = await ClientFor("wellstrap.test").GetStringAsync("/Account/Login");

        html.ShouldContain("data-ws-page=\"login\"");
        html.ShouldContain("Host administration");
    }

    [Fact]
    public async Task Login_page_offers_no_registration_and_no_tenant_switch()
    {
        await CreateAsync("pages2", TenantTier.Shared);

        var html = await ClientFor("pages2.wellstrap.test").GetStringAsync("/Account/Login");

        html.ShouldNotContain("/Account/Register");
        html.ShouldNotContain("TenantSwitch", Case.Insensitive);
    }

    [Fact]
    public async Task Login_form_posts_the_fields_the_sign_in_logic_expects()
    {
        await CreateAsync("pages5", TenantTier.Shared);

        var html = await ClientFor("pages5.wellstrap.test").GetStringAsync("/Account/Login");

        html.ShouldContain("name=\"LoginInput.UserNameOrEmailAddress\"");
        html.ShouldContain("name=\"LoginInput.Password\"");
        html.ShouldContain("name=\"LoginInput.RememberMe\"");
        html.ShouldContain("name=\"__RequestVerificationToken\"");
        html.ShouldContain("name=\"Action\"");
    }

    [Fact]
    public async Task Wrong_password_shows_an_error_on_our_page()
    {
        await CreateAsync("pages6", TenantTier.Shared);
        var client = ClientFor("pages6.wellstrap.test");
        var page = await client.GetStringAsync("/Account/Login");
        var token = System.Text.RegularExpressions.Regex.Match(page,
            "name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]+)\"").Groups[1].Value;

        var res = await client.PostAsync("/Account/Login", new System.Net.Http.FormUrlEncodedContent(new[]
        {
            new System.Collections.Generic.KeyValuePair<string, string>("LoginInput.UserNameOrEmailAddress", "admin"),
            new System.Collections.Generic.KeyValuePair<string, string>("LoginInput.Password", "definitely-wrong"),
            new System.Collections.Generic.KeyValuePair<string, string>("Action", "Login"),
            new System.Collections.Generic.KeyValuePair<string, string>("__RequestVerificationToken", token)
        }));
        var html = await res.Content.ReadAsStringAsync();

        html.ShouldContain("data-ws-page=\"login\"");
        html.ShouldContain("data-ws-error");
    }

    [Fact]
    public async Task Register_page_is_not_available()
    {
        await CreateAsync("pages3", TenantTier.Shared);

        var res = await ClientFor("pages3.wellstrap.test").GetAsync("/Account/Register");

        res.IsSuccessStatusCode.ShouldBeFalse();
    }
}
