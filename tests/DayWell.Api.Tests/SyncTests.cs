using System.Net;
using System.Text;
using DayWell.Api.Tests.Support;
using Microsoft.EntityFrameworkCore;

namespace DayWell.Api.Tests;

public sealed class SyncTests(DayWellApp app) : ApiTest(app)
{
    private const string Settings =
        """{"timeZone":"Europe/Istanbul","dayStart":"09:00","dayEnd":"22:00","breakStart":null,"breakEnd":null,"planDays":[1]}""";

    private static readonly object InBerlin = new
    {
        timeZone = "Europe/Berlin",
        dayStart = "10:00",
        dayEnd = "20:00",
        breakStart = "13:00",
        breakEnd = "14:00",
        planDays = new[] { 1, 2, 3 },
    };

    [Fact]
    public async Task What_was_done_without_a_connection_reaches_the_server_and_the_other_devices()
    {
        var account = await TestUser.RegisterAsync(App);
        var phone = await Phone.SignedInAsync(App, account);
        var tablet = await Phone.SignedInAsync(App, account);

        await phone.User.AddEventAsync("Ders", "04 09:00", "04 12:00", new { frequency = "weekly" });
        await phone.User.AddTaskAsync("Rapor", 60, "06");
        Assert.Empty(await account.BlocksAsync());

        Assert.Equal(0, await phone.SyncAsync());
        await tablet.SyncAsync();

        foreach (var user in new[] { phone.User, account, tablet.User })
        {
            Assert.Equal(["Ders 04 09:00-12:00"], await user.EventsAsync("04", "04"));
            Assert.Equal(["Rapor 04 13:00-14:00"], await user.BlocksAsync());
        }
    }

    [Fact]
    public async Task New_items_keep_their_ids()
    {
        var account = await TestUser.RegisterAsync(App);
        var phone = await Phone.SignedInAsync(App, account);
        var task = await phone.User.AddTaskAsync("Rapor", 60, "06");
        var block = await phone.User.BlockIdAsync("Rapor 04 09:00-10:00");

        await phone.SyncAsync();

        Assert.Equal(task, (await account.TaskAsync("Rapor")).GetProperty("id").GetString());
        Assert.Equal(block, await account.BlockIdAsync("Rapor 04 09:00-10:00"));
    }

    [Fact]
    public async Task An_answer_that_got_lost_does_not_repeat_anything()
    {
        var account = await TestUser.RegisterAsync(App);
        var phone = await Phone.SignedInAsync(App, account);
        var id = await phone.User.AddTaskAsync("Rapor", 60, "06");
        await phone.LoseAnswerAsync();
        await account.SendAsync(HttpMethod.Put, $"/api/tasks/{id}", TestUser.WorkItem("Son rapor", 30, "06"));

        await phone.SyncAsync();

        Assert.Equal(["Son rapor 04 09:00-09:30"], await account.BlocksAsync());
        Assert.Equal(["Son rapor 04 09:00-09:30"], await phone.User.BlocksAsync());
    }

    [Fact]
    public async Task The_same_operations_at_the_same_time_are_done_once()
    {
        var account = await TestUser.RegisterAsync(App);
        var phone = await Phone.SignedInAsync(App, account);
        await phone.User.AddTaskAsync("Rapor", 60, "06");
        var id = await phone.User.BlockIdAsync("Rapor 04 09:00-10:00");
        await phone.User.SendAsync(HttpMethod.Put, $"/api/blocks/{id}", new { start = "2027-01-04T15:00" });

        await Task.WhenAll(Enumerable.Range(0, 6).Select(_ => phone.LoseAnswerAsync()));

        Assert.Equal(["Rapor 04 15:00-16:00 *"], await account.BlocksAsync());
        Assert.Equal(0, await phone.SyncAsync());
    }

    [Fact]
    public async Task An_app_that_had_to_sign_in_again_may_repeat_what_it_added()
    {
        var account = await TestUser.RegisterAsync(App);
        var phone = await Phone.SignedInAsync(App, account);
        await phone.User.AddTaskAsync("Rapor", 60, "06");
        await phone.User.AddEventAsync("Dişçi", "05 15:00", "05 16:00");
        await phone.LoseAnswerAsync();

        await phone.SignInAsync(account);

        Assert.Equal(["Rapor 04 09:00-10:00"], await account.BlocksAsync());
        Assert.Equal(["Dişçi 05 15:00-16:00"], await phone.User.EventsAsync());
    }

