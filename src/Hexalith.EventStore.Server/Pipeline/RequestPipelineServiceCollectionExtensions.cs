using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Hexalith.EventStore.Server.Pipeline;

/// <summary>
/// Dependency injection registration extensions for the EventStore request pipeline.
/// </summary>
public static class RequestPipelineServiceCollectionExtensions
{
    /// <summary>
    /// Registers the EventStore <see cref="IRequestDispatcher"/> and optional request handlers and pipeline behaviors.
    /// </summary>
    /// <param name="services">The dependency injection service collection.</param>
    /// <param name="configure">An optional delegate to register handlers and pipeline behaviors.</param>
    /// <returns>The service collection for fluent chaining.</returns>
    public static IServiceCollection AddEventStoreRequestPipeline(
        this IServiceCollection services,
        Action<RequestPipelineBuilder>? configure = null)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.TryAddTransient<IRequestDispatcher, RequestDispatcher>();
        configure?.Invoke(new RequestPipelineBuilder(services));
        return services;
    }
}
