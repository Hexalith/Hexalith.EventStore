namespace Hexalith.EventStore.AppHost.Tests.TopologyDrift;

/// <summary>
/// Represents the canonical typed topology projection extracted from a single authoritative or observed source.
/// </summary>
/// <param name="SourceName">The canonical source identifier (for example <c>apphost-run</c>, <c>candidate-5.16-5.17</c>).</param>
/// <param name="ProfileId">The profile identifier associated with this projection.</param>
/// <param name="Posture">The conflict-guard, recovery/init posture, and bound SDK/runtime/component versions.</param>
/// <param name="Workloads">The normalized workload entries projected from this source.</param>
/// <param name="Components">The normalized Dapr component entries projected from this source.</param>
/// <param name="AclRules">The normalized Dapr service-invocation ACL operation rules projected from this source.</param>
/// <param name="Subscriptions">The normalized Dapr pub/sub subscription entries projected from this source.</param>
/// <param name="ResiliencyTargets">The normalized Dapr resiliency target entries projected from this source.</param>
/// <param name="LaneStatuses">The explicit verification states for every relevant local, production, and provider lane.</param>
/// <param name="SourceFileDigests">Repository-relative input file paths mapped to lowercase hex SHA-256 digests.</param>
public sealed record TopologyProjection(
    string SourceName,
    string ProfileId,
    ConflictGuardPosture Posture,
    IReadOnlyList<WorkloadTopologyEntry> Workloads,
    IReadOnlyList<ComponentTopologyEntry> Components,
    IReadOnlyList<AclRuleTopologyEntry> AclRules,
    IReadOnlyList<SubscriptionTopologyEntry> Subscriptions,
    IReadOnlyList<ResiliencyTargetTopologyEntry> ResiliencyTargets,
    IReadOnlyList<ProviderLaneStatus> LaneStatuses,
    IReadOnlyDictionary<string, string> SourceFileDigests);