    [Fact]
    public async Task Changes_to_something_that_is_gone_are_reported_and_the_rest_is_kept()
    {
        var account = await TestUser.RegisterAsync(App);
        var id = await account.AddTaskAsync("Rapor", 60, "06");
        var phone = await Phone.SignedInAsync(App, account);
        await account.SendAsync(HttpMethod.Delete, $"/api/tasks/{id}");

        await phone.User.SendAsync(HttpMethod.Put, $"/api/tasks/{id}", TestUser.WorkItem("Uzun rapor", 90, "06"));
        await phone.User.AddTaskAsync("Kitap", 30, "06");

        Assert.Equal(1, await phone.SyncAsync());
        Assert.Equal(["Kitap 04 09:00-09:30"], await phone.User.BlocksAsync());
        Assert.Equal(["Kitap 04 09:00-09:30"], await account.BlocksAsync());
    }

    [Fact]
    public async Task What_the_app_has_refused_itself_is_not_reported_as_a_surprise()
    {
        var account = await TestUser.RegisterAsync(App);
        var phone = await Phone.SignedInAsync(App, account);
        await phone.User.AddTaskAsync("Rapor", 60, "04");
        await phone.User.AddEventAsync("Toplantı", "04 09:00", "04 10:00");
        var proposal = (await phone.User.ProposalAsync())!;

        // The proposal wants to move the task to 10:00. It is refused, but leads to a new plan, which is a change as well.
        ItIsNow("04 10:30");
        Assert.Equal(HttpStatusCode.Conflict, (await phone.User.FailAsync(HttpMethod.Post, $"/api/proposal/{proposal.Id}/apply")).Status);
        Assert.Equal(3, phone.Pending);

        Assert.Equal(0, await phone.SyncAsync());
        Assert.Null(await phone.User.ProposalAsync());
        Assert.Null(await account.ProposalAsync());
    }

    [Fact]
    public async Task An_app_that_is_up_to_date_gets_no_calendar()
    {
        var account = await TestUser.RegisterAsync(App);
        await account.AddTaskAsync("Rapor", 60, "06");
        var phone = await Phone.SignedInAsync(App, account);

        Assert.False(await SendsCalendarAsync());
        await account.AddTaskAsync("Kitap", 60, "06");
        Assert.True(await SendsCalendarAsync());

        async Task<bool> SendsCalendarAsync()
        {
            using var answer = await phone.SendAsync(phone.NextSync());
            return (await TestUser.JsonAsync(answer)).GetProperty("calendar").ValueKind != System.Text.Json.JsonValueKind.Null;
        }
    }

    [Fact]
    public async Task Work_goes_on_while_the_answer_is_on_its_way()
    {
        var account = await TestUser.RegisterAsync(App);
        var phone = await Phone.SignedInAsync(App, account);
        await phone.User.AddTaskAsync("Rapor", 60, "06");

        using var answer = await phone.SendAsync(phone.NextSync());
        await phone.User.AddTaskAsync("Kitap", 60, "06");
        await phone.TakeAsync(answer);

        Assert.Equal(["Rapor 04 09:00-10:00", "Kitap 04 10:00-11:00"], await phone.User.BlocksAsync());
        await phone.SyncAsync();
        Assert.Equal(["Rapor 04 09:00-10:00", "Kitap 04 10:00-11:00"], await account.BlocksAsync());
    }

    [Fact]
    public async Task An_answer_that_comes_late_does_not_bring_an_old_calendar_back()
    {
        var account = await TestUser.RegisterAsync(App);
        var phone = await Phone.SignedInAsync(App, account);
        await account.AddTaskAsync("Rapor", 60, "06");

        // As if the app were open in two windows that both ask.
        using var late = await phone.SendAsync(phone.NextSync());
        await account.AddTaskAsync("Kitap", 60, "06");
        await phone.SyncAsync();
        await phone.TakeAsync(late);

        Assert.Equal(["Rapor 04 09:00-10:00", "Kitap 04 10:00-11:00"], await phone.User.BlocksAsync());
    }

