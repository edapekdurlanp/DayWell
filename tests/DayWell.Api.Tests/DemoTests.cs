using System.Globalization;
using System.Text.Json;
using DayWell.Api.Tests.Support;
using Microsoft.EntityFrameworkCore;

namespace DayWell.Api.Tests;

public sealed class DemoTests(DayWellApp app) : ApiTest(app)
{
    /// <summary>The sample data hangs on today's date, so it has to work on every weekday and across a change of month.</summary>
    [Theory]
    [InlineData("2027-01-04T07:30")]
    [InlineData("2027-01-05T12:00")]
    [InlineData("2027-01-06T23:59")]
    [InlineData("2027-01-07T00:00")]
    [InlineData("2027-01-08T15:10")]
    [InlineData("2027-01-30T18:00")]
    [InlineData("2027-02-28T09:00")]
    public async Task A_guest_starts_with_a_tidy_calendar_and_a_meeting_that_asks_first(string now)
    {
        var local = DateTime.Parse(now, CultureInfo.InvariantCulture);
        App.Clock.Now = new DateTimeOffset(local, TimeSpan.FromHours(3)).ToUniversalTime();
        var tomorrow = DateOnly.FromDateTime(local).AddDays(1);
        var guest = await StartAsync();

        Assert.Null(await guest.ProposalAsync());
        Assert.All((await guest.GetAsync("/api/tasks")).EnumerateArray(), task => Assert.Equal(0, task.GetProperty("unplacedMinutes").GetInt32()));

        var day = await guest.GetAsync($"/api/calendar?from={tomorrow:yyyy-MM-dd}&to={tomorrow:yyyy-MM-dd}");
        Assert.Equal(["Ders 09:00", "Dişçi 15:00"], Titles(day.GetProperty("events")));
        Assert.Equal(["Rapor 13:00", "Rapor 16:00", "Spor 17:00"], Titles(day.GetProperty("blocks")));

        await guest.SendAsync(HttpMethod.Post, "/api/events", new
        {
            title = "Toplantı",
            start = $"{tomorrow:yyyy-MM-dd}T14:00",
            end = $"{tomorrow:yyyy-MM-dd}T15:00",
        });

        Assert.Equal([$"Rapor 60 min: {tomorrow:dd} 14:00 -> {tomorrow:dd} 18:00"], (await guest.ProposalAsync())!.Moves);
    }

    [Fact]
    public async Task Guests_are_deleted_after_a_day_and_members_are_not()
    {
        var member = await TestUser.RegisterAsync(App);
        var oldGuest = await StartAsync();
        App.Clock.Now += TimeSpan.FromHours(23);
        var youngGuest = await StartAsync();
        Assert.True(await IsSignedInAsync(oldGuest));

        App.Clock.Now += TimeSpan.FromHours(2);
        await StartAsync();

        Assert.False(await IsSignedInAsync(oldGuest));
        Assert.True(await IsSignedInAsync(youngGuest));
        Assert.True(await IsSignedInAsync(member));
    }

    [Fact]
    public async Task A_guest_who_logs_out_is_deleted_at_once()
    {
        var before = await App.WithDatabaseAsync(db => db.Users.CountAsync());
        var guest = await StartAsync();

        await guest.SendAsync(HttpMethod.Post, "/api/account/logout");

        Assert.Equal(before, await App.WithDatabaseAsync(db => db.Users.CountAsync()));
    }

    [Fact]
    public async Task The_time_zone_of_the_browser_is_used_if_it_is_known()
    {
        async Task<string?> ZoneOfAsync(string? timeZone)
        {
            var guest = new TestUser(App.CreateClient(), "guest");
            await guest.SendAsync(HttpMethod.Post, "/api/account/demo", new { timeZone });
            return (await guest.GetAsync("/api/session")).GetProperty("user").GetProperty("timeZone").GetString();
        }

        Assert.Equal("Europe/Berlin", await ZoneOfAsync("Europe/Berlin"));
        Assert.Equal("Europe/Istanbul", await ZoneOfAsync("Mars/Olympus"));
        Assert.Equal("Europe/Istanbul", await ZoneOfAsync(null));
    }

    private async Task<TestUser> StartAsync()
    {
        var guest = new TestUser(App.CreateClient(), "guest");
        await guest.SendAsync(HttpMethod.Post, "/api/account/demo", new { timeZone = "Europe/Istanbul" });
        return guest;
    }

    private static async Task<bool> IsSignedInAsync(TestUser user) =>
        (await user.GetAsync("/api/session")).GetProperty("user").ValueKind != JsonValueKind.Null;

    private static IEnumerable<string> Titles(JsonElement items) =>
        items.EnumerateArray().Select(item => $"{item.GetProperty("title").GetString()} {item.GetProperty("start").GetString()![11..]}");
}
