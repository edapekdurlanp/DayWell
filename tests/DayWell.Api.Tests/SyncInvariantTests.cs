using System.Net;
using System.Text.Json;
using DayWell.Api.Tests.Support;

namespace DayWell.Api.Tests;

/// <summary>What must hold for the apps and the server whatever people do. The seeds make every run the same.</summary>
public sealed class SyncInvariantTests(DayWellApp app) : ApiTest(app)
{
    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    [InlineData(6)]
    [InlineData(7)]
    [InlineData(8)]
    public async Task The_server_comes_to_the_same_calendar_as_the_app(int seed)
    {
        var phone = await Phone.SignedInAsync(App, await TestUser.RegisterAsync(App));
        var someone = new Someone(phone.User, App.Clock, seed);

        for (var round = 0; round < 4; round++)
        {
            for (var i = 0; i < 20; i++)
            {
                await someone.DoSomethingAsync();
            }

            var before = Calendar(phone);
            Assert.Equal(0, await phone.SyncAsync());
            Assert.Equal(before, Calendar(phone));
        }
    }

    [Theory]
    [InlineData(11)]
    [InlineData(12)]
    [InlineData(13)]
    [InlineData(14)]
    public async Task All_devices_end_up_with_the_same_calendar(int seed)
    {
        var account = await TestUser.RegisterAsync(App);
        Phone[] phones = [await Phone.SignedInAsync(App, account), await Phone.SignedInAsync(App, account)];
        Someone[] people = [.. phones.Select((phone, i) => new Someone(phone.User, App.Clock, seed * 10 + i)), new Someone(account, App.Clock, seed)];
        var random = new Random(seed);

        for (var i = 0; i < 90; i++)
        {
            await people[random.Next(people.Length)].DoSomethingAsync();

            if (random.Next(8) == 0)
            {
                await phones[random.Next(phones.Length)].SyncAsync();
            }
        }

        await phones[0].SyncAsync();
        await phones[1].SyncAsync();
        await phones[0].SyncAsync();

        Assert.Equal(Calendar(phones[0]), Calendar(phones[1]));
        Assert.Equal(await account.BlocksAsync(), await phones[0].User.BlocksAsync());
        Assert.Equal(await account.EventsAsync(), await phones[0].User.EventsAsync());
        Assert.Equal((await account.ProposalAsync())?.Moves, (await phones[0].User.ProposalAsync())?.Moves);
    }

    /// <summary>The calendar in an app with everything in it, in an order that does not depend on how it got there.</summary>
    private static string Calendar(Phone phone)
    {
        return Sorted(JsonDocument.Parse(phone.Saved).RootElement.GetProperty("calendar"));

        static string Sorted(JsonElement json) => json.ValueKind switch
        {
            JsonValueKind.Object => "{" + string.Join(",", json.EnumerateObject().Select(property => $"{property.Name}:{Sorted(property.Value)}")) + "}\n",
            JsonValueKind.Array => "[" + string.Join(",", json.EnumerateArray().Select(Sorted).Order(StringComparer.Ordinal)) + "]",
            _ => json.GetRawText(),
        };
    }

    /// <summary>Does this and that, a little later each time. Not everything is possible, which is fine.</summary>
    private sealed class Someone(TestUser user, TestClock clock, int seed)
    {
        private readonly Random _random = new(seed);

        public async Task DoSomethingAsync()
        {
            clock.Now += TimeSpan.FromSeconds(_random.Next(1, 5000));
            var today = DateOnly.FromDateTime(clock.Now.UtcDateTime.AddHours(3));
            var (method, path, body) = await ChooseAsync(today);

            using var answer = await user.TrySendAsync(method, path, body);
            Assert.True((int)answer.StatusCode < 500 && answer.StatusCode != HttpStatusCode.BadRequest, $"{method} {path}: {answer.StatusCode}");
        }

