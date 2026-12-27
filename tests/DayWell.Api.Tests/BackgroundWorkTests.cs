using DayWell.Api.Common;
using DayWell.Api.Tests.Support;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace DayWell.Api.Tests;

/// <summary>.NET stops the whole server when background work ends with an exception, so none may get out.</summary>
public sealed class BackgroundWorkTests(LiveApp app) : IClassFixture<LiveApp>
{
    [Fact(Timeout = 10_000)]
    public async Task A_failed_warm_up_does_not_stop_the_server()
    {
        // The server cannot call itself here, because the test server has no address.
        var warmUp = app.Services.GetServices<IHostedService>().OfType<WarmUp>().Single();

        await warmUp.ExecuteTask!.WaitAsync(TestContext.Current.CancellationToken);
    }

    [Fact(Timeout = 10_000)]
    public async Task A_mail_server_that_does_not_answer_does_not_stop_the_server()
    {
        var tried = new TaskCompletionSource();
        app.Mailer.Meanwhile = () => { tried.TrySetResult(); return Task.CompletedTask; };
        app.Mailer.Failure = new TaskCanceledException("This is how HttpClient reports a timeout.");
        await TestUser.RegisterAsync(app);
        await tried.Task.WaitAsync(TestContext.Current.CancellationToken);

        app.Mailer.Failure = null;
        var user = await TestUser.RegisterAsync(app);

        while (app.Mailer.Sent.Count == 0)
        {
            await Task.Delay(10, TestContext.Current.CancellationToken);
        }

        Assert.Equal(user.Email, app.Mailer.Sent[0].To);
    }
}

/// <summary>Works like the real server, including what it does in the background.</summary>
public sealed class LiveApp(PostgresServer postgres) : DayWellApp(postgres)
{
    protected override bool WorksInBackground => true;

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        base.ConfigureWebHost(builder);
        builder.UseEnvironment("Production");

        // These tests provoke errors, which would only clutter the output.
        builder.UseSetting("Logging:LogLevel:Default", "None");
    }
}
