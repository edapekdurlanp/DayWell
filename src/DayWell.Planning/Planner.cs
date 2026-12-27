namespace DayWell.Planning;

/// <summary>
/// Places tasks into free time. The most urgent task goes first: nearest deadline, then higher priority,
/// then the one that was added earlier.
/// </summary>
public static class Planner
{
    /// <summary>Blocks begin on quarter hours.</summary>
    public const int GridMinutes = 15;

    /// <summary>A task may be split, but the planner does not make parts shorter than this.</summary>
    public const int MinPartMinutes = 30;

    /// <summary>
    /// Places missing minutes into free time and leaves every existing block where it is,
    /// even if an event now covers it.
    /// </summary>
    public static Plan Fill(PlanInput input)
    {
        var draft = new Draft(input);
        return draft.ToPlan(draft.Fill());
    }

    /// <summary>
    /// Solves conflicts while moving as little as possible. If a task still does not fit before its deadline,
    /// less urgent tasks give their time to it, starting with the least urgent one.
    /// </summary>
    public static Plan Rearrange(PlanInput input)
    {
        var draft = new Draft(input);
        var layout = Improve(draft, draft.Planned);

        // Room made for one task can help another. Go on until nothing gets better,
        // otherwise the user would accept a plan and be offered the next one right away.
        for (var next = Improve(draft, layout); draft.IsBetter(next, layout); next = Improve(draft, layout))
        {
            layout = next;
        }

        return draft.ToPlan(layout);
    }

    private static Layout Improve(Draft draft, Layout current)
    {
        var yielding = new HashSet<TaskState>();
        var best = draft.SolveConflicts(current, yielding);

        foreach (var task in draft.MostUrgentFirst.Reverse())
        {
            if (best.IsComplete)
            {
                break;
            }

            yielding.Add(task);
            var candidate = draft.SolveConflicts(current, yielding);

            if (draft.IsBetter(candidate, best))
            {
                best = candidate;
            }
        }

        return best;
    }
}
