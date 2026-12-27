namespace DayWell.Api.Devices;

/// <summary>Lets the installed apps call the API. Their pages come with the app and not from this server.</summary>
public static class AppOrigins
{
    /// <summary>The address of the page on macOS, iOS and Linux, and the one on Windows and Android.</summary>
    private static readonly string[] Origins = ["tauri://localhost", "http://tauri.localhost"];

    public static void AddAppOrigins(this IHostApplicationBuilder builder) =>
        // Without AllowCredentials: apps send a token, so a cookie of the website is never involved.
        builder.Services.AddCors(options => options.AddDefaultPolicy(policy => policy
            .WithOrigins(Origins)
            .WithHeaders("Authorization", "Content-Type")
            .AllowAnyMethod()
            .SetPreflightMaxAge(TimeSpan.FromHours(2))));
}
