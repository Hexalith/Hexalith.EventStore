using Hexalith.EventStore.Queries;
using Hexalith.EventStore.Server.Queries;
using Hexalith.EventStore.Server.DomainServices;
using Hexalith.EventStore.ServiceDefaults;
using Hexalith.EventStore.ServiceDefaults.Routing;

using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Http.Resilience;
using Microsoft.Extensions.Options;

namespace Hexalith.EventStore.Extensions;

/// <summary>
/// Registers capability-declared query routing: queries a domain advertises via <c>IDomainQueryHandler</c>
/// (per its operational-index metadata) are dispatched to the domain service's <c>/query</c> endpoint; all
/// other queries use the projection-actor router. Must be called <b>after</b> <c>AddEventStoreServer</c> so
/// the <see cref="HandlerAwareQueryRouter"/> decorator overrides the default <see cref="IQueryRouter"/>.
/// </summary>
public static class DomainQueryRoutingServiceCollectionExtensions {
    /// <summary>
    /// Adds the domain query-handler registry, the DAPR <c>/query</c> invoker, and the handler-aware
    /// <see cref="IQueryRouter"/> decorator.
    /// </summary>
    /// <param name="services">The service collection.</param>
    /// <returns>The service collection for chaining.</returns>
    public static IServiceCollection AddEventStoreDomainQueryRouting(this IServiceCollection services) {
        ArgumentNullException.ThrowIfNull(services);

        _ = services.AddHttpClient(DaprDomainQueryInvoker.HttpClientName)
            .AddEventStoreBoundedInvocationResilience();
        // The named resilience pipeline owns dispatch through headers. Body consumption gets a
        // separate deadline using the same options-derived budget, without retrying the invocation.
        _ = services.AddOptions<HttpStandardResilienceOptions>(DaprDomainQueryInvoker.HttpClientName + "-standard")
            .Configure<IOptions<DomainServiceOptions>>(static (options, domainServices) =>
            {
                TimeSpan timeout = DaprDomainQueryInvoker.GetInvocationTimeout(domainServices.Value);
                options.AttemptTimeout.Timeout = timeout;
                options.TotalRequestTimeout.Timeout = timeout;
                options.CircuitBreaker.SamplingDuration = TimeSpan.FromSeconds(
                    Math.Max(options.CircuitBreaker.SamplingDuration.TotalSeconds, timeout.TotalSeconds * 2));
            });
        services.TryAddSingleton<IDomainQueryHandlerRegistry, DaprDomainQueryHandlerRegistry>();
        services.TryAddTransient<IDomainQueryInvoker>(static provider => new DaprDomainQueryInvoker(
            provider.GetRequiredService<Dapr.Client.DaprClient>(),
            provider.GetRequiredService<IHttpClientFactory>(),
            provider.GetRequiredService<IDomainServiceResolver>(),
            provider.GetRequiredService<ILogger<DaprDomainQueryInvoker>>(),
            provider.GetRequiredService<IRouteCatalogAuthority>(),
            DaprDomainQueryInvoker.GetInvocationTimeout(provider.GetRequiredService<IOptions<DomainServiceOptions>>().Value),
            provider.GetService<TimeProvider>()));

        // Register the concrete projection-actor router and decorate IQueryRouter with the handler-aware
        // router. The factory passes the concrete QueryRouter as the inner router (resolving IQueryRouter
        // here would resolve back to the decorator). Added after AddEventStoreServer's TryAddScoped, so the
        // last IQueryRouter registration — the decorator — wins.
        // AddEventStoreServer owns concrete construction, including source-guard and lifecycle proof.
        _ = services.AddScoped<IQueryRouter>(serviceProvider => new HandlerAwareQueryRouter(
            serviceProvider.GetRequiredService<Hexalith.EventStore.ServiceDefaults.Routing.IRouteCatalogAuthority>(),
            serviceProvider.GetRequiredService<QueryRouter>(),
            serviceProvider.GetRequiredService<IDomainQueryHandlerRegistry>(),
            serviceProvider.GetRequiredService<IDomainQueryInvoker>(),
            serviceProvider.GetRequiredService<ILogger<HandlerAwareQueryRouter>>()));

        return services;
    }
}
