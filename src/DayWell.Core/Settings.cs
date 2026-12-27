using System.ComponentModel.DataAnnotations;
using DayWell.Core.Common;

namespace DayWell.Core;

/// <param name="DayEnd">00:00 means midnight.</param>
/// <param name="PlanDays">Days on which tasks may be planned, 1 is Monday.</param>
public sealed record Settings(
    [Required, StringLength(64)] string TimeZone,
    TimeOnly DayStart,
    TimeOnly DayEnd,
    TimeOnly? BreakStart,
    TimeOnly? BreakEnd,
    [Required, MinLength(1), MaxLength(7)] int[] PlanDays) : IValidatableObject
{
    public IEnumerable<ValidationResult> Validate(ValidationContext context)
    {
        if (!TimeZones.Exists(TimeZone))
        {
            yield return new ValidationResult("This time zone is unknown.", [nameof(TimeZone)]);
        }

        if (DayEnd != TimeOnly.MinValue && DayEnd <= DayStart)
        {
            yield return new ValidationResult("The day must end after it starts.", [nameof(DayEnd)]);
        }

        if (BreakStart.HasValue != BreakEnd.HasValue || BreakEnd <= BreakStart)
        {
            yield return new ValidationResult("A break needs a start and a later end.", [nameof(BreakEnd)]);
        }

        if (PlanDays is not null && !WeekdayNumbers.AreValid(PlanDays))
        {
            yield return new ValidationResult("Weekdays are numbers from 1 to 7.", [nameof(PlanDays)]);
        }
    }
}
