using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;
using DayWell.Core.Common;
using DayWell.Core.Events;
using DayWell.Core.Plans;
using DayWell.Core.Tasks;

namespace DayWell.Core.Devices;

/// <summary>Reads and writes JSON with code made at compile time. The apps have no room for the general way.</summary>
[JsonSourceGenerationOptions(GenerationMode = JsonSourceGenerationMode.Metadata)]
[JsonSerializable(typeof(Settings))]
[JsonSerializable(typeof(CalendarResponse))]
[JsonSerializable(typeof(EventRequest))]
[JsonSerializable(typeof(EventResponse))]
[JsonSerializable(typeof(OccurrenceRequest))]
[JsonSerializable(typeof(TaskRequest))]
[JsonSerializable(typeof(TaskResponse))]
[JsonSerializable(typeof(IReadOnlyList<TaskResponse>))]
[JsonSerializable(typeof(MoveBlockRequest))]
[JsonSerializable(typeof(CurrentProposalResponse))]
[JsonSerializable(typeof(CalendarSnapshot))]
[JsonSerializable(typeof(Problem))]
[JsonSerializable(typeof(SyncRequest))]
[JsonSerializable(typeof(SyncResponse))]
[JsonSerializable(typeof(OfflineCalendar.State))]
internal sealed partial class CalendarJson : JsonSerializerContext
{
    private static readonly CalendarJson Instance = new(Formats());

    public static string Write<T>(T value) => JsonSerializer.Serialize(value, TypeInfo<T>());

    public static JsonElement WriteElement<T>(T value) => JsonSerializer.SerializeToElement(value, TypeInfo<T>());

    /// <summary>Throws a <see cref="JsonException"/> if the text does not describe a <typeparamref name="T"/>.</summary>
    public static T Read<T>(string json) => JsonSerializer.Deserialize(json, TypeInfo<T>()) ?? throw new JsonException();

    public static T Read<T>(JsonElement json) => json.Deserialize(TypeInfo<T>()) ?? throw new JsonException();

    private static JsonTypeInfo<T> TypeInfo<T>() => (JsonTypeInfo<T>)Instance.GetTypeInfo(typeof(T))!;

    private static JsonSerializerOptions Formats()
    {
        var options = new JsonSerializerOptions();
        options.UseCalendarFormats();
        return options;
    }
}
