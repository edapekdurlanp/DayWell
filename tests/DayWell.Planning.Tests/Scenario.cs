using System.Globalization;

namespace DayWell.Planning.Tests;

/// <summary>
/// Builds planner input from short texts like "04 13:00" (4 January 2027, a Monday) and prints plans the same way.
/// </summary>
internal sealed class Scenario(string now)
{
    private readonly List<TimeRange> _busy = [];
    private readonly List<(string Name, PlanTask Task)> _tasks = [];
    private readonly List<Block> _blocks = [];

    public PlanningHours Hours { get; set; } =
        new(new TimeOnly(9, 0), new TimeOnly(22, 0), new TimeOnly(12, 0), new TimeOnly(13, 0), Weekdays.All);

    public Scenario Event(string start, string end)
    {
        _busy.Add(new TimeRange(At(start), At(end)));
        return this;
    }

    public Scenario Task(string name, int minutes, int dueDay, Priority priority = Priority.Normal)
    {
        _tasks.Add((name, new PlanTask(Guid.NewGuid(), minutes, new DateOnly(2027, 1, dueDay), priority, _tasks.Count)));
        return this;
    }

    public Scenario Block(string name, string start, string end, bool pinned = false)
    {
        _blocks.Add(new Block(_tasks.Single(t => t.Name == name).Task.Id, At(start), At(end), pinned));
        return this;
    }

    public Plan Fill() => Planner.Fill(Input);

    public Plan Rearrange() => Planner.Rearrange(Input);

    public string[] Blocks(Plan plan) =>
        [.. plan.Blocks.OrderBy(b => b.Start).Select(b => $"{Name(b.TaskId)} {b.Start:dd HH:mm}-{b.End:HH:mm}{(b.IsPinned ? " pinned" : "")}")];

    public string[] Moves(Plan plan) =>
        [.. plan.Moves.Select(m => $"{Name(m.TaskId)} {m.Minutes}: {Text(m.From)} -> {Text(m.To)}")];

    public string[] Unplaced(Plan plan) =>
        [.. _tasks.Where(t => plan.Unplaced.ContainsKey(t.Task.Id)).Select(t => $"{t.Name} {plan.Unplaced[t.Task.Id]}")];

    private PlanInput Input => new(At(now), Hours, _busy, [.. _tasks.Select(t => t.Task)], _blocks);

    private string Name(Guid id) => _tasks.Single(t => t.Task.Id == id).Name;

    private static string Text(DateTime? time) => time?.ToString("dd HH:mm") ?? "none";

    private static DateTime At(string text) =>
        DateTime.ParseExact($"2027-01-{text}", "yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture);
}
