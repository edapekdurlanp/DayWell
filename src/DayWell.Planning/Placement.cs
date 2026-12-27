namespace DayWell.Planning;

/// <summary>Finds places for the minutes one task is still missing.</summary>
internal sealed class Placement(TaskState task, List<TimeRange> parts, FreeTime free)
{
    private int Missing => task.Need - parts.Sum(part => part.Minutes);

    /// <param name="before">Where the parts were. Minutes that lost their place stay on the same day if they can.</param>
    /// <param name="mayShorten">Whether existing parts may give minutes away.</param>
    public void Complete(IReadOnlyList<TimeRange> before, bool mayShorten)
    {
        // True for most tasks, and this is asked for every task in every attempt to find a better plan.
        if (Missing <= 0)
        {
            return;
        }

        var emptiedDays = EmptiedDays(before);

        // Without emptied days the task simply got longer, so it may grow wherever it is.
        Grow(onDay: day => emptiedDays.Count == 0 || emptiedDays.Contains(day));

        if (mayShorten && Missing is > 0 and < Planner.MinPartMinutes)
        {
            ShortenLastPart();
        }

        foreach (var day in EmptiedDays(before))
        {
            FillGaps(new TimeRange(day, day.AddDays(1)));
        }

        FillGaps(new TimeRange(DateTime.MinValue, DateTime.MaxValue));
    }

    private List<DateTime> EmptiedDays(IReadOnlyList<TimeRange> before) =>
        [.. TimeRange.Subtract(before, parts).Select(range => range.Start.Date).Distinct()];

    /// <summary>Extends parts into the free time right after or before them.</summary>
    private void Grow(Predicate<DateTime> onDay)
    {
        for (var i = 0; i < parts.Count; i++)
        {
            if (!onDay(parts[i].Start.Date))
            {
                continue;
            }

            var after = Usable(free.FirstOrDefault(range => range.Start == parts[i].End));
            var minutes = WithoutShortRest(Missing, new TimeRange(parts[i].End, after.End).Minutes);

            if (minutes > 0)
            {
                free.Remove(new TimeRange(parts[i].End, parts[i].End.AddMinutes(minutes)));
                parts[i] = parts[i] with { End = parts[i].End.AddMinutes(minutes) };
            }

            var before = free.FirstOrDefault(range => range.End == parts[i].Start);
            minutes = WithoutShortRest(Missing, (before with { Start = Grid.Up(before.Start) }).Minutes);

            if (minutes > 0)
            {
                free.Remove(new TimeRange(parts[i].Start.AddMinutes(-minutes), parts[i].Start));
                parts[i] = parts[i] with { Start = parts[i].Start.AddMinutes(-minutes) };
            }
        }
    }

    /// <summary>
    /// A rest of 15 minutes is too short for a part of its own. If there is room for a proper part elsewhere,
    /// the last part gives some of its minutes away.
    /// </summary>
    private void ShortenLastPart()
    {
        if (parts.Count == 0 || !free.Any(gap => Usable(gap).Minutes >= Planner.MinPartMinutes))
        {
            return;
        }

        var last = parts[^1];
        var minutes = last.Minutes - (Planner.MinPartMinutes - Missing);
        parts.RemoveAt(parts.Count - 1);

        if (minutes >= Planner.MinPartMinutes)
        {
            parts.Add(last with { End = last.Start.AddMinutes(minutes) });
            free.Add(last with { Start = last.Start.AddMinutes(minutes) });
        }
        else
        {
            free.Add(last);
        }
    }

    /// <summary>Puts new parts into the gaps inside <paramref name="limits"/>, earliest first.</summary>
    private void FillGaps(TimeRange limits)
    {
        foreach (var gap in free.Within(limits).Select(Usable).ToList())
        {
            var minutes = WithoutShortRest(Missing, gap.Minutes);

            // A short part is fine only when it is all the task needs.
            if (minutes >= Planner.MinPartMinutes || (minutes > 0 && minutes == task.Need))
            {
                var part = new TimeRange(gap.Start, gap.Start.AddMinutes(minutes));
                parts.Add(part);
                free.Remove(part);
            }
        }
    }

    /// <summary>The part of a gap that lies on the quarter-hour grid and before the deadline.</summary>
    private TimeRange Usable(TimeRange gap) =>
        new(Grid.Up(gap.Start), Grid.Down(gap.End < task.DeadlineEnd ? gap.End : task.DeadlineEnd));

    /// <summary>How much of <paramref name="room"/> to use so that the rest is either nothing or a proper part.</summary>
    private static int WithoutShortRest(int missing, int room) =>
        room >= missing ? missing : Math.Min(room, missing - Planner.MinPartMinutes);
}
