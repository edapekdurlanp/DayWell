namespace DayWell.Api.Plans;

public enum ProposalStatus
{
    /// <summary>Waiting for an answer.</summary>
    Open,

    /// <summary>The user said "leave it", but can still change their mind.</summary>
    Declined,

    /// <summary>In use. The row stays until the next change so that it can be undone.</summary>
    Applied,
}

/// <summary>
/// A new plan that would move blocks and therefore needs the user's approval. A user has at most one.
/// Any change to the calendar replaces it, so an outdated proposal cannot be applied.
/// </summary>
public sealed class PlanProposal
{
    public Guid Id { get; init; } = Guid.CreateVersion7();

    public required Guid UserId { get; init; }

    public ProposalStatus Status { get; set; }

    public List<ProposedMove> Moves { get; set; } = [];

    /// <summary>All blocks of the open tasks if the proposal is accepted.</summary>
    public List<ProposedBlock> Blocks { get; set; } = [];

    /// <summary>The blocks before the proposal was applied.</summary>
    public List<ProposedBlock> Previous { get; set; } = [];
}

public sealed record ProposedMove(Guid TaskId, int Minutes, DateTime? From, DateTime? To);

public sealed record ProposedBlock(Guid TaskId, DateTime Start, DateTime End, bool IsPinned);
