using DayWell.Api.Common;
using DayWell.Api.Data;
using DayWell.Api.Reminders;
using DayWell.Core;
using DayWell.Core.Events;
using Microsoft.EntityFrameworkCore;

namespace DayWell.Api.Calendars;

/// <summary>
/// The only way to change a stored calendar. The user's row is locked first, so two requests of the same user
/// run one after the other and always plan with the latest data. Other users are not affected.
/// </summary>
public sealed class CalendarWriter(AppDbContext db, ReminderSchedule reminders, ReminderSignal signal, TimeProvider clock)
{
    /// <param name="task">The task a change is about. Tasks that are already completed are not loaded otherwise.</param>
    public Task<TResult> ChangeAsync<TResult>(
        Guid userId, Func<UserCalendar, Change, TResult> change, CancellationToken cancellation, Guid? task = null) =>
        LockAsync(
            userId,
            async calendar =>
            {
                await db.Tasks.Of(userId).Include(t => t.Blocks).Where(t => t.CompletedAt == null || t.Id == task).LoadAsync(cancellation);

                var now = clock.GetUtcNow();
                return change(calendar, calendar.NewChange(Guid.CreateVersion7(now), now));
            },
            cancellation);

    /// <summary>Runs an action while no one else can change this calendar, and stores the result. The action has to load the tasks.</summary>
    public async Task<TResult> LockAsync<TResult>(Guid userId, Func<UserCalendar, Task<TResult>> action, CancellationToken cancellation)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(cancellation);

        var locked = await db.Calendars
            .FromSql($"SELECT * FROM user_calendars WHERE user_id = {userId} FOR UPDATE")
            .ToListAsync(cancellation);
        var calendar = locked.SingleOrDefault() ?? throw new UserGoneException();

        // The calendar collects these rows by itself, because EF connects everything it loads.
        await db.Events.Of(userId).Include(e => e.Exceptions).LoadAsync(cancellation);
        await db.Proposals.Of(userId).LoadAsync(cancellation);

        var timeZone = calendar.TimeZoneId;
        var result = await action(calendar);

        foreach (var calendarEvent in EventsToRemindOf(calendar, hasMoved: calendar.TimeZoneId != timeZone))
        {
            await reminders.UpdateAsync(calendarEvent, calendar, cancellation);
        }

        await db.SaveChangesAsync(cancellation);
        await transaction.CommitAsync(cancellation);

        signal.CalendarChanged();
        return result;
    }

    /// <summary>The events whose next reminder may be a different one now.</summary>
    /// <param name="hasMoved">Whether the calendar is in another time zone now.</param>
    private List<CalendarEvent> EventsToRemindOf(UserCalendar calendar, bool hasMoved)
    {
        db.ChangeTracker.DetectChanges();

        return calendar.Events.FindAll(calendarEvent =>
            (hasMoved && calendarEvent.ReminderMinutes is not null)
            || HasChanged(calendarEvent)
            || calendarEvent.Exceptions.Exists(HasChanged));
    }

    private bool HasChanged(object item) => db.Entry(item).State != EntityState.Unchanged;
}
