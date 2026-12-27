using System.Net;
using DayWell.Api.Tests.Support;

namespace DayWell.Api.Tests;

public sealed class EventTestsOnTheServer(DayWellApp place) : EventTests(place), IClassFixture<DayWellApp>;

public sealed class EventTestsInAnApp(OfflineApp place) : EventTests(place), IClassFixture<OfflineApp>;

public abstract class EventTests(ICalendarPlace place) : CalendarTest(place)
{
    [Fact]
    public async Task An_event_can_be_added_changed_and_deleted()
    {
        var user = await NewUserAsync();
        var id = await user.AddEventAsync("  Dişçi ", "05 15:00", "05 16:00", reminderMinutes: 60);

        var saved = await user.GetAsync($"/api/events/{id}");
        Assert.Equal("Dişçi", saved.GetProperty("title").GetString());
        Assert.Equal("2027-01-05T15:00", saved.GetProperty("start").GetString());
        Assert.Equal(60, saved.GetProperty("reminderMinutes").GetInt32());
        Assert.Equal(["Dişçi 05 15:00-16:00"], await user.EventsAsync());

        await user.SendAsync(HttpMethod.Put, $"/api/events/{id}", TestUser.Event("Kontrol", "06 09:30", "06 10:00"));
        Assert.Equal(["Kontrol 06 09:30-10:00"], await user.EventsAsync());

        await user.SendAsync(HttpMethod.Delete, $"/api/events/{id}");
        Assert.Empty(await user.EventsAsync());
        Assert.Equal((HttpStatusCode.NotFound, "not_found"), await user.FailAsync(HttpMethod.Delete, $"/api/events/{id}"));
    }

    [Fact]
    public async Task A_series_is_shown_on_every_date_and_keeps_its_rule()
    {
        var user = await NewUserAsync();
        var repeat = new { frequency = "weekly", interval = 1, weekdays = new[] { 1, 3 }, until = "2027-01-13" };
        var id = await user.AddEventAsync("Ders", "04 09:00", "04 12:00", repeat);

        Assert.Equal(
            ["Ders 04 09:00-12:00", "Ders 06 09:00-12:00", "Ders 11 09:00-12:00", "Ders 13 09:00-12:00"],
            await user.EventsAsync());

        var saved = (await user.GetAsync($"/api/events/{id}")).GetProperty("repeat");
        Assert.Equal("weekly", saved.GetProperty("frequency").GetString());
        Assert.Equal([1, 3], saved.GetProperty("weekdays").EnumerateArray().Select(day => day.GetInt32()));
        Assert.Equal("2027-01-13", saved.GetProperty("until").GetString());
    }

    [Fact]
    public async Task Single_dates_of_a_series_can_be_changed_and_cancelled()
    {
        var user = await NewUserAsync();
        var id = await user.AddEventAsync("Ders", "04 09:00", "04 12:00", new { frequency = "weekly" });

        await user.SendAsync(HttpMethod.Delete, $"/api/events/{id}/occurrences/2027-01-11");
        await user.SendAsync(HttpMethod.Put, $"/api/events/{id}/occurrences/2027-01-18", TestUser.Event("Telafi", "20 14:00", "20 17:00"));

        Assert.Equal(["Ders 04 09:00-12:00", "Telafi 20 14:00-17:00", "Ders 25 09:00-12:00"], await user.EventsAsync());

        // The moved date is found by the day it is on now, not by the day it came from.
        Assert.Equal(["Telafi 20 14:00-17:00"], await user.EventsAsync("20", "20"));
        Assert.Empty(await user.EventsAsync("18", "18"));

        // There is no such date in the series.
        Assert.Equal(
            (HttpStatusCode.NotFound, "not_found"),
            await user.FailAsync(HttpMethod.Delete, $"/api/events/{id}/occurrences/2027-01-12"));
    }

    [Fact]
    public async Task Changing_the_time_of_a_series_does_not_bring_cancelled_dates_back()
    {
        var user = await NewUserAsync();
        var id = await user.AddEventAsync("Ders", "04 09:00", "04 12:00", new { frequency = "weekly", until = "2027-01-18" });
        await user.SendAsync(HttpMethod.Delete, $"/api/events/{id}/occurrences/2027-01-11");

        await user.SendAsync(
            HttpMethod.Put,
            $"/api/events/{id}",
            TestUser.Event("Ders", "04 10:00", "04 13:00", new { frequency = "weekly", until = "2027-01-18" }));

        Assert.Equal(["Ders 04 10:00-13:00", "Ders 18 10:00-13:00"], await user.EventsAsync());
    }

    [Fact]
    public async Task A_date_moved_beyond_the_end_of_its_series_is_still_shown()
    {
        var user = await NewUserAsync();
        var id = await user.AddEventAsync("Ders", "04 09:00", "04 12:00", new { frequency = "weekly", until = "2027-01-11" });

        await user.SendAsync(HttpMethod.Put, $"/api/events/{id}/occurrences/2027-01-11", TestUser.Event("Ders", "28 09:00", "28 12:00"));

        Assert.Equal(["Ders 28 09:00-12:00"], await user.EventsAsync("20", "31"));
    }

