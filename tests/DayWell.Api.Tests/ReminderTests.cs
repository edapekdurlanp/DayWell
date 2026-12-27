using DayWell.Api.Reminders;
using DayWell.Api.Tests.Support;
using DayWell.Core.Common;
using Microsoft.EntityFrameworkCore;

namespace DayWell.Api.Tests;

public sealed class ReminderTests(DayWellApp app) : ApiTest(app), IAsyncLifetime
{
    /// <summary>Leftovers of other tests in this class would be due as well.</summary>
    public async ValueTask InitializeAsync() => await App.WithDatabaseAsync(db => db.Reminders.ExecuteDeleteAsync());

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    [Fact]
    public async Task A_reminder_is_sent_once_when_it_is_due_and_then_waits_for_the_next_date()
    {
        var user = await ConfirmedUserAsync();
        await user.AddEventAsync("Ders <1>", "04 09:00", "04 12:00", new { frequency = "weekly" }, reminderMinutes: 30);

        ItIsNow("04 08:29");
        Assert.Equal(0, await SendDueAsync());

        ItIsNow("04 08:30");
        Assert.Equal(1, await SendDueAsync());
        Assert.Equal(0, await SendDueAsync());

        var mail = Assert.Single(App.Mailer.Sent);
        Assert.Equal(user.Email, mail.To);
        Assert.Equal("Hatırlatma: Ders <1>, 09:00", mail.Subject);
        Assert.Contains("4 Ocak Pazartesi 09:00 - 12:00", mail.Text);
        Assert.Contains("https://daywell.test/?gun=2027-01-04", mail.Text);
        Assert.Contains("Ders &lt;1&gt;", mail.Html);
        Assert.DoesNotContain("<1>", mail.Html);

        ItIsNow("11 08:30");
        Assert.Equal(1, await SendDueAsync());
        Assert.Contains("11 Ocak", App.Mailer.Sent[1].Text);
    }

    [Fact]
    public async Task Cancelled_and_moved_dates_are_respected()
    {
        var user = await ConfirmedUserAsync();
        var id = await user.AddEventAsync("Ders", "04 09:00", "04 12:00", new { frequency = "weekly" }, reminderMinutes: 30);
        await user.SendAsync(HttpMethod.Delete, $"/api/events/{id}/occurrences/2027-01-04");
        await user.SendAsync(HttpMethod.Put, $"/api/events/{id}/occurrences/2027-01-11", TestUser.Event("Telafi", "12 15:00", "12 17:00"));

        ItIsNow("11 23:00");
        Assert.Equal(0, await SendDueAsync());

        ItIsNow("12 14:30");
        await SendDueAsync();
        Assert.Equal("Hatırlatma: Telafi, 15:00", Assert.Single(App.Mailer.Sent).Subject);
    }

    [Fact]
    public async Task Only_confirmed_addresses_get_mail()
    {
        var user = await TestUser.RegisterAsync(App);
        await user.AddEventAsync("Dişçi", "04 09:00", "04 10:00", reminderMinutes: 30);

        ItIsNow("04 08:30");
        await SendDueAsync();

        Assert.Empty(App.Mailer.Sent);
        Assert.Equal(0, await WaitingAsync());
    }

    [Fact]
    public async Task A_late_reminder_is_still_sent_until_the_event_begins()
    {
        var user = await ConfirmedUserAsync();
        await user.AddEventAsync("Dişçi", "04 09:00", "04 10:00", reminderMinutes: 30);
        await user.AddEventAsync("Toplantı", "04 08:50", "04 09:30", reminderMinutes: 15);

        // The server was asleep from 8:00 to 8:55.
        ItIsNow("04 08:55");
        await SendDueAsync();

        Assert.Equal("Hatırlatma: Dişçi, 09:00", Assert.Single(App.Mailer.Sent).Subject);
        Assert.Equal(0, await WaitingAsync());
    }

    [Theory]
    [InlineData(typeof(HttpRequestException))]
    [InlineData(typeof(TaskCanceledException))] // This is how HttpClient reports a server that does not answer in time.
    public async Task Sending_is_tried_again_with_growing_delays_and_then_given_up(Type failure)
    {
        var user = await ConfirmedUserAsync();
        await user.AddEventAsync("Dişçi", "04 18:00", "04 19:00", new { frequency = "daily" }, reminderMinutes: 480);
        App.Mailer.Failure = (Exception)Activator.CreateInstance(failure)!;

        ItIsNow("04 10:00");
        foreach (var next in new[] { "04 10:01", "04 10:06", "04 10:21" })
        {
            Assert.Equal(1, await SendDueAsync());
            Assert.Equal(TestUser.Time(next), await NextDueAsync());
            ItIsNow(next);
        }

        // The last attempt fails too, so this date is given up. The next one is not.
        Assert.Equal(1, await SendDueAsync());
        Assert.Equal(TestUser.Time("05 10:00"), await NextDueAsync());

        App.Mailer.Failure = null;
        ItIsNow("05 10:00");
        await SendDueAsync();
        Assert.Single(App.Mailer.Sent);
    }

