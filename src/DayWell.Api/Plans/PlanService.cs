using DayWell.Api.Calendars;
using DayWell.Api.Data;
using DayWell.Api.Events;
using DayWell.Api.Tasks;
using DayWell.Planning;
using Microsoft.EntityFrameworkCore;

namespace DayWell.Api.Plans;

/// <summary>Runs the planner on the user's data and stores what comes out. The calendar must be locked.</summary>
public sealed class PlanService(AppDbContext db, TimeProvider clock)
{
    /// <summary>
    /// Plans what fits without moving anything. If blocks would have to move, stores a proposal
    /// and leaves the decision to the user.
    /// </summary>
    /// <param name="status">Status of a new proposal. Undoing a plan must not ask the same question again.</param>
    public async Task ReplanAsync(UserCalendar calendar, CancellationToken cancellation, ProposalStatus status = ProposalStatus.Open)
    {
        var tasks = await OpenTasksAsync(calendar, cancellation);
        var input = await InputAsync(calendar, tasks, cancellation);

        var filled = Planner.Fill(input);
        SetBlocks(tasks, filled.Blocks);

        var plan = Planner.Rearrange(input with { Blocks = filled.Blocks });
        var current = await db.Proposals.SingleOrDefaultAsync(proposal => proposal.UserId == calendar.UserId, cancellation);

        if (plan.Moves.All(move => move.From is null))
        {
            SetBlocks(tasks, plan.Blocks);

            if (current is not null)
            {
                db.Proposals.Remove(current);
            }

            return;
        }

        var moves = plan.Moves.Select(move => new ProposedMove(move.TaskId, move.Minutes, move.From, move.To)).ToList();
        var blocks = Snapshot(plan.Blocks);

        // An unrelated change leads to the same moves. The user has already seen those, so the proposal stays valid.
        if (current is { Status: not ProposalStatus.Applied } && current.Moves.SequenceEqual(moves))
        {
            current.Blocks = blocks;
            return;
        }

        if (current is not null)
        {
            db.Proposals.Remove(current);
            await db.SaveChangesAsync(cancellation);
        }

        db.Proposals.Add(new PlanProposal { UserId = calendar.UserId, Status = status, Moves = moves, Blocks = blocks });
    }

    /// <summary>Puts a proposal into use. Returns false if it is outdated.</summary>
    public async Task<bool> ApplyAsync(UserCalendar calendar, Guid proposalId, CancellationToken cancellation)
    {
        var proposal = await FindAsync(calendar, proposalId, cancellation);

        if (proposal is null or { Status: ProposalStatus.Applied })
        {
            return false;
        }

        // Time went by while the proposal was on the screen, and it would now plan something in the past.
        if (proposal.Moves.Any(move => move.To < calendar.Now(clock)))
        {
            await ReplanAsync(calendar, cancellation);
            return false;
        }

        var tasks = await OpenTasksAsync(calendar, cancellation);
        proposal.Previous = Snapshot(tasks.SelectMany(task => task.Blocks).Select(ToPlannerBlock));
        proposal.Status = ProposalStatus.Applied;
        SetBlocks(tasks, proposal.Blocks.Select(block => new Block(block.TaskId, block.Start, block.End, block.IsPinned)));
        return true;
    }

    /// <summary>Leaves everything where it is. Returns false if the proposal is outdated.</summary>
    public async Task<bool> DeclineAsync(UserCalendar calendar, Guid proposalId, CancellationToken cancellation)
    {
        var proposal = await FindAsync(calendar, proposalId, cancellation);

        if (proposal is null or { Status: ProposalStatus.Applied })
        {
            return false;
        }

        proposal.Status = ProposalStatus.Declined;
        return true;
    }

    /// <summary>Goes back to the blocks before the proposal was applied. Returns false if the calendar has changed since.</summary>
    public async Task<bool> UndoAsync(UserCalendar calendar, Guid proposalId, CancellationToken cancellation)
    {
        var proposal = await FindAsync(calendar, proposalId, cancellation);

        if (proposal is not { Status: ProposalStatus.Applied })
        {
            return false;
        }

        var tasks = await OpenTasksAsync(calendar, cancellation);
        SetBlocks(tasks, proposal.Previous.Select(block => new Block(block.TaskId, block.Start, block.End, block.IsPinned)));
        await db.SaveChangesAsync(cancellation);
        await ReplanAsync(calendar, cancellation, ProposalStatus.Declined);
        return true;
    }

    private Task<PlanProposal?> FindAsync(UserCalendar calendar, Guid id, CancellationToken cancellation) =>
        db.Proposals.SingleOrDefaultAsync(proposal => proposal.UserId == calendar.UserId && proposal.Id == id, cancellation);

    private Task<List<TaskItem>> OpenTasksAsync(UserCalendar calendar, CancellationToken cancellation) =>
        db.Tasks
            .Include(task => task.Blocks)
            .Where(task => task.UserId == calendar.UserId && task.CompletedAt == null)
            .OrderBy(task => task.CreatedAt)
            .ToListAsync(cancellation);

    private async Task<PlanInput> InputAsync(UserCalendar calendar, List<TaskItem> tasks, CancellationToken cancellation)
    {
        var now = calendar.Now(clock);
        var today = DateOnly.FromDateTime(now);
        var lastDay = tasks.Select(task => task.Deadline).Append(today).Max();
        var events = await db.Events.Touching(calendar.UserId, today, lastDay).ToListAsync(cancellation);

        return new PlanInput(
            now,
            calendar.Hours,
            [.. events.SelectMany(e => e.Between(today, lastDay)).Select(occurrence => occurrence.Range)],
            [.. tasks.Select((task, order) => new PlanTask(task.Id, task.Minutes, task.Deadline, task.Priority, order))],
            [.. tasks.SelectMany(task => task.Blocks).Select(ToPlannerBlock)]);
    }

    private static void SetBlocks(IEnumerable<TaskItem> tasks, IEnumerable<Block> blocks)
    {
        var wanted = blocks.ToLookup(block => block.TaskId);

        foreach (var task in tasks)
        {
            var leftOver = task.Blocks.ToList();

            foreach (var block in wanted[task.Id])
            {
                // A block that starts at the same time keeps its row, so its id stays valid for the client.
                if (leftOver.Find(row => row.Start == block.Start && row.IsPinned == block.IsPinned) is { } row)
                {
                    leftOver.Remove(row);
                    row.End = block.End;
                }
                else
                {
                    task.Blocks.Add(new PlanBlock { TaskId = task.Id, Start = block.Start, End = block.End, IsPinned = block.IsPinned });
                }
            }

            task.Blocks.RemoveAll(leftOver.Contains);
        }
    }

    private static List<ProposedBlock> Snapshot(IEnumerable<Block> blocks) =>
        [.. blocks.Select(block => new ProposedBlock(block.TaskId, block.Start, block.End, block.IsPinned))];

    private static Block ToPlannerBlock(PlanBlock block) => new(block.TaskId, block.Start, block.End, block.IsPinned);
}
