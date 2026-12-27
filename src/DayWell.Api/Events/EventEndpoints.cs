using System.Security.Claims;
using DayWell.Api.Calendars;
using DayWell.Api.Common;
using DayWell.Api.Data;
using DayWell.Core;
using DayWell.Core.Events;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;

namespace DayWell.Api.Events;

public static class EventEndpoints
{
    public static void MapEvents(this IEndpointRouteBuilder api)
    {
        var events = api.MapGroup("/events").WithTags("Events").RequireAuthorization();

        events.MapPost("", Create).WithSummary("Add an event and plan around it")
            .ProducesValidationProblem().ProducesProblem(StatusCodes.Status409Conflict);
        events.MapGet("/{id:guid}", Get).WithSummary("An event with its repeat rule")
            .ProducesProblem(StatusCodes.Status404NotFound);
        events.MapPut("/{id:guid}", Update).WithSummary("Change an event or a whole series")
            .ProducesValidationProblem().ProducesProblem(StatusCodes.Status404NotFound);
        events.MapDelete("/{id:guid}", Delete).WithSummary("Delete an event or a whole series")
            .ProducesProblem(StatusCodes.Status404NotFound);

        events.MapPut("/{id:guid}/occurrences/{date}", ChangeOccurrence).WithSummary("Change one date of a series")
            .ProducesValidationProblem().ProducesProblem(StatusCodes.Status404NotFound);
        events.MapDelete("/{id:guid}/occurrences/{date}", CancelOccurrence).WithSummary("Cancel one date of a series")
            .ProducesProblem(StatusCodes.Status404NotFound);
    }

    private static async Task<Results<Created<EventResponse>, ProblemHttpResult>> Create(
        EventRequest request, ClaimsPrincipal user, CalendarWriter calendars, CancellationToken cancellation)
    {
        var (added, problem) = await calendars.ChangeAsync(
            user.Id(), (calendar, change) => calendar.AddEvent(request, change), cancellation);

        return added is null ? problem!.ToResult() : TypedResults.Created($"/api/events/{added.Id}", added);
    }

    private static async Task<Results<Ok<EventResponse>, ProblemHttpResult>> Get(
        Guid id, ClaimsPrincipal user, AppDbContext db, CancellationToken cancellation) =>
        await db.Events.AsNoTracking().Of(user.Id()).SingleOrDefaultAsync(e => e.Id == id, cancellation) is { } calendarEvent
            ? TypedResults.Ok(EventResponse.From(calendarEvent))
            : Problem.NotFound.ToResult();

    private static async Task<Results<NoContent, ProblemHttpResult>> Update(
        Guid id, EventRequest request, ClaimsPrincipal user, CalendarWriter calendars, CancellationToken cancellation) =>
        (await calendars.ChangeAsync(user.Id(), (calendar, change) => calendar.ChangeEvent(id, request, change), cancellation))
        .OrNoContent();

    private static async Task<Results<NoContent, ProblemHttpResult>> Delete(
        Guid id, ClaimsPrincipal user, CalendarWriter calendars, CancellationToken cancellation) =>
        (await calendars.ChangeAsync(user.Id(), (calendar, change) => calendar.RemoveEvent(id, change), cancellation))
        .OrNoContent();

    private static async Task<Results<NoContent, ProblemHttpResult>> ChangeOccurrence(
        Guid id, DateOnly date, OccurrenceRequest request, ClaimsPrincipal user, CalendarWriter calendars, CancellationToken cancellation) =>
        (await calendars.ChangeAsync(user.Id(), (calendar, change) => calendar.ChangeOccurrence(id, date, request, change), cancellation))
        .OrNoContent();

    private static async Task<Results<NoContent, ProblemHttpResult>> CancelOccurrence(
        Guid id, DateOnly date, ClaimsPrincipal user, CalendarWriter calendars, CancellationToken cancellation) =>
        (await calendars.ChangeAsync(user.Id(), (calendar, change) => calendar.CancelOccurrence(id, date, change), cancellation))
        .OrNoContent();
}
