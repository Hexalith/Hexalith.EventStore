using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Hexalith.EventStore.Server.Pipeline;

/// <summary>
/// Configures request handlers and pipeline behaviors for the EventStore request pipeline.
/// </summary>
/// <param name="services">The dependency injection service collection.</param>
public sealed class RequestPipelineBuilder(IServiceCollection services)
{
    private readonly IServiceCollection _services = services ?? throw new ArgumentNullException(nameof(services));

    /// <summary>
    /// Registers an open-generic pipeline behavior executed for every matching request type in registration order.
    /// </summary>
    /// <param name="openBehaviorType">An open generic class implementing <see cref="IPipelineBehavior{TRequest, TResponse}"/>.</param>
    /// <param name="lifetime">The service lifetime for the behavior registration.</param>
    /// <returns>This builder for fluent chaining.</returns>
    public RequestPipelineBuilder AddOpenBehavior(Type openBehaviorType, ServiceLifetime lifetime = ServiceLifetime.Transient)
    {
        ArgumentNullException.ThrowIfNull(openBehaviorType);

        if (!openBehaviorType.IsClass
            || openBehaviorType.IsAbstract
            || !openBehaviorType.IsGenericTypeDefinition)
        {
            throw new ArgumentException(
                $"Type '{openBehaviorType.FullName}' must be a non-abstract open generic class implementing IPipelineBehavior<TRequest, TResponse>.",
                nameof(openBehaviorType));
        }

        Type[] typeArguments = openBehaviorType.GetGenericArguments();
        bool implementsMatchingBehavior = typeArguments.Length == 2
            && openBehaviorType.GetInterfaces().Any(i =>
                i.IsGenericType
                && i.GetGenericTypeDefinition() == typeof(IPipelineBehavior<,>)
                && i.GetGenericArguments()[0] == typeArguments[0]
                && i.GetGenericArguments()[1] == typeArguments[1]);

        if (!implementsMatchingBehavior)
        {
            throw new ArgumentException(
                $"Type '{openBehaviorType.FullName}' must have two generic type parameters matching IPipelineBehavior<TRequest, TResponse>.",
                nameof(openBehaviorType));
        }

        _services.Add(ServiceDescriptor.Describe(typeof(IPipelineBehavior<,>), openBehaviorType, lifetime));
        return this;
    }

    /// <summary>
    /// Registers a closed-generic pipeline behavior executed for the specified request and response types in registration order.
    /// </summary>
    /// <typeparam name="TRequest">The request type handled by the behavior.</typeparam>
    /// <typeparam name="TResponse">The response type returned by the behavior.</typeparam>
    /// <typeparam name="TBehavior">The concrete pipeline behavior implementation.</typeparam>
    /// <param name="lifetime">The service lifetime for the behavior registration.</param>
    /// <returns>This builder for fluent chaining.</returns>
    public RequestPipelineBuilder AddBehavior<TRequest, TResponse, TBehavior>(ServiceLifetime lifetime = ServiceLifetime.Transient)
        where TRequest : notnull
        where TBehavior : class, IPipelineBehavior<TRequest, TResponse>
    {
        _services.Add(ServiceDescriptor.Describe(
            typeof(IPipelineBehavior<TRequest, TResponse>),
            typeof(TBehavior),
            lifetime));
        return this;
    }

    /// <summary>
    /// Registers a default request handler for the specified request and response types if no handler is already registered.
    /// </summary>
    /// <typeparam name="TRequest">The request type.</typeparam>
    /// <typeparam name="TResponse">The response type.</typeparam>
    /// <typeparam name="THandler">The concrete request handler implementation.</typeparam>
    /// <param name="lifetime">The service lifetime for the handler registration.</param>
    /// <returns>This builder for fluent chaining.</returns>
    public RequestPipelineBuilder AddRequestHandler<TRequest, TResponse, THandler>(ServiceLifetime lifetime = ServiceLifetime.Transient)
        where TRequest : IRequest<TResponse>
        where THandler : class, IRequestHandler<TRequest, TResponse>
    {
        _services.TryAdd(ServiceDescriptor.Describe(
            typeof(IRequestHandler<TRequest, TResponse>),
            typeof(THandler),
            lifetime));
        return this;
    }
}
