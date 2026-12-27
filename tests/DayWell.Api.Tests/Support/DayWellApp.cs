using System.Threading.Channels;
using DayWell.Api.Data;
using DayWell.Api.Email;
using DayWell.Api.Reminders;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;

namespace DayWell.Api.Tests.Support;

/// <summary>The real application with its own database, a clock the test can set and mails that go nowhere.</summary>
public class DayWellApp(PostgresServer postgres) : WebApplicationFactory<Program>, ICalendarPlace
{
    /// <summary>Monday, 4 January 2027, 08:00 in Istanbul.</summary>
    public static readonly DateTimeOffset MondayMorning = new(2027, 1, 4, 5, 0, 0, TimeSpan.Zero);

    public TestClock Clock { get; } = new() { Now = MondayMorning };

    public FakeMailer Mailer { get; } = new();

    public FakeWakeUpCall WakeUpCall { get; } = new();

    protected virtual int CredentialsPerMinute => 100_000;

    protected virtual int SyncsPerMinute => 100_000;

    /// <summary>Usually off, because tests decide themselves when mails and reminders are sent.</summary>
    protected virtual bool WorksInBackground => false;

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.UseSetting("ConnectionStrings:Database", postgres.CreateDatabase());
        builder.UseSetting("PublicUrl", "https://daywell.test");
        builder.UseSetting("RateLimits:CredentialsPerMinute", CredentialsPerMinute.ToString());
        builder.UseSetting("RateLimits:DemosPerHour", "100000");
        builder.UseSetting("RateLimits:SyncsPerMinute", SyncsPerMinute.ToString());

        // Unhandled exceptions are still logged. EF also reports errors that the application expects and handles.
        builder.UseSetting("Logging:LogLevel:Default", "Error");
        builder.UseSetting("Logging:LogLevel:Microsoft.AspNetCore", "Error");
        builder.UseSetting("Logging:LogLevel:Microsoft.EntityFrameworkCore", "None");
        builder.UseSetting("Logging:LogLevel:Microsoft.EntityFrameworkCore.Database.Command", "None");

        builder.ConfigureTestServices(services =>
        {
            if (!WorksInBackground)
            {
                services.RemoveAll<IHostedService>();
            }

            services.AddSingleton<TimeProvider>(Clock);
            services.AddSingleton<IMailer>(Mailer);
            services.AddSingleton<IWakeUpCall>(WakeUpCall);

            // Hashing passwords is slow on purpose, which only costs time here.
            services.Configure<PasswordHasherOptions>(options => options.IterationCount = 1);
        });
    }

    public Task<TestUser> NewUserAsync() => TestUser.RegisterAsync(this);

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

    /// <param name="time">Day in January and time in Istanbul, for example "05 14:30".</param>
    public void SetTo(string time) => Now = new DateTimeOffset(TestUser.Time(time), TimeSpan.FromHours(3)).ToUniversalTime();

    public override DateTimeOffset GetUtcNow() => Now;
}

public sealed class FakeWakeUpCall : IWakeUpCall
{
    private readonly Channel<DateTimeOffset> _times = Channel.CreateUnbounded<DateTimeOffset>();

    /// <summary>The times that were asked for, in this order.</summary>
    public ChannelReader<DateTimeOffset> Times => _times.Reader;

    public Task SetAsync(DateTimeOffset at, CancellationToken cancellation) => _times.Writer.WriteAsync(at, cancellation).AsTask();
}

public sealed class FakeMailer : IMailer
{
    private readonly Lock _lock = new();

    public List<Mail> Sent { get; } = [];

    /// <summary>What sending ends with. Null if the mail arrives.</summary>
    public Exception? Failure { get; set; }

    /// <summary>What happens while a mail is on its way.</summary>
    public Func<Task> Meanwhile { get; set; } = () => Task.CompletedTask;

    public void Reset()
    {
        Sent.Clear();
        Failure = null;
        Meanwhile = () => Task.CompletedTask;
    }

    public bool HasSentTo(string address)
    {
        lock (_lock)
        {
            return Sent.Exists(mail => mail.To == address);
        }
    }

    public async Task SendAsync(Mail mail, CancellationToken cancellation)
    {
        var failure = Failure;
        await Meanwhile();

        if (failure is not null)
        {
            throw failure;
        }

        lock (_lock)
        {
            Sent.Add(mail);
        }
    }
}
