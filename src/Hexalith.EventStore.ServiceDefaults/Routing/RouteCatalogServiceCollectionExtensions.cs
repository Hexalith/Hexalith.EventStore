using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

using Hexalith.EventStore.ServiceDefaults.Authentication;

namespace Hexalith.EventStore.ServiceDefaults.Routing;

/// <summary>Common fail-closed runtime catalog wiring for gateway, domain and generated hosts.</summary>
public static class RouteCatalogServiceCollectionExtensions
{
    /// <summary>Registers the composition owner's independent observation of actual loaded host inputs.</summary>
    public static IServiceCollection AddEventStoreRouteCatalogObservation(this IServiceCollection services,
        Func<IServiceProvider, CancellationToken, Task<RouteCatalogHostObservation>> observe)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(observe);
        services.AddSingleton<IRouteCatalogHostObserver>(provider => new ObservedRouteCatalogHost(async token =>
        {
            var ownerOptions = provider.GetRequiredService<Microsoft.Extensions.Options.IOptions<RouteCatalogHostOptions>>().Value;
            ownerOptions.ActorStateOwnerBoundary?.RequireUnchanged(ownerOptions.DevelopmentActorStateOwners);
            var actual = await observe(provider, token).ConfigureAwait(false);
            var coordinates = provider.GetRequiredService<IRouteCatalogStateStore>().Coordinates
                ?? throw new RouteCatalogUnavailableException("The authority state store has no independently selected coordinates.", RouteCatalogRefusalReason.Configuration);
            return actual with { AuthorityCoordinates = coordinates };
        },
        getChangeToken: () => CreateHostObservationChangeToken(provider)));
        return services;
    }

    private static Microsoft.Extensions.Primitives.IChangeToken? CreateHostObservationChangeToken(IServiceProvider provider)
    {
        List<Microsoft.Extensions.Primitives.IChangeToken> tokens = [];
        if (provider.GetService<IConfiguration>() is { } configuration)
        {
            tokens.Add(configuration.GetReloadToken());
        }

        if (provider.GetService<TechnicalHttpRouteCatalogReceiver>()?.GetChangeToken() is { } receiverToken)
        {
            tokens.Add(receiverToken);
        }

        foreach (Microsoft.AspNetCore.Routing.EndpointDataSource source in provider.GetServices<Microsoft.AspNetCore.Routing.EndpointDataSource>())
        {
            tokens.Add(source.GetChangeToken());
        }

        return tokens.Count switch
        {
            0 => null,
            1 => tokens[0],
            _ => new Microsoft.Extensions.Primitives.CompositeChangeToken(tokens),
        };
    }

    /// <summary>Registers shared Dapr activation without inferring activation from declarations or configuration.</summary>
    public static IServiceCollection AddEventStoreRouteCatalog(this IServiceCollection services, IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);
        if (services.Any(d => d.ServiceType == typeof(RouteCatalogRegistration))) return services;
        services.AddSingleton<RouteCatalogRegistration>();
        if (TechnicalHttpRouteCatalogReceiver.IsEnabled(configuration)) services.TryAddSingleton<TechnicalHttpRouteCatalogReceiver>();
        services.TryAddSingleton<IConfiguration>(configuration);
        services.AddOptions<RouteCatalogHostOptions>().Bind(configuration.GetSection("EventStore:RouteCatalog"));
        if (configuration.GetSection("EventStore:RouteCatalog:DevelopmentActorStateOwners").GetChildren().Any())
        {
            var boundary = new DevelopmentActorStateOwnerBoundary(configuration);
            services.Configure<RouteCatalogHostOptions>(options => options.ActorStateOwnerBoundary = boundary);
        }
        services.AddHttpClient("route-catalog-state");
        services.TryAddEnumerable(ServiceDescriptor.Singleton<Microsoft.Extensions.Http.IHttpMessageHandlerBuilderFilter, RouteCatalogStateHttpClientFilter>());
        services.TryAddSingleton<IRouteCatalogStateStore, DaprRouteCatalogStateStore>();
        services.TryAddSingleton<IRouteCatalogTrustValidator, DevelopmentRouteCatalogTrustValidator>();
        services.TryAddSingleton<IRouteCatalogAuthority>(provider =>
        {
            var authority = new RouteCatalogAuthority(
                provider.GetRequiredService<IRouteCatalogStateStore>(), provider.GetRequiredService<IRouteCatalogTrustValidator>(),
                provider.GetRequiredService<Microsoft.Extensions.Options.IOptions<RouteCatalogHostOptions>>(),
                provider.GetService<IRouteCatalogHostObserver>(), provider.GetService<IRouteCatalogQuiescenceVerifier>(),
                OptionalAuthorityLogger(provider), provider.GetService<Microsoft.Extensions.Hosting.IHostEnvironment>());
            provider.GetService<TechnicalHttpRouteCatalogReceiver>()?.AttachPrivateImageOwner(authority);
            return authority;
        });
        services.TryAddSingleton<RouteCatalogInvocationScope>();
        services.TryAddScoped<GeneratedRouteCatalogFilter>();
        // Run before ApiController's ModelStateInvalidFilter (Order = -2000) so scope and reserved-tenant preflight take precedence.
        services.Configure<Microsoft.AspNetCore.Mvc.MvcOptions>(mvc => mvc.Filters.AddService<GeneratedRouteCatalogFilter>(-2001));
        services.AddAuthentication()
            .AddEventStoreSidecarChannelScheme()
            .AddEventStoreWorkloadScheme(RouteCatalogEndpointExtensions.WorkloadScheme, "Authentication:RouteCatalogWorkload");
        services.AddEventStoreWorkloadPolicies(RouteCatalogEndpointExtensions.WorkloadScheme,
            [Hexalith.EventStore.Contracts.Authorization.EventStoreOperationIdentifiers.RouteCatalogRead,
             Hexalith.EventStore.Contracts.Authorization.EventStoreOperationIdentifiers.RouteCatalogActivate]);
        services.AddHealthChecks().AddCheck<RouteCatalogReadinessCheck>("route-catalog", tags: ["ready"]);
        return services;
    }

    private static Microsoft.Extensions.Logging.ILogger<RouteCatalogAuthority>? OptionalAuthorityLogger(IServiceProvider provider)
    {
        try { return provider.GetService<Microsoft.Extensions.Logging.ILogger<RouteCatalogAuthority>>(); }
        catch { return null; }
    }
}
