using System.ComponentModel.DataAnnotations;
using DayWell.Api.Common;
using DayWell.Planning;

namespace DayWell.Api.Events;

/// <param name="Repeat">Null for an event that happens once.</param>
/// <param name="ReminderMinutes">How long before the start to send a mail, null for no reminder.</param>
public sealed record EventRequest(
    [Required, StringLength(Limits.TitleLength)] string Title,
    [CalendarDate] DateTime Start,
    [CalendarDate] DateTime End,
    Repeat? Repeat = null,
    [Range(EventRequest.MinReminder, 7 * 24 * 60)] int? ReminderMinutes = null) : IValidatableObject
{
    /// <summary>A reminder is not sent once the event has begun, so it needs some minutes to arrive.</summary>
    public const int MinReminder = 5;

    public const int MaxInterval = 30;

    public IEnumerable<ValidationResult> Validate(ValidationContext context)
    {
        foreach (var error in Duration.Validate(Start, End))
        {
            yield return error;
        }

        if (Repeat is null)
        {
            yield break;
        }

        if (Repeat.Until < DateOnly.FromDateTime(Start))
        {
            yield return new ValidationResult("The series ends before it starts.", [nameof(Repeat)]);
        }

        if (Repeat.Weekdays is { Length: > 0 } weekdays
            && !weekdays.ToWeekdays().HasFlag(DateOnly.FromDateTime(Start).Weekday()))
        {
            yield return new ValidationResult("The weekdays must include the day of the first event.", [nameof(Repeat)]);
        }
    }

    public void CopyTo(CalendarEvent calendarEvent)
    {
        calendarEvent.Title = Title.Trim();
        calendarEvent.Start = Start;
        calendarEvent.End = End;
        calendarEvent.Frequency = Repeat?.Frequency ?? Frequency.Once;
        calendarEvent.Interval = Repeat?.Interval ?? 1;
        calendarEvent.Weekdays = Repeat is { Frequency: Frequency.Weekly, Weekdays: { } weekdays } ? weekdays.ToWeekdays() : Weekdays.None;
        calendarEvent.Until = Repeat?.Until;
        calendarEvent.ReminderMinutes = ReminderMinutes;
    }
}

/// <param name="Interval">2 with "weekly" means every other week.</param>
/// <param name="Weekdays">For weekly events, 1 is Monday. Empty means the weekday of the start.</param>
/// <param name="Until">The last day on which the event may start.</param>
public sealed record Repeat(
    Frequency Frequency,
    [Range(1, EventRequest.MaxInterval)] int Interval = 1,
    [MaxLength(7)] int[]? Weekdays = null,
    [CalendarDate] DateOnly? Until = null) : IValidatableObject
{
    public IEnumerable<ValidationResult> Validate(ValidationContext context)
    {
        if (Frequency == Frequency.Once)
        {
            yield return new ValidationResult("Leave \"repeat\" out for an event that happens once.", [nameof(Frequency)]);
        }

        if (Weekdays is not null && !WeekdayNumbers.AreValid(Weekdays))
        {
            yield return new ValidationResult("Weekdays are numbers from 1 to 7.", [nameof(Weekdays)]);
        }
    }
}

public sealed record OccurrenceRequest(
    [Required, StringLength(Limits.TitleLength)] string Title,
    [CalendarDate] DateTime Start,
    [CalendarDate] DateTime End) : IValidatableObject
{
    public IEnumerable<ValidationResult> Validate(ValidationContext context) => Duration.Validate(Start, End);
}

public sealed record EventResponse(Guid Id, string Title, DateTime Start, DateTime End, Repeat? Repeat, int? ReminderMinutes)
{
    public static EventResponse From(CalendarEvent calendarEvent) => new(
        calendarEvent.Id,
        calendarEvent.Title,
        calendarEvent.Start,
        calendarEvent.End,
        calendarEvent.Repeats
            ? new Repeat(calendarEvent.Frequency, calendarEvent.Interval, calendarEvent.Weekdays.ToNumbers(), calendarEvent.Until)
            : null,
        calendarEvent.ReminderMinutes);
}

internal static class Duration
{
    public static IEnumerable<ValidationResult> Validate(DateTime start, DateTime end)
    {
        if (end <= start || end - start > TimeSpan.FromDays(1))
        {
            yield return new ValidationResult("An event ends after it starts and takes at most 24 hours.", ["End"]);
        }
    }
}