    [Fact]
    public async Task What_version_1_1_has_saved_can_still_be_used()
    {
        // Apps are updated while a calendar is on the device, so this file never changes and always has to work.
        var saved = await File.ReadAllTextAsync("Saved/calendar-1.1.json", TestContext.Current.CancellationToken);
        var account = await TestUser.RegisterAsync(App);
        var phone = Phone.With(saved, App);
        Assert.Equal(3, phone.Pending);

        await phone.SignInAgainAsync(account);

        foreach (var user in new[] { phone.User, account })
        {
            Assert.Equal(["Rapor 04 12:00-13:00", "Rapor 04 14:00-15:00", "Spor 05 10:00-11:00 *"], await user.BlocksAsync());
            Assert.Equal(["Rapor 60 min: 04 14:00 -> 04 15:00"], (await user.ProposalAsync())!.Moves);
            Assert.Equal(
                ["Ders 04 09:00-12:00", "Toplantı 04 14:00-15:00", "Telafi 20 14:00-17:00", "Ders 25 09:00-12:00"],
                await user.EventsAsync());
        }
    }

    [Fact]
    public async Task Two_copies_of_an_app_do_not_lose_each_others_work()
    {
        var account = await TestUser.RegisterAsync(App);
        var old = await Phone.SignedInAsync(App, account);
        await old.User.AddTaskAsync("Rapor", 60, "06");
        await old.SyncAsync();

        // The new phone is set up from the backup of the old one, and both are used from then on.
        var copy = old.Copy(App);
        App.Clock.Now += TimeSpan.FromMinutes(1);
        await copy.User.AddTaskAsync("Kitap", 60, "06");
        await copy.SyncAsync();
        App.Clock.Now += TimeSpan.FromMinutes(1);
        await old.User.AddTaskAsync("Film", 60, "06");

        using var refusal = await old.SendAsync(old.NextSync());
        Assert.Equal(HttpStatusCode.Unauthorized, refusal.StatusCode);
        Assert.Equal("signed_out", (await TestUser.JsonAsync(refusal)).GetProperty("code").GetString());

        await old.SignInAgainAsync(account);
        await copy.SyncAsync();
        string[] all = ["Rapor 04 09:00-10:00", "Kitap 04 10:00-11:00", "Film 04 11:00-12:00"];
        Assert.Equal(all, await account.BlocksAsync());
        Assert.Equal(all, await old.User.BlocksAsync());
        Assert.Equal(all, await copy.User.BlocksAsync());
    }

    [Fact]
    public async Task An_app_from_an_old_backup_has_to_sign_in_again()
    {
        var account = await TestUser.RegisterAsync(App);
        var phone = await Phone.SignedInAsync(App, account);
        var backup = phone.Copy(App);
        await phone.User.AddTaskAsync("Rapor", 60, "06");
        await phone.SyncAsync();
        await phone.User.AddTaskAsync("Kitap", 60, "06");
        await phone.SyncAsync();

        using var refusal = await backup.SendAsync(backup.NextSync());
        Assert.Equal(HttpStatusCode.Unauthorized, refusal.StatusCode);

        await backup.SignInAgainAsync(account);
        Assert.Equal(await phone.User.BlocksAsync(), await backup.User.BlocksAsync());
        Assert.Equal(0, await phone.SyncAsync());
    }

    [Fact]
    public async Task A_long_time_without_a_connection_is_caught_up_in_several_steps()
    {
        var account = await TestUser.RegisterAsync(App);
        var phone = await Phone.SignedInAsync(App, account);

        for (var i = 0; i < 120; i++)
        {
            await phone.User.AddEventAsync($"Etkinlik {i}", "05 15:00", "05 16:00");
        }

        Assert.Equal(120, phone.Pending);
        await phone.SyncAsync();

        Assert.Equal(0, phone.Pending);
        Assert.Equal(120, (await account.EventsAsync()).Length);
    }

    [Fact]
    public async Task A_calendar_that_was_filled_without_an_account_is_taken_along()
    {
        var account = await TestUser.RegisterAsync(App);
        var phone = new Phone(App.Clock, App.CreateClient());
        await phone.User.SendAsync(HttpMethod.Put, "/api/settings", InBerlin);
        var series = await phone.User.AddEventAsync("Ders", "04 09:00", "04 12:00", new { frequency = "weekly" });
        await phone.User.SendAsync(HttpMethod.Delete, $"/api/events/{series}/occurrences/2027-01-11");
        await phone.User.AddTaskAsync("Rapor", 60, "06");
        var done = await phone.User.AddTaskAsync("Kitap", 60, "06");
        await phone.User.SendAsync(HttpMethod.Put, $"/api/tasks/{done}/completion");

        await phone.SignInAsync(account);

        Assert.Equal("Europe/Berlin", (await account.GetAsync("/api/settings")).GetProperty("timeZone").GetString());
        Assert.Equal(["Ders 04 09:00-12:00", "Ders 18 09:00-12:00"], (await account.EventsAsync("01", "20")));
        Assert.Equal(["Rapor 04 12:00-13:00"], await account.BlocksAsync());
        Assert.True((await account.TaskAsync("Kitap")).GetProperty("isCompleted").GetBoolean());
        Assert.Equal(await account.BlocksAsync(), await phone.User.BlocksAsync());
    }

