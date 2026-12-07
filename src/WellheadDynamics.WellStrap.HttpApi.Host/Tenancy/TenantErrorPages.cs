using System.Net;

namespace WellheadDynamics.WellStrap.Tenancy;

/// <summary>
/// The pages shown when a request's subdomain does not lead to a usable tenant.
/// They are self-contained so they render before any tenant, theme or script is available.
/// </summary>
public static class TenantErrorPages
{
    public const string TenantNotFoundTitle = "Tenant not found";
    public const string TenantDeactivatedTitle = "This tenant is deactivated";

    public static string TenantNotFound => Page(
        TenantNotFoundTitle,
        "There is no WellStrap account at this web address. Check the address, or ask your administrator for the right one.");

    public static string TenantDeactivated => Page(
        TenantDeactivatedTitle,
        "This WellStrap account has been deactivated. Contact your administrator.");

    private static string Page(string title, string message)
    {
        var safeTitle = WebUtility.HtmlEncode(title);
        var safeMessage = WebUtility.HtmlEncode(message);

        return $$"""
            <!DOCTYPE html>
            <html lang="en">
            <head>
              <meta charset="utf-8">
              <meta name="viewport" content="width=device-width, initial-scale=1">
              <title>{{safeTitle}} - WellStrap</title>
              <style>
                body { margin: 0; min-height: 100vh; display: grid; place-items: center;
                       font-family: ui-sans-serif, system-ui, sans-serif; background: #f8fafc; color: #0f172a; }
                main { max-width: 28rem; padding: 2rem; text-align: center; }
                h1 { font-size: 1.5rem; font-weight: 600; margin: 0 0 0.75rem; }
                p { margin: 0; color: #475569; line-height: 1.5; }
              </style>
            </head>
            <body>
              <main>
                <h1>{{safeTitle}}</h1>
                <p>{{safeMessage}}</p>
              </main>
            </body>
            </html>
            """;
    }
}
