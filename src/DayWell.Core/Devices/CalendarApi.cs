using System.Text.Json;
using DayWell.Core.Events;
using DayWell.Core.Plans;
using DayWell.Core.Tasks;

namespace DayWell.Core.Devices;

/// <param name="Path">Without the "/api" in front, for example "/tasks".</param>
public sealed record Request(string Method, string Path, JsonElement? Body = null);

/// <param name="Json">Null if there is nothing to say.</param>
public sealed record Reply(int Status, string? Json = null)
{
    public bool IsSuccess => Status < 400;
}

/// <summary>
/// The REST API for one calendar without HTTP: the same addresses, the same JSON and the same answers.
/// The apps use it to work without a connection, and the server to repeat what has been done in them.
/// </summary>
public static class CalendarApi
{
    private static readonly Problem Unreadable = Problem.Invalid("invalid_request", "The request cannot be read.");

    public static Reply Handle(UserCalendar calendar, Request request, Change change)
    {
        var (path, query) = request.Path.Split('?', 2) is [var before, var after] ? (before, after) : (request.Path, "");

        // Ids and dates are recognized first, so the patterns below can ask for them.
        object[] parts = [.. path.Split('/', StringSplitOptions.RemoveEmptyEntries).Select(Recognize)];

        return (request.Method, parts) switch
        {
            ("GET", ["calendar"]) => Calendar(calendar, query),

            ("GET", ["settings"]) => Ok(calendar.Settings),
            ("PUT", ["settings"]) => With<Settings>(request, settings => Done(calendar.ChangeSettings(settings, change))),

            ("POST", ["events"]) => With<EventRequest>(request, details => Created(calendar.AddEvent(details, change))),
            ("GET", ["events", Guid id]) => calendar.Events.Find(calendarEvent => calendarEvent.Id == id) is { } found
                ? Ok(EventResponse.From(found))
                : Refused(Problem.NotFound),
            ("PUT", ["events", Guid id]) => With<EventRequest>(request, details => Done(calendar.ChangeEvent(id, details, change))),
            ("DELETE", ["events", Guid id]) => Done(calendar.RemoveEvent(id, change)),
            ("PUT", ["events", Guid id, "occurrences", DateOnly date]) =>
                With<OccurrenceRequest>(request, details => Done(calendar.ChangeOccurrence(id, date, details, change))),
            ("DELETE", ["events", Guid id, "occurrences", DateOnly date]) => Done(calendar.CancelOccurrence(id, date, change)),

            ("GET", ["tasks"]) => Ok(TaskResponse.List(calendar.Tasks, calendar.LocalTime(change.At))),
            ("POST", ["tasks"]) => With<TaskRequest>(request, details => Created(calendar.AddTask(details, change))),
            ("PUT", ["tasks", Guid id]) => With<TaskRequest>(request, details => Done(calendar.ChangeTask(id, details, change))),
            ("DELETE", ["tasks", Guid id]) => Done(calendar.RemoveTask(id, change)),
            ("PUT", ["tasks", Guid id, "completion"]) => Done(calendar.CompleteTask(id, change)),
            ("DELETE", ["tasks", Guid id, "completion"]) => Done(calendar.ReopenTask(id, change)),

            ("PUT", ["blocks", Guid id]) => With<MoveBlockRequest>(request, details => Done(calendar.MoveBlock(id, details, change))),
            ("DELETE", ["blocks", Guid id, "pin"]) => Done(calendar.UnpinBlock(id, change)),
            ("DELETE", ["blocks", Guid id]) => Done(calendar.DiscardBlock(id, change)),

            ("GET", ["proposal"]) => Ok(CurrentProposalResponse.From(calendar.Proposal, calendar.Tasks)),
            ("POST", ["proposal", Guid id, "apply"]) => Done(calendar.ApplyProposal(id, change)),
            ("POST", ["proposal", Guid id, "decline"]) => Done(calendar.DeclineProposal(id, change)),
            ("POST", ["proposal", Guid id, "undo"]) => Done(calendar.UndoProposal(id, change)),

            // Only for apps: what was entered before signing in.
            ("POST", ["import"]) => With<CalendarSnapshot>(request, other => Done(calendar.Import(other, change))),

            _ => Refused(Problem.NotFound),
        };
    }

    private static object Recognize(string part) =>
        Guid.TryParse(part, out var id) ? id
        : DateOnly.TryParseExact(part, "O", out var date) ? date
        : part;

    private static Reply Calendar(UserCalendar calendar, string query)
    {
        var limits = query.Split('&')
            .Select(pair => pair.Split('=', 2))
            .Where(pair => pair.Length == 2 && Recognize(pair[1]) is DateOnly)
            .ToLookup(pair => pair[0], pair => (DateOnly)Recognize(pair[1]));

        if (limits["from"].ToArray() is not [var from] || limits["to"].ToArray() is not [var to])
        {
            return Refused(Unreadable);
        }

        return CalendarResponse.Check(from, to) is { } problem
            ? Refused(problem)
            : Ok(CalendarResponse.Between(from, to, calendar.Events, calendar.Tasks));
    }

    private static Reply With<T>(Request request, Func<T, Reply> handle)
        where T : class
    {
        T details;

        try
        {
            details = CalendarJson.Read<T>(request.Body ?? default);
        }
        catch (Exception exception) when (exception is JsonException or InvalidOperationException)
        {
            return Refused(Unreadable);
        }

        return RequestValidation.Check(details) is { } errors
            ? Refused(Problem.Invalid("invalid_request", "The request has errors.") with { Errors = errors })
            : handle(details);
    }

    private static Reply Ok<T>(T answer) => new(200, CalendarJson.Write(answer));

    private static Reply Created<T>(Outcome<T> outcome)
        where T : class =>
        outcome.Value is { } added ? new Reply(201, CalendarJson.Write(added)) : Refused(outcome.Problem!);

    private static Reply Done(Problem? problem) => problem is null ? new Reply(204) : Refused(problem);

    private static Reply Refused(Problem problem) => new(problem.Status, CalendarJson.Write(problem));
}