    [Fact]
    public async Task Signing_in_adds_to_a_calendar_that_is_already_in_use()
    {
        var account = await TestUser.RegisterAsync(App);
        await account.AddTaskAsync("Rapor", 60, "06");
        var phone = new Phone(App.Clock, App.CreateClient());
        await phone.User.SendAsync(HttpMethod.Put, "/api/settings", InBerlin);
        await phone.User.AddTaskAsync("Kitap", 60, "06");

        await phone.SignInAsync(account);

        Assert.Equal("Europe/Istanbul", (await phone.User.GetAsync("/api/settings")).GetProperty("timeZone").GetString());
        Assert.Equal(["Rapor 04 09:00-10:00", "Kitap 04 10:00-11:00"], await phone.User.BlocksAsync());
    }

    [Fact]
    public async Task Two_full_calendars_become_one_but_nothing_grows_forever()
    {
        var account = await TestUser.RegisterAsync(App);

        Assert.Equal(0, await RejectedAsync(events: 500));
        Assert.Equal(0, await RejectedAsync(events: 500));
        Assert.Equal(1, await RejectedAsync(events: 1));
        Assert.Equal((HttpStatusCode.Conflict, "limit_reached"), await account.FailAsync(
            HttpMethod.Post, "/api/events", new { title = "Ders", start = "2027-01-06T10:00", end = "2027-01-06T11:00" }));

        // Another app hands over the calendar that was filled in there.
        async Task<int> RejectedAsync(int events)
        {
            var phone = await Phone.SignedInAsync(App, account);
            var list = string.Join(',', Enumerable.Range(0, events).Select(_ =>
                $$"""{"id":"{{Guid.CreateVersion7()}}","event":{"title":"Ders","start":"2027-01-06T10:00","end":"2027-01-06T11:00"},"exceptions":[] }"""));

            using var answer = await phone.SendAsync(
                Operations(count: 1, "/import", $$"""{"settings":{{Settings}},"events":[{{list}}],"tasks":[] }"""));
            return (await TestUser.JsonAsync(answer)).GetProperty("rejected").GetArrayLength();
        }
    }

    [Fact]
    public async Task Time_does_not_run_backwards()
    {
        var account = await TestUser.RegisterAsync(App);
        var phone = await Phone.SignedInAsync(App, account);
        await phone.User.AddTaskAsync("Rapor", 60, "06");

        // The phone was offline on Monday. By the time it is back, somebody has planned Tuesday afternoon in the browser.
        ItIsNow("05 14:00");
        await account.AddTaskAsync("Kitap", 60, "06");
        await phone.SyncAsync();

        Assert.Equal(["Kitap 05 14:00-15:00", "Rapor 05 15:00-16:00"], await account.BlocksAsync());
    }

    [Fact]
    public async Task A_phone_whose_clock_is_ahead_does_not_take_the_calendar_with_it()
    {
        var account = await TestUser.RegisterAsync(App);
        var phone = await Phone.SignedInAsync(App, account);
        ItIsNow("05 14:00");
        await phone.User.AddTaskAsync("Rapor", 60, "06");
        ItIsNow("04 08:00");

        await phone.SyncAsync();

        Assert.Equal(["Rapor 04 09:00-10:00"], await account.BlocksAsync());
    }

    [Fact]
    public async Task Events_from_an_app_are_reminded_of()
    {
        var phone = await Phone.SignedInAsync(App, await TestUser.RegisterAsync(App));
        var before = await RemindersAsync();

        var id = await phone.User.AddEventAsync("Dişçi", "05 15:00", "05 16:00", reminderMinutes: 60);
        await phone.SyncAsync();
        Assert.Equal(before + 1, await RemindersAsync());

        await phone.User.SendAsync(HttpMethod.Delete, $"/api/events/{id}");
        await phone.SyncAsync();
        Assert.Equal(before, await RemindersAsync());

        Task<int> RemindersAsync() => App.WithDatabaseAsync(db => db.Reminders.CountAsync());
    }

