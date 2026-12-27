using DayWell.Core.Plans;
using DayWell.Core.Tasks;
using DayWell.Planning;

namespace DayWell.Core;

public sealed partial class UserCalendar
{
    /// <summary>Puts a proposal into use.</summary>
    public Problem? ApplyProposal(Guid id, Change change)
    {
        if (Proposal is not { Status: not ProposalStatus.Applied } proposal || proposal.Id != id)
        {
            return ProposalOutdated;
        }

        // Time went by while the proposal was on the screen, and it would now plan something in the past.
        if (proposal.Moves.Exists(move => move.To < LocalTime(change.At)))
        {
            Replan(change);
            return ProposalOutdated;
        }

        var tasks = OpenTasks;
        proposal.Previous = Snapshot(tasks.SelectMany(InOrder, ToPlannerBlock));
        proposal.Status = ProposalStatus.Applied;
        SetBlocks(tasks, proposal.Blocks.Select(ToPlannerBlock), change);
        Touch(change);
        return null;
    }

    /// <summary>Leaves everything where it is.</summary>
    public Problem? DeclineProposal(Guid id, Change change)
    {
        if (Proposal is not { Status: not ProposalStatus.Applied } proposal || proposal.Id != id)
        {
            return ProposalOutdated;
        }

        proposal.Status = ProposalStatus.Declined;
        Touch(change);
        return null;
    }

    /// <summary>Goes back to the blocks before the proposal was applied.</summary>
    public Problem? UndoProposal(Guid id, Change change)
    {
        if (Proposal is not { Status: ProposalStatus.Applied } proposal || proposal.Id != id)
        {
            return ProposalOutdated;
        }

        SetBlocks(OpenTasks, proposal.Previous.Select(ToPlannerBlock), change);

        // The user has just said no to this plan, so the same question is not asked again.
        Replan(change, ProposalStatus.Declined);
        return null;
    }

    private static Problem ProposalOutdated =>
        Problem.Conflict("proposal_outdated", "The calendar has changed since this proposal was made.");

    /// <summary>
    /// Has to follow every change. Plans what fits without moving anything. If blocks would have to move,
    /// it makes a proposal and leaves the decision to the user.
    /// </summary>
    /// <param name="status">Status of a new proposal.</param>
    private void Replan(Change change, ProposalStatus status = ProposalStatus.Open)
    {
        Touch(change);

        var tasks = OpenTasks;
        var input = PlannerInput(tasks, LocalTime(change.At));

        var filled = Planner.Fill(input);
        SetBlocks(tasks, filled.Blocks, change);

        var plan = Planner.Rearrange(input with { Blocks = filled.Blocks });

        if (plan.Moves.All(move => move.From is null))
        {
            SetBlocks(tasks, plan.Blocks, change);
            Proposal = null;
            return;
        }

        var moves = plan.Moves.Select(move => new ProposedMove(move.TaskId, move.Minutes, move.From, move.To)).ToList();
        var blocks = Snapshot(plan.Blocks);

        // An unrelated change leads to the same moves. The user has already seen those, so the proposal stays valid.
        if (Proposal is { Status: not ProposalStatus.Applied } && Proposal.Moves.SequenceEqual(moves))
        {
            Proposal.Blocks = blocks;
            return;
        }

        Proposal = new PlanProposal { Id = change.NewId(), Status = status, Moves = moves, Blocks = blocks };
    }

    private PlanInput PlannerInput(List<TaskItem> tasks, DateTime now)
    {
        var today = DateOnly.FromDateTime(now);
        var lastDay = tasks.Select(task => task.Deadline).Append(today).Max();

        return new PlanInput(
            now,
            Hours,
            [.. Events.SelectMany(calendarEvent => calendarEvent.Between(today, lastDay)).Select(occurrence => occurrence.Range)],
            [.. tasks.Select((task, order) => new PlanTask(task.Id, task.Minutes, task.Deadline, task.Priority, order))],
            [.. tasks.SelectMany(InOrder, ToPlannerBlock)]);
    }

    private static void SetBlocks(List<TaskItem> tasks, IEnumerable<Block> blocks, Change change)
    {
        var wanted = blocks.ToLookup(block => block.TaskId);

        foreach (var task in tasks)
        {
            var leftOver = InOrder(task).ToList();

            foreach (var block in wanted[task.Id])
            {
                // A block that starts at the same time stays the same block, so its id remains valid for the client.
                if (leftOver.Find(row => row.Start == block.Start && row.IsPinned == block.IsPinned) is { } row)
                {
                    leftOver.Remove(row);
                    row.End = block.End;
                }
                else
                {
                    task.Blocks.Add(new PlanBlock { Id = change.NewId(), Start = block.Start, End = block.End, IsPinned = block.IsPinned });
                }
            }

            task.Blocks.RemoveAll(leftOver.Contains);
        }
    }

    /// <summary>The blocks of a task in an order that does not depend on how they were loaded.</summary>
    private static IOrderedEnumerable<PlanBlock> InOrder(TaskItem task) => task.Blocks.OrderBy(block => block.Start).ThenBy(block => block.Id);

    private static List<ProposedBlock> Snapshot(IEnumerable<Block> blocks) =>
        [.. blocks.Select(block => new ProposedBlock(block.TaskId, block.Start, block.End, block.IsPinned))];

    private static Block ToPlannerBlock(TaskItem task, PlanBlock block) => new(task.Id, block.Start, block.End, block.IsPinned);

    private static Block ToPlannerBlock(ProposedBlock block) => new(block.TaskId, block.Start, block.End, block.IsPinned);
}
