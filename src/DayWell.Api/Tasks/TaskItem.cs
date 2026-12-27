using DayWell.Planning;

namespace DayWell.Api.Tasks;

/// <summary>Work that needs a number of minutes before a day. DayWell decides when.</summary>
public sealed class TaskItem
{
    public Guid Id { get; init; } = Guid.CreateVersion7();

    public required Guid UserId { get; init; }

    public required string Title { get; set; }

    public int Minutes { get; set; }

    /// <summary>The last day on which the task may be planned.</summary>
    public DateOnly Deadline { get; set; }

    public Priority Priority { get; set; } = Priority.Normal;

    public DateTimeOffset CreatedAt { get; init; }

    public DateTimeOffset? CompletedAt { get; set; }

    public List<PlanBlock> Blocks { get; } = [];

    /// <summary>Ticks the task off. Time it no longer needs is freed; time already spent stays in the calendar.</summary>
    public void Complete(DateTimeOffset moment, DateTime now)
    {
        CompletedAt ??= moment;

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
    public Guid Id { get; init; } = Guid.CreateVersion7();

    public Guid TaskId { get; init; }

    public TaskItem Task { get; init; } = null!;

    public DateTime Start { get; set; }

    public DateTime End { get; set; }

    /// <summary>The user chose this time, so the planner leaves it alone.</summary>
    public bool IsPinned { get; set; }

    public TimeRange Range => new(Start, End);
}
