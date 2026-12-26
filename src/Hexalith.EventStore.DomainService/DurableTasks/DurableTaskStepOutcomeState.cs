using System.Text.Json.Serialization;

namespace Hexalith.EventStore.DomainService.DurableTasks;

/// <summary>Internal immutable persisted outcome state stored at an O(1) key per canonical step.</summary>
/// <param name="TenantId">The target tenant identifier.</param>
/// <param name="Domain">The target domain name.</param>
/// <param name="AggregateId">The target aggregate identifier.</param>
/// <param name="TaskId">The committed Durable Task identifier.</param>
/// <param name="StepNumber">The one-based step number.</param>
/// <param name="StepKey">The canonical step key.</param>
/// <param name="RequestSha256">The canonical lowercase SHA-256 request digest.</param>
/// <param name="ExpectedVersion">The expected pre-commit stream version.</param>
/// <param name="Outcome">The authoritative recorded outcome.</param>
/// <param name="CommittedVersion">The committed stream version, present only when committed.</param>
/// <param name="EventCount">The number of persisted events, positive only when committed.</param>
/// <param name="Receipt">The durable content-free receipt, present only when committed.</param>
/// <param name="FailureReason">The non-sensitive reason when rejected or unresolved.</param>
/// <param name="RecordedAt">The UTC timestamp when the outcome was persisted.</param>
internal sealed record DurableTaskStepOutcomeState(
    string TenantId,
    string Domain,
    string AggregateId,
    string TaskId,
    int StepNumber,
    string StepKey,
    string RequestSha256,
    long ExpectedVersion,
    [property: JsonConverter(typeof(JsonStringEnumConverter<DurableTaskEffectLookup>))] DurableTaskEffectLookup Outcome,
    long? CommittedVersion,
    int EventCount,
    string? Receipt,
    string? FailureReason,
    DateTimeOffset RecordedAt);
