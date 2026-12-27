using System.Net;
using System.Text.Json;
using System.Web;
using DayWell.Api.Email;
using DayWell.Api.Tests.Support;
using Microsoft.EntityFrameworkCore;

namespace DayWell.Api.Tests;

public sealed class AccountTests(DayWellApp app) : ApiTest(app)
{
    [Fact]
    public async Task Registering_signs_in_and_logging_out_ends_the_session()
    {
        var user = await TestUser.RegisterAsync(App);

        var session = await user.GetAsync("/api/session");
        Assert.Equal(user.Email, session.GetProperty("user").GetProperty("email").GetString());
        Assert.False(session.GetProperty("user").GetProperty("isGuest").GetBoolean());

        await user.SendAsync(HttpMethod.Post, "/api/account/logout");

        Assert.Equal(JsonValueKind.Null, (await user.GetAsync("/api/session")).GetProperty("user").ValueKind);
        Assert.Equal((HttpStatusCode.Unauthorized, "signed_out"), await user.FailAsync(HttpMethod.Get, "/api/tasks"));

        await user.SendAsync(HttpMethod.Post, "/api/account/login", new { email = user.Email.ToUpperInvariant(), password = TestUser.Password });
        Assert.Empty((await user.GetAsync("/api/tasks")).EnumerateArray());
    }

    [Fact]
    public async Task An_address_can_be_registered_only_once_even_at_the_same_moment()
    {
        var clients = Enumerable.Range(1, 6).Select(_ => new TestUser(App.CreateClient(), "ayni@example.com")).ToList();

        var responses = await Task.WhenAll(clients.Select(client => client.TrySendAsync(
            HttpMethod.Post, "/api/account/register", new { email = client.Email, password = TestUser.Password })));

        Assert.Single(responses, response => response.StatusCode == HttpStatusCode.NoContent);
        Assert.Equal(5, responses.Count(response => response.StatusCode == HttpStatusCode.Conflict));
        Assert.Equal(
            (HttpStatusCode.Conflict, "email_taken"),
            await clients[0].FailAsync(HttpMethod.Post, "/api/account/register", new { email = "AYNI@example.com", password = TestUser.Password }));
    }

    [Theory]
    [InlineData("adres degil", "uzun bir parola")]
    [InlineData("ada@example.com,x", "uzun bir parola")]
    [InlineData("ada@example.com;kerem@example.com", "uzun bir parola")]
    [InlineData("Ada <ada@example.com>", "uzun bir parola")]
    [InlineData("\"ada,kerem\"@example.com", "uzun bir parola")]
    [InlineData("ada@example.com\n", "uzun bir parola")]
    [InlineData("yeni@example.com", "kisa")]
    [InlineData("", "uzun bir parola")]
    public async Task Invalid_registrations_are_refused(string email, string password)
    {
        var client = new TestUser(App.CreateClient(), email);

        Assert.Equal(
            (HttpStatusCode.BadRequest, "invalid_request"),
            await client.FailAsync(HttpMethod.Post, "/api/account/register", new { email, password }));
    }

    [Fact]
    public async Task Guessing_a_password_locks_the_account_for_a_while()
    {
        var user = await TestUser.RegisterAsync(App);
        var wrong = new { email = user.Email, password = "yanlis parola" };

        for (var attempt = 1; attempt < 5; attempt++)
        {
            Assert.Equal((HttpStatusCode.Unauthorized, "wrong_credentials"), await user.FailAsync(HttpMethod.Post, "/api/account/login", wrong));
        }

        // From the fifth attempt on, not even the right password helps.
        Assert.Equal((HttpStatusCode.Unauthorized, "locked_out"), await user.FailAsync(HttpMethod.Post, "/api/account/login", wrong));
        Assert.Equal(
            (HttpStatusCode.Unauthorized, "locked_out"),
            await user.FailAsync(HttpMethod.Post, "/api/account/login", new { email = user.Email, password = TestUser.Password }));
    }

