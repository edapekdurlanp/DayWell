using System.Data;
using System.Security.Claims;
using DayWell.Api.Calendars;
using DayWell.Api.Common;
using DayWell.Api.Data;
using DayWell.Core.Plans;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;

namespace DayWell.Api.Plans;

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
        // Both reads see the same moment, so a task that is deleted in between cannot leave a move without a title.
        await using var snapshot = await db.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead, cancellation);

        var proposal = await db.Proposals.AsNoTracking().Of(user.Id()).SingleOrDefaultAsync(cancellation);
        var tasks = proposal is null
            ? []
            : await db.Tasks.AsNoTracking().Of(user.Id()).Where(task => task.CompletedAt == null).ToListAsync(cancellation);

        return TypedResults.Ok(CurrentProposalResponse.From(proposal, tasks));
    }

    private static async Task<Results<NoContent, ProblemHttpResult>> Apply(
        Guid id, ClaimsPrincipal user, CalendarWriter calendars, CancellationToken cancellation) =>
        (await calendars.ChangeAsync(user.Id(), (calendar, change) => calendar.ApplyProposal(id, change), cancellation))
        .OrNoContent();

    private static async Task<Results<NoContent, ProblemHttpResult>> Decline(
        Guid id, ClaimsPrincipal user, CalendarWriter calendars, CancellationToken cancellation) =>
        (await calendars.ChangeAsync(user.Id(), (calendar, change) => calendar.DeclineProposal(id, change), cancellation))
        .OrNoContent();

    private static async Task<Results<NoContent, ProblemHttpResult>> Undo(
        Guid id, ClaimsPrincipal user, CalendarWriter calendars, CancellationToken cancellation) =>
        (await calendars.ChangeAsync(user.Id(), (calendar, change) => calendar.UndoProposal(id, change), cancellation))
        .OrNoContent();
}
