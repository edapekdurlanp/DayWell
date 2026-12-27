namespace DayWell.Planning;

/// <summary>When tasks may be placed.</summary>
/// <param name="End">00:00 means midnight, the end of the day.</param>
public sealed record PlanningHours(
    TimeOnly Start,
    TimeOnly End,
    TimeOnly? BreakStart,
    TimeOnly? BreakEnd,
    Weekdays Days)
{
    public IEnumerable<TimeRange> On(DateOnly date)
    {
        if (!Days.HasFlag(date.Weekday()))
        {
            return [];
        }

        var end = End == TimeOnly.MinValue ? date.AddDays(1) : date;
        var day = new TimeRange(date.ToDateTime(Start), end.ToDateTime(End));

        return BreakStart is { } breakStart && BreakEnd is { } breakEnd
            ? day.Without(new TimeRange(date.ToDateTime(breakStart), date.ToDateTime(breakEnd)))
            : [day];
    }
}
