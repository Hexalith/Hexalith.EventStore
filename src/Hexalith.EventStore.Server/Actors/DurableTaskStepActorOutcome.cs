using System.Runtime.Serialization;
using System.Text.Json.Serialization;

using Hexalith.EventStore.DomainService.DurableTasks;

namespace Hexalith.EventStore.Server.Actors;

/// <summary>Authoritative aggregate-actor outcome for a Durable Task step lookup or submission.</summary>
/// <param name="Outcome">The four-state step outcome (<c>Committed</c>, <c>Absent</c>, <c>Rejected</c>, or <c>Unresolved</c>).</param>
/// <param name="CommittedVersion">The aggregate stream version produced by the step when committed.</param>
/// <param name="EventCount">The number of domain events committed by the step.</param>
/// <param name="Receipt">The durable content-free step receipt when committed.</param>
/// <param name="FailureReason">The non-sensitive failure reason when rejected or unresolved.</param>
[DataContract]
public sealed record DurableTaskStepActorOutcome(
    [property: DataMember, JsonConverter(typeof(JsonStringEnumConverter<DurableTaskEffectLookup>))] DurableTaskEffectLookup Outcome,
    [property: DataMember] long? CommittedVersion = null,
    [property: DataMember] int EventCount = 0,
    [property: DataMember] string? Receipt = null,
    [property: DataMember] string? FailureReason = null);
