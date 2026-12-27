using System.Security.Claims;
using DayWell.Api.Common;
using DayWell.Api.Data;
using DayWell.Core;
using Microsoft.AspNetCore.Http.HttpResults;

namespace DayWell.Api.Calendars;

public static class SettingsEndpoints
{
    public static void MapSettings(this IEndpointRouteBuilder api)
    {
        var settings = api.MapGroup("/settings").WithTags("Settings").RequireAuthorization();

        settings.MapGet("", Get).WithSummary("When tasks may be planned");
        settings.MapPut("", Put).WithSummary("Change the planning hours and plan again").ProducesValidationProblem();
    }

    private static async Task<Ok<Settings>> Get(ClaimsPrincipal user, AppDbContext db, CancellationToken cancellation) =>
        TypedResults.Ok((await db.Calendars.FindAsync([user.Id()], cancellation) ?? throw new UserGoneException()).Settings);

    private static async Task<Results<NoContent, ProblemHttpResult>> Put(
        Settings settings, ClaimsPrincipal user, CalendarWriter calendars, CancellationToken cancellation) =>
        (await calendars.ChangeAsync(user.Id(), (calendar, change) => calendar.ChangeSettings(settings, change), cancellation))
        .OrNoContent();
}
