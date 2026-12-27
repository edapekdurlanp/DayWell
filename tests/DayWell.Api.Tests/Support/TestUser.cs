using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace DayWell.Api.Tests.Support;

/// <summary>
/// A signed-in user who talks to the API over HTTP. Times are written as day and time in January 2027:
/// "04 13:00" is Monday at 13:00.
/// </summary>
public sealed class TestUser(HttpClient http, string email)
{
    public const string Password = "uzun bir parola";

    private static int _count;

    public HttpClient Http => http;

    public string Email => email;

    public static async Task<TestUser> RegisterAsync(DayWellApp app)
    {
        var user = new TestUser(app.CreateClient(), $"user{Interlocked.Increment(ref _count)}@example.com");
        await user.SendAsync(HttpMethod.Post, "/api/account/register", new { email = user.Email, password = Password });
        return user;
    }

    public static DateTime Time(string text) =>
        DateTime.ParseExact($"2027-01-{text}", "yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture);

    public async Task<string> AddEventAsync(string title, string start, string end, object? repeat = null, int? reminderMinutes = null) =>
        await CreateAsync("/api/events", Event(title, start, end, repeat, reminderMinutes));

    public static object Event(string title, string start, string end, object? repeat = null, int? reminderMinutes = null) =>
        new { title, start = Local(start), end = Local(end), repeat, reminderMinutes };

    public async Task<string> AddTaskAsync(string title, int minutes, string deadline, string priority = "normal") =>
        await CreateAsync("/api/tasks", WorkItem(title, minutes, deadline, priority));

    public static object WorkItem(string title, int minutes, string deadline, string priority = "normal") =>
        new { title, minutes, deadline = $"2027-01-{deadline}", priority };

    /// <summary>All planned blocks in January, for example "Rapor 04 13:00-15:00". Pinned ones end with an asterisk.</summary>
    public async Task<string[]> BlocksAsync() =>
        [.. (await CalendarAsync("01", "31")).GetProperty("blocks").EnumerateArray().Select(
            block => Describe(block) + (block.GetProperty("isPinned").GetBoolean() ? " *" : ""))];

    public async Task<string[]> EventsAsync(string from = "01", string to = "31") =>
        [.. (await CalendarAsync(from, to)).GetProperty("events").EnumerateArray().Select(Describe)];

    public async Task<string> BlockIdAsync(string block) =>
        (await CalendarAsync("01", "31")).GetProperty("blocks").EnumerateArray()
            .Single(json => Describe(json) == block).GetProperty("id").GetString()!;

    public Task<JsonElement> CalendarAsync(string from, string to) => GetAsync($"/api/calendar?from=2027-01-{from}&to=2027-01-{to}");

    public async Task<Proposal?> ProposalAsync()
    {
        var proposal = (await GetAsync("/api/proposal")).GetProperty("proposal");

        return proposal.ValueKind == JsonValueKind.Null
            ? null
            : new Proposal(
                proposal.GetProperty("id").GetString()!,
                proposal.GetProperty("status").GetString()!,
                [.. proposal.GetProperty("moves").EnumerateArray().Select(DescribeMove)]);
    }

    public async Task<JsonElement> TaskAsync(string title) =>
        (await GetAsync("/api/tasks")).EnumerateArray().Single(task => task.GetProperty("title").GetString() == title);

    public async Task<JsonElement> GetAsync(string path)
    {
        using var response = await http.GetAsync(path, TestContext.Current.CancellationToken);
        await AssertSuccessAsync(response);
        return await JsonAsync(response);
    }

    /// <summary>Sends a request that is expected to work.</summary>
    public async Task SendAsync(HttpMethod method, string path, object? body = null)
    {
        using var response = await TrySendAsync(method, path, body);
        await AssertSuccessAsync(response);
    }

    /// <summary>Sends a request that is expected to fail and returns the status and the error code.</summary>
    public async Task<(HttpStatusCode Status, string? Code)> FailAsync(HttpMethod method, string path, object? body = null)
    {
        using var response = await TrySendAsync(method, path, body);
        var text = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        Assert.False(response.IsSuccessStatusCode, $"{method} {path} was expected to fail: {text}");

        return (response.StatusCode, text.Length > 0 ? JsonDocument.Parse(text).RootElement.GetProperty("code").GetString() : null);
    }

    public Task<HttpResponseMessage> TrySendAsync(HttpMethod method, string path, object? body = null) =>
        http.SendAsync(
            new HttpRequestMessage(method, path) { Content = body is null ? null : JsonContent.Create(body) },
            TestContext.Current.CancellationToken);

    public static async Task<JsonElement> JsonAsync(HttpResponseMessage response) =>
        await response.Content.ReadFromJsonAsync<JsonElement>(TestContext.Current.CancellationToken);

    private async Task<string> CreateAsync(string path, object body)
    {
        using var response = await TrySendAsync(HttpMethod.Post, path, body);
        await AssertSuccessAsync(response);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await JsonAsync(response)).GetProperty("id").GetString()!;
    }

    private static async Task AssertSuccessAsync(HttpResponseMessage response) =>
        Assert.True(
            response.IsSuccessStatusCode,
            $"{response.RequestMessage?.RequestUri}: {response.StatusCode} {await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken)}");

    private static string Local(string time) => Time(time).ToString("yyyy-MM-dd'T'HH:mm", CultureInfo.InvariantCulture);

    private static string Describe(JsonElement item)
    {
        var start = Read(item.GetProperty("start"))!.Value;
        var end = Read(item.GetProperty("end"))!.Value;
        return $"{item.GetProperty("title").GetString()} {start:dd HH:mm}-{end:HH:mm}";
    }

    private static string DescribeMove(JsonElement move) =>
        $"{move.GetProperty("title").GetString()} {move.GetProperty("minutes").GetInt32()} min: "
        + $"{Read(move.GetProperty("from")):dd HH:mm} -> {Read(move.GetProperty("to")):dd HH:mm}";

    private static DateTime? Read(JsonElement time) =>
        time.ValueKind == JsonValueKind.Null
            ? null
            : DateTime.ParseExact(time.GetString()!, "yyyy-MM-dd'T'HH:mm", CultureInfo.InvariantCulture);
}

public sealed record Proposal(string Id, string Status, string[] Moves);
