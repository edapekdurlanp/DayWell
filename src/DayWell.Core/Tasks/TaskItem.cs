using DayWell.Planning;

namespace DayWell.Core.Tasks;

/// <summary>Work that needs a number of minutes before a day. DayWell decides when.</summary>
public sealed class TaskItem
{
    public required Guid Id { get; init; }

    public string Title { get; private set; } = "";

    public int Minutes { get; private set; }

    /// <summary>The last day on which the task may be planned.</summary>
    public DateOnly Deadline { get; private set; }

    public Priority Priority { get; private set; } = Priority.Normal;

    public DateTimeOffset CreatedAt { get; init; }

    public DateTimeOffset? CompletedAt { get; set; }

    public List<PlanBlock> Blocks { get; } = [];

    /// <summary>Returns whether anything is different now.</summary>
    public bool Set(TaskRequest request)
    {
        var before = (Title, Minutes, Deadline, Priority);
        (Title, Minutes, Deadline, Priority) = (request.Title.Trim(), request.Minutes, request.Deadline, request.Priority);
        return before != (Title, Minutes, Deadline, Priority);
    }

    /// <param name="moment">When it was ticked off.</param>
    /// <param name="now">What the user's wall clock shows at this moment.</param>
    public void Complete(DateTimeOffset moment, DateTime now)
    {
        CompletedAt = moment;
        Blocks.RemoveAll(block => block.Start >= now);

        foreach (var running in Blocks.Where(block => block.End > now))
        {
            running.End = now;
        }
    }
}

/// <summary>A stretch of time given to a task.</summary>
public sealed class PlanBlock
{
    public required Guid Id { get; init; }

    public DateTime Start { get; set; }

    public DateTime End { get; set; }

    /// <summary>The user chose this time, so the planner leaves it alone.</summary>
    public bool IsPinned { get; set; }

    public TimeRange Range => new(Start, End);
}