    [Fact]
    public async Task An_event_across_midnight_belongs_to_both_days()
    {
        var user = await NewUserAsync();
        await user.AddEventAsync("Gece treni", "05 22:00", "06 10:00", new { frequency = "weekly" });

        Assert.Single(await user.EventsAsync("05", "05"));
        Assert.Single(await user.EventsAsync("06", "06"));
        Assert.Empty(await user.EventsAsync("07", "07"));

        // The second half of the night train takes the first hour of Wednesday.
        await user.AddTaskAsync("Dolgu", 24 * 60, "05");
        await user.AddTaskAsync("Rapor", 60, "06");
        Assert.Contains("Rapor 06 10:00-11:00", await user.BlocksAsync());
    }

    public static TheoryData<string, object> InvalidEvents => new()
    {
        { "no title", TestUser.Event("   ", "04 09:00", "04 10:00") },
        { "title too long", TestUser.Event(new string('a', 121), "04 09:00", "04 10:00") },
        { "ends before it starts", TestUser.Event("Ders", "04 10:00", "04 09:00") },
        { "longer than a day", TestUser.Event("Ders", "04 10:00", "05 10:01") },
        { "reminder at the start", TestUser.Event("Ders", "04 09:00", "04 10:00", reminderMinutes: 0) },
        { "unknown frequency", TestUser.Event("Ders", "04 09:00", "04 10:00", new { frequency = "hourly" }) },
        { "repeats once", TestUser.Event("Ders", "04 09:00", "04 10:00", new { frequency = "once" }) },
        { "interval of zero", TestUser.Event("Ders", "04 09:00", "04 10:00", new { frequency = "daily", interval = 0 }) },
        { "no such weekday", TestUser.Event("Ders", "04 09:00", "04 10:00", new { frequency = "weekly", weekdays = new[] { 1, 8 } }) },
        { "starts on another weekday", TestUser.Event("Ders", "04 09:00", "04 10:00", new { frequency = "weekly", weekdays = new[] { 2 } }) },
        { "series ends before it starts", TestUser.Event("Ders", "04 09:00", "04 10:00", new { frequency = "daily", until = "2027-01-03" }) },
        { "year out of range", new { title = "Ders", start = "1700-01-04T09:00", end = "1700-01-04T10:00" } },
        { "time with an offset", new { title = "Ders", start = "2027-01-04T09:00+03:00", end = "2027-01-04T10:00+03:00" } },
        { "no end", new { title = "Ders", start = "2027-01-04T09:00" } },
        { "not an object", "Ders" },
    };

    [Theory]
    [MemberData(nameof(InvalidEvents), DisableDiscoveryEnumeration = true)]
    public async Task Invalid_events_are_refused(string reason, object request)
    {
        var user = await NewUserAsync();

        Assert.True((HttpStatusCode.BadRequest, "invalid_request") == await user.FailAsync(HttpMethod.Post, "/api/events", request), reason);
        Assert.Empty(await user.EventsAsync());
    }

    [Theory]
    [InlineData("2027-01-10", "2027-01-09")]
    [InlineData("2027-01-01", "2027-12-31")]
    [InlineData("0001-01-01", "0001-01-02")]
    [InlineData("9999-12-30", "9999-12-31")]
    public async Task Ranges_that_make_no_sense_are_refused(string from, string to)
    {
        var user = await NewUserAsync();

        Assert.Equal(
            (HttpStatusCode.BadRequest, "invalid_range"),
            await user.FailAsync(HttpMethod.Get, $"/api/calendar?from={from}&to={to}"));
    }

    [Fact]
    public async Task Nobody_can_see_or_change_the_events_of_someone_else()
    {
        var owner = await NewUserAsync();
        var stranger = await NewUserAsync();
        var id = await owner.AddEventAsync("Ders", "04 09:00", "04 12:00", new { frequency = "daily" });
        var request = TestUser.Event("Benim", "04 09:00", "04 12:00");

        foreach (var (method, path) in new[]
        {
            (HttpMethod.Get, $"/api/events/{id}"),
            (HttpMethod.Put, $"/api/events/{id}"),
            (HttpMethod.Delete, $"/api/events/{id}"),
            (HttpMethod.Put, $"/api/events/{id}/occurrences/2027-01-05"),
            (HttpMethod.Delete, $"/api/events/{id}/occurrences/2027-01-05"),
        })
        {
            Assert.Equal((HttpStatusCode.NotFound, "not_found"), await stranger.FailAsync(method, path, method == HttpMethod.Put ? request : null));
        }

        Assert.Empty(await stranger.EventsAsync());
        Assert.Equal(28, (await owner.EventsAsync()).Length);
    }
}
