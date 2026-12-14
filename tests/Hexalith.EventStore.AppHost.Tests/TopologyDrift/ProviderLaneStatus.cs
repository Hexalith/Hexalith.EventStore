namespace Hexalith.EventStore.AppHost.Tests.TopologyDrift;

/// <summary>
/// Captures the explicit verification status of a provider, environment, or platform topology lane.
/// </summary>
/// <param name="LaneId">The unique identifier for the lane.</param>
/// <param name="Provider">The Dapr component provider or descriptor surface represented by the lane.</param>
/// <param name="Scope">The execution scope covered by this lane.</param>
/// <param name="State">The explicit verification state; unexecuted lanes must report <see cref="LaneVerificationState.Unproven"/>.</param>
/// <param name="Reason">The concise factual justification for the current state.</param>
/// <param name="OwnerStory">The story or architecture decision that owns full closure of this lane.</param>
public sealed record ProviderLaneStatus(
    string LaneId,
    string Provider,
    string Scope,
    LaneVerificationState State,
    string Reason,
    string OwnerStory);
