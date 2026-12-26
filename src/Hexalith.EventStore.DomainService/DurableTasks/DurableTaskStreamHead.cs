namespace Hexalith.EventStore.DomainService.DurableTasks;

/// <summary>Represents the current committed head of an aggregate stream managed by <see cref="DurableTaskStepCommitStore"/>.</summary>
/// <param name="TenantId">The tenant identifier.</param>
/// <param name="Domain">The domain name.</param>
/// <param name="AggregateId">The aggregate identifier.</param>
/// <param name="Version">The current stream version (0 when no events exist).</param>
/// <param name="LastGlobalPosition">The global position of the latest committed event (0 when empty).</param>
/// <param name="LastStepKey">The canonical step key of the latest Durable Task commit, or null when absent or non-task.</param>
public sealed record DurableTaskStreamHead(
    string TenantId,
    string Domain,
    string AggregateId,
    long Version,
    long LastGlobalPosition,
    string? LastStepKey);
