using System.ComponentModel.DataAnnotations;
using DayWell.Api.Common;
using DayWell.Planning;

namespace DayWell.Api.Tasks;

/// <param name="Minutes">How long the task takes, in steps of 15 minutes and up to 40 hours.</param>
/// <param name="Deadline">The last day on which the task may be planned.</param>
public sealed record TaskRequest(
    [Required, StringLength(Limits.TitleLength)] string Title,
    [Range(Planner.GridMinutes, 40 * 60)] int Minutes,
    [CalendarDate] DateOnly Deadline,
    Priority Priority = Priority.Normal) : IValidatableObject
{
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
    DateTime? NextStart);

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
