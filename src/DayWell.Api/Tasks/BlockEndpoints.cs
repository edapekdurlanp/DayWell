using System.Security.Claims;
using DayWell.Api.Calendars;
using DayWell.Api.Common;
using DayWell.Api.Data;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;

namespace DayWell.Api.Tasks;

public static class BlockEndpoints
{
    public static void MapBlocks(this IEndpointRouteBuilder api)
    {
        var blocks = api.MapGroup("/blocks").WithTags("Blocks").RequireAuthorization();

        blocks.MapPut("/{id:guid}", Move).WithSummary("Move a block to another time and pin it there")
            .ProducesValidationProblem().ProducesProblem(StatusCodes.Status404NotFound).ProducesProblem(StatusCodes.Status409Conflict);
        blocks.MapDelete("/{id:guid}/pin", Unpin).WithSummary("Let the planner move the block again")
            .ProducesProblem(StatusCodes.Status404NotFound);
        blocks.MapDelete("/{id:guid}", Discard).WithSummary("Say that a block did not happen, so its minutes are planned again")
            .ProducesProblem(StatusCodes.Status404NotFound).ProducesProblem(StatusCodes.Status409Conflict);
    }

    private static Task<Results<NoContent, ProblemHttpResult>> Move(
        Guid id,
        MoveBlockRequest request,
        ClaimsPrincipal user,
        AppDbContext db,
        CalendarWriter calendars,
        TimeProvider clock,
        CancellationToken cancellation) =>
        ChangeAsync(
            id,
            user,
            db,
            calendars,
            (calendar, block) =>
            {
                // Minutes in the past count as done, so a block can only be moved ahead of now.
                if (request.Start < calendar.Now(clock))
                {
                    return Problems.Conflict("time_has_passed", "This time has already passed.");
                }

                (block.Start, block.End, block.IsPinned) = (request.Start, request.Start.AddMinutes(block.Range.Minutes), true);
                return null;
            },
            cancellation);

    private static Task<Results<NoContent, ProblemHttpResult>> Unpin(
        Guid id, ClaimsPrincipal user, AppDbContext db, CalendarWriter calendars, CancellationToken cancellation) =>
        ChangeAsync(
            id,
            user,
            db,
            calendars,
            (_, block) =>
            {
                block.IsPinned = false;
                return null;
            },
            cancellation);

    private static Task<Results<NoContent, ProblemHttpResult>> Discard(
        Guid id, ClaimsPrincipal user, AppDbContext db, CalendarWriter calendars, TimeProvider clock, CancellationToken cancellation) =>
        ChangeAsync(
            id,
            user,
            db,
            calendars,
            (calendar, block) =>
            {
                if (block.Start > calendar.Now(clock))
                {
                    return Problems.Conflict("block_not_started", "This block has not started yet.");
                }

                db.Blocks.Remove(block);
                return null;
            },
            cancellation);

    /// <param name="change">Returns a problem if the change is not possible.</param>
    private static Task<Results<NoContent, ProblemHttpResult>> ChangeAsync(
        Guid id,
        ClaimsPrincipal user,
        AppDbContext db,
        CalendarWriter calendars,
        Func<UserCalendar, PlanBlock, ProblemHttpResult?> change,
        CancellationToken cancellation) =>
        calendars.ChangeAsync<Results<NoContent, ProblemHttpResult>>(
            user.Id(),
            async calendar =>
            {
                // Blocks of a completed task are its history and stay as they are.
                var block = await db.Blocks.SingleOrDefaultAsync(
                    b => b.Id == id && b.Task.UserId == calendar.UserId && b.Task.CompletedAt == null, cancellation);

                if (block is null)
                {
                    return Problems.NotFound();
                }

                return change(calendar, block) is { } problem ? problem : TypedResults.NoContent();
            },
            cancellation);
}
