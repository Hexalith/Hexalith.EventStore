namespace Hexalith.EventStore.DomainService.DurableTasks;

/// <summary>Internal persisted stream-head state stored at an O(1) key per aggregate stream.</summary>
/// <param name="TenantId">The tenant identifier.</param>
/// <param name="Domain">The domain name.</param>
/// <param name="AggregateId">The aggregate identifier.</param>
/// <param name="Version">The current stream version.</param>
/// <param name="LastGlobalPosition">The latest allocated global position in this stream.</param>
/// <param name="LastStepKey">The canonical step key of the latest Durable Task commit, if any.</param>
internal sealed record DurableTaskStreamHeadState(
    string TenantId,
    string Domain,
    string AggregateId,
    long Version,
    long LastGlobalPosition,
    string? LastStepKey);
