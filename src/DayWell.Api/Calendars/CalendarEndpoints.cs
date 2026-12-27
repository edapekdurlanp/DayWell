using System.Security.Claims;
using DayWell.Api.Common;
using DayWell.Api.Data;
using DayWell.Api.Events;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;

namespace DayWell.Api.Calendars;

public sealed record CalendarResponse(IReadOnlyList<OccurrenceResponse> Events, IReadOnlyList<BlockResponse> Blocks);

/// <param name="Date">The date in the series. Together with the event id it names this occurrence, even if it was moved.</param>
public sealed record OccurrenceResponse(
    Guid EventId, DateOnly Date, string Title, DateTime Start, DateTime End, bool Repeats, bool IsChanged);

public sealed record BlockResponse(
    Guid Id, Guid TaskId, string Title, DateTime Start, DateTime End, bool IsPinned, bool IsTaskCompleted);

public static class CalendarEndpoints
{
    /// <summary>A month page shows at most six weeks; this leaves room to load the neighbours with it.</summary>
    private const int MaxDays = 130;

    public static void MapCalendar(this IEndpointRouteBuilder api) =>
        api.MapGet("/calendar", Get).WithTags("Calendar").RequireAuthorization()
            .WithSummary("Events and planned blocks between two dates, both included")
            .ProducesProblem(StatusCodes.Status400BadRequest);

    private static async Task<Results<Ok<CalendarResponse>, ProblemHttpResult>> Get(
        DateOnly from, DateOnly to, ClaimsPrincipal user, AppDbContext db, CancellationToken cancellation)
    {
        if (!Limits.Contains(from) || !Limits.Contains(to) || to < from || to.DayNumber - from.DayNumber >= MaxDays)
        {
            return Problems.Invalid("invalid_range", $"Ask for 1 to {MaxDays} days between {Limits.FirstDate:O} and {Limits.LastDate:O}.");
        }

        var userId = user.Id();
        var start = from.ToDateTime(TimeOnly.MinValue);
        var end = to.AddDays(1).ToDateTime(TimeOnly.MinValue);

        var events = await db.Events.AsNoTracking().Touching(userId, from, to).ToListAsync(cancellation);

        var blocks = await db.Blocks
            .Where(block => block.Task.UserId == userId && block.Start < end && block.End > start)
            .OrderBy(block => block.Start)
            .Select(block => new BlockResponse(
                block.Id, block.TaskId, block.Task.Title, block.Start, block.End, block.IsPinned, block.Task.CompletedAt != null))
            .ToListAsync(cancellation);

        return TypedResults.Ok(new CalendarResponse(
            [.. events
                .SelectMany(e => e.Between(from, to))
                .OrderBy(occurrence => occurrence.Start)
                .Select(occurrence => new OccurrenceResponse(
                    occurrence.Event.Id,
                    occurrence.Date,
                    occurrence.Title,
                    occurrence.Start,
                    occurrence.End,
                    occurrence.Event.Repeats,
                    occurrence.IsChanged))],
            blocks));
    }
}
