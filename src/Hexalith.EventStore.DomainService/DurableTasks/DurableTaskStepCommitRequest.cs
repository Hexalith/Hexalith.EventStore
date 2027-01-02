using System.Text.Json.Serialization;

namespace Hexalith.EventStore.DomainService.DurableTasks;

/// <summary>Encapsulates a fenced, expected-version Durable Task step commit submission.</summary>
/// <param name="Target">The aggregate stream targeted by the step.</param>
/// <param name="Step">The canonical Durable Task step identity and lease generation.</param>
/// <param name="LeaseOwner">The active worker lease owner identity.</param>
/// <param name="ExpectedVersion">The expected current aggregate stream version before this commit.</param>
/// <param name="Events">The non-empty ordered events to append atomically.</param>
/// <param name="Receipt">The durable content-free receipt recorded on commit.</param>
public sealed record DurableTaskStepCommitRequest(
    DurableTaskAggregateTarget Target,
    DurableTaskEffectStep Step,
    string LeaseOwner,
    long ExpectedVersion,
    IReadOnlyList<DurableTaskStepEvent> Events,
    string Receipt)
{
    /// <summary>Gets a value indicating whether an expected-version mismatch persists an immutable <see cref="DurableTaskEffectLookup.Rejected"/> step outcome.</summary>
    /// <remarks>Defaults to <see langword="true"/> for admission-bound steps. Set to <see langword="false"/> for dynamic-head post-commit steps so a concurrent version advance returns <see cref="DurableTaskEffectLookup.Absent"/> with failure reason <c>concurrent_version_mismatch</c> without poisoning the step outcome key.</remarks>
    public bool RejectOnVersionMismatch { get; init; } = true;

    /// <summary>Gets the optional authenticated worker identity bound to the active lease. Required when the persisted lease is worker-bound.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? WorkerId { get; init; }
}
