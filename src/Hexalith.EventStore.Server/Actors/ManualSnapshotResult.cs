using System.Runtime.Serialization;

namespace Hexalith.EventStore.Server.Actors;

/// <summary>
/// Internal actor-side result of <see cref="IAggregateActor.CreateManualSnapshotAsync"/>.
/// </summary>
/// <remarks>
/// The EventStore controller derives the deterministic, sequence-scoped operation id from
/// <see cref="SequenceNumber"/> when the outcome is <see cref="ManualSnapshotOutcome.Created"/>
/// or <see cref="ManualSnapshotOutcome.AlreadyCurrent"/>. The actor itself does not own
/// operation-id derivation.
/// </remarks>
/// <param name="Outcome">Classification of the manual snapshot attempt.</param>
/// <param name="SequenceNumber">Stream sequence number at the time of the call (0 when the stream is missing).</param>
/// <param name="SnapshotKey">The state-store snapshot key, when known.</param>
/// <param name="ReasonCode">Safe stable reason code on non-success outcomes; null otherwise.</param>
/// <param name="Message">Safe operator-facing message on non-success outcomes; null otherwise.</param>
[DataContract]
public sealed record ManualSnapshotResult(
    [property: DataMember] ManualSnapshotOutcome Outcome,
    [property: DataMember] long SequenceNumber,
    [property: DataMember] string? SnapshotKey,
    [property: DataMember] string? ReasonCode,
    [property: DataMember] string? Message);
