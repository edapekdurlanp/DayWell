using DayWell.Core.Tasks;

namespace DayWell.Core.Plans;

/// <param name="Blocks">The whole plan if the proposal is accepted, for a preview.</param>
public sealed record ProposalResponse(
    Guid Id, ProposalStatus Status, IReadOnlyList<MoveResponse> Moves, IReadOnlyList<ProposedBlockResponse> Blocks);

/// <param name="From">Null when these minutes were not planned before.</param>
/// <param name="To">Null when there is no room left for them.</param>
public sealed record MoveResponse(Guid TaskId, string Title, int Minutes, DateTime? From, DateTime? To);

public sealed record ProposedBlockResponse(Guid TaskId, string Title, DateTime Start, DateTime End, bool IsPinned);

/// <summary>Wrapped, because "no proposal" is a normal answer and not an error.</summary>
public sealed record CurrentProposalResponse(ProposalResponse? Proposal)
{
    public static CurrentProposalResponse From(PlanProposal? proposal, IEnumerable<TaskItem> tasks)
    {
        if (proposal is null)
        {
            return new CurrentProposalResponse((ProposalResponse?)null);
        }

        var titles = tasks.ToDictionary(task => task.Id, task => task.Title);

        return new CurrentProposalResponse(new ProposalResponse(
            proposal.Id,
            proposal.Status,
            [.. proposal.Moves.Select(move => new MoveResponse(move.TaskId, titles[move.TaskId], move.Minutes, move.From, move.To))],
            [.. proposal.Blocks.Select(block => new ProposedBlockResponse(block.TaskId, titles[block.TaskId], block.Start, block.End, block.IsPinned))]));
    }
}
