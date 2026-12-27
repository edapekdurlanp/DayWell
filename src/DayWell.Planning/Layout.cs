namespace DayWell.Planning;

/// <summary>One way to place the movable time of every task.</summary>
internal sealed class Layout(IReadOnlyDictionary<TaskState, List<TimeRange>> parts)
{
    public IReadOnlyList<TimeRange> PartsOf(TaskState task) => parts[task];

    /// <summary>Minutes of the task that have no place.</summary>
    public int Missing(TaskState task) => task.Need - parts[task].Sum(part => part.Minutes);

    /// <summary>Whether there is nothing left to improve.</summary>
    public bool IsComplete => parts.Keys.All(task => Missing(task) == 0 || task.IsOverdue);
}
