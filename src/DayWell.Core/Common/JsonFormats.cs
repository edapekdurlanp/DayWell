using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;
using DayWell.Core.Plans;
using DayWell.Planning;

namespace DayWell.Core.Common;

/// <summary>How requests and answers look as JSON. The server and the installed apps use the same rules.</summary>
public static class JsonFormats
{
    public static void UseCalendarFormats(this JsonSerializerOptions json)
    {
        json.PropertyNamingPolicy = JsonNamingPolicy.CamelCase;
        json.PropertyNameCaseInsensitive = true;
        json.NumberHandling = JsonNumberHandling.Strict;
        json.RespectNullableAnnotations = true;
        json.RespectRequiredConstructorParameters = true;
        json.Converters.Add(ByName<Frequency>());
        json.Converters.Add(ByName<Priority>());
        json.Converters.Add(ByName<ProposalStatus>());
        json.Converters.Add(new LocalDateTimeConverter());
        json.Converters.Add(new TimeOfDayConverter());
    }

    /// <summary>"Repeat.Until" is called "repeat.until" in a request.</summary>
    public static string NameInJson(string path) =>
        string.Join('.', path.Split('.').Select(JsonNamingPolicy.CamelCase.ConvertName));

    private static JsonStringEnumConverter<T> ByName<T>()
        where T : struct, Enum =>
        new(JsonNamingPolicy.CamelCase, allowIntegerValues: false);
}

/// <summary>
/// Wall-clock times travel as "2026-12-29T14:00", without an offset. Anything with an offset is refused,
/// because it would silently change the time the user sees.
/// </summary>
public sealed class LocalDateTimeConverter : JsonConverter<DateTime>
{
    private const string Format = "yyyy-MM-dd'T'HH:mm";

    public override DateTime Read(ref Utf8JsonReader reader, Type type, JsonSerializerOptions options) =>
        DateTime.TryParseExact(reader.GetString(), Format, CultureInfo.InvariantCulture, DateTimeStyles.None, out var time)
            ? time
            : throw new JsonException("Expected a local time such as 2026-12-29T14:00.");

    public override void Write(Utf8JsonWriter writer, DateTime value, JsonSerializerOptions options) =>
        writer.WriteStringValue(value.ToString(Format, CultureInfo.InvariantCulture));
}

/// <summary>Times of day travel as "09:00".</summary>
public sealed class TimeOfDayConverter : JsonConverter<TimeOnly>
{
    private const string Format = "HH:mm";

    public override TimeOnly Read(ref Utf8JsonReader reader, Type type, JsonSerializerOptions options) =>
        TimeOnly.TryParseExact(reader.GetString(), Format, CultureInfo.InvariantCulture, DateTimeStyles.None, out var time)
            ? time
            : throw new JsonException("Expected a time such as 09:00.");

    public override void Write(Utf8JsonWriter writer, TimeOnly value, JsonSerializerOptions options) =>
        writer.WriteStringValue(value.ToString(Format, CultureInfo.InvariantCulture));
}
