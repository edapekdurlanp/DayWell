using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using DayWell.Api.Common;
using DayWell.Api.Data;
using DayWell.Api.Reminders;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;

namespace DayWell.Api.Calendars;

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

public static class SettingsEndpoints
{
    public static void MapSettings(this IEndpointRouteBuilder api)
    {
        var settings = api.MapGroup("/settings").WithTags("Settings").RequireAuthorization();

        settings.MapGet("", Get).WithSummary("When tasks may be planned");
        settings.MapPut("", Put).WithSummary("Change the planning hours and plan again").ProducesValidationProblem();
    }

    private static async Task<Ok<Settings>> Get(ClaimsPrincipal user, AppDbContext db, CancellationToken cancellation)
    {
        var calendar = await db.Calendars.FindAsync([user.Id()], cancellation) ?? throw new UserGoneException();

        return TypedResults.Ok(new Settings(
            calendar.TimeZoneId,
            calendar.DayStart,
            calendar.DayEnd,
            calendar.BreakStart,
            calendar.BreakEnd,
            calendar.PlanDays.ToNumbers()));
    }

    private static async Task<NoContent> Put(
        Settings settings,
        ClaimsPrincipal user,
        AppDbContext db,
        CalendarWriter calendars,
        ReminderSchedule reminders,
        CancellationToken cancellation)
    {
        await calendars.ChangeAsync(
            user.Id(),
            async calendar =>
            {
                var movesReminders = calendar.TimeZoneId != settings.TimeZone;

                calendar.TimeZoneId = settings.TimeZone;
                calendar.DayStart = settings.DayStart;
                calendar.DayEnd = settings.DayEnd;
                calendar.BreakStart = settings.BreakStart;
                calendar.BreakEnd = settings.BreakEnd;
                calendar.PlanDays = settings.PlanDays.ToWeekdays();

                if (movesReminders)
                {
                    var events = await db.Events
                        .Include(e => e.Exceptions)
                        .Where(e => e.UserId == calendar.UserId && e.ReminderMinutes != null)
                        .ToListAsync(cancellation);

                    foreach (var calendarEvent in events)
                    {
                        await reminders.UpdateAsync(calendarEvent, calendar, cancellation);
                    }
                }

                return true;
            },
            cancellation);

        return TypedResults.NoContent();
    }
}
