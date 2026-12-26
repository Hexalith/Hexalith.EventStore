namespace Hexalith.EventStore.Server.Pipeline;

/// <summary>
/// Defines a pipeline behavior that wraps execution of an EventStore request handler.
/// </summary>
/// <typeparam name="TRequest">The request type entering the pipeline.</typeparam>
/// <typeparam name="TResponse">The response type returned by the pipeline.</typeparam>
public interface IPipelineBehavior<in TRequest, TResponse>
    where TRequest : notnull
{
    /// <summary>
    /// Executes behavior logic around the next stage in the request pipeline.
    /// </summary>
    /// <param name="request">The incoming request.</param>
    /// <param name="next">The awaitable continuation for the next behavior or terminal handler.</param>
    /// <param name="cancellationToken">The cancellation token for the operation.</param>
    /// <returns>A task producing the response.</returns>
    Task<TResponse> Handle(
        TRequest request,
        RequestHandlerDelegate<TResponse> next,
        CancellationToken cancellationToken);
}
