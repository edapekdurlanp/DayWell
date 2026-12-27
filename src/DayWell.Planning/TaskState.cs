namespace DayWell.Planning;

/// <summary>A task and what the input says about its blocks, seen from the moment planning starts.</summary>
internal sealed class TaskState
{
    public TaskState(PlanTask task, IEnumerable<Block> blocks, DateTime start)
    {
        Task = task;
        DeadlineEnd = task.Deadline.AddDays(1).ToDateTime(TimeOnly.MinValue);
        IsOverdue = DeadlineEnd <= start;

        var doneOrPinned = 0;
        var movable = new List<TimeRange>();

        foreach (var block in blocks.OrderBy(block => block.Start))
        {
            var passed = new TimeRange(block.Start, block.End < start ? block.End : start);
            var ahead = new TimeRange(block.Start > start ? block.Start : start, block.End);

            doneOrPinned += Math.Max(0, passed.Minutes);

            if (block.IsPinned)
            {
                doneOrPinned += Math.Max(0, ahead.Minutes);
            }
            else if (ahead.Minutes > 0)
            {
                movable.Add(ahead);

                if (passed.Minutes > 0)
                {
                    Running.Add(passed);
                }
            }
        }

        Need = Math.Max(0, task.Minutes - doneOrPinned);
        Planned = FirstMinutes(movable, Need);
    }

    public PlanTask Task { get; }

    public DateTime DeadlineEnd { get; }

    /// <summary>There is no time left before the deadline, so nothing can be planned for this task any more.</summary>
    public bool IsOverdue { get; }

    /// <summary>Minutes that are neither done nor pinned.</summary>
    public int Need { get; }

    /// <summary>The part of a block under way that has already passed.</summary>
    public List<TimeRange> Running { get; } = [];

    /// <summary>Movable time that is already planned. A task that got shorter loses its last minutes.</summary>
    public List<TimeRange> Planned { get; }

    private static List<TimeRange> FirstMinutes(List<TimeRange> ranges, int need)
    {
        var result = new List<TimeRange>();

        foreach (var range in ranges)
        {
            var minutes = Math.Min(range.Minutes, need - result.Sum(taken => taken.Minutes));

            if (minutes > 0)
            {
                result.Add(range with { End = range.Start.AddMinutes(minutes) });
            }
        }

        return result;
    }
}
