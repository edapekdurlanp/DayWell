using System.Net;
using DayWell.Api.Tests.Support;

namespace DayWell.Api.Tests;

public sealed class BlockTestsOnTheServer(DayWellApp place) : BlockTests(place), IClassFixture<DayWellApp>;

public sealed class BlockTestsInAnApp(OfflineApp place) : BlockTests(place), IClassFixture<OfflineApp>;

public abstract class BlockTests(ICalendarPlace place) : CalendarTest(place)
{
    [Fact]
    public async Task A_moved_block_is_pinned_and_other_tasks_are_planned_around_it()
    {
        var user = await NewUserAsync();
        await user.AddTaskAsync("Rapor", 120, "08");

        await MoveAsync(user, "Rapor 04 09:00-11:00", "2027-01-04T13:30");
        Assert.Equal(["Rapor 04 13:30-15:30 *"], await user.BlocksAsync());

        // More urgent, but a pinned block does not give way.
        await user.AddTaskAsync("Sunum", 300, "04", "high");
        Assert.Equal(
            ["Sunum 04 09:00-12:00", "Sunum 04 13:00-13:30", "Rapor 04 13:30-15:30 *", "Sunum 04 15:30-17:00"],
            await user.BlocksAsync());
        Assert.Null(await user.ProposalAsync());
    }

    [Fact]
    public async Task An_unpinned_block_stays_until_there_is_a_reason_to_move_it()
    {
        var user = await NewUserAsync();
        await user.AddTaskAsync("Rapor", 60, "08");
        var id = await MoveAsync(user, "Rapor 04 09:00-10:00", "2027-01-05T16:00");

        await user.SendAsync(HttpMethod.Delete, $"/api/blocks/{id}/pin");

        Assert.Equal(["Rapor 05 16:00-17:00"], await user.BlocksAsync());
        Assert.Null(await user.ProposalAsync());
    }

    [Fact]
    public async Task A_block_that_did_not_happen_is_planned_again()
    {
        var user = await NewUserAsync();
        await user.AddTaskAsync("Rapor", 60, "08");
        var id = await user.BlockIdAsync("Rapor 04 09:00-10:00");

        Assert.Equal((HttpStatusCode.Conflict, "block_not_started"), await user.FailAsync(HttpMethod.Delete, $"/api/blocks/{id}"));

        ItIsNow("04 14:00");
        await user.SendAsync(HttpMethod.Delete, $"/api/blocks/{id}");

        Assert.Equal(["Rapor 04 14:00-15:00"], await user.BlocksAsync());
    }

    [Fact]
    public async Task A_past_block_can_be_moved_to_a_later_time_but_nothing_can_be_moved_into_the_past()
    {
        var user = await NewUserAsync();
        await user.AddTaskAsync("Rapor", 60, "08");
        ItIsNow("04 14:20");
        var id = await user.BlockIdAsync("Rapor 04 09:00-10:00");

        Assert.Equal(
            (HttpStatusCode.Conflict, "time_has_passed"),
            await user.FailAsync(HttpMethod.Put, $"/api/blocks/{id}", new { start = "2027-01-04T14:15" }));
        Assert.Equal(
            (HttpStatusCode.BadRequest, "invalid_request"),
            await user.FailAsync(HttpMethod.Put, $"/api/blocks/{id}", new { start = "2027-01-04T14:40" }));

        await user.SendAsync(HttpMethod.Put, $"/api/blocks/{id}", new { start = "2027-01-04T14:30" });
        Assert.Equal(["Rapor 04 14:30-15:30 *"], await user.BlocksAsync());
    }

    [Fact]
    public async Task The_history_of_a_completed_task_cannot_be_changed()
    {
        var user = await NewUserAsync();
        var task = await user.AddTaskAsync("Rapor", 60, "08");
        var id = await user.BlockIdAsync("Rapor 04 09:00-10:00");
        ItIsNow("04 14:00");
        await user.SendAsync(HttpMethod.Put, $"/api/tasks/{task}/completion");

        Assert.Equal((HttpStatusCode.NotFound, "not_found"), await user.FailAsync(HttpMethod.Delete, $"/api/blocks/{id}"));
        Assert.Equal(["Rapor 04 09:00-10:00"], await user.BlocksAsync());
    }

    [Fact]
    public async Task Nobody_can_change_the_blocks_of_someone_else()
    {
        var owner = await NewUserAsync();
        var stranger = await NewUserAsync();
        await owner.AddTaskAsync("Rapor", 60, "06");
        var id = await owner.BlockIdAsync("Rapor 04 09:00-10:00");
        ItIsNow("04 14:00");

        Assert.Equal((HttpStatusCode.NotFound, "not_found"), await stranger.FailAsync(HttpMethod.Delete, $"/api/blocks/{id}"));
        Assert.Equal((HttpStatusCode.NotFound, "not_found"), await stranger.FailAsync(HttpMethod.Delete, $"/api/blocks/{id}/pin"));
        Assert.Equal(
            (HttpStatusCode.NotFound, "not_found"),
            await stranger.FailAsync(HttpMethod.Put, $"/api/blocks/{id}", new { start = "2027-01-05T15:00" }));
        Assert.Equal(["Rapor 04 09:00-10:00"], await owner.BlocksAsync());
    }

    private static async Task<string> MoveAsync(TestUser user, string block, string start)
    {
        var id = await user.BlockIdAsync(block);
        await user.SendAsync(HttpMethod.Put, $"/api/blocks/{id}", new { start });
        return id;
    }
}
