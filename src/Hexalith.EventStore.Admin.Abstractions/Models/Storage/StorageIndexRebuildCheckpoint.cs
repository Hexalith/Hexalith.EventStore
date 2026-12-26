namespace Hexalith.EventStore.Admin.Abstractions.Models.Storage;

/// <summary>
/// Durable checkpoint persisted in DAPR state so an interrupted storage index rebuild can resume idempotently.
/// </summary>
/// <param name="RunId">The unique identifier for the rebuild run.</param>
/// <param name="StartedAtUtc">When the run started.</param>
/// <param name="UpdatedAtUtc">When the checkpoint was last updated.</param>
/// <param name="TargetTenants">Sorted canonical tenant identifiers covered by the run.</param>
/// <param name="TargetStreams">Sorted canonical stream seeds covered by the run.</param>
/// <param name="CompletedActivityTenants">Tenants whose versioned activity/overview/hot-stream/stream-count keys have been durably committed.</param>
/// <param name="GlobalActivityCompleted">Whether the versioned global activity/overview/hot-stream/stream-count keys have been durably committed.</param>
/// <param name="CompletedPolicyTenants">Tenants whose versioned snapshot policy step has been processed.</param>
/// <param name="GlobalPoliciesCompleted">Whether the versioned global snapshot policy step has been processed.</param>
/// <param name="CompletedSnapshotJobTenants">Tenants whose versioned manual snapshot jobs step has been processed.</param>
/// <param name="GlobalSnapshotJobsCompleted">Whether the versioned global manual snapshot jobs step has been processed.</param>
/// <param name="Completed">Whether the entire rebuild run has completed.</param>
public sealed record StorageIndexRebuildCheckpoint(
    string RunId,
    DateTimeOffset StartedAtUtc,
    DateTimeOffset UpdatedAtUtc,
    IReadOnlyList<string> TargetTenants,
    IReadOnlyList<StorageRebuildStreamSeed> TargetStreams,
    IReadOnlyList<string> CompletedActivityTenants,
    bool GlobalActivityCompleted,
    IReadOnlyList<string> CompletedPolicyTenants,
    bool GlobalPoliciesCompleted,
    IReadOnlyList<string> CompletedSnapshotJobTenants,
    bool GlobalSnapshotJobsCompleted,
    bool Completed);
