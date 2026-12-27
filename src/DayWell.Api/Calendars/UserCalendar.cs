using DayWell.Planning;

namespace DayWell.Api.Calendars;

/// <summary>
/// A user's planning settings. There is exactly one row per user, and every change to the calendar locks it first.
/// </summary>
public sealed class UserCalendar
{
    public Guid UserId { get; init; }

    /// <summary>IANA name such as Europe/Istanbul.</summary>
    public required string TimeZoneId { get; set; }

    public TimeOnly DayStart { get; set; } = new(9, 0);

    /// <summary>00:00 means midnight.</summary>
    public TimeOnly DayEnd { get; set; } = new(22, 0);

    public TimeOnly? BreakStart { get; set; } = new(12, 0);

    public TimeOnly? BreakEnd { get; set; } = new(13, 0);

    public Weekdays PlanDays { get; set; } = Weekdays.All;

    public PlanningHours Hours => new(DayStart, DayEnd, BreakStart, BreakEnd, PlanDays);

    public TimeZoneInfo TimeZone => TimeZoneInfo.FindSystemTimeZoneById(TimeZoneId);

    /// <summary>What the user's wall clock shows, in whole minutes.</summary>
    public DateTime Now(TimeProvider clock)
    {
        var now = TimeZoneInfo.ConvertTime(clock.GetUtcNow(), TimeZone).DateTime;
        return now.AddTicks(-(now.Ticks % TimeSpan.TicksPerMinute));
    }
}
