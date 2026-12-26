namespace Hexalith.EventStore.DomainService.DurableTasks;

/// <summary>Internal persisted global event-position counter for <see cref="DurableTaskStepCommitStore"/>.</summary>
/// <param name="LastPosition">The highest allocated global position.</param>
internal sealed record DurableTaskGlobalPositionState(long LastPosition);
