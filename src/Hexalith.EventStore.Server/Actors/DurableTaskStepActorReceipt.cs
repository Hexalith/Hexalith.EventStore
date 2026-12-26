using System.Runtime.Serialization;
using System.Text.Json.Serialization;

using Hexalith.EventStore.DomainService.DurableTasks;

namespace Hexalith.EventStore.Server.Actors;

/// <summary>Persisted actor-scoped receipt recording the immutable outcome of one canonical Durable Task step.</summary>
/// <param name="TenantId">The aggregate tenant identifier.</param>
/// <param name="Domain">The aggregate domain name.</param>
/// <param name="AggregateId">The aggregate identifier.</param>
/// <param name="TaskId">The committed Durable Task identifier.</param>
/// <param name="StepNumber">The one-based Durable Task step number.</param>
/// <param name="StepKey">The canonical step key.</param>
/// <param name="ExpectedVersion">The expected pre-commit stream version.</param>
/// <param name="RequestSha256">The canonical lowercase SHA-256 request digest.</param>
/// <param name="Outcome">The authoritative step outcome.</param>
/// <param name="CommittedVersion">The resulting stream version when committed.</param>
/// <param name="EventCount">The number of persisted events when committed.</param>
/// <param name="Receipt">The durable content-free receipt when committed.</param>
/// <param name="FailureReason">The non-sensitive failure reason when rejected or unresolved.</param>
/// <param name="RecordedAt">The UTC instant when the receipt was recorded.</param>
[DataContract]
internal sealed record DurableTaskStepActorReceipt(
    [property: DataMember] string TenantId,
    [property: DataMember] string Domain,
    [property: DataMember] string AggregateId,
    [property: DataMember] string TaskId,
    [property: DataMember] int StepNumber,
    [property: DataMember] string StepKey,
    [property: DataMember] long ExpectedVersion,
    [property: DataMember] string RequestSha256,
    [property: DataMember, JsonConverter(typeof(JsonStringEnumConverter<DurableTaskEffectLookup>))] DurableTaskEffectLookup Outcome,
    [property: DataMember] long? CommittedVersion,
    [property: DataMember] int EventCount,
    [property: DataMember] string? Receipt,
    [property: DataMember] string? FailureReason,
    [property: DataMember] DateTimeOffset RecordedAt)
{
    /// <summary>Gets the worker lease fence that recorded this receipt.</summary>
    [DataMember(EmitDefaultValue = false)]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public long Fence { get; init; }
}
