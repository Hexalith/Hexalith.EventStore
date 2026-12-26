using System.Collections.Concurrent;

namespace Hexalith.EventStore.Server.Pipeline;

/// <summary>
/// Default EventStore request dispatcher that executes registered <see cref="IPipelineBehavior{TRequest, TResponse}"/>
/// instances in registration order before invoking the resolved <see cref="IRequestHandler{TRequest, TResponse}"/>.
/// </summary>
/// <param name="serviceProvider">The service provider used to resolve behaviors and handlers for the current scope.</param>
public sealed class RequestDispatcher(IServiceProvider serviceProvider) : IRequestDispatcher
{
    private static readonly ConcurrentDictionary<(Type RequestType, Type ResponseType), object> _wrappers = new();
    private readonly IServiceProvider _serviceProvider = serviceProvider ?? throw new ArgumentNullException(nameof(serviceProvider));

    /// <inheritdoc />
    public Task<TResponse> SendAsync<TResponse>(IRequest<TResponse> request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        Type requestType = request.GetType();
        var wrapper = (RequestHandlerWrapper<TResponse>)_wrappers.GetOrAdd(
            (requestType, typeof(TResponse)),
            static key => Activator.CreateInstance(
                typeof(RequestHandlerWrapperImpl<,>).MakeGenericType(key.RequestType, key.ResponseType))
                ?? throw new InvalidOperationException(
                    $"Could not create request pipeline wrapper for '{key.RequestType.FullName}'."));

        return wrapper.HandleAsync(request, _serviceProvider, cancellationToken);
    }
}
