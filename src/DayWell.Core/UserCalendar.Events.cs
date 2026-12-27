using DayWell.Core.Common;
using DayWell.Core.Events;

namespace DayWell.Core;

public sealed partial class UserCalendar
{
    public Outcome<EventResponse> AddEvent(EventRequest request, Change change)
    {
        if (Events.Count >= Limits.EventsPerUser)
        {
            return Problem.LimitReached($"A calendar holds at most {Limits.EventsPerUser} events.");
        }

        var id = change.NewId();

        // An app that never got the answer to its request sends it again.
        if (FindEvent(id) is { } existing)
        {
            return EventResponse.From(existing);
        }

        var added = new CalendarEvent { Id = id };
        added.Set(request);
        Events.Add(added);
        Replan(change);

        return EventResponse.From(added);
    }

    public Problem? ChangeEvent(Guid id, EventRequest request, Change change)
    {
        if (FindEvent(id) is not { } calendarEvent)
        {
            return Problem.NotFound;
        }

        if (calendarEvent.Set(request))
        {
            Replan(change);
        }

        return null;
    }

    public Problem? RemoveEvent(Guid id, Change change)
    {
        if (FindEvent(id) is not { } calendarEvent)
        {
            return Problem.NotFound;
        }

        Events.Remove(calendarEvent);
        Replan(change);
        return null;
    }

    /// <summary>Gives one date of a series its own title and time.</summary>
    public Problem? ChangeOccurrence(Guid id, DateOnly date, OccurrenceRequest request, Change change) =>
        ChangeDate(id, date, exception => exception.Set(isCancelled: false, request.Title.Trim(), request.Start, request.End), change);

    /// <summary>Takes one date out of a series.</summary>
    public Problem? CancelOccurrence(Guid id, DateOnly date, Change change) =>
        ChangeDate(id, date, exception => exception.Set(isCancelled: true), change);

    private Problem? ChangeDate(Guid id, DateOnly date, Func<EventException, bool> set, Change change)
    {
        if (FindEvent(id)?.ExceptionOn(date) is not { } exception)
        {
            return Problem.NotFound;
        }

        if (set(exception))
        {
            Replan(change);
        }

        return null;
    }

    private CalendarEvent? FindEvent(Guid id) => Events.Find(calendarEvent => calendarEvent.Id == id);
}
