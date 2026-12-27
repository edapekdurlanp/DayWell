using System.ComponentModel.DataAnnotations;
using DayWell.Core.Common;
using DayWell.Planning;

namespace DayWell.Core.Tasks;

/// <param name="Minutes">How long the task takes, in steps of 15 minutes and up to 40 hours.</param>
/// <param name="Deadline">The last day on which the task may be planned.</param>
public sealed record TaskRequest(
    [Required, StringLength(Limits.TitleLength)] string Title,
    [Range(Planner.GridMinutes, TaskRequest.MaxMinutes)] int Minutes,
    [CalendarDate] DateOnly Deadline,
    Priority Priority = Priority.Normal) : IValidatableObject
{
    public const int MaxMinutes = 40 * 60;

    public IEnumerable<ValidationResult> Validate(ValidationContext context)
    {
        if (Minutes % Planner.GridMinutes != 0)
        {
            yield return new ValidationResult($"The duration must be a multiple of {Planner.GridMinutes} minutes.", [nameof(Minutes)]);
        }
    }
}

/// <param name="UnplacedMinutes">Minutes for which there is no room before the deadline.</param>
/// <param name="NextStart">Start of the block that is under way or comes next. Null when all planned time has passed.</param>
public sealed record TaskResponse(
    Guid Id,
    string Title,
    int Minutes,
    DateOnly Deadline,
    Priority Priority,
    bool IsCompleted,
    int UnplacedMinutes,
    DateTime? NextStart)
{
    /// <summary>How many completed tasks the list of tasks goes on with.</summary>
    public const int CompletedShown = 50;

    /// <summary>The open tasks, the most urgent first, and after them the ones that were completed last.</summary>
    public static IReadOnlyList<TaskResponse> List(IEnumerable<TaskItem> tasks, DateTime now)
    {
        var all = tasks.ToLookup(task => task.CompletedAt is null);

        return
        [
            .. all[true]
                .OrderBy(task => task.Deadline).ThenByDescending(task => task.Priority)
                .ThenBy(task => task.CreatedAt).ThenBy(task => task.Id)
                .Concat(all[false].OrderByDescending(task => task.CompletedAt).ThenBy(task => task.Id).Take(CompletedShown))
                .Select(task => From(task, now)),
        ];
    }

    public static TaskResponse From(TaskItem task, DateTime now)
    {
        var isOpen = task.CompletedAt is null;

        return new TaskResponse(
            task.Id,
            task.Title,
            task.Minutes,
            task.Deadline,
            task.Priority,
            IsCompleted: !isOpen,
            isOpen ? Math.Max(0, task.Minutes - task.Blocks.Sum(block => block.Range.Minutes)) : 0,
            isOpen ? task.Blocks.Where(block => block.End > now).Min(block => (DateTime?)block.Start) : null);
    }
}

public sealed record MoveBlockRequest([CalendarDate] DateTime Start) : IValidatableObject
{
    public IEnumerable<ValidationResult> Validate(ValidationContext context)
    {
        if (Grid.Down(Start) != Start)
        {
            yield return new ValidationResult("Blocks start on a quarter hour.", [nameof(Start)]);
        }
    }
}
