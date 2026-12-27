using DayWell.Api.Calendars;
using DayWell.Api.Common;
using DayWell.Api.Data;
using DayWell.Api.Events;

namespace DayWell.Api.Reminders;

/// <summary>Keeps the row with the next reminder of an event up to date.</summary>
public sealed class ReminderSchedule(AppDbContext db, TimeProvider clock)
{
    public async Task UpdateAsync(CalendarEvent calendarEvent, UserCalendar calendar, CancellationToken cancellation)
    {
        var row = await db.Reminders.FindAsync([calendarEvent.Id], cancellation);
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
