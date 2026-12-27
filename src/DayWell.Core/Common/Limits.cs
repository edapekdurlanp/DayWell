using System.ComponentModel.DataAnnotations;

namespace DayWell.Core.Common;

public static class Limits
{
    public const int TitleLength = 120;
    public const int EventsPerUser = 500;
    public const int OpenTasksPerUser = 200;

    /// <summary>Far away from the first and last date .NET knows, so date arithmetic cannot overflow.</summary>
    public static readonly DateOnly FirstDate = new(2000, 1, 1);
    public static readonly DateOnly LastDate = new(2100, 12, 31);

    public static bool Contains(DateOnly date) => date >= FirstDate && date <= LastDate;

    public static bool Contains(DateTime time) => Contains(DateOnly.FromDateTime(time));
}

/// <summary>A date the calendar can show.</summary>
[AttributeUsage(AttributeTargets.Parameter | AttributeTargets.Property)]
public sealed class CalendarDateAttribute() : ValidationAttribute("The date is out of range.")
{
    public override bool IsValid(object? value) => value switch
    {
        null => true,
        DateOnly date => Limits.Contains(date),
        DateTime time => Limits.Contains(time),
        _ => false,
    };
}
