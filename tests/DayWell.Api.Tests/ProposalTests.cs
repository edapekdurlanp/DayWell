using System.Net;
using DayWell.Api.Tests.Support;

namespace DayWell.Api.Tests;

public sealed class ProposalTestsOnTheServer(DayWellApp place) : ProposalTests(place), IClassFixture<DayWellApp>;

public sealed class ProposalTestsInAnApp(OfflineApp place) : ProposalTests(place), IClassFixture<OfflineApp>;

public abstract class ProposalTests(ICalendarPlace place) : CalendarTest(place)
{
    [Fact]
    public async Task Nothing_moves_until_the_user_agrees()
    {
        var user = await UserWithConflictAsync();

        Assert.Equal(["Rapor 04 13:00-15:00"], await user.BlocksAsync());
        var proposal = await user.ProposalAsync();
        Assert.Equal("open", proposal!.Status);
        Assert.Equal(["Rapor 60 min: 04 14:00 -> 04 15:00"], proposal.Moves);

        await AnswerAsync(user, proposal, "apply");

        Assert.Equal(["Rapor 04 13:00-14:00", "Rapor 04 15:00-16:00"], await user.BlocksAsync());
        Assert.Equal("applied", (await user.ProposalAsync())!.Status);
    }

    [Fact]
    public async Task An_applied_plan_can_be_undone_and_is_not_offered_again_as_new()
    {
        var user = await UserWithConflictAsync();
        await AnswerAsync(user, (await user.ProposalAsync())!, "apply");

        await AnswerAsync(user, (await user.ProposalAsync())!, "undo");

        Assert.Equal(["Rapor 04 13:00-15:00"], await user.BlocksAsync());
        var proposal = await user.ProposalAsync();
        Assert.Equal("declined", proposal!.Status);
        Assert.Equal(["Rapor 60 min: 04 14:00 -> 04 15:00"], proposal.Moves);

        // The user can still change their mind.
        await AnswerAsync(user, proposal, "apply");
        Assert.Equal(["Rapor 04 13:00-14:00", "Rapor 04 15:00-16:00"], await user.BlocksAsync());
    }

    [Fact]
    public async Task An_applied_plan_cannot_be_undone_after_another_change()
    {
        var user = await UserWithConflictAsync();
        var proposal = (await user.ProposalAsync())!;
        await AnswerAsync(user, proposal, "apply");
        await user.AddTaskAsync("Spor", 60, "06");

        Assert.Null(await user.ProposalAsync());
        Assert.Equal((HttpStatusCode.Conflict, "proposal_outdated"), await RefusedAsync(user, proposal, "undo"));
        Assert.Contains("Rapor 04 15:00-16:00", await user.BlocksAsync());
    }

    [Fact]
    public async Task A_declined_plan_stays_declined_until_something_relevant_changes()
    {
        var user = await UserWithConflictAsync();
        var proposal = (await user.ProposalAsync())!;
        await AnswerAsync(user, proposal, "decline");

        // Far away from the conflict: same moves, so the question is not asked twice.
        await user.AddEventAsync("Konser", "20 20:00", "20 22:00");
        Assert.Equal((proposal.Id, "declined"), ((await user.ProposalAsync())!.Id, (await user.ProposalAsync())!.Status));

        // Now the proposed hour is taken as well.
        await user.AddEventAsync("Dişçi", "04 15:00", "04 16:00");
        var next = (await user.ProposalAsync())!;
        Assert.Equal("open", next.Status);
        Assert.Equal(["Rapor 60 min: 04 14:00 -> 04 16:00"], next.Moves);
    }

    [Fact]
    public async Task A_proposal_from_another_tab_cannot_overwrite_newer_data()
    {
        var user = await UserWithConflictAsync();
        var seenInFirstTab = (await user.ProposalAsync())!;

        // The second tab takes the hour that the first one is about to give away.
        await user.AddEventAsync("Dişçi", "04 15:00", "04 16:00");

        Assert.Equal((HttpStatusCode.Conflict, "proposal_outdated"), await RefusedAsync(user, seenInFirstTab, "apply"));
        Assert.Equal(["Rapor 04 13:00-15:00"], await user.BlocksAsync());

        await AnswerAsync(user, (await user.ProposalAsync())!, "apply");
        Assert.Equal(["Rapor 04 13:00-14:00", "Rapor 04 16:00-17:00"], await user.BlocksAsync());
    }

