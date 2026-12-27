namespace DayWell.Planning;

public enum Frequency
{
    Once,
    Daily,
    Weekly,
    Monthly,
    Yearly,
}

/// <summary>
/// How an event repeats. Only the rule is stored; the dates are worked out for the range someone asks about.
/// </summary>
/// <param name="Interval">2 with <see cref="Frequency.Weekly"/> means every other week.</param>
/// <param name="Weekdays">Used by weekly series. Empty means the weekday of the first date.</param>
/// <param name="Until">Last day on which the event may occur.</param>
public sealed record Recurrence(
    Frequency Frequency,
    int Interval = 1,
    Weekdays Weekdays = Weekdays.None,
    DateOnly? Until = null)
{
    public static readonly Recurrence Once = new(Frequency.Once);

    /// <summary>
    /// The dates on which a series that begins on <paramref name="first"/> occurs,
    /// limited to <paramref name="from"/>..<paramref name="to"/> (both included).
    /// </summary>
    public IEnumerable<DateOnly> Dates(DateOnly first, DateOnly from, DateOnly to)
    {
        if (Frequency == Frequency.Once)
        {
            return first >= from && first <= to ? [first] : [];
        }

        var start = from > first ? from : first;
        var end = Until < to ? Until.Value : to;

        var candidates = Frequency switch
        {
            Frequency.Daily => EveryNthDay(first, start),
            Frequency.Weekly => EveryNthWeek(first, start),
            Frequency.Monthly => EveryNthMonth(first, start, Interval),
            Frequency.Yearly => EveryNthMonth(first, start, Interval * 12),
            _ => throw new InvalidOperationException($"Unknown frequency {Frequency}."),
        };

        return candidates.SkipWhile(date => date < start).TakeWhile(date => date <= end);
    }

    private IEnumerable<DateOnly> EveryNthDay(DateOnly first, DateOnly start)
    {
        for (var day = NextMultiple(start.DayNumber - first.DayNumber, Interval); ; day += Interval)
        {
            yield return first.AddDays(day);
        }
    }

    private IEnumerable<DateOnly> EveryNthWeek(DateOnly first, DateOnly start)
    {
        var weekdays = Weekdays == Weekdays.None ? first.Weekday() : Weekdays;
        var firstMonday = first.AddDays(-first.WeekdayIndex());

        for (var week = NextMultiple((start.DayNumber - firstMonday.DayNumber) / 7, Interval); ; week += Interval)
        {
            for (var day = 0; day < 7; day++)
            {
                if (weekdays.HasFlag((Weekdays)(1 << day)))
                {
                    yield return firstMonday.AddDays(week * 7 + day);
                }
            }
        }
    }

    private static IEnumerable<DateOnly> EveryNthMonth(DateOnly first, DateOnly start, int interval)
    {
        var firstMonth = new DateOnly(first.Year, first.Month, 1);
        var monthsUntilStart = (start.Year - first.Year) * 12 + start.Month - first.Month;

        for (var month = NextMultiple(monthsUntilStart, interval); ; month += interval)
        {
            var date = firstMonth.AddMonths(month);

            // The 31st of April and the 29th of February 2027 do not exist, so those months are skipped.
            if (first.Day <= DateTime.DaysInMonth(date.Year, date.Month))
            {
                yield return date.AddDays(first.Day - 1);
            }
        }
    }

    /// <summary>The smallest multiple of <paramref name="step"/> that is not below <paramref name="value"/>.</summary>
    private static int NextMultiple(int value, int step) => (value + step - 1) / step * step;
}
