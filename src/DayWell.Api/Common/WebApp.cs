namespace DayWell.Api.Common;

/// <summary>Serves the built web app from the same address as the API.</summary>
public static class WebApp
{
    /// <summary>The page /app/ runs the calendar as WebAssembly, which needs 'wasm-unsafe-eval'. It allows no JavaScript from texts.</summary>
    private const string PagePolicy =
        "default-src 'self'; script-src 'self' 'wasm-unsafe-eval'; img-src 'self' data: blob:; "
        + "object-src 'none'; base-uri 'none'; form-action 'self'; frame-ancestors 'none'";

    /// <summary>The API documentation page starts itself with an inline script.</summary>
    private const string DocsPolicy =
        "default-src 'self'; script-src 'self' 'unsafe-inline'; style-src 'self' 'unsafe-inline'; img-src 'self' data:; font-src 'self' data:; "
        + "object-src 'none'; base-uri 'none'; frame-ancestors 'none'";

    public static void UseSecurityHeaders(this IApplicationBuilder app) =>
        app.Use((context, next) =>
        {
            var headers = context.Response.Headers;
            headers.XContentTypeOptions = "nosniff";
            headers.ContentSecurityPolicy = context.Request.Path.StartsWithSegments("/docs") ? DocsPolicy : PagePolicy;

            // Links in mails carry a token in the address, which must not travel to other sites.
            headers["Referrer-Policy"] = "same-origin";

            return next(context);
        });

    public static void MapWebApp(this WebApplication app)
    {
        app.Use((context, next) =>
        {
            // Vite puts a hash of the content into these file names, so a file never changes under its name.
            if (context.Request.Path.StartsWithSegments("/assets"))
            {
                context.Response.OnStarting(() =>
                {
                    if (context.Response.StatusCode == StatusCodes.Status200OK)
                    {
                        context.Response.Headers.CacheControl = "public, max-age=31536000, immutable";
                    }

                    return Task.CompletedTask;
                });
            }

            return next(context);
        });

        app.MapStaticAssets();

        // The page names the files that belong to it, so after an update an old copy would ask for files that are gone.
        var page = new StaticFileOptions { OnPrepareResponse = file => file.Context.Response.Headers.CacheControl = "no-cache" };

        // Addresses such as /sifre-yenile belong to the web app. Unknown API addresses must stay a 404.
        // The start page needs a line of its own, because the regular expression never matches an empty path.
        app.MapFallbackToFile("/", "index.html", page);
        app.MapFallbackToFile("{*path:nonfile:regex(^(?!api(/|$)))}", "index.html", page);
    }
}
