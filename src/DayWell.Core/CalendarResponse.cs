using DayWell.Core.Common;
using DayWell.Core.Events;
using DayWell.Core.Tasks;
using DayWell.Planning;

namespace DayWell.Core;

public sealed record CalendarResponse(IReadOnlyList<OccurrenceResponse> Events, IReadOnlyList<BlockResponse> Blocks)
{
    /// <summary>A month page shows at most six weeks; this leaves room to load the neighbours with it.</summary>
    private const int MaxDays = 130;

    /// <summary>Whether somebody may ask for the days from..to, both included.</summary>
    public static Problem? Check(DateOnly from, DateOnly to) =>
        !Limits.Contains(from) || !Limits.Contains(to) || to < from || to.DayNumber - from.DayNumber >= MaxDays
            ? Problem.Invalid("invalid_range", $"Ask for 1 to {MaxDays} days between {Limits.FirstDate:O} and {Limits.LastDate:O}.")
            : null;

    /// <summary>What touches the days from..to, in order. More events and blocks than needed do no harm.</summary>
    public static CalendarResponse Between(DateOnly from, DateOnly to, IEnumerable<CalendarEvent> events, IEnumerable<TaskItem> tasks)
    {
        var limits = new TimeRange(from.ToDateTime(TimeOnly.MinValue), to.AddDays(1).ToDateTime(TimeOnly.MinValue));

        return new CalendarResponse(
            [.. events
                .SelectMany(calendarEvent => calendarEvent.Between(from, to))
                .OrderBy(occurrence => occurrence.Start).ThenBy(occurrence => occurrence.Event.Id)
                .Select(occurrence => new OccurrenceResponse(
                    occurrence.Event.Id,
                    occurrence.Date,
                    occurrence.Title,
                    occurrence.Start,
                    occurrence.End,
                    occurrence.Event.Repeats,
                    occurrence.IsChanged))],
            [.. tasks
                .SelectMany(task => task.Blocks, (task, block) => (Task: task, Block: block))
                .Where(item => item.Block.Range.Overlaps(limits))
                .OrderBy(item => item.Block.Start).ThenBy(item => item.Block.Id)
                .Select(item => new BlockResponse(
                    item.Block.Id,
                    item.Task.Id,
                    item.Task.Title,
                    item.Block.Start,
                    item.Block.End,
                    item.Block.IsPinned,
                    item.Task.CompletedAt is not null))]);
    }
}

/// <param name="Date">The date in the series. Together with the event id it names this occurrence, even if it was moved.</param>
public sealed record OccurrenceResponse(
    Guid EventId, DateOnly Date, string Title, DateTime Start, DateTime End, bool Repeats, bool IsChanged);

public sealed record BlockResponse(
    Guid Id, Guid TaskId, string Title, DateTime Start, DateTime End, bool IsPinned, bool IsTaskCompleted);
