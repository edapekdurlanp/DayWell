using System.Net;
using System.Web;
using DayWell.Api.Tests.Support;
using Microsoft.EntityFrameworkCore;

namespace DayWell.Api.Tests;

public sealed class DeviceTests(DayWellApp app) : ApiTest(app)
{
    [Fact]
    public async Task An_app_that_is_signed_in_can_use_the_whole_api()
    {
        var account = await TestUser.RegisterAsync(App);
        await account.AddTaskAsync("Rapor", 60, "06");
        var phone = await Phone.SignedInAsync(App, account);

        Assert.Equal(account.Email, (await phone.Online.GetAsync("/api/session")).GetProperty("user").GetProperty("email").GetString());
        Assert.Equal(["Rapor 04 09:00-10:00"], await phone.Online.BlocksAsync());
    }

    [Theory]
    [InlineData("yanlis parola", HttpStatusCode.Unauthorized, "wrong_credentials")]
    [InlineData("", HttpStatusCode.BadRequest, "invalid_request")]
    public async Task Signing_in_needs_the_right_password(string password, HttpStatusCode status, string code)
    {
        var account = await TestUser.RegisterAsync(App);

        Assert.Equal((status, code), await account.FailAsync(HttpMethod.Post, "/api/devices", new { email = account.Email, password }));
    }

    [Fact]
    public async Task Signing_out_only_affects_this_app()
    {
        var account = await TestUser.RegisterAsync(App);
        var phone = await Phone.SignedInAsync(App, account);
        var tablet = await Phone.SignedInAsync(App, account);

        await phone.Online.SendAsync(HttpMethod.Post, "/api/account/logout");

        await AssertSignedOutAsync(phone);
        await tablet.SyncAsync();
        await account.GetAsync("/api/tasks");
    }

    [Fact]
    public async Task A_new_password_signs_every_app_out()
    {
        var account = await TestUser.RegisterAsync(App);
        var phone = await Phone.SignedInAsync(App, account);
        App.TakeQueuedMails();

        await account.SendAsync(HttpMethod.Post, "/api/account/forgot-password", new { email = account.Email });
        var mail = Assert.Single(App.TakeQueuedMails());
        var link = HttpUtility.ParseQueryString(mail.Text[mail.Text.IndexOf('?')..].Trim());
        await account.SendAsync(
            HttpMethod.Post, "/api/account/reset-password", new { user = link["user"], token = link["token"], password = "yeni bir parola" });

        await AssertSignedOutAsync(phone);
    }

    [Fact]
    public async Task Deleting_the_account_in_an_app_signs_it_out()
    {
        var phone = await Phone.SignedInAsync(App, await TestUser.RegisterAsync(App));

        await phone.Online.SendAsync(HttpMethod.Delete, "/api/account", new { password = TestUser.Password });

        await AssertSignedOutAsync(phone);
    }

    [Fact]
    public async Task An_app_that_was_not_opened_for_half_a_year_has_to_sign_in_again()
    {
        var phone = await Phone.SignedInAsync(App, await TestUser.RegisterAsync(App));

        App.Clock.Now += TimeSpan.FromDays(179);
        await phone.SyncAsync();
        App.Clock.Now += TimeSpan.FromDays(179);
        await phone.SyncAsync();
        App.Clock.Now += TimeSpan.FromDays(181);

        await AssertSignedOutAsync(phone);
    }

    [Theory]
    [InlineData("Bearer")]
    [InlineData("Bearer uydurma")]
    [InlineData("Basic a2ltc2U6eW9r")]
    public async Task A_made_up_token_opens_nothing(string authorization)
    {
        var account = await TestUser.RegisterAsync(App);
        account.Http.DefaultRequestHeaders.TryAddWithoutValidation("Authorization", authorization);

        Assert.Equal((HttpStatusCode.Unauthorized, "signed_out"), await account.FailAsync(HttpMethod.Get, "/api/tasks"));
        Assert.Equal((HttpStatusCode.Unauthorized, "signed_out"), await account.FailAsync(HttpMethod.Post, "/api/sync", new { operations = Array.Empty<object>() }));
    }

    [Fact]
    public async Task The_token_is_not_stored()
    {
        var account = await TestUser.RegisterAsync(App);
        using var answer = await account.TrySendAsync(HttpMethod.Post, "/api/devices", new { email = account.Email, password = TestUser.Password });
        var token = (await TestUser.JsonAsync(answer)).GetProperty("token").GetString()!;

        var hashes = await App.WithDatabaseAsync(db => db.Devices.Select(device => device.TokenHash).ToListAsync());

        Assert.DoesNotContain(hashes, hash => hash.AsSpan().IndexOf(System.Text.Encoding.UTF8.GetBytes(token)) >= 0);
        Assert.DoesNotContain(hashes, hash => hash.AsSpan().SequenceEqual(System.Buffers.Text.Base64Url.DecodeFromChars(token)));
    }

    [Theory]
    [InlineData("tauri://localhost", true)]
    [InlineData("http://tauri.localhost", true)]
    [InlineData("https://example.com", false)]
    public async Task Only_the_pages_of_the_apps_may_call_the_api_from_elsewhere(string origin, bool isAllowed)
    {
        var request = new HttpRequestMessage(HttpMethod.Options, "/api/sync");
        request.Headers.Add("Origin", origin);
        request.Headers.Add("Access-Control-Request-Method", "POST");
        request.Headers.Add("Access-Control-Request-Headers", "authorization,content-type");

        using var answer = await App.CreateClient().SendAsync(request, TestContext.Current.CancellationToken);

        Assert.Equal(isAllowed ? [origin] : [], answer.Headers.TryGetValues("Access-Control-Allow-Origin", out var origins) ? origins : []);
        Assert.False(answer.Headers.Contains("Access-Control-Allow-Credentials"));
    }

    private static async Task AssertSignedOutAsync(Phone phone) =>
        Assert.Equal((HttpStatusCode.Unauthorized, "signed_out"), await phone.Online.FailAsync(HttpMethod.Get, "/api/tasks"));
}
