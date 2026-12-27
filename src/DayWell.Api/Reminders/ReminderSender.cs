using DayWell.Api.Data;
using DayWell.Api.Email;
using DayWell.Core.Common;
using Microsoft.EntityFrameworkCore;

namespace DayWell.Api.Reminders;

public sealed class ReminderSender(AppDbContext db, IMailer mailer, MailTexts texts, TimeProvider clock, ILogger<ReminderSender> logger)
{
    /// <summary>How long to wait after the first, second and third failure. After the last one the reminder is given up.</summary>
    private static readonly TimeSpan[] RetryDelays = [TimeSpan.FromMinutes(1), TimeSpan.FromMinutes(5), TimeSpan.FromMinutes(15)];

    public async Task<DateTimeOffset?> NextDueAsync(CancellationToken cancellation) =>
        await db.Reminders.MinAsync(reminder => (DateTimeOffset?)reminder.DueAt, cancellation);

    /// <summary>When the next mail goes out. Reminders for addresses that are not confirmed are due as well, but are not sent.</summary>
    public async Task<DateTimeOffset?> NextMailAsync(CancellationToken cancellation) => await db.Users
        .Where(user => user.EmailConfirmed)
        .SelectMany(user => user.Calendar.Events)
        .Join(db.Reminders, calendarEvent => calendarEvent.Id, reminder => reminder.EventId, (_, reminder) => (DateTimeOffset?)reminder.DueAt)
        .MinAsync(cancellation);

    /// <summary>
    /// Sends one reminder that is due. Returns false if there is none. The row stays locked while the mail goes out,
    /// and other servers skip locked rows, so a reminder is picked up only once.
    /// </summary>
    public async Task<bool> SendOneAsync(CancellationToken cancellation)
    {
        var now = clock.GetUtcNow();
        await using var transaction = await db.Database.BeginTransactionAsync(cancellation);

        var due = await db.Reminders
            .FromSql($"SELECT * FROM event_reminders WHERE due_at <= {now} ORDER BY due_at LIMIT 1 FOR UPDATE SKIP LOCKED")
            .ToListAsync(cancellation);

        if (due.SingleOrDefault() is not { } reminder)
        {
            return false;
        }

        var calendarEvent = await db.Events.Include(e => e.Exceptions).SingleAsync(e => e.Id == reminder.EventId, cancellation);
        var userId = db.Entry(calendarEvent).Property<Guid>(AppDbContext.UserId).CurrentValue;
        var user = await db.Users.Include(u => u.Calendar).SingleAsync(u => u.Id == userId, cancellation);
        var zone = user.Calendar.TimeZone;

        var day = DateOnly.FromDateTime(reminder.OccurrenceStart);
        var occurrence = calendarEvent.Between(day, day).FirstOrDefault(o => o.Start == reminder.OccurrenceStart);

        // The server may have been asleep. A late reminder is still useful, but not once the event has begun.
        var isUseful = occurrence is not null && user.EmailConfirmed && zone.ToInstant(occurrence.Start) > now;

        if (isUseful && !await TrySendAsync(texts.Reminder(user.Email!, occurrence!.Title, occurrence.Start, occurrence.End), cancellation)
            && reminder.Attempts < RetryDelays.Length)
        {
            reminder.DueAt = now + RetryDelays[reminder.Attempts];
            reminder.Attempts++;
        }
        else if (ReminderSchedule.Next(calendarEvent, zone, now) is { } next)
        {
            reminder.OccurrenceStart = next.Start;
            reminder.DueAt = next.DueAt;
            reminder.Attempts = 0;
        }
        else
        {
            db.Reminders.Remove(reminder);
        }

        await db.SaveChangesAsync(cancellation);
        await transaction.CommitAsync(cancellation);
        return true;
    }

    private async Task<bool> TrySendAsync(Mail mail, CancellationToken cancellation)
    {
        try
        {
            await mailer.SendAsync(mail, cancellation);
            return true;
        }
        catch (Exception exception) when (!cancellation.IsCancellationRequested)
        {
            logger.LogWarning(exception, "A reminder could not be sent");
            return false;
        }
    }
}
