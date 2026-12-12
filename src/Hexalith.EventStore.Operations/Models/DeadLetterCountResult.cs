namespace Hexalith.EventStore.Operations.Models;

/// <summary>
/// Represents a bounded open-backlog summary returned by the drain actor.
/// </summary>
/// <param name="TotalCount">The total matching open item count.</param>
public sealed record DeadLetterCountResult(int TotalCount)
{
    /// <summary>Gets the first observed failure among the authorized open entries.</summary>
    public DateTimeOffset? OldestFailureAt { get; init; }
}
