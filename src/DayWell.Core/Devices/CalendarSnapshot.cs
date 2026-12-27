using System.ComponentModel.DataAnnotations;
using DayWell.Core.Common;
using DayWell.Core.Events;
using DayWell.Core.Plans;
using DayWell.Core.Tasks;

namespace DayWell.Core.Devices;

/// <summary>A whole calendar as data. An app stores it, gets it from the server and hands it over when its user signs in.</summary>
public sealed record CalendarSnapshot(
    Settings Settings,
    [MaxLength(Limits.EventsPerUser)] IReadOnlyList<EventData> Events,
    [MaxLength(CalendarSnapshot.MaxTasks)] IReadOnlyList<TaskData> Tasks,
    ProposalData? Proposal = null,
    DateTimeOffset? ChangedAt = null)
{
    private const int MaxTasks = 10_000;

    public static CalendarSnapshot Of(UserCalendar calendar) => new(
        calendar.Settings,
        [.. calendar.Events.Select(EventData.Of)],
        [.. calendar.Tasks.Select(TaskData.Of)],
        calendar.Proposal is { } proposal ? ProposalData.Of(proposal) : null,
        calendar.ChangedAt);

    public UserCalendar ToCalendar()
    {
        var calendar = new UserCalendar { TimeZoneId = Settings.TimeZone, Proposal = Proposal?.ToProposal(), ChangedAt = ChangedAt };
        calendar.Set(Settings);
        calendar.Events.AddRange(Events.Select(data => data.ToEvent()));
        calendar.Tasks.AddRange(Tasks.Select(data => data.ToTask()));
        return calendar;
    }
}

public sealed record EventData(Guid Id, EventRequest Event, [MaxLength(EventData.MaxExceptions)] IReadOnlyList<ExceptionData> Exceptions)
{
    private const int MaxExceptions = 1000;

    public static EventData Of(CalendarEvent calendarEvent) => new(
        calendarEvent.Id,
        calendarEvent.Details,
        [.. calendarEvent.Exceptions.Select(ExceptionData.Of)]);

    public CalendarEvent ToEvent()
    {
        var calendarEvent = new CalendarEvent { Id = Id };
        calendarEvent.Set(Event);
        calendarEvent.Exceptions.AddRange(Exceptions.DistinctBy(data => data.Date).Select(data => data.ToException()));
        return calendarEvent;
    }
}

/// <param name="Change">Null if this date is cancelled.</param>
public sealed record ExceptionData([CalendarDate] DateOnly Date, OccurrenceRequest? Change)
{
    public static ExceptionData Of(EventException exception) => new(
        exception.Date,
        exception.IsCancelled ? null : new OccurrenceRequest(exception.Title!, exception.Start!.Value, exception.End!.Value));

    public EventException ToException()
    {
        var exception = new EventException { Date = Date };
        exception.Set(isCancelled: Change is null, Change?.Title.Trim(), Change?.Start, Change?.End);
        return exception;
    }
}

public sealed record TaskData(
    Guid Id,
    TaskRequest Task,
    DateTimeOffset CreatedAt,
    DateTimeOffset? CompletedAt,
    [MaxLength(TaskData.MaxBlocks)] IReadOnlyList<BlockData> Blocks)
{
    private const int MaxBlocks = 1000;

    public static TaskData Of(TaskItem task) => new(
        task.Id,
        new TaskRequest(task.Title, task.Minutes, task.Deadline, task.Priority),
        task.CreatedAt,
        task.CompletedAt,
        [.. task.Blocks.Select(block => new BlockData(block.Id, block.Start, block.End, block.IsPinned))]);

    public TaskItem ToTask()
    {
        var task = new TaskItem { Id = Id, CreatedAt = CreatedAt.ToUniversalTime(), CompletedAt = CompletedAt?.ToUniversalTime() };
        task.Set(Task);
        task.Blocks.AddRange(Blocks.DistinctBy(data => data.Id).Select(data => data.ToBlock()));
        return task;
    }
}

public sealed record BlockData(Guid Id, [CalendarDate] DateTime Start, [CalendarDate] DateTime End, bool IsPinned) : IValidatableObject
{
    public IEnumerable<ValidationResult> Validate(ValidationContext context)
    {
        if (End <= Start || End - Start > TimeSpan.FromMinutes(TaskRequest.MaxMinutes))
        {
            yield return new ValidationResult("A block ends after it starts and is not longer than a task.", [nameof(End)]);
        }
    }

    public PlanBlock ToBlock() => new() { Id = Id, Start = Start, End = End, IsPinned = IsPinned };
}

public sealed record ProposalData(
    Guid Id,
    ProposalStatus Status,
    IReadOnlyList<ProposedMove> Moves,
    IReadOnlyList<ProposedBlock> Blocks,
    IReadOnlyList<ProposedBlock> Previous)
{
    public static ProposalData Of(PlanProposal proposal) =>
        new(proposal.Id, proposal.Status, proposal.Moves, proposal.Blocks, proposal.Previous);

    public PlanProposal ToProposal() =>
        new() { Id = Id, Status = Status, Moves = [.. Moves], Blocks = [.. Blocks], Previous = [.. Previous] };
}
