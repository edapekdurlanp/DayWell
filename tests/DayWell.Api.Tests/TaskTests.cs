using System.Net;
using DayWell.Api.Tests.Support;

namespace DayWell.Api.Tests;

public sealed class TaskTests(DayWellApp app) : ApiTest(app)
{
    [Fact]
    public async Task A_new_task_gets_the_earliest_free_time_and_is_split_around_events()
    {
        var user = await TestUser.RegisterAsync(App);
        await user.AddEventAsync("Ders", "04 09:00", "04 11:00");

        await user.AddTaskAsync("Rapor", 180, "06");

        // From 11 to 12, then after the lunch break.
        Assert.Equal(["Rapor 04 11:00-12:00", "Rapor 04 13:00-15:00"], await user.BlocksAsync());
        Assert.Equal(0, (await user.TaskAsync("Rapor")).GetProperty("unplacedMinutes").GetInt32());
        Assert.Null(await user.ProposalAsync());
    }

    [Fact]
    public async Task The_next_block_of_a_task_is_known_until_all_of_its_time_has_passed()
    {
        var user = await TestUser.RegisterAsync(App);
        await user.AddEventAsync("Ders", "04 09:00", "04 11:00");

        // The answer to the request already says where the task went.
        using var response = await user.TrySendAsync(HttpMethod.Post, "/api/tasks", TestUser.WorkItem("Rapor", 180, "06"));
        Assert.Equal("2027-01-04T11:00", (await TestUser.JsonAsync(response)).GetProperty("nextStart").GetString());

        async Task<string?> NextAsync(string time)
        {
            ItIsNow(time);
            return (await user.TaskAsync("Rapor")).GetProperty("nextStart").GetString();
        }

        Assert.Equal("2027-01-04T11:00", await NextAsync("04 11:59"));
        Assert.Equal("2027-01-04T13:00", await NextAsync("04 12:00"));
        Assert.Null(await NextAsync("04 15:00"));
    }

    [Fact]
    public async Task Minutes_without_room_are_reported_and_planned_once_there_is_room()
    {
        var user = await TestUser.RegisterAsync(App);
        var fair = await user.AddEventAsync("Fuar", "04 09:00", "04 21:00");

        await user.AddTaskAsync("Rapor", 120, "04");
        Assert.Equal(["Rapor 04 21:00-22:00"], await user.BlocksAsync());
        Assert.Equal(60, (await user.TaskAsync("Rapor")).GetProperty("unplacedMinutes").GetInt32());

        await user.SendAsync(HttpMethod.Delete, $"/api/events/{fair}");
        Assert.Equal(0, (await user.TaskAsync("Rapor")).GetProperty("unplacedMinutes").GetInt32());
    }

    [Fact]
    public async Task A_task_due_today_after_the_planning_hours_has_no_place_but_is_accepted()
    {
        ItIsNow("04 23:50");
        var user = await TestUser.RegisterAsync(App);

        await user.AddTaskAsync("Rapor", 60, "04");

        Assert.Empty(await user.BlocksAsync());
        Assert.Equal(60, (await user.TaskAsync("Rapor")).GetProperty("unplacedMinutes").GetInt32());
    }

    [Fact]
    public async Task Completing_a_task_frees_its_future_and_keeps_its_past()
    {
        var user = await TestUser.RegisterAsync(App);
        var id = await user.AddTaskAsync("Rapor", 240, "06");
        Assert.Equal(["Rapor 04 09:00-12:00", "Rapor 04 13:00-14:00"], await user.BlocksAsync());

        ItIsNow("04 10:20");
        await user.SendAsync(HttpMethod.Put, $"/api/tasks/{id}/completion");

        Assert.Equal(["Rapor 04 09:00-10:20"], await user.BlocksAsync());
        Assert.True((await user.TaskAsync("Rapor")).GetProperty("isCompleted").GetBoolean());

        // The freed time goes to the next task.
        await user.AddTaskAsync("Spor", 60, "06");
        Assert.Equal(["Rapor 04 09:00-10:20", "Spor 04 10:30-11:30"], await user.BlocksAsync());
    }

    [Fact]
    public async Task A_reopened_task_is_planned_again_without_the_time_already_spent()
    {
        var user = await TestUser.RegisterAsync(App);
        var id = await user.AddTaskAsync("Rapor", 120, "06");

        ItIsNow("04 10:00");
        await user.SendAsync(HttpMethod.Put, $"/api/tasks/{id}/completion");
        ItIsNow("04 15:00");
        await user.SendAsync(HttpMethod.Delete, $"/api/tasks/{id}/completion");

        Assert.Equal(["Rapor 04 09:00-10:00", "Rapor 04 15:00-16:00"], await user.BlocksAsync());
    }

    [Fact]
    public async Task Changing_and_deleting_a_task_updates_the_plan()
    {
        var user = await TestUser.RegisterAsync(App);
        var id = await user.AddTaskAsync("Rapor", 120, "06");

        await user.SendAsync(HttpMethod.Put, $"/api/tasks/{id}", TestUser.WorkItem("Rapor v2", 60, "05", "high"));
        Assert.Equal(["Rapor v2 04 09:00-10:00"], await user.BlocksAsync());
        Assert.Equal("high", (await user.TaskAsync("Rapor v2")).GetProperty("priority").GetString());

        await user.SendAsync(HttpMethod.Delete, $"/api/tasks/{id}");
        Assert.Empty(await user.BlocksAsync());
    }

