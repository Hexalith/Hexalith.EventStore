namespace Hexalith.EventStore.DomainService.DurableTasks;

/// <summary>Represents a single domain event submitted as part of a Durable Task step commit.</summary>
/// <param name="EventTypeName">The canonical event type name.</param>
/// <param name="Payload">The serialized event payload bytes.</param>
/// <param name="OccurredAt">The UTC timestamp when the event occurred.</param>
public sealed record DurableTaskStepEvent(string EventTypeName, byte[] Payload, DateTimeOffset OccurredAt);
