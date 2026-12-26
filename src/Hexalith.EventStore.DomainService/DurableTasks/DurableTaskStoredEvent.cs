using System.Text.Json.Serialization;

namespace Hexalith.EventStore.DomainService.DurableTasks;

/// <summary>Represents an immutable persisted aggregate event stored at a dedicated per-sequence key.</summary>
/// <param name="TenantId">The tenant identifier.</param>
/// <param name="Domain">The domain name.</param>
/// <param name="AggregateId">The aggregate identifier.</param>
/// <param name="SequenceNumber">The one-based aggregate stream sequence number.</param>
/// <param name="GlobalPosition">The monotonically allocated global stream position.</param>
/// <param name="EventTypeName">The canonical event type name.</param>
/// <param name="Payload">The serialized event payload bytes.</param>
/// <param name="OccurredAt">The UTC timestamp when the event occurred.</param>
/// <param name="ActorId">The original actor identifier bound to the write.</param>
/// <param name="TaskId">The Durable Task identifier, or empty for non-task events.</param>
/// <param name="StepKey">The canonical Durable Task step key, or empty for non-task events.</param>
/// <param name="RequestSha256">The canonical lowercase SHA-256 request digest, or empty for non-task events.</param>
public sealed record DurableTaskStoredEvent(
    string TenantId,
    string Domain,
    string AggregateId,
    long SequenceNumber,
    long GlobalPosition,
    string EventTypeName,
    byte[] Payload,
    DateTimeOffset OccurredAt,
    string ActorId,
    string TaskId,
    string StepKey,
    string RequestSha256)
{
    /// <summary>Gets the optional correlation identifier recorded for non-task events.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? CorrelationId { get; init; }

    /// <summary>Gets the optional message identifier recorded for non-task events.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? MessageId { get; init; }
}
