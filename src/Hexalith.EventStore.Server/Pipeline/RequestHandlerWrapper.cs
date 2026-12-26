namespace Hexalith.EventStore.Server.Pipeline;

/// <summary>
/// Non-generic-request base wrapper that executes a strongly typed EventStore request pipeline.
/// </summary>
/// <typeparam name="TResponse">The response type produced by the pipeline.</typeparam>
internal abstract class RequestHandlerWrapper<TResponse>
{
    /// <summary>
    /// Dispatches the request through resolved behaviors and its terminal handler.
    /// </summary>
    /// <param name="request">The request instance.</param>
    /// <param name="serviceProvider">The scoped service provider.</param>
    /// <param name="cancellationToken">The cancellation token for the operation.</param>
    /// <returns>A task producing the response.</returns>
    public abstract Task<TResponse> HandleAsync(
        IRequest<TResponse> request,
        IServiceProvider serviceProvider,
        CancellationToken cancellationToken);
}
