namespace Hexalith.EventStore.Server.Pipeline;

/// <summary>
/// Represents an asynchronous continuation invoking the next behavior or terminal handler in the EventStore request pipeline.
/// </summary>
/// <typeparam name="TResponse">The response type returned by the pipeline.</typeparam>
/// <param name="cancellationToken">An optional cancellation token forwarded to the next pipeline stage.</param>
/// <returns>A task producing the pipeline response.</returns>
public delegate Task<TResponse> RequestHandlerDelegate<TResponse>(CancellationToken cancellationToken = default);
