namespace Hexalith.EventStore.Client.Projections;

internal sealed record SharedProjectionJournalEntry(
    string SourceStream,
    long EnvelopePosition,
    string Digest,
    byte[] CanonicalPayload,
    byte[] Checkpoint,
    SharedProjectionMutation[]? Prepared,
    SharedProjectionControlIndexIntent? PreparedControlIndexIntent = null,
    SharedProjectionFailureStatus? Failure = null,
    bool Parked = false,
    SharedProjectionChunkReference? PayloadChunks = null,
    bool PayloadReady = true,
    SharedProjectionChunkReference? PreparedChunks = null,
    bool PreparedReady = true,
    long OwnerSequenceNumber = 0)
{
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public DateTimeOffset? ObservedAt { get; init; }
}
