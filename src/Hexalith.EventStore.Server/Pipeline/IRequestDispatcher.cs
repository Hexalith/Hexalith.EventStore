namespace Hexalith.EventStore.Server.Pipeline;

/// <summary>
/// Dispatches typed requests through registered EventStore pipeline behaviors to their terminal request handler.
/// </summary>
public interface IRequestDispatcher
{
    /// <summary>
    /// Sends a typed request through the configured pipeline behaviors and terminal handler.
    /// </summary>
    /// <typeparam name="TResponse">The response type returned by the request handler.</typeparam>
    /// <param name="request">The request to dispatch.</param>
    /// <param name="cancellationToken">The cancellation token for the operation.</param>
    /// <returns>A task producing the handler response.</returns>
    Task<TResponse> SendAsync<TResponse>(IRequest<TResponse> request, CancellationToken cancellationToken = default);
}