    [Fact]
    public async Task Two_servers_do_not_send_the_same_reminder_twice()
    {
        var user = await ConfirmedUserAsync();
        await user.AddEventAsync("Dişçi", "04 09:00", "04 10:00", reminderMinutes: 30);
        await user.AddEventAsync("Toplantı", "04 09:00", "04 10:00", reminderMinutes: 30);
        App.Mailer.Meanwhile = () => Task.Delay(300);

        ItIsNow("04 08:30");
        await Task.WhenAll(SendDueAsync(), SendDueAsync(), SendDueAsync());

        Assert.Equal(["Hatırlatma: Dişçi, 09:00", "Hatırlatma: Toplantı, 09:00"], App.Mailer.Sent.Select(mail => mail.Subject).Order());
    }

    [Fact]
    public async Task Moving_to_another_time_zone_moves_the_reminders()
    {
        var user = await ConfirmedUserAsync();
        await user.AddEventAsync("Dişçi", "05 09:00", "05 10:00", reminderMinutes: 60);
        Assert.Equal(TestUser.Time("05 08:00"), await NextDueAsync());

        await user.SendAsync(HttpMethod.Put, "/api/settings", new
        {
            timeZone = "Europe/London",
            dayStart = "09:00",
            dayEnd = "22:00",
            breakStart = (string?)null,
            breakEnd = (string?)null,
            planDays = new[] { 1 },
        });

        // Nine o'clock in London is noon in Istanbul.
        Assert.Equal(TestUser.Time("05 11:00"), await NextDueAsync());
    }

    [Fact]
    public async Task Changing_an_event_replaces_its_reminder()
    {
        var user = await ConfirmedUserAsync();
        var id = await user.AddEventAsync("Dişçi", "05 09:00", "05 10:00", reminderMinutes: 60);

        await user.SendAsync(HttpMethod.Put, $"/api/events/{id}", TestUser.Event("Dişçi", "06 09:00", "06 10:00", reminderMinutes: 15));
        Assert.Equal(TestUser.Time("06 08:45"), await NextDueAsync());

        await user.SendAsync(HttpMethod.Put, $"/api/events/{id}", TestUser.Event("Dişçi", "06 09:00", "06 10:00"));
        Assert.Equal(0, await WaitingAsync());
    }

    [Fact]
    public async Task An_event_can_be_changed_while_its_reminder_goes_out()
    {
        var user = await ConfirmedUserAsync();
        var id = await user.AddEventAsync("Dişçi", "04 09:00", "04 10:00", reminderMinutes: 30);
        var change = Task.CompletedTask;

        App.Mailer.Meanwhile = async () =>
        {
            change = user.SendAsync(HttpMethod.Put, $"/api/events/{id}", TestUser.Event("Dişçi", "05 09:00", "05 10:00", reminderMinutes: 30));

            while (!change.IsCompleted && !await IsSomeoneWaitingForALockAsync())
            {
                await Task.Delay(10, TestContext.Current.CancellationToken);
            }
        };

        ItIsNow("04 08:30");
        Assert.Equal(1, await SendDueAsync());
        await change;

        Assert.Equal(TestUser.Time("05 08:30"), await NextDueAsync());
    }

    [Fact]
    public void A_time_that_the_clocks_skip_means_an_hour_later()
    {
        var berlin = TimeZoneInfo.FindSystemTimeZoneById("Europe/Berlin");

        Assert.Equal(new DateTimeOffset(2027, 3, 28, 1, 30, 0, TimeSpan.Zero), berlin.ToInstant(new DateTime(2027, 3, 28, 2, 30, 0)));
        Assert.Equal(new DateTimeOffset(2027, 3, 28, 0, 30, 0, TimeSpan.Zero), berlin.ToInstant(new DateTime(2027, 3, 28, 1, 30, 0)));
    }

    [Fact]
    public async Task The_worker_wakes_up_when_a_calendar_changes()
    {
        var signal = new ReminderSignal();
        var waiting = signal.WaitAsync(TimeSpan.FromMinutes(5), TestContext.Current.CancellationToken);
        Assert.False(waiting.IsCompleted);

        signal.CalendarChanged();
        signal.CalendarChanged();
        await waiting.WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);

        // Without a signal it returns when the time is up.
        await signal.WaitAsync(TimeSpan.FromMilliseconds(20), TestContext.Current.CancellationToken);
    }

    private async Task<TestUser> ConfirmedUserAsync()
    {
        var user = await TestUser.RegisterAsync(App);
        await App.WithDatabaseAsync(db => db.Users
            .Where(u => u.Email == user.Email)
            .ExecuteUpdateAsync(update => update.SetProperty(u => u.EmailConfirmed, true)));
        return user;
    }

    private Task<int> SendDueAsync() => App.WithServiceAsync<ReminderSender, int>(async sender =>
    {
        var count = 0;

        while (await sender.SendOneAsync(TestContext.Current.CancellationToken))
        {
            count++;
        }

        return count;
    });

    private Task<bool> IsSomeoneWaitingForALockAsync() => App.WithDatabaseAsync(db => db.Database
        .SqlQuery<bool>($"""
            SELECT EXISTS (SELECT 1 FROM pg_stat_activity WHERE datname = current_database() AND wait_event_type = 'Lock') AS "Value"
            """)
        .SingleAsync(TestContext.Current.CancellationToken));

    private Task<int> WaitingAsync() => App.WithDatabaseAsync(db => db.Reminders.CountAsync());

    private Task<DateTime?> NextDueAsync() => App.WithServiceAsync<ReminderSender, DateTime?>(async sender =>
        (await sender.NextDueAsync(TestContext.Current.CancellationToken))?.ToOffset(TimeSpan.FromHours(3)).DateTime);
}
