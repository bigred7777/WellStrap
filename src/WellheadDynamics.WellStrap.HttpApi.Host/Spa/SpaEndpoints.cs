using System.IO;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;

namespace WellheadDynamics.WellStrap.Spa;

/// <summary>
/// Serves the React app. It is built into wwwroot/app and lives under /app,
/// so its addresses cannot collide with the API, sign-in or Swagger.
/// </summary>
public static class SpaEndpoints
{
    public const string BasePath = "/app";
    private const string IndexFile = "app/index.html";

    public static void MapWellStrapSpa(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapGet("/", () => Results.Redirect(BasePath + "/"));

        // Any address under /app that is not a file belongs to the React
        // app's own router, so the app's index page is returned for it.
        endpoints.MapFallback(BasePath + "/{**path}", ServeIndexAsync);
    }

    private static async Task ServeIndexAsync(HttpContext context)
    {
        var environment = context.RequestServices.GetRequiredService<IWebHostEnvironment>();
        var index = environment.WebRootFileProvider.GetFileInfo(IndexFile);

        if (!index.Exists)
        {
            context.Response.StatusCode = StatusCodes.Status404NotFound;
            context.Response.ContentType = "text/plain; charset=utf-8";
            await context.Response.WriteAsync(
                "The WellStrap web app has not been built. Run \"npm install\" and \"npm run build\" in the react folder.");
            return;
        }

        // The index page names the current script and style files. It must not
        // be cached, or browsers would keep loading a previous release.
        context.Response.Headers.CacheControl = "no-cache";
        context.Response.ContentType = "text/html; charset=utf-8";
        await using var stream = index.CreateReadStream();
        await stream.CopyToAsync(context.Response.Body);
    }
}