    [Fact]
    public async Task A_proposal_that_would_plan_the_past_is_replaced()
    {
        var user = await UserWithConflictAsync();
        var proposal = (await user.ProposalAsync())!;

        ItIsNow("04 15:10");
        Assert.Equal((HttpStatusCode.Conflict, "proposal_outdated"), await RefusedAsync(user, proposal, "apply"));

        // By now the block has passed and counts as done, so there is nothing left to move.
        Assert.Null(await user.ProposalAsync());
    }

    [Fact]
    public async Task Deleting_the_event_takes_the_question_back()
    {
        var user = await NewUserAsync();
        await user.AddTaskAsync("Rapor", 60, "06");
        var meeting = await user.AddEventAsync("Toplantı", "04 09:00", "04 10:00");
        Assert.NotNull(await user.ProposalAsync());

        await user.SendAsync(HttpMethod.Delete, $"/api/events/{meeting}");

        Assert.Null(await user.ProposalAsync());
        Assert.Equal(["Rapor 04 09:00-10:00"], await user.BlocksAsync());
    }

    [Fact]
    public async Task Minutes_that_lose_their_place_without_a_new_one_are_named()
    {
        var user = await NewUserAsync();
        await user.AddTaskAsync("Rapor", 60, "04");
        await user.AddEventAsync("Fuar", "04 08:00", "04 22:00");

        var proposal = (await user.ProposalAsync())!;
        Assert.Equal(["Rapor 60 min: 04 09:00 -> "], proposal.Moves);

        await AnswerAsync(user, proposal, "apply");
        Assert.Empty(await user.BlocksAsync());
        Assert.Equal(60, (await user.TaskAsync("Rapor")).GetProperty("unplacedMinutes").GetInt32());
    }

    [Fact]
    public async Task Nobody_can_answer_for_someone_else()
    {
        var owner = await UserWithConflictAsync();
        var stranger = await NewUserAsync();
        var proposal = (await owner.ProposalAsync())!;

        foreach (var answer in new[] { "apply", "decline", "undo" })
        {
            Assert.Equal((HttpStatusCode.Conflict, "proposal_outdated"), await RefusedAsync(stranger, proposal, answer));
        }

        Assert.Null(await stranger.ProposalAsync());
        Assert.Equal("open", (await owner.ProposalAsync())!.Status);
    }

    [Fact]
    public async Task Requests_that_arrive_together_do_not_plan_the_same_time_twice()
    {
        var user = await NewUserAsync();

        await Task.WhenAll(Enumerable.Range(1, 12).Select(i => user.AddTaskAsync($"İş {i}", 60, "05")));

        var blocks = (await user.CalendarAsync("04", "05")).GetProperty("blocks").EnumerateArray()
            .Select(block => (Start: block.GetProperty("start").GetString()!, End: block.GetProperty("end").GetString()!))
            .ToList();

        Assert.Equal(12, blocks.Count);
        Assert.All(blocks.Zip(blocks.Skip(1)), pair => Assert.True(string.CompareOrdinal(pair.First.End, pair.Second.Start) <= 0));
    }

    /// <summary>"Rapor" is planned from 13:00 to 15:00, then a meeting takes the second hour.</summary>
    private async Task<TestUser> UserWithConflictAsync()
    {
        var user = await NewUserAsync();
        await user.AddEventAsync("Ders", "04 09:00", "04 12:00");
        await user.AddTaskAsync("Rapor", 120, "06");
        await user.AddEventAsync("Toplantı", "04 14:00", "04 15:00");
        return user;
    }

    private static Task AnswerAsync(TestUser user, Proposal proposal, string answer) =>
        user.SendAsync(HttpMethod.Post, $"/api/proposal/{proposal.Id}/{answer}");

    private static Task<(HttpStatusCode Status, string? Code)> RefusedAsync(TestUser user, Proposal proposal, string answer) =>
        user.FailAsync(HttpMethod.Post, $"/api/proposal/{proposal.Id}/{answer}");
}
