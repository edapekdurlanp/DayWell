using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Http.Features;

namespace DayWell.Api.Common;

/// <summary>
/// Methods are compiled and queries translated when they are used for the first time. On a server with a tenth of a
/// processor the first guest would wait five seconds for that. So the server is its own first guest, and signs out
/// again, which deletes the account.
/// </summary>
public sealed class WarmUp(IServer server, IHostApplicationLifetime lifetime, ILogger<WarmUp> log) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var started = new TaskCompletionSource();
        await using var onStarted = lifetime.ApplicationStarted.Register(started.SetResult);
        await started.Task.WaitAsync(stoppingToken);

        try
        {
            var address = server.Features.GetRequiredFeature<IServerAddressesFeature>().Addresses.First();
            using var http = new HttpClient { BaseAddress = new UriBuilder(address) { Host = "127.0.0.1" }.Uri };
            using var demo = await http.PostAsJsonAsync("/api/account/demo", new { }, stoppingToken);
            demo.EnsureSuccessStatusCode();
            using var logout = await http.PostAsync("/api/account/logout", null, stoppingToken);
            logout.EnsureSuccessStatusCode();
        }
        catch (Exception exception) when (!stoppingToken.IsCancellationRequested)
        {
            log.LogWarning(exception, "The warm-up failed, so the first guest has to wait a little.");
        }
    }
}
