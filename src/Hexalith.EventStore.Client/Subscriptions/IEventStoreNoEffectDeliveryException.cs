namespace Hexalith.EventStore.Client.Subscriptions;

/// <summary>
/// Marker interface for exceptions thrown by an <see cref="IEventStoreDomainEventHandler{TEvent}"/>
/// when the handler proves that no durable or external side effect occurred.
/// </summary>
/// <remarks>
/// <see cref="EventStoreDomainEventProcessor"/> releases the fenced delivery marker on failure only when
/// no earlier handler has completed (<c>completedHandlers == 0</c>), the thrown exception implements this
/// interface, the exception is not an <see cref="OperationCanceledException"/>, and the delivery
/// cancellation token has not been canceled. Because handlers execute in dependency-injection registration
/// order, any handler registered ahead of the throwing handler—including a no-op handler that returns
/// <see cref="Task.CompletedTask"/>—increments <c>completedHandlers</c> and prevents marker release. Hosts
/// relying on confirmed-no-effect redelivery must register the throwing handler first for each subscribed
/// event type.
/// </remarks>
public interface IEventStoreNoEffectDeliveryException;
