using DayWell.Core.Common;
using DayWell.Core.Tasks;

namespace DayWell.Core;

public sealed partial class UserCalendar
{
    /// <summary>In the order in which they were added.</summary>
    private List<TaskItem> OpenTasks =>
        [.. Tasks.Where(task => task.CompletedAt is null).OrderBy(task => task.CreatedAt).ThenBy(task => task.Id)];

    private Problem? TooManyTasks => Tasks.Count(task => task.CompletedAt is null) >= Limits.OpenTasksPerUser
        ? Problem.LimitReached($"A calendar holds at most {Limits.OpenTasksPerUser} open tasks.")
        : null;

    public Outcome<TaskResponse> AddTask(TaskRequest request, Change change)
    {
        var now = LocalTime(change.At);

        if ((DeadlineProblem(request.Deadline, now) ?? TooManyTasks) is { } problem)
        {
            return problem;
        }

        var id = change.NewId();

        // An app that never got the answer to its request sends it again.
        if (FindTask(id) is { } existing)
        {
            return TaskResponse.From(existing, now);
        }

        var added = new TaskItem { Id = id, CreatedAt = change.At };
        added.Set(request);
        Tasks.Add(added);
        Replan(change);

        // The task has been planned by now, so the answer already says where it went.
        return TaskResponse.From(added, now);
    }

    public Problem? ChangeTask(Guid id, TaskRequest request, Change change)
    {
        if (FindTask(id) is not { } task)
        {
            return Problem.NotFound;
        }

        // The title of an overdue task can be corrected without inventing a new deadline.
        if (request.Deadline != task.Deadline && DeadlineProblem(request.Deadline, LocalTime(change.At)) is { } problem)
        {
            return problem;
        }

        if (task.Set(request))
        {
            Replan(change);
        }

        return null;
    }

    public Problem? RemoveTask(Guid id, Change change)
    {
        if (FindTask(id) is not { } task)
        {
            return Problem.NotFound;
        }

        Tasks.Remove(task);
        Replan(change);
        return null;
    }

    /// <summary>Ticks a task off. Time it no longer needs is freed; time already spent stays in the calendar.</summary>
    public Problem? CompleteTask(Guid id, Change change)
    {
        if (FindTask(id) is not { } task)
        {
            return Problem.NotFound;
        }

        if (task.CompletedAt is null)
        {
            task.Complete(change.At, LocalTime(change.At));
            Replan(change);
        }

        return null;
    }

    public Problem? ReopenTask(Guid id, Change change)
    {
        if (FindTask(id) is not { } task)
        {
            return Problem.NotFound;
        }

        if (task.CompletedAt is null)
        {
            return null;
        }

        if (TooManyTasks is { } problem)
        {
            return problem;
        }

        task.CompletedAt = null;
        Replan(change);
        return null;
    }

    /// <summary>Moves a block to a time the user chose and pins it there.</summary>
    public Problem? MoveBlock(Guid id, MoveBlockRequest request, Change change)
    {
        if (FindBlock(id) is not (_, { } block))
        {
            return Problem.NotFound;
        }

        // Minutes in the past count as done, so a block can only be moved ahead of now.
        if (request.Start < LocalTime(change.At))
        {
            return Problem.Conflict("time_has_passed", "This time has already passed.");
        }

        if (block.Start != request.Start || !block.IsPinned)
        {
            (block.Start, block.End, block.IsPinned) = (request.Start, request.Start.AddMinutes(block.Range.Minutes), true);
            Replan(change);
        }

        return null;
    }

    /// <summary>Lets the planner move a block again.</summary>
    public Problem? UnpinBlock(Guid id, Change change)
    {
        if (FindBlock(id) is not (_, { } block))
        {
            return Problem.NotFound;
        }

        if (block.IsPinned)
        {
            block.IsPinned = false;
            Replan(change);
        }

        return null;
    }

    /// <summary>A block did not happen, so its minutes are planned again.</summary>
    public Problem? DiscardBlock(Guid id, Change change)
    {
        if (FindBlock(id) is not ({ } task, { } block))
        {
            return Problem.NotFound;
        }

        if (block.Start > LocalTime(change.At))
        {
            return Problem.Conflict("block_not_started", "This block has not started yet.");
        }

        task.Blocks.Remove(block);
        Replan(change);
        return null;
    }

    private TaskItem? FindTask(Guid id) => Tasks.Find(task => task.Id == id);

    /// <summary>Blocks of a completed task are its history and stay as they are.</summary>
    private (TaskItem? Task, PlanBlock? Block) FindBlock(Guid id) => Tasks
        .Where(task => task.CompletedAt is null)
        .SelectMany(task => task.Blocks, (task, block) => ((TaskItem?)task, (PlanBlock?)block))
        .FirstOrDefault(found => found.Item2!.Id == id);

    private static Problem? DeadlineProblem(DateOnly deadline, DateTime now)
    {
        var today = DateOnly.FromDateTime(now);

        return deadline < today || deadline > today.AddYears(1)
            ? Problem.Invalid("deadline_out_of_range", "The deadline must be between today and a year from now.")
            : null;
    }
}
