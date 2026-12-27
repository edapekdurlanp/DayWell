using DayWell.Core.Common;
using DayWell.Core.Devices;
using DayWell.Core.Events;
using DayWell.Core.Plans;
using DayWell.Core.Tasks;
using DayWell.Planning;

namespace DayWell.Core;

/// <summary>
/// One user's calendar and the rules for changing it. It knows neither the database nor the network,
/// so the server and the installed apps run the same code.
/// </summary>
public sealed partial class UserCalendar
{
    public Guid UserId { get; init; }

    /// <summary>IANA name such as Europe/Istanbul.</summary>
    public required string TimeZoneId { get; set; }

    public TimeOnly DayStart { get; private set; } = new(9, 0);

    /// <summary>00:00 means midnight.</summary>
    public TimeOnly DayEnd { get; private set; } = new(22, 0);

    public TimeOnly? BreakStart { get; private set; } = new(12, 0);

    public TimeOnly? BreakEnd { get; private set; } = new(13, 0);

    public Weekdays PlanDays { get; private set; } = Weekdays.All;

    public List<CalendarEvent> Events { get; } = [];

    public List<TaskItem> Tasks { get; } = [];

    /// <summary>A plan that waits for an answer or can still be undone. There is at most one.</summary>
    public PlanProposal? Proposal { get; internal set; }

    /// <summary>Counts the changes, so an app can tell whether its copy is up to date.</summary>
    public long Version { get; internal set; }

    public DateTimeOffset? ChangedAt { get; internal set; }

    public Settings Settings => new(TimeZoneId, DayStart, DayEnd, BreakStart, BreakEnd, PlanDays.ToNumbers());

    public TimeZoneInfo TimeZone => TimeZoneInfo.FindSystemTimeZoneById(TimeZoneId);

    private PlanningHours Hours => new(DayStart, DayEnd, BreakStart, BreakEnd, PlanDays);

    /// <summary>What the user's wall clock shows at this moment, in whole minutes.</summary>
    public DateTime LocalTime(DateTimeOffset moment)
    {
        var time = TimeZoneInfo.ConvertTime(moment, TimeZone).DateTime;
        return time.AddTicks(-(time.Ticks % TimeSpan.TicksPerMinute));
    }

    /// <summary>
    /// Time does not run backwards in a calendar. An app may report today what was done in it yesterday. That counts as done
    /// after the last change the server knows, or it would plan again what has already passed.
    /// </summary>
    public Change NewChange(Guid id, DateTimeOffset at) => new(id, at < ChangedAt ? ChangedAt.Value : at);

    public Problem? ChangeSettings(Settings settings, Change change)
    {
        if (Set(settings))
        {
            Replan(change);
        }

        return null;
    }

    /// <summary>
    /// Takes over what somebody entered in an app before signing in. Into a calendar that is still empty, the settings
    /// come along.
    /// </summary>
    public Problem? Import(CalendarSnapshot other, Change change)
    {
        var events = other.Events.DistinctBy(data => data.Id).Where(data => FindEvent(data.Id) is null).ToList();
        var tasks = other.Tasks.DistinctBy(data => data.Id).Where(data => FindTask(data.Id) is null).ToList();

        // Both calendars may be full. Going over the limit once is better than losing one of them.
        if (Events.Count + events.Count > 2 * Limits.EventsPerUser
            || OpenTasks.Count + tasks.Count(data => data.CompletedAt is null) > 2 * Limits.OpenTasksPerUser)
        {
            return Problem.LimitReached("There is not enough room for a second calendar.");
        }

        if (Events.Count == 0 && Tasks.Count == 0)
        {
            Set(other.Settings);
        }

        Events.AddRange(events.Select(data => data.ToEvent()));
        Tasks.AddRange(tasks.Select(data => data.ToTask()));
        Replan(change);
        return null;
    }

    /// <summary>Returns whether anything is different now.</summary>
    internal bool Set(Settings settings)
    {
        var before = (TimeZoneId, Hours);

        TimeZoneId = settings.TimeZone;
        DayStart = settings.DayStart;
        DayEnd = settings.DayEnd;
        BreakStart = settings.BreakStart;
        BreakEnd = settings.BreakEnd;
        PlanDays = settings.PlanDays.ToWeekdays();

        return before != (TimeZoneId, Hours);
    }

    private void Touch(Change change)
    {
        Version++;
        ChangedAt = change.At;
    }
}
