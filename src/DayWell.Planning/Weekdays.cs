namespace DayWell.Planning;

/// <summary>A set of weekdays. Monday comes first, as on the calendar page.</summary>
[Flags]
public enum Weekdays
{
    None = 0,
    Monday = 1,
    Tuesday = 2,
    Wednesday = 4,
    Thursday = 8,
    Friday = 16,
    Saturday = 32,
    Sunday = 64,
    All = 127,
}

public static class WeekdaysExtensions
{
    /// <summary>0 for Monday, 6 for Sunday.</summary>
    public static int WeekdayIndex(this DateOnly date) => ((int)date.DayOfWeek + 6) % 7;

    public static Weekdays Weekday(this DateOnly date) => (Weekdays)(1 << date.WeekdayIndex());
}
