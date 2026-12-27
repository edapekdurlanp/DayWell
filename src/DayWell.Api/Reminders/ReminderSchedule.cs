using DayWell.Api.Calendars;
using DayWell.Api.Common;
using DayWell.Api.Data;
using DayWell.Api.Events;
using Microsoft.EntityFrameworkCore;

namespace DayWell.Api.Reminders;

/// <summary>Keeps the row with the next reminder of an event up to date.</summary>
public sealed class ReminderSchedule(AppDbContext db, TimeProvider clock)
{
    public async Task UpdateAsync(CalendarEvent calendarEvent, UserCalendar calendar, CancellationToken cancellation)
    {
        // If the reminder is going out at this moment, its row is about to change or to disappear. The lock waits for that.
        var rows = await db.Reminders
            .FromSql($"SELECT * FROM event_reminders WHERE event_id = {calendarEvent.Id} FOR UPDATE")
            .ToListAsync(cancellation);
        var row = rows.SingleOrDefault();
        var next = Next(calendarEvent, calendar.TimeZone, clock.GetUtcNow());

        if (next is null)
        {
            if (row is not null)
            {
                db.Reminders.Remove(row);
            }

            return;
        }

        row ??= db.Reminders.Add(new EventReminder { EventId = calendarEvent.Id }).Entity;
        row.OccurrenceStart = next.Value.Start;
        row.DueAt = next.Value.DueAt;
        row.Attempts = 0;
    }

    /// <summary>The first reminder that is due after <paramref name="after"/>.</summary>
    public static (DateTime Start, DateTimeOffset DueAt)? Next(CalendarEvent calendarEvent, TimeZoneInfo zone, DateTimeOffset after)
    {
        if (calendarEvent.ReminderMinutes is not { } minutes)
        {
            return null;
        }

        DateTimeOffset DueAt(Occurrence occurrence) => zone.ToInstant(occurrence.Start).AddMinutes(-minutes);

        var today = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(after, zone).DateTime);

        return calendarEvent.Next(today, occurrence => DueAt(occurrence) > after) is { } next
            ? (next.Start, DueAt(next))
            : null;
    }
}
