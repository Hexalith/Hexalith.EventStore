namespace Hexalith.EventStore.Server.Pipeline;

/// <summary>
/// Defines a terminal handler for a typed EventStore pipeline request.
/// </summary>
/// <typeparam name="TRequest">The request type being handled.</typeparam>
/// <typeparam name="TResponse">The response type returned by the handler.</typeparam>
public interface IRequestHandler<in TRequest, TResponse>
    where TRequest : IRequest<TResponse>
{
    /// <summary>
    /// Handles the specified request.
    /// </summary>
    /// <param name="request">The request to handle.</param>
    /// <param name="cancellationToken">The cancellation token for the operation.</param>
    /// <returns>A task producing the response.</returns>
    Task<TResponse> Handle(TRequest request, CancellationToken cancellationToken);
}
