using System.Security.Claims;
using DayWell.Api.Calendars;
using DayWell.Api.Common;
using DayWell.Api.Data;
using DayWell.Api.Reminders;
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

    private static Task<Results<Created<EventResponse>, ProblemHttpResult>> Create(
        EventRequest request,
        ClaimsPrincipal user,
        AppDbContext db,
        CalendarWriter calendars,
        ReminderSchedule reminders,
        CancellationToken cancellation) =>
        calendars.ChangeAsync<Results<Created<EventResponse>, ProblemHttpResult>>(
            user.Id(),
            async calendar =>
            {
                if (await db.Events.CountAsync(e => e.UserId == calendar.UserId, cancellation) >= Limits.EventsPerUser)
                {
                    return Problems.LimitReached($"A calendar holds at most {Limits.EventsPerUser} events.");
                }

                var calendarEvent = new CalendarEvent { UserId = calendar.UserId, Title = request.Title };
                request.CopyTo(calendarEvent);
                db.Events.Add(calendarEvent);
                await reminders.UpdateAsync(calendarEvent, calendar, cancellation);

                return TypedResults.Created($"/api/events/{calendarEvent.Id}", EventResponse.From(calendarEvent));
            },
            cancellation);

    private static async Task<Results<Ok<EventResponse>, ProblemHttpResult>> Get(
        Guid id, ClaimsPrincipal user, AppDbContext db, CancellationToken cancellation) =>
        await FindAsync(db, user.Id(), id, cancellation) is { } calendarEvent
            ? TypedResults.Ok(EventResponse.From(calendarEvent))
            : Problems.NotFound();

    private static Task<Results<NoContent, ProblemHttpResult>> Update(
        Guid id,
        EventRequest request,
        ClaimsPrincipal user,
        AppDbContext db,
        CalendarWriter calendars,
        ReminderSchedule reminders,
        CancellationToken cancellation) =>
        ChangeAsync(id, user, db, calendars, reminders, calendarEvent => { request.CopyTo(calendarEvent); return true; }, cancellation);

    private static Task<Results<NoContent, ProblemHttpResult>> Delete(
        Guid id, ClaimsPrincipal user, AppDbContext db, CalendarWriter calendars, CancellationToken cancellation) =>
        calendars.ChangeAsync<Results<NoContent, ProblemHttpResult>>(
            user.Id(),
            async calendar =>
            {
                if (await FindAsync(db, calendar.UserId, id, cancellation) is not { } calendarEvent)
                {
                    return Problems.NotFound();
                }

                db.Events.Remove(calendarEvent);
                return TypedResults.NoContent();
            },
            cancellation);

    private static Task<Results<NoContent, ProblemHttpResult>> ChangeOccurrence(
        Guid id,
        DateOnly date,
        OccurrenceRequest request,
        ClaimsPrincipal user,
        AppDbContext db,
        CalendarWriter calendars,
        ReminderSchedule reminders,
        CancellationToken cancellation) =>
        ChangeAsync(
            id,
            user,
            db,
            calendars,
            reminders,
            calendarEvent => calendarEvent.ChangeOccurrence(date, request.Title.Trim(), request.Start, request.End),
            cancellation);

    private static Task<Results<NoContent, ProblemHttpResult>> CancelOccurrence(
        Guid id,
        DateOnly date,
        ClaimsPrincipal user,
        AppDbContext db,
        CalendarWriter calendars,
        ReminderSchedule reminders,
        CancellationToken cancellation) =>
        ChangeAsync(id, user, db, calendars, reminders, calendarEvent => calendarEvent.CancelOccurrence(date), cancellation);

    /// <param name="change">Returns false if there is nothing to change on that date.</param>
    private static Task<Results<NoContent, ProblemHttpResult>> ChangeAsync(
        Guid id,
        ClaimsPrincipal user,
        AppDbContext db,
        CalendarWriter calendars,
        ReminderSchedule reminders,
        Func<CalendarEvent, bool> change,
        CancellationToken cancellation) =>
        calendars.ChangeAsync<Results<NoContent, ProblemHttpResult>>(
            user.Id(),
            async calendar =>
            {
                if (await FindAsync(db, calendar.UserId, id, cancellation) is not { } calendarEvent || !change(calendarEvent))
                {
                    return Problems.NotFound();
                }

                await reminders.UpdateAsync(calendarEvent, calendar, cancellation);
                return TypedResults.NoContent();
            },
            cancellation);

    private static Task<CalendarEvent?> FindAsync(AppDbContext db, Guid userId, Guid id, CancellationToken cancellation) =>
        db.Events.Include(e => e.Exceptions).SingleOrDefaultAsync(e => e.Id == id && e.UserId == userId, cancellation);
}
