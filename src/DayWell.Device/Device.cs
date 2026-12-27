using System.Runtime.InteropServices.JavaScript;
using System.Runtime.Versioning;
using System.Text.Json;
using DayWell.Core.Common;
using DayWell.Core.Devices;

[assembly: SupportedOSPlatform("browser")]

namespace DayWell.Device;

/// <summary>The calendar as the pages of the apps see it. It lives in a web worker, and everything passes this door as text.</summary>
internal static partial class Device
{
    private static OfflineCalendar _calendar = OfflineCalendar.Empty(TimeZones.Default, TimeProvider.System);

    /// <summary>Starts with an empty calendar.</summary>
    [JSExport]
    internal static void Create(string timeZone) =>
        _calendar = OfflineCalendar.Empty(TimeZones.Exists(timeZone) ? timeZone : TimeZones.Default, TimeProvider.System);

    /// <summary>Goes on with a calendar that was saved.</summary>
    [JSExport]
    internal static void Open(string saved) => _calendar = OfflineCalendar.Open(saved, TimeProvider.System);

    [JSExport]
    internal static string Save() => _calendar.Save();

    /// <summary>Answers a request with JSON: the status, the body and whether there is something new to save.</summary>
    [JSExport]
    internal static string Handle(string method, string path, string? body)
    {
        var (reply, hasChanged) = _calendar.Handle(new Request(method, path, body is null ? null : JsonElement.Parse(body)));

        return $$"""{"status":{{reply.Status}},"hasChanged":{{(hasChanged ? "true" : "false")}},"body":{{reply.Json ?? "null"}}}""";
    }

    [JSExport]
    internal static void Connect() => _calendar.Connect();

    [JSExport]
    internal static int Pending() => _calendar.Pending;

    [JSExport]
    internal static string NextSync() => _calendar.NextSync();

    [JSExport]
    internal static int Merge(string answer) => _calendar.Merge(answer);

    /// <summary>A program needs a beginning, but this one only waits for calls.</summary>
    private static void Main()
    {
    }
}