    [Fact]
    public async Task The_link_in_the_mail_confirms_the_address()
    {
        var user = await TestUser.RegisterAsync(App);
        var mail = Assert.Single(App.TakeQueuedMails());
        Assert.Equal(user.Email, mail.To);

        // Asking again sends another link that works as well.
        await user.SendAsync(HttpMethod.Post, "/api/account/resend-confirmation");
        var (id, token) = ReadLink(Assert.Single(App.TakeQueuedMails()), "eposta-onay");

        Assert.Equal(
            (HttpStatusCode.BadRequest, "link_expired"),
            await user.FailAsync(HttpMethod.Post, "/api/account/confirm-email", new { user = id, token = token + "x" }));

        await user.SendAsync(HttpMethod.Post, "/api/account/confirm-email", new { user = id, token });
        Assert.True((await user.GetAsync("/api/session")).GetProperty("user").GetProperty("isEmailConfirmed").GetBoolean());

        await user.SendAsync(HttpMethod.Post, "/api/account/resend-confirmation");
        Assert.Empty(App.TakeQueuedMails());
    }

    [Fact]
    public async Task A_forgotten_password_can_be_replaced_once_with_the_link()
    {
        var user = await TestUser.RegisterAsync(App);
        App.TakeQueuedMails();

        // The answer does not tell whether the address has an account.
        await user.SendAsync(HttpMethod.Post, "/api/account/forgot-password", new { email = "kimse@example.com" });
        Assert.Empty(App.TakeQueuedMails());

        await user.SendAsync(HttpMethod.Post, "/api/account/forgot-password", new { email = user.Email });
        var (id, token) = ReadLink(Assert.Single(App.TakeQueuedMails()), "sifre-yenile");
        var request = new { user = id, token, password = "yeni bir parola" };

        await user.SendAsync(HttpMethod.Post, "/api/account/reset-password", request);
        Assert.Equal((HttpStatusCode.BadRequest, "link_expired"), await user.FailAsync(HttpMethod.Post, "/api/account/reset-password", request));

        Assert.Equal(
            (HttpStatusCode.Unauthorized, "wrong_credentials"),
            await user.FailAsync(HttpMethod.Post, "/api/account/login", new { email = user.Email, password = TestUser.Password }));
        await user.SendAsync(HttpMethod.Post, "/api/account/login", new { email = user.Email, password = "yeni bir parola" });
    }

    [Fact]
    public async Task Deleting_an_account_needs_the_password_and_leaves_nothing_behind()
    {
        var user = await TestUser.RegisterAsync(App);
        await user.AddEventAsync("Ders", "04 09:00", "04 12:00", new { frequency = "weekly" }, reminderMinutes: 30);
        await user.AddTaskAsync("Rapor", 60, "06");
        var id = await App.WithDatabaseAsync(db => db.Users.Where(u => u.Email == user.Email).Select(u => u.Id).SingleAsync());

        Assert.Equal(
            (HttpStatusCode.Unauthorized, "wrong_password"),
            await user.FailAsync(HttpMethod.Delete, "/api/account", new { password = "yanlis parola" }));
        await user.SendAsync(HttpMethod.Delete, "/api/account", new { password = TestUser.Password });

        Assert.Equal((HttpStatusCode.Unauthorized, "signed_out"), await user.FailAsync(HttpMethod.Get, "/api/tasks"));
        Assert.Equal(0, await RowsOfAsync(id));
    }

    [Fact]
    public async Task A_session_whose_user_is_gone_is_told_to_sign_in_again()
    {
        var user = await TestUser.RegisterAsync(App);
        await App.WithDatabaseAsync(db => db.Users.Where(u => u.Email == user.Email).ExecuteDeleteAsync());

        Assert.Equal(JsonValueKind.Null, (await user.GetAsync("/api/session")).GetProperty("user").ValueKind);
        Assert.Equal(
            (HttpStatusCode.Unauthorized, "signed_out"),
            await user.FailAsync(HttpMethod.Post, "/api/tasks", TestUser.WorkItem("Rapor", 60, "06")));
    }

    private Task<int> RowsOfAsync(Guid userId) => App.WithDatabaseAsync(async db =>
        await db.Users.CountAsync(u => u.Id == userId)
        + await db.Calendars.CountAsync(c => c.UserId == userId)
        + await db.Events.CountAsync(e => e.UserId == userId)
        + await db.Tasks.CountAsync(t => t.UserId == userId)
        + await db.Blocks.CountAsync(b => b.Task.UserId == userId));

    private static (string User, string Token) ReadLink(Mail mail, string page)
    {
        var link = new Uri(mail.Text[mail.Text.IndexOf("https://", StringComparison.Ordinal)..].Trim());
        Assert.Equal($"https://daywell.test/{page}", link.GetLeftPart(UriPartial.Path));
        var query = HttpUtility.ParseQueryString(link.Query);
        return (query["user"]!, query["token"]!);
    }
}
