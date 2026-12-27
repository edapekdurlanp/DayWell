namespace DayWell.Planning;

public enum Priority
{
    Low,
    Normal,
    High,
}

/// <param name="Order">Breaks ties between equally urgent tasks: the lower one was added earlier.</param>
public sealed record PlanTask(Guid Id, int Minutes, DateOnly Deadline, Priority Priority, int Order);

/// <summary>A stretch of time given to a task. Pinned blocks were put there by hand and are never moved.</summary>
public sealed record Block(Guid TaskId, DateTime Start, DateTime End, bool IsPinned = false)
{
    public TimeRange Range => new(Start, End);
}

/// <param name="Now">The current wall-clock time. It is an input, so the same input always gives the same plan.</param>
/// <param name="Busy">Events.</param>
/// <param name="Tasks">Open tasks.</param>
/// <param name="Blocks">Blocks of the open tasks, including those that are already over.</param>
public sealed record PlanInput(
    DateTime Now,
    PlanningHours Hours,
    IReadOnlyList<TimeRange> Busy,
    IReadOnlyList<PlanTask> Tasks,
    IReadOnlyList<Block> Blocks);

/// <param name="Blocks">All blocks of the open tasks as they should be now. Those that are over are unchanged.</param>
/// <param name="Moves">What changed compared with the blocks in the input.</param>
/// <param name="Unplaced">Minutes that did not fit before the deadline, by task.</param>
public sealed record Plan(
    IReadOnlyList<Block> Blocks,
    IReadOnlyList<Move> Moves,
    IReadOnlyDictionary<Guid, int> Unplaced);

/// <param name="From">Null when these minutes were not planned before.</param>
/// <param name="To">Null when there is no room left for them.</param>
public sealed record Move(Guid TaskId, int Minutes, DateTime? From, DateTime? To);
