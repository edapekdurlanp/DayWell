using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using DayWell.Core.Common;
using DayWell.Core.Devices;

namespace DayWell.Api.Tests.Support;

/// <summary>Apps that nobody has signed in to, so everything happens inside the app.</summary>
public sealed class OfflineApp : ICalendarPlace
{
    public TestClock Clock { get; } = new();

    public Task<TestUser> NewUserAsync() => Task.FromResult(new Phone(Clock, new HttpClient()).User);
}

/// <summary>An app with a calendar of its own, which talks to the server only when a test wants it to.</summary>
public sealed class Phone
{
    private readonly TestClock _clock;
    private readonly HttpClient _server;
    private OfflineCalendar _calendar;

    public Phone(TestClock clock, HttpClient server)
    {
        _clock = clock;
        _server = server;
        _calendar = OfflineCalendar.Empty(TimeZones.Default, clock);
        User = new TestUser(new HttpClient(new Requests(this)) { BaseAddress = new Uri("http://localhost") }, "");
        Online = new TestUser(server, "");
    }

    /// <summary>The user of the app. Whatever they do stays in the app until <see cref="SyncAsync"/>.</summary>
    public TestUser User { get; }

    /// <summary>The same user, but asking the server directly.</summary>
    public TestUser Online { get; }

    public int Pending => _calendar.Pending;

    /// <summary>What the app would keep on the phone.</summary>
    public string Saved => _calendar.Save();

    /// <summary>An app that finds this on the phone when it starts.</summary>
    public static Phone With(string saved, DayWellApp app) =>
        new(app.Clock, app.CreateClient()) { _calendar = OfflineCalendar.Open(saved, app.Clock) };

    public static async Task<Phone> SignedInAsync(DayWellApp app, TestUser account)
    {
        var phone = new Phone(app.Clock, app.CreateClient());
        await phone.SignInAsync(account);
        return phone;
    }

    public Task SignInAsync(TestUser account)
    {
        _calendar.Connect();
        return SignInAgainAsync(account);
    }

    /// <summary>The app goes on with the calendar of an account that it had been signed out of.</summary>
    public async Task SignInAgainAsync(TestUser account)
    {
        using var answer = await Online.TrySendAsync(HttpMethod.Post, "/api/devices", new { email = account.Email, password = TestUser.Password });
        var token = (await TestUser.JsonAsync(answer)).GetProperty("token").GetString();

        _server.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        await SyncAsync();
    }

    /// <summary>Another phone with everything that is on this one, as if it had been set up from a backup.</summary>
    public Phone Copy(DayWellApp app)
    {
        var copy = With(Saved, app);
        copy._server.DefaultRequestHeaders.Authorization = _server.DefaultRequestHeaders.Authorization;
        return copy;
    }

    /// <summary>Sends what the server does not know yet and takes over its calendar. Returns how much was not possible any more.</summary>
    public async Task<int> SyncAsync()
    {
        var rejected = 0;

        do
        {
            using var answer = await SendAsync(_calendar.NextSync());
            rejected += await TakeAsync(answer);
        }
        while (_calendar.Pending > 0);

        return rejected;
    }

    public async Task<int> TakeAsync(HttpResponseMessage answer)
    {
        var text = await answer.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        Assert.True(answer.IsSuccessStatusCode, text);
        return _calendar.Merge(text);
    }

    /// <summary>The server gets everything, but the answer does not reach the phone.</summary>
    public async Task LoseAnswerAsync() => (await SendAsync(_calendar.NextSync())).EnsureSuccessStatusCode();

    public Task<HttpResponseMessage> SendAsync(string request) => _server.PostAsync(
        "/api/sync", new StringContent(request, Encoding.UTF8, "application/json"), TestContext.Current.CancellationToken);

    /// <summary>What the server still has to be told.</summary>
    public string NextSync() => _calendar.NextSync();

    /// <summary>Answers requests with the calendar in the app.</summary>
    private sealed class Requests(Phone phone) : HttpMessageHandler
    {
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellation)
        {
            // Phones close apps whenever they like, so nothing may be lost between two requests.
            phone._calendar = OfflineCalendar.Open(phone._calendar.Save(), phone._clock);

            JsonElement? body = request.Content is null
                ? null
                : JsonDocument.Parse(await request.Content.ReadAsStringAsync(cancellation)).RootElement;
            var (reply, _) = phone._calendar.Handle(
                new Request(request.Method.Method, request.RequestUri!.PathAndQuery["/api".Length..], body));

            return new HttpResponseMessage((HttpStatusCode)reply.Status)
            {
                RequestMessage = request,
                Content = new StringContent(reply.Json ?? "", Encoding.UTF8, "application/json"),
            };
        }
    }
}
