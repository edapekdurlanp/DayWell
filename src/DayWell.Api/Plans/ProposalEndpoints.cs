using System.Data;
using System.Security.Claims;
using DayWell.Api.Calendars;
using DayWell.Api.Common;
using DayWell.Api.Data;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;

namespace DayWell.Api.Plans;

/// <param name="Blocks">The whole plan if the proposal is accepted, for a preview.</param>
public sealed record ProposalResponse(
    Guid Id, ProposalStatus Status, IReadOnlyList<MoveResponse> Moves, IReadOnlyList<ProposedBlockResponse> Blocks);

/// <param name="From">Null when these minutes were not planned before.</param>
/// <param name="To">Null when there is no room left for them.</param>
public sealed record MoveResponse(Guid TaskId, string Title, int Minutes, DateTime? From, DateTime? To);

public sealed record ProposedBlockResponse(Guid TaskId, string Title, DateTime Start, DateTime End, bool IsPinned);

/// <summary>Wrapped, because "no proposal" is a normal answer and not an error.</summary>
public sealed record CurrentProposalResponse(ProposalResponse? Proposal);

public static class ProposalEndpoints
{
    public static void MapProposals(this IEndpointRouteBuilder api)
    {
        var proposal = api.MapGroup("/proposal").WithTags("Proposal").RequireAuthorization();

        proposal.MapGet("", Get).WithSummary("The plan that waits for approval, or was just applied");
        proposal.MapPost("/{id:guid}/apply", Apply).WithSummary("Accept the plan")
            .ProducesProblem(StatusCodes.Status409Conflict);
        proposal.MapPost("/{id:guid}/decline", Decline).WithSummary("Leave everything where it is")
            .ProducesProblem(StatusCodes.Status409Conflict);
        proposal.MapPost("/{id:guid}/undo", Undo).WithSummary("Go back to the blocks before the plan was applied")
            .ProducesProblem(StatusCodes.Status409Conflict);
    }

    private static async Task<Ok<CurrentProposalResponse>> Get(ClaimsPrincipal user, AppDbContext db, CancellationToken cancellation)
    {
        var userId = user.Id();

        // Both reads see the same moment, so a task that is deleted in between cannot leave a move without a title.
        await using var snapshot = await db.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead, cancellation);

        var proposal = await db.Proposals.AsNoTracking().SingleOrDefaultAsync(p => p.UserId == userId, cancellation);

        if (proposal is null)
        {
            return TypedResults.Ok(new CurrentProposalResponse(null));
        }

        var titles = await db.Tasks
            .Where(task => task.UserId == userId && task.CompletedAt == null)
            .ToDictionaryAsync(task => task.Id, task => task.Title, cancellation);

        return TypedResults.Ok(new CurrentProposalResponse(new ProposalResponse(
            proposal.Id,
            proposal.Status,
            [.. proposal.Moves.Select(move => new MoveResponse(move.TaskId, titles[move.TaskId], move.Minutes, move.From, move.To))],
            [.. proposal.Blocks.Select(block => new ProposedBlockResponse(block.TaskId, titles[block.TaskId], block.Start, block.End, block.IsPinned))])));
    }

    private static Task<Results<NoContent, ProblemHttpResult>> Apply(
        Guid id, ClaimsPrincipal user, PlanService plans, CalendarWriter calendars, CancellationToken cancellation) =>
        AnswerAsync(user, calendars, calendar => plans.ApplyAsync(calendar, id, cancellation), cancellation);

    private static Task<Results<NoContent, ProblemHttpResult>> Decline(
        Guid id, ClaimsPrincipal user, PlanService plans, CalendarWriter calendars, CancellationToken cancellation) =>
        AnswerAsync(user, calendars, calendar => plans.DeclineAsync(calendar, id, cancellation), cancellation);

    private static Task<Results<NoContent, ProblemHttpResult>> Undo(
        Guid id, ClaimsPrincipal user, PlanService plans, CalendarWriter calendars, CancellationToken cancellation) =>
        AnswerAsync(user, calendars, calendar => plans.UndoAsync(calendar, id, cancellation), cancellation);

    private static async Task<Results<NoContent, ProblemHttpResult>> AnswerAsync(
        ClaimsPrincipal user, CalendarWriter calendars, Func<UserCalendar, Task<bool>> answer, CancellationToken cancellation) =>
        await calendars.LockAsync(user.Id(), answer, cancellation)
            ? TypedResults.NoContent()
            : Problems.Conflict("proposal_outdated", "The calendar has changed since this proposal was made.");
}
