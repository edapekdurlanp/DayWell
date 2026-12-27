namespace DayWell.Core.Common;

public static class TimeZones
{
    public const string Default = "Europe/Istanbul";

    public static bool Exists(string? id) => id is not null && TimeZoneInfo.TryFindSystemTimeZoneById(id, out _);

    /// <summary>The moment at which the wall clock in this zone shows <paramref name="local"/>.</summary>
    public static DateTimeOffset ToInstant(this TimeZoneInfo zone, DateTime local)
    {
        // Where clocks jump forward, 02:30 does not exist on that night and means 03:30.
        var existing = zone.IsInvalidTime(local) ? local.AddHours(1) : local;
        return new DateTimeOffset(TimeZoneInfo.ConvertTimeToUtc(existing, zone));
    }
}
