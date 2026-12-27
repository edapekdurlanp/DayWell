using System.Threading.RateLimiting;

namespace DayWell.Api.Common;

public static class RateLimits
{
    /// <summary>Endpoints that take a password or send a mail.</summary>
    public const string Credentials = "credentials";

    public const string Demo = "demo";

    /// <summary>An app asks after every change, but one that never stops asking has a problem.</summary>
    public const string Sync = "sync";

    public static void AddRateLimits(this IHostApplicationBuilder builder)
    {
        var limits = builder.Configuration.GetSection("RateLimits");
        var credentialsPerMinute = limits.GetValue("CredentialsPerMinute", 10);
        var demosPerHour = limits.GetValue("DemosPerHour", 30);
        var syncsPerMinute = limits.GetValue("SyncsPerMinute", 120);

        // Behind a proxy the visitor's address comes from a header. Which one can be trusted depends on the proxy.
        builder.Services.Configure<ForwardedHeadersOptions>(builder.Configuration.GetSection("ForwardedHeaders"));

        builder.Services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            options.AddPolicy(Credentials, context => PerAddress(context, credentialsPerMinute, TimeSpan.FromMinutes(1)));
            options.AddPolicy(Demo, context => PerAddress(context, demosPerHour, TimeSpan.FromHours(1)));
            options.AddPolicy(Sync, context => PerAddress(context, syncsPerMinute, TimeSpan.FromMinutes(1)));
        });
    }

    private static RateLimitPartition<string> PerAddress(HttpContext context, int permits, TimeSpan window) =>
        RateLimitPartition.GetFixedWindowLimiter(
            context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
            _ => new FixedWindowRateLimiterOptions { PermitLimit = permits, Window = window });
}
