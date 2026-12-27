using DayWell.Planning;

namespace DayWell.Core.Common;

/// <summary>The API writes weekdays as ISO numbers: 1 is Monday, 7 is Sunday.</summary>
public static class WeekdayNumbers
{
    public static int[] ToNumbers(this Weekdays weekdays) =>
        [.. Enumerable.Range(1, 7).Where(number => weekdays.HasFlag(ToWeekday(number)))];

    public static Weekdays ToWeekdays(this IEnumerable<int> numbers) =>
        numbers.Aggregate(Weekdays.None, (weekdays, number) => weekdays | ToWeekday(number));

    public static bool AreValid(IEnumerable<int> numbers) => numbers.All(number => number is >= 1 and <= 7);

    private static Weekdays ToWeekday(int number) => (Weekdays)(1 << (number - 1));
}
