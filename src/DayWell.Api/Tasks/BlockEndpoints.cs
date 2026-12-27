using System.Security.Claims;
using DayWell.Api.Calendars;
using DayWell.Api.Common;
using DayWell.Core.Tasks;
using Microsoft.AspNetCore.Http.HttpResults;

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

    private static async Task<Results<NoContent, ProblemHttpResult>> Move(
        Guid id, MoveBlockRequest request, ClaimsPrincipal user, CalendarWriter calendars, CancellationToken cancellation) =>
        (await calendars.ChangeAsync(user.Id(), (calendar, change) => calendar.MoveBlock(id, request, change), cancellation))
        .OrNoContent();

    private static async Task<Results<NoContent, ProblemHttpResult>> Unpin(
        Guid id, ClaimsPrincipal user, CalendarWriter calendars, CancellationToken cancellation) =>
        (await calendars.ChangeAsync(user.Id(), (calendar, change) => calendar.UnpinBlock(id, change), cancellation))
        .OrNoContent();

    private static async Task<Results<NoContent, ProblemHttpResult>> Discard(
        Guid id, ClaimsPrincipal user, CalendarWriter calendars, CancellationToken cancellation) =>
        (await calendars.ChangeAsync(user.Id(), (calendar, change) => calendar.DiscardBlock(id, change), cancellation))
        .OrNoContent();
}