    [Fact]
    public async Task An_id_that_belongs_to_somebody_else_is_refused()
    {
        var owner = await TestUser.RegisterAsync(App);
        var id = await owner.AddEventAsync("Dişçi", "05 15:00", "05 16:00");
        var phone = await Phone.SignedInAsync(App, await TestUser.RegisterAsync(App));

        using var answer = await phone.SendAsync($$"""
            {"version":null,"lastOperation":0,"operations":[{"number":1,"id":"{{id}}","at":"2027-01-04T05:00:00Z","method":"POST","path":"/events","status":201,
              "body":{"title":"Benim","start":"2027-01-06T10:00","end":"2027-01-06T11:00"} }]}
            """);

        Assert.Equal(HttpStatusCode.Conflict, answer.StatusCode);
        Assert.Equal(["Dişçi 05 15:00-16:00"], await owner.EventsAsync());
    }

    public static TheoryData<string, string> StrangeRequests => new()
    {
        { "no operations", "{}" },
        { "too many operations", Operations(count: 51, "/tasks") },
        { "an operation without an id", """{"version":null,"lastOperation":0,"operations":[{"number":1,"at":"2027-01-04T05:00:00Z","method":"GET","path":"/tasks","status":200}]}""" },
    };

    [Theory]
    [MemberData(nameof(StrangeRequests), DisableDiscoveryEnumeration = true)]
    public async Task Requests_that_no_app_would_send_are_refused(string reason, string request)
    {
        var phone = await Phone.SignedInAsync(App, await TestUser.RegisterAsync(App));
        using var answer = await phone.SendAsync(request);

        Assert.True(answer.StatusCode == HttpStatusCode.BadRequest, reason);
    }

    [Theory]
    [InlineData("/nirgends")]
    [InlineData("")]
    [InlineData("/events/00000000-0000-0000-0000-000000000000/occurrences/morgen")]
    public async Task Operations_that_mean_nothing_are_rejected(string path)
    {
        var phone = await Phone.SignedInAsync(App, await TestUser.RegisterAsync(App));
        using var answer = await phone.SendAsync(Operations(count: 1, path));

        Assert.Equal(HttpStatusCode.OK, answer.StatusCode);
        Assert.Equal(1, (await TestUser.JsonAsync(answer)).GetProperty("rejected").GetArrayLength());
    }

    [Theory]
    [InlineData("""{"settings":null,"events":[],"tasks":[]}""")]
    [InlineData("""{"settings":SETTINGS,"events":[null],"tasks":[]}""")]
    [InlineData("""{"settings":SETTINGS,"events":[],"tasks":[null]}""")]
    [InlineData("""{"settings":SETTINGS,"events":[{"id":"0198b0a0-0000-7000-8000-000000000001","event":{"title":"","start":"2027-01-06T10:00","end":"2027-01-06T11:00"},"exceptions":[]}],"tasks":[]}""")]
    [InlineData("""{"settings":SETTINGS,"events":[],"tasks":[{"id":"0198b0a0-0000-7000-8000-000000000002","task":{"title":"Rapor","minutes":60,"deadline":"2027-01-06"},"createdAt":"2027-01-04T05:00:00Z","completedAt":null,"blocks":[{"id":"0198b0a0-0000-7000-8000-000000000003","start":"2027-01-06T11:00","end":"2027-01-06T10:00","isPinned":false}]}]}""")]
    public async Task A_calendar_with_errors_is_not_taken_over(string calendar)
    {
        var account = await TestUser.RegisterAsync(App);
        var phone = await Phone.SignedInAsync(App, account);

        using var answer = await phone.SendAsync(Operations(count: 1, "/import", calendar.Replace("SETTINGS", Settings)));

        Assert.Equal(HttpStatusCode.OK, answer.StatusCode);
        Assert.Equal(1, (await TestUser.JsonAsync(answer)).GetProperty("rejected").GetArrayLength());
        Assert.Empty(await account.EventsAsync());
        Assert.Empty(await account.BlocksAsync());
    }

    private static string Operations(int count, string path, string body = "null")
    {
        var operations = Enumerable.Range(1, count).Select(number =>
            $$"""{"number":{{number}},"id":"{{Guid.CreateVersion7()}}","at":"2027-01-04T05:00:00Z","method":"POST","path":"{{path}}","status":204,"body":{{body}} }""");

        return new StringBuilder("""{"version":null,"lastOperation":0,"operations":[""").AppendJoin(',', operations).Append("]}").ToString();
    }
}
