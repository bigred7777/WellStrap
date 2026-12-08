using System.Linq;
using System.Threading.Tasks;
using Shouldly;
using Xunit;

namespace WellheadDynamics.WellStrap.Host;

/// <summary>
/// The sign-in pages and the React app share one site, so a signed-in browser sends the sign-in
/// cookie with every API call, and the server then insists on an anti-forgery token for anything
/// that changes data. The React app reads that token from this cookie and sends it back as the
/// "RequestVerificationToken" header.
/// </summary>
public class AntiForgeryTests : WellStrapHostTestBase
{
    [Fact]
    public async Task Application_configuration_hands_out_the_anti_forgery_cookie_the_React_app_reads()
    {
        var response = await ClientFor("wellstrap.test").GetAsync("/api/abp/application-configuration");

        response.IsSuccessStatusCode.ShouldBeTrue();
        response.Headers.TryGetValues("Set-Cookie", out var cookies).ShouldBeTrue();
        var token = cookies!.SingleOrDefault(x => x.StartsWith("XSRF-TOKEN="));
        token.ShouldNotBeNull();
        // The app's script has to be able to read it.
        token.ToLowerInvariant().ShouldNotContain("httponly");
    }
}
