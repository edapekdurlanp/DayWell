using Microsoft.AspNetCore.Http.HttpResults;

namespace DayWell.Api.Common;

/// <summary>Errors a client can react to. The code never changes; the title is for people reading the response.</summary>
public static class Problems
{
    public static ProblemHttpResult NotFound() =>
        Problem(StatusCodes.Status404NotFound, "not_found", "There is no such item in your calendar.");

    public static ProblemHttpResult LimitReached(string title) =>
        Problem(StatusCodes.Status409Conflict, "limit_reached", title);

    public static ProblemHttpResult Conflict(string code, string title) =>
        Problem(StatusCodes.Status409Conflict, code, title);

    public static ProblemHttpResult Unauthorized(string code, string title) =>
        Problem(StatusCodes.Status401Unauthorized, code, title);

    public static ProblemHttpResult Invalid(string code, string title) =>
        Problem(StatusCodes.Status400BadRequest, code, title);

    private static ProblemHttpResult Problem(int status, string code, string title) =>
        TypedResults.Problem(statusCode: status, title: title, extensions: new Dictionary<string, object?> { ["code"] = code });
}
