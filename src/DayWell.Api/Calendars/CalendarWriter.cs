using DayWell.Api.Common;
using DayWell.Api.Data;
using DayWell.Api.Plans;
using DayWell.Api.Reminders;
using Microsoft.EntityFrameworkCore;

namespace DayWell.Api.Calendars;

/// <summary>
/// The only way to change a calendar. The user's row is locked first, so two requests of the same user
/// run one after the other and always plan with the latest data. Other users are not affected.
/// </summary>
public sealed class CalendarWriter(AppDbContext db, PlanService plans, ReminderSignal reminders)
{
    /// <summary>Makes a change and plans again, all in one transaction. If nothing changed, the plan stays as it is.</summary>
    public Task<TResult> ChangeAsync<TResult>(Guid userId, Func<UserCalendar, Task<TResult>> change, CancellationToken cancellation) =>
        LockAsync(
            userId,
            async calendar =>
            {
                var result = await change(calendar);

                if (db.ChangeTracker.HasChanges())
                {
                    await db.SaveChangesAsync(cancellation);
                    await plans.ReplanAsync(calendar, cancellation);
                }

                return result;
            },
            cancellation);

    /// <summary>Runs an action while no one else can change this calendar.</summary>
    public async Task<TResult> LockAsync<TResult>(Guid userId, Func<UserCalendar, Task<TResult>> action, CancellationToken cancellation)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(cancellation);

        var locked = await db.Calendars
            .FromSql($"SELECT * FROM user_calendars WHERE user_id = {userId} FOR UPDATE")
            .ToListAsync(cancellation);
        var calendar = locked.SingleOrDefault() ?? throw new UserGoneException();

        var result = await action(calendar);
        await db.SaveChangesAsync(cancellation);
        await transaction.CommitAsync(cancellation);

        reminders.CalendarChanged();
        return result;
    }
}
