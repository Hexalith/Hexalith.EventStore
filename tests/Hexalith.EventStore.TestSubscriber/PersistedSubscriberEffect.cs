namespace Hexalith.EventStore.TestSubscriber;

/// <summary>Durable proof of every invocation of the non-idempotent test handler for one message.</summary>
internal sealed record PersistedSubscriberEffect(string AggregateId, int HandlerCalls, DateTimeOffset ReceivedAt);
