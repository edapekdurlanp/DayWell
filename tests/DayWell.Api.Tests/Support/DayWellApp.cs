using DayWell.Api.Data;
using DayWell.Api.Email;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;

namespace DayWell.Api.Tests.Support;

/// <summary>The real application with its own database, a clock the test can set and mails that go nowhere.</summary>
public class DayWellApp(PostgresServer postgres) : WebApplicationFactory<Program>
{
    /// <summary>Monday, 4 January 2027, 08:00 in Istanbul.</summary>
    public static readonly DateTimeOffset MondayMorning = new(2027, 1, 4, 5, 0, 0, TimeSpan.Zero);

    public TestClock Clock { get; } = new() { Now = MondayMorning };

    public FakeMailer Mailer { get; } = new();

    protected virtual int CredentialsPerMinute => 100_000;

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.UseSetting("ConnectionStrings:Database", postgres.CreateDatabase());
        builder.UseSetting("PublicUrl", "https://daywell.test");
        builder.UseSetting("RateLimits:CredentialsPerMinute", CredentialsPerMinute.ToString());
        builder.UseSetting("RateLimits:DemosPerHour", "100000");

        // Unhandled exceptions are still logged. EF also reports errors that the application expects and handles.
        builder.UseSetting("Logging:LogLevel:Default", "Error");
        builder.UseSetting("Logging:LogLevel:Microsoft.AspNetCore", "Error");
        builder.UseSetting("Logging:LogLevel:Microsoft.EntityFrameworkCore", "None");
        builder.UseSetting("Logging:LogLevel:Microsoft.EntityFrameworkCore.Database.Command", "None");

        builder.ConfigureTestServices(services =>
        {
            // Tests decide themselves when reminders are sent.
            services.RemoveAll<IHostedService>();
            services.AddSingleton<TimeProvider>(Clock);
            services.AddSingleton<IMailer>(Mailer);

            // Hashing passwords is slow on purpose, which only costs time here.
            services.Configure<PasswordHasherOptions>(options => options.IterationCount = 1);
        });
    }

    /// <summary>The mails that requests have queued since the last call.</summary>
    public List<Mail> TakeQueuedMails()
    {
        var mails = new List<Mail>();
        var queue = Services.GetRequiredService<MailQueue>().Mails;

        while (queue.TryRead(out var mail))
        {
            mails.Add(mail);
        }

        return mails;
    }

    public async Task<T> WithServiceAsync<TService, T>(Func<TService, Task<T>> action)
        where TService : notnull
    {
        await using var scope = Services.CreateAsyncScope();
        return await action(scope.ServiceProvider.GetRequiredService<TService>());
    }

    public Task<T> WithDatabaseAsync<T>(Func<AppDbContext, Task<T>> action) => WithServiceAsync(action);
}

public sealed class TestClock : TimeProvider
{
    public DateTimeOffset Now { get; set; }

    public override DateTimeOffset GetUtcNow() => Now;
}

public sealed class FakeMailer : IMailer
{
    private readonly Lock _lock = new();

    public List<Mail> Sent { get; } = [];

    public bool IsBroken { get; set; }

    /// <summary>How long sending takes.</summary>
    public TimeSpan Delay { get; set; }

    public async Task SendAsync(Mail mail, CancellationToken cancellation)
    {
        await Task.Delay(Delay, cancellation);

        if (IsBroken)
        {
            throw new InvalidOperationException("The mail server is down.");
        }

        lock (_lock)
        {
            Sent.Add(mail);
        }
    }
}
