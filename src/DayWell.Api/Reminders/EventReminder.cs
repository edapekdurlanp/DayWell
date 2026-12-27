namespace DayWell.Api.Reminders;

/// <summary>The next reminder of an event. When it has been sent, the row moves on to the following occurrence.</summary>
public sealed class EventReminder
{
    public Guid EventId { get; init; }

    public DateTime OccurrenceStart { get; set; }

    public DateTimeOffset DueAt { get; set; }

    /// <summary>How many times sending has failed.</summary>
    public int Attempts { get; set; }
}
