using System.Net;
using DayWell.Api.Tests.Support;

namespace DayWell.Api.Tests;

public sealed class SettingsTestsOnTheServer(DayWellApp place) : SettingsTests(place), IClassFixture<DayWellApp>;

public sealed class SettingsTestsInAnApp(OfflineApp place) : SettingsTests(place), IClassFixture<OfflineApp>;

public abstract class SettingsTests(ICalendarPlace place) : CalendarTest(place)
{
    [Fact]
    public async Task New_hours_apply_to_new_tasks_and_only_propose_to_move_old_ones()
    {
        var user = await NewUserAsync();
        await user.AddTaskAsync("Rapor", 60, "08");

        await user.SendAsync(HttpMethod.Put, "/api/settings", Settings(dayStart: "18:00", dayEnd: "00:00", planDays: [2, 4]));

        Assert.Equal(["Rapor 04 09:00-10:00"], await user.BlocksAsync());
        Assert.Equal(["Rapor 60 min: 04 09:00 -> 05 18:00"], (await user.ProposalAsync())!.Moves);

        await user.AddTaskAsync("Kitap", 6 * 60, "05");
        Assert.Contains("Kitap 05 18:00-00:00", await user.BlocksAsync());
    }

    [Fact]
    public async Task Settings_are_returned_as_they_were_saved()
    {
        var user = await NewUserAsync();
        var defaults = await user.GetAsync("/api/settings");
        Assert.Equal("Europe/Istanbul", defaults.GetProperty("timeZone").GetString());
        Assert.Equal("09:00", defaults.GetProperty("dayStart").GetString());
        Assert.Equal(7, defaults.GetProperty("planDays").GetArrayLength());

        await user.SendAsync(HttpMethod.Put, "/api/settings", Settings(timeZone: "Europe/Berlin", breakStart: null, breakEnd: null, planDays: [1, 7]));

        var saved = await user.GetAsync("/api/settings");
        Assert.Equal("Europe/Berlin", saved.GetProperty("timeZone").GetString());
        Assert.Equal(System.Text.Json.JsonValueKind.Null, saved.GetProperty("breakStart").ValueKind);
        Assert.Equal([1, 7], saved.GetProperty("planDays").EnumerateArray().Select(day => day.GetInt32()));
    }

    public static TheoryData<string, object> InvalidSettings => new()
    {
        { "unknown time zone", Settings(timeZone: "Mars/Olympus") },
        { "ends before it starts", Settings(dayStart: "18:00", dayEnd: "09:00") },
        { "break without an end", Settings(breakEnd: null) },
        { "break ends before it starts", Settings(breakStart: "13:00", breakEnd: "12:00") },
        { "no days", Settings(planDays: []) },
        { "no such day", Settings(planDays: [0]) },
    };

    [Theory]
    [MemberData(nameof(InvalidSettings), DisableDiscoveryEnumeration = true)]
    public async Task Invalid_settings_are_refused(string reason, object settings)
    {
        var user = await NewUserAsync();

        Assert.True((HttpStatusCode.BadRequest, "invalid_request") == await user.FailAsync(HttpMethod.Put, "/api/settings", settings), reason);
    }

    [Fact]
    public async Task A_refusal_names_the_fields_like_the_request_does()
    {
        var user = await NewUserAsync();

        using var settings = await user.TrySendAsync(HttpMethod.Put, "/api/settings", Settings(dayStart: "18:00", dayEnd: "09:00"));
        using var series = await user.TrySendAsync(
            HttpMethod.Post, "/api/events", TestUser.Event("Ders", "04 09:00", "04 12:00", new { frequency = "weekly", until = "2999-01-01" }));

        Assert.Equal(["dayEnd"], await FieldsAsync(settings));
        Assert.Equal(["repeat.until"], await FieldsAsync(series));

        static async Task<string[]> FieldsAsync(HttpResponseMessage response) =>
            [.. (await TestUser.JsonAsync(response)).GetProperty("errors").EnumerateObject().Select(field => field.Name)];
    }

    private static object Settings(
        string timeZone = "Europe/Istanbul",
        string dayStart = "09:00",
        string dayEnd = "22:00",
        string? breakStart = "12:00",
        string? breakEnd = "13:00",
        int[]? planDays = null) =>
        new { timeZone, dayStart, dayEnd, breakStart, breakEnd, planDays = planDays ?? [1, 2, 3, 4, 5, 6, 7] };
}
