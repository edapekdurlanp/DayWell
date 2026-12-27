using System.Text.Json.Serialization;

namespace DayWell.Core;

/// <summary>Why a request was not carried out. The code never changes; the title is for people reading the response.</summary>
/// <param name="Status">The HTTP status that goes with it.</param>
/// <param name="Errors">What is wrong with which part of the request.</param>
public sealed record Problem(
    int Status,
    string Code,
    string Title,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] IReadOnlyDictionary<string, string[]>? Errors = null)
{
    public static readonly Problem NotFound = new(404, "not_found", "There is no such item in your calendar.");

    public static Problem Invalid(string code, string title) => new(400, code, title);

    public static Problem Conflict(string code, string title) => new(409, code, title);

    public static Problem LimitReached(string title) => Conflict("limit_reached", title);
}

/// <summary>Either the answer to a request or the reason why there is none.</summary>
public readonly record struct Outcome<T>(T? Value, Problem? Problem)
    where T : class
{
    public static implicit operator Outcome<T>(T value) => new(value, null);

    public static implicit operator Outcome<T>(Problem problem) => new(null, problem);
}
