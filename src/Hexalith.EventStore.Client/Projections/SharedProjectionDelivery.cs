namespace Hexalith.EventStore.Client.Projections;

/// <summary>One source position, its canonical payload, and its consumer checkpoint.</summary>
public sealed record SharedProjectionDelivery(
    string SourceStream,
    long EnvelopePosition,
    byte[] CanonicalPayload,
    byte[] Checkpoint,
    SharedProjectionControlIndexIntent? ControlIndexIntent = null,
    long OwnerSequenceNumber = 0)
{
    // Only the dispatcher can bind a verified prefix. Neither field is part of the original delivery digest.
    internal long VerifiedHeadPosition { get; init; }

    /// <summary>Gets the durable observation time of a verified admission for deterministic catch-up and chunk replay.</summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public DateTimeOffset? ObservedAt { get; internal init; }
}
