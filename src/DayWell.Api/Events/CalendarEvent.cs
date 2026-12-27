using DayWell.Planning;

namespace DayWell.Api.Events;

/// <summary>An event at a fixed time. A repeating event is one row with a rule, not one row per date.</summary>
public sealed class CalendarEvent
{
    public Guid Id { get; init; } = Guid.CreateVersion7();

    public required Guid UserId { get; init; }

    public required string Title { get; set; }

    public DateTime Start { get; set; }

    public DateTime End { get; set; }

    public Frequency Frequency { get; set; }

    public int Interval { get; set; } = 1;

    public Weekdays Weekdays { get; set; }

    public DateOnly? Until { get; set; }

    public int? ReminderMinutes { get; set; }

    /// <summary>Dates of a series that were changed or cancelled on their own.</summary>
    public List<EventException> Exceptions { get; } = [];

    public bool Repeats => Frequency != Frequency.Once;

    private Recurrence Recurrence => new(Frequency, Interval, Weekdays, Until);

    private DateOnly FirstDate => DateOnly.FromDateTime(Start);

    /// <summary>Gives one date of the series its own title and time. Returns false if the series has no such date.</summary>
    public bool ChangeOccurrence(DateOnly date, string title, DateTime start, DateTime end)
    {
        if (ExceptionOn(date) is not { } exception)
        {
            return false;
        }

        (exception.IsCancelled, exception.Title, exception.Start, exception.End) = (false, title, start, end);
        return true;
    }

    /// <summary>Takes one date out of the series. Returns false if the series has no such date.</summary>
    public bool CancelOccurrence(DateOnly date)
    {
        if (ExceptionOn(date) is not { } exception)
        {
            return false;
        }

        (exception.IsCancelled, exception.Title, exception.Start, exception.End) = (true, null, null, null);
        return true;
    }

    /// <summary>Everything of this event that touches the days from..to, in order.</summary>
    public IEnumerable<Occurrence> Between(DateOnly from, DateOnly to)
    {
        var limits = new TimeRange(from.ToDateTime(TimeOnly.MinValue), to.AddDays(1).ToDateTime(TimeOnly.MinValue));

        // An event that began yesterday may go on after midnight.
        return Unchanged(from.AddDays(-1), to)
            .Concat(Changed)
            .Where(occurrence => occurrence.Range.Overlaps(limits))
            .OrderBy(occurrence => occurrence.Start);
    }

    /// <summary>The first occurrence that satisfies the condition, looking far enough ahead for the longest interval.</summary>
    public Occurrence? Next(DateOnly from, Func<Occurrence, bool> condition)
    {
        var unchanged = Unchanged(from, from.AddYears(EventRequest.MaxInterval + 1)).FirstOrDefault(condition);

        return Changed.Where(condition).Append(unchanged).OfType<Occurrence>().MinBy(occurrence => occurrence.Start);
    }

    private bool OccursOn(DateOnly date) => Recurrence.Dates(FirstDate, date, date).Any();

    private EventException? ExceptionOn(DateOnly date)
    {
        if (!Repeats || !OccursOn(date))
        {
            return null;
        }

        var exception = Exceptions.Find(exception => exception.Date == date);

        if (exception is null)
        {
            exception = new EventException { EventId = Id, Date = date };
            Exceptions.Add(exception);
        }

        return exception;
    }

    private IEnumerable<Occurrence> Changed =>
        from exception in Exceptions
        where !exception.IsCancelled && OccursOn(exception.Date)
        select new Occurrence(this, exception.Date, exception.Title!, exception.Start!.Value, exception.End!.Value, IsChanged: true);

    private IEnumerable<Occurrence> Unchanged(DateOnly from, DateOnly to) =>
        Recurrence.Dates(FirstDate, from, to)
            .Where(date => Exceptions.All(exception => exception.Date != date))
            .Select(OccurrenceOn);

    private Occurrence OccurrenceOn(DateOnly date)
    {
        var start = date.ToDateTime(TimeOnly.FromDateTime(Start));
        return new Occurrence(this, date, Title, start, start + (End - Start), IsChanged: false);
    }
}

/// <summary>One date of a series that is cancelled or has its own title and time.</summary>
public sealed class EventException
{
    public Guid EventId { get; init; }

    /// <summary>The date the rule gives, even if the event was moved to another day.</summary>
    public DateOnly Date { get; init; }

    public bool IsCancelled { get; set; }

    public string? Title { get; set; }

    public DateTime? Start { get; set; }

    public DateTime? End { get; set; }
}

public sealed record Occurrence(CalendarEvent Event, DateOnly Date, string Title, DateTime Start, DateTime End, bool IsChanged)
{
    public TimeRange Range => new(Start, End);
}
