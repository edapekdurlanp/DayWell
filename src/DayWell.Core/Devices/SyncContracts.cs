using System.Text.Json;

namespace DayWell.Core.Devices;

/// <param name="Version">Which version of the calendar the app got last. Null if it has none yet.</param>
/// <param name="Operations">What the server does not know yet, in the order in which it happened.</param>
public sealed record SyncRequest(long? Version, IReadOnlyList<Operation> Operations)
{
    public const int MaxOperations = 50;
}

/// <summary>A request to the REST API that the app has already carried out in its own copy of the calendar.</summary>
/// <param name="Number">Counts up in every app, so the server recognizes what it has done before.</param>
/// <param name="Id">Becomes the id of what the request adds.</param>
/// <param name="Status">What the app answered.</param>
public sealed record Operation(long Number, Guid Id, DateTimeOffset At, string Method, string Path, JsonElement? Body, int Status);

/// <param name="LastOperation">The server has dealt with everything up to this number.</param>
/// <param name="Calendar">Null if the app has the latest version already.</param>
/// <param name="Rejected">Operations that worked in the app but are not possible any more, because the calendar has changed elsewhere.</param>
public sealed record SyncResponse(long Version, long LastOperation, CalendarSnapshot? Calendar, IReadOnlyList<long> Rejected);
