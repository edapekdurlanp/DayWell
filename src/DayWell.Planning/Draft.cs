namespace DayWell.Planning;

/// <summary>Builds and compares layouts for one input.</summary>
internal sealed class Draft
{
    private readonly List<TimeRange> _free;
    private readonly List<Block> _over;
    private readonly List<Block> _pinned;

    public Draft(PlanInput input)
    {
        var start = Grid.Up(input.Now);
        var blocks = input.Blocks.ToLookup(block => block.TaskId);

        MostUrgentFirst = [.. input.Tasks
            .OrderBy(task => task.Deadline)
            .ThenByDescending(task => task.Priority)
            .ThenBy(task => task.Order)
            .Select(task => new TaskState(task, blocks[task.Id], start))];

        Planned = new Layout(MostUrgentFirst.ToDictionary(task => task, task => task.Planned));

        _over = [.. input.Blocks.Where(block => block.End <= start)];
        _pinned = [.. input.Blocks.Where(block => block.IsPinned && block.End > start)];
        _free = FreeTimeFor(input, start);
    }

    public IReadOnlyList<TaskState> MostUrgentFirst { get; }

    /// <summary>The layout the input came with.</summary>
    public Layout Planned { get; }

    /// <summary>Keeps every part where it is, even in the middle of an event, and places what is missing.</summary>
    public Layout Fill() => Build(Planned, keepConflicts: true, yielding: new HashSet<TaskState>());

    /// <summary>Keeps parts that are still in free time, moves the rest and places what is missing.</summary>
    /// <param name="yielding">Tasks that give their time to more urgent ones and keep only what is left of it.</param>
    public Layout SolveConflicts(Layout current, IReadOnlySet<TaskState> yielding) => Build(current, keepConflicts: false, yielding);

    /// <summary>A layout is better if the most urgent task that differs has fewer minutes without a place.</summary>
    public bool IsBetter(Layout candidate, Layout current) => MostUrgentFirst
        .Select(task => candidate.Missing(task) - current.Missing(task))
        .FirstOrDefault(difference => difference != 0) < 0;

    public Plan ToPlan(Layout layout) => new(
        [
            .. _over,
            .. _pinned,
            .. from task in MostUrgentFirst
               from range in FreeTime.Merge([.. task.Running, .. layout.PartsOf(task)])
               select new Block(task.Task.Id, range.Start, range.End),
        ],
        [.. MostUrgentFirst.SelectMany(task => MovesBetween(task.Task.Id, task.Planned, layout.PartsOf(task)))],
        MostUrgentFirst.Where(task => layout.Missing(task) > 0).ToDictionary(task => task.Task.Id, layout.Missing));

    private Layout Build(Layout current, bool keepConflicts, IReadOnlySet<TaskState> yielding)
    {
        var free = new FreeTime(_free);
        var parts = MostUrgentFirst
            .Where(task => !yielding.Contains(task))
            .ToDictionary(task => task, task => Keep(task, current, free, keepConflicts));

        foreach (var task in MostUrgentFirst)
        {
            if (yielding.Contains(task))
            {
                parts[task] = Keep(task, current, free, keepConflicts);
            }

            new Placement(task, parts[task], free).Complete(current.PartsOf(task), mayShorten: !keepConflicts);
        }

        return new Layout(parts);
    }

    /// <summary>Takes the parts that can stay where they are out of the free time.</summary>
    private static List<TimeRange> Keep(TaskState task, Layout current, FreeTime free, bool keepConflicts)
    {
        var parts = current.PartsOf(task).SelectMany(part => keepConflicts ? [part] : StillFree(task, part, free)).ToList();
        parts.ForEach(free.Remove);
        return parts;
    }

    private static IEnumerable<TimeRange> StillFree(TaskState task, TimeRange planned, FreeTime free)
    {
        var continuesRunningBlock = task.Running.Any(running => running.End == planned.Start);

        foreach (var piece in free.Within(planned).Where(piece => piece.Start < task.DeadlineEnd))
        {
            // Where an event cut the block, go back to the quarter-hour grid.
            var end = piece.End < task.DeadlineEnd ? piece.End : task.DeadlineEnd;
            var part = new TimeRange(
                piece.Start == planned.Start ? piece.Start : Grid.Up(piece.Start),
                end == planned.End ? end : Grid.Down(end));

            var longEnough = part.Minutes >= Planner.MinPartMinutes
                || part == planned
                || (continuesRunningBlock && part.Start == planned.Start);

            if (longEnough && part.Minutes > 0)
            {
                yield return part;
            }
        }
    }

    /// <summary>Pairs the minutes that left with the minutes that arrived, both in order of time.</summary>
    private static IEnumerable<Move> MovesBetween(Guid taskId, IReadOnlyList<TimeRange> before, IReadOnlyList<TimeRange> after)
    {
        var left = new Stack<TimeRange>(TimeRange.Subtract(before, after).OrderByDescending(range => range.Start));
        var arrived = new Stack<TimeRange>(TimeRange.Subtract(after, before).OrderByDescending(range => range.Start));

        while (left.Count > 0 || arrived.Count > 0)
        {
            var from = left.Count > 0 ? left.Pop() : (TimeRange?)null;
            var to = arrived.Count > 0 ? arrived.Pop() : (TimeRange?)null;
            var minutes = Math.Min(from?.Minutes ?? int.MaxValue, to?.Minutes ?? int.MaxValue);

            yield return new Move(taskId, minutes, from?.Start, to?.Start);

            if (from?.Minutes > minutes)
            {
                left.Push(from.Value with { Start = from.Value.Start.AddMinutes(minutes) });
            }

            if (to?.Minutes > minutes)
            {
                arrived.Push(to.Value with { Start = to.Value.Start.AddMinutes(minutes) });
            }
        }
    }

    private List<TimeRange> FreeTimeFor(PlanInput input, DateTime start)
    {
        if (input.Tasks.Count == 0)
        {
            return [];
        }

        var firstDay = DateOnly.FromDateTime(start);
        var days = Math.Max(0, input.Tasks.Max(task => task.Deadline).DayNumber - firstDay.DayNumber + 1);
        var free = new FreeTime(FreeTime.Merge(Enumerable.Range(0, days).SelectMany(day => input.Hours.On(firstDay.AddDays(day)))));

        free.Remove(new TimeRange(DateTime.MinValue, start));

        foreach (var taken in input.Busy.Concat(_pinned.Select(block => block.Range)))
        {
            free.Remove(taken);
        }

        return [.. free];
    }
}
