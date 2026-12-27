using DayWell.Planning;
using Microsoft.EntityFrameworkCore;

namespace DayWell.Api.Events;

public static class EventQueries
{
    /// <summary>Events of a user that may touch the days from..to, with their exceptions.</summary>
    public static IQueryable<CalendarEvent> Touching(this IQueryable<CalendarEvent> events, Guid userId, DateOnly from, DateOnly to)
    {
        var start = from.ToDateTime(TimeOnly.MinValue);
        var end = to.AddDays(1).ToDateTime(TimeOnly.MinValue);

        // The dates of a series are worked out in memory. A date that was moved may lie outside the series.
        return events
            .Include(e => e.Exceptions)
            .Where(e => e.UserId == userId)
            .Where(e => e.Frequency == Frequency.Once
                ? e.Start < end && e.End > start
                : (e.Start < end && (e.Until == null || e.Until >= from.AddDays(-1))) || e.Exceptions.Any());
    }
}
