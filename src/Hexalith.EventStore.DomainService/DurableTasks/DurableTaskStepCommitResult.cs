using System.Text.Json.Serialization;

namespace Hexalith.EventStore.DomainService.DurableTasks;

/// <summary>The authoritative four-state outcome of a Durable Task step lookup, submission, or rejection.</summary>
/// <param name="Outcome">The authoritative step outcome (<c>Committed</c>, <c>Absent</c>, <c>Rejected</c>, or <c>Unresolved</c>).</param>
/// <param name="CommittedVersion">The aggregate stream version produced by the step when committed.</param>
/// <param name="EventCount">The number of events persisted when committed.</param>
/// <param name="Receipt">The durable content-free receipt when committed.</param>
/// <param name="FailureReason">The non-sensitive reason when rejected or unresolved.</param>
public sealed record DurableTaskStepCommitResult(
    [property: JsonConverter(typeof(JsonStringEnumConverter<DurableTaskEffectLookup>))] DurableTaskEffectLookup Outcome,
    long? CommittedVersion = null,
    int EventCount = 0,
    string? Receipt = null,
    string? FailureReason = null);
