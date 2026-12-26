namespace Hexalith.EventStore.Admin.Abstractions.Models.Storage;

/// <summary>
/// Final outcome returned by an idempotent, resumable Admin storage index rebuild run.
/// </summary>
/// <param name="RunId">The durable run identifier recorded in the rebuild checkpoint.</param>
/// <param name="ResumedFromCheckpoint">Whether this execution resumed from an interrupted checkpoint.</param>
/// <param name="Completed">Whether the rebuild pass finished all eligible families.</param>
/// <param name="RebuiltTenants">Canonical tenant identifiers processed by this rebuild run.</param>
/// <param name="Families">Per-family rebuild outcomes, including unavailable families and repopulation guidance.</param>
/// <param name="GlobalOverview">The rebuilt global storage overview when available.</param>
/// <param name="GlobalSnapshotPolicyCount">The number of policies in the rebuilt global policy index, or <see langword="null"/> when unavailable.</param>
/// <param name="GlobalSnapshotJobCount">The number of jobs in the rebuilt global manual snapshot jobs index, or <see langword="null"/> when unavailable.</param>
public sealed record StorageIndexRebuildResult(
    string RunId,
    bool ResumedFromCheckpoint,
    bool Completed,
    IReadOnlyList<string> RebuiltTenants,
    IReadOnlyList<StorageIndexFamilyRebuildReport> Families,
    StorageOverview? GlobalOverview,
    int? GlobalSnapshotPolicyCount,
    int? GlobalSnapshotJobCount);
