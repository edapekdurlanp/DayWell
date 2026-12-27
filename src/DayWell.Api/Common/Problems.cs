using DayWell.Core;
using Microsoft.AspNetCore.Http.HttpResults;

namespace DayWell.Api.Common;

/// <summary>Turns what the calendar or an account objects to into an HTTP response.</summary>
public static class Problems
{
    public static ProblemHttpResult ToResult(this Problem problem) => TypedResults.Problem(
        statusCode: problem.Status, title: problem.Title, extensions: new Dictionary<string, object?> { ["code"] = problem.Code });

    /// <summary>For changes that have nothing to answer if they work.</summary>
    public static Results<NoContent, ProblemHttpResult> OrNoContent(this Problem? problem) =>
        problem is null ? TypedResults.NoContent() : problem.ToResult();

    public static ProblemHttpResult Conflict(string code, string title) => Problem.Conflict(code, title).ToResult();

    public static ProblemHttpResult Unauthorized(string code, string title) =>
        new Problem(StatusCodes.Status401Unauthorized, code, title).ToResult();

    public static ProblemHttpResult Invalid(string code, string title) => Problem.Invalid(code, title).ToResult();
}