        private async Task<(HttpMethod Method, string Path, object? Body)> ChooseAsync(DateOnly today)
        {
            var tasks = Ids(await user.GetAsync("/api/tasks"), "id");
            var calendar = await user.GetAsync($"/api/calendar?from={today:O}&to={today.AddDays(20):O}");
            var events = calendar.GetProperty("events").EnumerateArray().ToList();
            var blocks = calendar.GetProperty("blocks").EnumerateArray().ToList();
            var proposal = (await user.ProposalAsync())?.Id;

            return _random.Next(16) switch
            {
                0 or 1 or 2 => (HttpMethod.Post, "/api/tasks", WorkItem(today)),
                3 or 4 => (HttpMethod.Post, "/api/events", Event(today)),
                5 when tasks.Count > 0 => (HttpMethod.Put, $"/api/tasks/{Any(tasks)}", WorkItem(today)),
                6 when tasks.Count > 0 => (HttpMethod.Put, $"/api/tasks/{Any(tasks)}/completion", null),
                7 when tasks.Count > 0 => (HttpMethod.Delete, $"/api/tasks/{Any(tasks)}{(_random.Next(3) == 0 ? "" : "/completion")}", null),
                8 when events.Count > 0 => (HttpMethod.Put, $"/api/events/{Id(Any(events), "eventId")}", Event(today)),
                9 when events.Count > 0 => (HttpMethod.Delete, $"/api/events/{Id(Any(events), "eventId")}", null),
                10 or 11 when events.Count > 0 => Occurrence(Any(events), today),
                12 when blocks.Count > 0 => (HttpMethod.Delete, $"/api/blocks/{Id(Any(blocks), "id")}{(_random.Next(2) == 0 ? "" : "/pin")}", null),
                13 when blocks.Count > 0 => (HttpMethod.Put, $"/api/blocks/{Id(Any(blocks), "id")}", new { start = Time(today, _random.Next(0, 4)) }),
                14 when proposal is not null => (HttpMethod.Post, $"/api/proposal/{proposal}/{Any(["apply", "decline", "undo"])}", null),
                15 => (HttpMethod.Put, "/api/settings", Settings()),
                _ => (HttpMethod.Post, "/api/tasks", WorkItem(today)),
            };
        }

        private object WorkItem(DateOnly today) => new
        {
            title = $"Görev {_random.Next(1000)}",
            minutes = _random.Next(1, 20) * 15,
            deadline = today.AddDays(_random.Next(0, 12)).ToString("O"),
            priority = Any(["low", "normal", "high"]),
        };

        private object Event(DateOnly today)
        {
            var day = _random.Next(0, 10);
            var start = _random.Next(8 * 4, 20 * 4);

            return new
            {
                title = $"Etkinlik {_random.Next(1000)}",
                start = Time(today, day, start),
                end = Time(today, day, start + _random.Next(1, 14)),
                repeat = _random.Next(3) == 0 ? new { frequency = Any(["daily", "weekly", "monthly"]), interval = _random.Next(1, 4) } : null,
                reminderMinutes = _random.Next(3) == 0 ? 30 : (int?)null,
            };
        }

        private (HttpMethod, string, object?) Occurrence(JsonElement occurrence, DateOnly today)
        {
            var path = $"/api/events/{Id(occurrence, "eventId")}/occurrences/{Id(occurrence, "date")}";
            var start = _random.Next(8 * 4, 20 * 4);
            var day = _random.Next(0, 10);

            return _random.Next(2) == 0
                ? (HttpMethod.Delete, path, null)
                : (HttpMethod.Put, path, new { title = "Başka", start = Time(today, day, start), end = Time(today, day, start + 4) });
        }

        private object Settings() => new
        {
            timeZone = Any(["Europe/Istanbul", "Europe/Berlin"]),
            dayStart = $"{_random.Next(7, 11):00}:00",
            dayEnd = $"{_random.Next(17, 24):00}:30",
            breakStart = "12:00",
            breakEnd = $"{_random.Next(13, 15)}:00",
            planDays = Enumerable.Range(1, 7).Where(day => day < 4 || _random.Next(2) == 0),
        };

        private string Time(DateOnly today, int day, int? quarter = null) => today.AddDays(day).ToDateTime(TimeOnly.MinValue)
            .AddMinutes(15 * (quarter ?? _random.Next(0, 96))).ToString("yyyy-MM-dd'T'HH:mm");

        private T Any<T>(IReadOnlyList<T> items) => items[_random.Next(items.Count)];

        private static string Id(JsonElement item, string name) => item.GetProperty(name).GetString()!;

        private static List<string> Ids(JsonElement items, string name) => [.. items.EnumerateArray().Select(item => Id(item, name))];
    }
}
