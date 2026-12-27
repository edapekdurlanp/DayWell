using System.Security.Claims;
using DayWell.Api.Common;
using DayWell.Api.Data;
using DayWell.Core;
using DayWell.Planning;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;

namespace DayWell.Api.Calendars;

public static class CalendarEndpoints
{
    public static void MapCalendar(this IEndpointRouteBuilder api) =>
        api.MapGet("/calendar", Get).WithTags("Calendar").RequireAuthorization()
            .WithSummary("Events and planned blocks between two dates, both included")
            .ProducesProblem(StatusCodes.Status400BadRequest);

    private static async Task<Results<Ok<CalendarResponse>, ProblemHttpResult>> Get(
        DateOnly from, DateOnly to, ClaimsPrincipal user, AppDbContext db, CancellationToken cancellation)
    {
        if (CalendarResponse.Check(from, to) is { } problem)
        {
            return problem.ToResult();
        }

        var start = from.ToDateTime(TimeOnly.MinValue);
        var end = to.AddDays(1).ToDateTime(TimeOnly.MinValue);

        // The dates of a series are worked out in memory. A date that was moved may lie outside the series.
        var events = await db.Events.AsNoTracking().Of(user.Id())
            .Include(e => e.Exceptions)
            .Where(e => e.Frequency == Frequency.Once
                ? e.Start < end && e.End > start
                : (e.Start < end && (e.Until == null || e.Until >= from.AddDays(-1))) || e.Exceptions.Any())
            .ToListAsync(cancellation);

        var tasks = await db.Tasks.AsNoTracking().Of(user.Id())
            .Include(task => task.Blocks.Where(block => block.Start < end && block.End > start))
            .Where(task => task.Blocks.Any(block => block.Start < end && block.End > start))
            .ToListAsync(cancellation);

        return TypedResults.Ok(CalendarResponse.Between(from, to, events, tasks));
    }
}
