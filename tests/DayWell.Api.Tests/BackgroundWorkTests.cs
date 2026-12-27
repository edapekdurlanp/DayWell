using DayWell.Api.Common;
using DayWell.Api.Tests.Support;
using Microsoft.AspNetCore.Hosting;
using Microsoft.EntityFrameworkCore;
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

        while (!app.Mailer.HasSentTo(user.Email))
        {
            await Task.Delay(10, TestContext.Current.CancellationToken);
        }
    }

    [Fact(Timeout = 20_000)]
    public async Task The_server_asks_to_be_woken_up_before_the_next_mail()
    {
        var cancellation = TestContext.Current.CancellationToken;
        var times = app.WakeUpCall.Times;

        // Nobody has to get up for an address that is not confirmed.
        var stranger = await TestUser.RegisterAsync(app);
        await stranger.AddEventAsync("Spor", "04 10:00", "04 11:00", reminderMinutes: 30);

        var user = await TestUser.RegisterAsync(app);
        await app.WithDatabaseAsync(db => db.Users
            .Where(u => u.Email == user.Email)
            .ExecuteUpdateAsync(update => update.SetProperty(u => u.EmailConfirmed, true), cancellation));

        await user.AddEventAsync("Ders", "05 09:00", "05 12:00", reminderMinutes: 60);
        Assert.Equal(TestUser.Time("05 07:52"), Istanbul(await times.ReadAsync(cancellation)));

        // A later one changes nothing, an earlier one does.
        await user.AddEventAsync("Konser", "06 20:00", "06 22:00", reminderMinutes: 60);
        await user.AddEventAsync("Dişçi", "04 15:00", "04 16:00", reminderMinutes: 60);
        Assert.Equal(TestUser.Time("04 13:52"), Istanbul(await times.ReadAsync(cancellation)));
        Assert.False(times.TryRead(out _));
    }

    private static DateTime Istanbul(DateTimeOffset time) => time.ToOffset(TimeSpan.FromHours(3)).DateTime;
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
