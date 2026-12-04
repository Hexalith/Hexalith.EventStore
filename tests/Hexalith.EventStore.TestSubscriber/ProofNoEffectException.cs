using Hexalith.EventStore.Client.Subscriptions;

namespace Hexalith.EventStore.TestSubscriber;

/// <summary>Signals that the private proof handler stopped before its first side effect.</summary>
internal sealed class ProofNoEffectException : Exception, IEventStoreNoEffectDeliveryException;
