using Microsoft.Extensions.DependencyInjection;

namespace Hexalith.EventStore.Server.Pipeline;

/// <summary>
/// Strongly typed pipeline execution wrapper for a specific request and response pair.
/// </summary>
/// <typeparam name="TRequest">The concrete request type.</typeparam>
/// <typeparam name="TResponse">The response type.</typeparam>
internal sealed class RequestHandlerWrapperImpl<TRequest, TResponse> : RequestHandlerWrapper<TResponse>
    where TRequest : IRequest<TResponse>
{
    /// <inheritdoc />
    public override Task<TResponse> HandleAsync(
        IRequest<TResponse> request,
        IServiceProvider serviceProvider,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(serviceProvider);

        var typedRequest = (TRequest)request;

        RequestHandlerDelegate<TResponse> pipeline = ct =>
        {
            IRequestHandler<TRequest, TResponse> handler =
                serviceProvider.GetService<IRequestHandler<TRequest, TResponse>>()
                ?? throw new InvalidOperationException(
                    $"No request handler is registered for request type '{typeof(TRequest).FullName}' and response type '{typeof(TResponse).FullName}'.");

            return handler.Handle(typedRequest, ct == default ? cancellationToken : ct);
        };

        IEnumerable<IPipelineBehavior<TRequest, TResponse>> behaviors =
            serviceProvider.GetServices<IPipelineBehavior<TRequest, TResponse>>();

        // Wrap from innermost to outermost so behaviors execute in exact registration order.
        foreach (IPipelineBehavior<TRequest, TResponse> behavior in behaviors.Reverse())
        {
            RequestHandlerDelegate<TResponse> next = pipeline;
            IPipelineBehavior<TRequest, TResponse> current = behavior;
            pipeline = ct =>
            {
                CancellationToken effectiveToken = ct == default ? cancellationToken : ct;
                return current.Handle(
                    typedRequest,
                    nextCt => next(nextCt == default ? effectiveToken : nextCt),
                    effectiveToken);
            };
        }

        return pipeline(cancellationToken);
    }
}