    [Fact]
    public async Task An_overdue_task_can_be_renamed_but_not_given_another_past_deadline()
    {
        var user = await TestUser.RegisterAsync(App);
        var id = await user.AddTaskAsync("Rapor", 60, "05");

        ItIsNow("07 09:00");
        await user.SendAsync(HttpMethod.Put, $"/api/tasks/{id}", TestUser.WorkItem("Son rapor", 60, "05"));

        Assert.Equal(
            (HttpStatusCode.BadRequest, "deadline_out_of_range"),
            await user.FailAsync(HttpMethod.Put, $"/api/tasks/{id}", TestUser.WorkItem("Son rapor", 60, "06")));
    }

    [Fact]
    public async Task Tasks_are_listed_by_urgency_with_completed_ones_at_the_end()
    {
        var user = await TestUser.RegisterAsync(App);
        var done = await user.AddTaskAsync("Biten", 30, "04");
        await user.AddTaskAsync("Sonraki", 30, "08");
        await user.AddTaskAsync("Önemsiz", 30, "06", "low");
        await user.AddTaskAsync("Önemli", 30, "06", "high");
        await user.SendAsync(HttpMethod.Put, $"/api/tasks/{done}/completion");

        var titles = (await user.GetAsync("/api/tasks")).EnumerateArray().Select(task => task.GetProperty("title").GetString());

        Assert.Equal(["Önemli", "Önemsiz", "Sonraki", "Biten"], titles);
    }

    public static TheoryData<string, object, string> InvalidTasks => new()
    {
        { "no title", TestUser.WorkItem("", 60, "05"), "invalid_request" },
        { "no duration", TestUser.WorkItem("Rapor", 0, "05"), "invalid_request" },
        { "not a multiple of 15", TestUser.WorkItem("Rapor", 50, "05"), "invalid_request" },
        { "longer than 40 hours", TestUser.WorkItem("Rapor", 2415, "05"), "invalid_request" },
        { "unknown priority", TestUser.WorkItem("Rapor", 60, "05", "urgent"), "invalid_request" },
        { "priority as a number", new { title = "Rapor", minutes = 60, deadline = "2027-01-05", priority = 2 }, "invalid_request" },
        { "minutes as text", new { title = "Rapor", minutes = "60", deadline = "2027-01-05" }, "invalid_request" },
        { "deadline yesterday", TestUser.WorkItem("Rapor", 60, "03"), "deadline_out_of_range" },
        { "deadline in two years", new { title = "Rapor", minutes = 60, deadline = "2029-01-05" }, "deadline_out_of_range" },
    };

    [Theory]
    [MemberData(nameof(InvalidTasks), DisableDiscoveryEnumeration = true)]
    public async Task Invalid_tasks_are_refused(string reason, object request, string code)
    {
        var user = await TestUser.RegisterAsync(App);

        Assert.True((HttpStatusCode.BadRequest, code) == await user.FailAsync(HttpMethod.Post, "/api/tasks", request), reason);
        Assert.Empty((await user.GetAsync("/api/tasks")).EnumerateArray());
    }

    [Fact]
    public async Task A_calendar_holds_a_limited_number_of_open_tasks()
    {
        var user = await TestUser.RegisterAsync(App);
        var first = await user.AddTaskAsync("İlk", 15, "04");

        await App.WithDatabaseAsync(async db =>
        {
            var userId = db.Users.Single(u => u.Email == user.Email).Id;
            db.Tasks.AddRange(Enumerable.Range(1, 199).Select(_ =>
                new Tasks.TaskItem { UserId = userId, Title = "Dolgu", Minutes = 15, Deadline = new DateOnly(2027, 2, 1) }));
            return await db.SaveChangesAsync();
        });

        var one = TestUser.WorkItem("Bir fazla", 15, "05");
        Assert.Equal((HttpStatusCode.Conflict, "limit_reached"), await user.FailAsync(HttpMethod.Post, "/api/tasks", one));

        await user.SendAsync(HttpMethod.Put, $"/api/tasks/{first}/completion");
        await user.AddTaskAsync("Yeri açıldı", 15, "05");
        Assert.Equal((HttpStatusCode.Conflict, "limit_reached"), await user.FailAsync(HttpMethod.Delete, $"/api/tasks/{first}/completion"));
    }

    [Fact]
    public async Task Nobody_can_see_or_change_the_tasks_of_someone_else()
    {
        var owner = await TestUser.RegisterAsync(App);
        var stranger = await TestUser.RegisterAsync(App);
        var id = await owner.AddTaskAsync("Rapor", 60, "06");

        foreach (var (method, path) in new[]
        {
            (HttpMethod.Put, $"/api/tasks/{id}"),
            (HttpMethod.Delete, $"/api/tasks/{id}"),
            (HttpMethod.Put, $"/api/tasks/{id}/completion"),
            (HttpMethod.Delete, $"/api/tasks/{id}/completion"),
        })
        {
            Assert.Equal(
                (HttpStatusCode.NotFound, "not_found"),
                await stranger.FailAsync(method, path, path.EndsWith(id) && method == HttpMethod.Put ? TestUser.WorkItem("Benim", 60, "06") : null));
        }

        Assert.Empty((await stranger.GetAsync("/api/tasks")).EnumerateArray());
        Assert.Empty(await stranger.BlocksAsync());
        Assert.Equal(["Rapor 04 09:00-10:00"], await owner.BlocksAsync());
    }
}
