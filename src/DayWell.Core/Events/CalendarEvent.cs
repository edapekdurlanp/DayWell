using DayWell.Core.Common;
using DayWell.Planning;

namespace DayWell.Core.Events;

/// <summary>An event at a fixed time. A repeating event is one row with a rule, not one row per date.</summary>
public sealed class CalendarEvent
{
    public required Guid Id { get; init; }

    public string Title { get; private set; } = "";

    public DateTime Start { get; private set; }

    public DateTime End { get; private set; }

    public Frequency Frequency { get; private set; }

    public int Interval { get; private set; } = 1;

    public Weekdays Weekdays { get; private set; }

    public DateOnly? Until { get; private set; }

    public int? ReminderMinutes { get; private set; }

    /// <summary>Dates of a series that were changed or cancelled on their own.</summary>
    public List<EventException> Exceptions { get; } = [];

    public bool Repeats => Frequency != Frequency.Once;

    /// <summary>The request that leads to this event.</summary>
    public EventRequest Details => new(
        Title,
        Start,
        End,
        Repeats ? new Repeat(Frequency, Interval, Weekdays.ToNumbers(), Until) : null,
        ReminderMinutes);

    private Recurrence Recurrence => new(Frequency, Interval, Weekdays, Until);

    private DateOnly FirstDate => DateOnly.FromDateTime(Start);

    /// <summary>Returns whether anything is different now.</summary>
    public bool Set(EventRequest request)
    {
        var before = Values;
        var repeat = request.Repeat;

        Title = request.Title.Trim();
        Start = request.Start;
        End = request.End;
        Frequency = repeat?.Frequency ?? Frequency.Once;
        Interval = repeat?.Interval ?? 1;
        Weekdays = repeat is { Frequency: Frequency.Weekly, Weekdays: { } weekdays } ? weekdays.ToWeekdays() : Weekdays.None;
        Until = repeat?.Until;
        ReminderMinutes = request.ReminderMinutes;

        return before != Values;
    }

    /// <summary>The place for changes to one date of the series. Null if the series has no such date.</summary>
    public EventException? ExceptionOn(DateOnly date)
    {
        if (!Repeats || !OccursOn(date))
        {
            return null;
        }

        var exception = Exceptions.Find(exception => exception.Date == date);

        if (exception is null)
        {
            exception = new EventException { Date = date };
            Exceptions.Add(exception);
        }

        return exception;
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
        var unchanged = Unchanged(from, from.AddYears(Repeat.MaxInterval + 1)).FirstOrDefault(condition);

        return Changed.Where(condition).Append(unchanged).OfType<Occurrence>().MinBy(occurrence => occurrence.Start);
    }

    private (string, DateTime, DateTime, Frequency, int, Weekdays, DateOnly?, int?) Values =>
        (Title, Start, End, Frequency, Interval, Weekdays, Until, ReminderMinutes);

    private bool OccursOn(DateOnly date) => Recurrence.Dates(FirstDate, date, date).Any();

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
    /// <summary>The date the rule gives, even if the event was moved to another day.</summary>
    public required DateOnly Date { get; init; }

    public bool IsCancelled { get; private set; }

    public string? Title { get; private set; }

    public DateTime? Start { get; private set; }

    public DateTime? End { get; private set; }

    /// <summary>Returns whether anything is different now.</summary>
    public bool Set(bool isCancelled, string? title = null, DateTime? start = null, DateTime? end = null)
    {
        var before = (IsCancelled, Title, Start, End);
        (IsCancelled, Title, Start, End) = (isCancelled, title, start, end);
        return before != (IsCancelled, Title, Start, End);
    }
}

public sealed record Occurrence(CalendarEvent Event, DateOnly Date, string Title, DateTime Start, DateTime End, bool IsChanged)
{
    public TimeRange Range => new(Start, End);
}
