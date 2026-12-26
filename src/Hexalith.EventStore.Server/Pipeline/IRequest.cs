namespace Hexalith.EventStore.Server.Pipeline;

/// <summary>
/// Marker interface representing a typed request dispatched through the EventStore request pipeline.
/// </summary>
/// <typeparam name="TResponse">The response type returned when the request is handled.</typeparam>
public interface IRequest<out TResponse>;
