using Hexalith.EventStore.ServiceDefaults.Authentication;
using Hexalith.EventStore.ServiceDefaults.Routing;

using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Hexalith.EventStore.DomainService;

/// <summary>
/// Registers the internal trust boundary of a domain-service host (FR28, AD-10, AD-16, AD-28).
/// </summary>
/// <remarks>
/// <para>
/// Every canonical operational route requires the Dapr application-channel token plus a short-lived workload
/// assertion from the trusted JWT issuer whose caller, audience (this service's Dapr application id), and granted
/// operation match the route. Sidecar-originated deliveries (pub/sub subscriptions, subscription discovery, actor
/// runtime calls) require the application-channel token. Every other endpoint must name an explicit policy; unclassified endpoints are denied.
/// Only <c>/health</c>, <c>/alive</c>, and <c>/ready</c> stay anonymous.
/// </para>
/// <para>
/// Configuration: <c>APP_API_TOKEN</c>, the shared JWT contract under <c>Authentication:JwtBearer</c>, and
/// <c>Authentication:Workload</c> (<c>Audience</c> defaults to <c>EventStore:DomainService:AppId</c>;
/// <c>AllowedCallers</c> defaults to <c>eventstore</c>).
/// </para>
/// <para>
/// The host also receives the outbound workload-assertion issuer (<c>Authentication:WorkloadIssuer</c>, whose
/// <c>Workload</c> defaults to <c>EventStore:DomainService:AppId</c>), used when it submits trusted effects through a
/// client configured with <see cref="EventStoreTrustedEffectSubmissionExtensions.AddEventStoreTrustedEffectWorkloadAssertion"/>.
/// </para>
/// </remarks>
public static class EventStoreDomainServiceSecurityExtensions
{
    /// <summary>Gets the configuration section holding the domain-service workload settings.</summary>
    public const string WorkloadSection = "Authentication:Workload";

    /// <summary>Gets the default workload allowed to call domain-service routes.</summary>
    public const string DefaultCaller = "eventstore";

    /// <summary>Registers the complete receiver security and catalog boundary for a host with custom domain callbacks.</summary>
    /// <param name="services">The host services.</param>
    /// <param name="configuration">The host configuration containing its catalog authority and identity.</param>
    /// <returns>The service collection, preserving existing processor and handler registrations.</returns>
    public static IServiceCollection AddEventStoreDomainServiceSecurity(this IServiceCollection services, IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configuration);
        services.AddEventStoreRouteCatalog(configuration);
        services.TryAddScoped<DomainRouteCatalogFilter>();
        services.TryAddScoped<IDomainRouteCatalogGuard, DomainRouteCatalogGuard>();
        return services.AddEventStoreDomainServiceSecurity();
    }

    /// <summary>
    /// Adds the domain-service trust boundary. Called by <c>AddEventStoreDomainService</c>; idempotent.
    /// </summary>
    /// <param name="services">The service collection.</param>
    /// <returns>The service collection.</returns>
    public static IServiceCollection AddEventStoreDomainServiceSecurity(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);
        if (services.Any(static descriptor => descriptor.ServiceType == typeof(EventStoreDomainServiceEndpointSource)))
        {
            return services;
        }

        _ = services.AddSingleton<EventStoreDomainServiceEndpointSource>();
        _ = services.AddEventStoreHttpHostSecurity();
        _ = services.AddSingleton(new JwtResourceReceiver(EventStoreWorkloadAuthenticationDefaults.WorkloadScheme));
        _ = services.AddEventStoreJwtInventory();
        _ = services
            .AddAuthentication()
            .AddEventStoreWorkloadScheme(
                EventStoreWorkloadAuthenticationDefaults.WorkloadScheme,
                WorkloadSection,
                static (options, serviceProvider) =>
                {
                    if (string.IsNullOrWhiteSpace(options.Audience))
                    {
                        options.Audience = serviceProvider.GetService<IOptions<DomainProjectionIdentityOptions>>()?.Value.AppId;
                    }

                    if (options.AllowedCallers.Count == 0)
                    {
                        options.AllowedCallers.Add(DefaultCaller);
                    }
                })
            .AddEventStoreSidecarChannelScheme();
        _ = services.AddEventStoreWorkloadPolicies(
            EventStoreWorkloadAuthenticationDefaults.WorkloadScheme,
            EventStoreDomainServiceRoutes.Operations);


        // A domain service is itself an internal caller when it submits trusted effects to EventStore: it proves its
        // own workload identity (its Dapr application id) with an assertion from the same trusted issuer.
        _ = services.AddEventStoreWorkloadAssertionIssuer();
        _ = services.AddOptions<WorkloadAssertionIssuerOptions>()
            .PostConfigure<IOptions<DomainProjectionIdentityOptions>>(static (options, identity) =>
            {
                if (string.IsNullOrWhiteSpace(options.Workload))
                {
                    options.Workload = identity.Value.AppId;
                }
            });
        services.TryAddEnumerable(
            ServiceDescriptor.Singleton<IHostedService, EventStoreDomainServiceSecurityStartupValidator>());
        return services;
    }

    /// <summary>Retains canonical policy and POST catalog-guard validation for endpoints changed after startup.</summary>
    internal static WebApplication UseEventStoreDomainServiceEndpointSecurity(this WebApplication app)
    {
        app.UseEventStoreHttpHostSecurity();
        const string marker = "Hexalith.EventStore.DomainService.EndpointSecurity";
        IDictionary<string, object?> properties = ((IApplicationBuilder)app).Properties;
        if (properties.ContainsKey(marker))
        {
            return app;
        }
        properties[marker] = true;
        app.Use(async (context, next) =>
        {
            if (context.GetEndpoint() is { } endpoint)
            {
                RouteOptions? hostRouteOptions = context.RequestServices.GetService<IOptions<RouteOptions>>()?.Value;
                IReadOnlyList<EventStoreDomainServiceRoute> canonicalRoutes =
                    EventStoreDomainServiceRouteMatcher.GetEffectiveCanonicalRoutes(context, endpoint, hostRouteOptions);
                bool canonicalPostWithoutGuard = canonicalRoutes.Count > 0
                    && (HttpMethods.IsPost(context.Request.Method) || EventStoreDomainServiceRouteMatcher.AllowsPost(endpoint))
                    && endpoint.Metadata.GetMetadata<DomainRouteCatalogGuardMetadata>() is null;

                bool inventoryViolation = canonicalPostWithoutGuard
                    || EventStoreDomainServiceEndpointInventory.ValidateSelectedEndpoint(context, endpoint, canonicalRoutes, hostRouteOptions).Count > 0;

                if (!inventoryViolation && canonicalRoutes.Count > 0)
                {
                    IAuthorizationPolicyProvider policyProvider = context.RequestServices.GetRequiredService<IAuthorizationPolicyProvider>();
                    HashSet<string> checkedPolicies = new(StringComparer.Ordinal);
                    foreach (EventStoreDomainServiceRoute route in canonicalRoutes)
                    {
                        if (checkedPolicies.Add(route.Policy)
                            && !await EventStoreDomainServiceEndpointInventory.HasCanonicalOperationPolicyAsync(route, policyProvider).ConfigureAwait(false))
                        {
                            inventoryViolation = true;
                            break;
                        }
                    }
                }

                if (inventoryViolation)
                {
                    Hexalith.EventStore.ServiceDefaults.Routing.RouteCatalogRefusalDiagnostics.Report(
                        context.RequestServices.GetService<ILoggerFactory>()?.CreateLogger("Hexalith.EventStore.DomainService.Security"),
                        canonicalPostWithoutGuard ? "domain-catalog-guard-missing" : "domain-endpoint-inventory", new UnauthorizedAccessException());
                    context.Response.StatusCode = StatusCodes.Status403Forbidden;
                    return;
                }
            }
            await next(context).ConfigureAwait(false);
        });
        return app;
    }

    /// <summary>
    /// Requires the catalog policy of a canonical operational route on an endpoint.
    /// </summary>
    /// <typeparam name="TBuilder">The endpoint convention builder type.</typeparam>
    /// <param name="builder">The endpoint convention builder.</param>
    /// <param name="route">The canonical route.</param>
    /// <returns>The builder.</returns>
    public static TBuilder RequireEventStoreDomainServicePolicy<TBuilder>(this TBuilder builder, string route)
        where TBuilder : IEndpointConventionBuilder
    {
        ArgumentNullException.ThrowIfNull(builder);
        if (builder is Microsoft.AspNetCore.Builder.RouteHandlerBuilder handler)
        {
            handler.AddEndpointFilter<DomainRouteCatalogFilter>();
            handler.WithMetadata(new DomainRouteCatalogGuardMetadata());
        }
        return EventStoreDomainServiceRoutes.TryGet(route, out EventStoreDomainServiceRoute? catalogRoute)
            ? builder.RequireAuthorization(catalogRoute!.Policy)
            : throw new ArgumentException("The route is not a canonical domain-service route.", nameof(route));
    }

    /// <summary>
    /// Requires an authenticated Dapr application channel and removes framework-supplied anonymous metadata, so a
    /// sidecar-originated route (such as the Dapr actor health route) cannot become an anonymous exception.
    /// </summary>
    /// <typeparam name="TBuilder">The endpoint convention builder type.</typeparam>
    /// <param name="builder">The endpoint convention builder.</param>
    /// <returns>The builder.</returns>
    public static TBuilder RequireEventStoreSidecarChannel<TBuilder>(this TBuilder builder)
        where TBuilder : IEndpointConventionBuilder
    {
        ArgumentNullException.ThrowIfNull(builder);
        return builder.RequireEventStoreChannel();
    }

    /// <summary>
    /// Applies a legacy public-endpoint marker for source compatibility. Conforming host inventory rejects all
    /// non-probe anonymous routes, including literal marked routes; this method grants no anonymous exception.
    /// </summary>
    /// <typeparam name="TBuilder">The endpoint convention builder type.</typeparam>
    /// <param name="builder">The endpoint convention builder.</param>
    /// <param name="route">The exact route pattern mapped by the host.</param>
    /// <returns>The builder.</returns>
    public static TBuilder AllowEventStorePublicEndpoint<TBuilder>(this TBuilder builder, string route)
        where TBuilder : IEndpointConventionBuilder
    {
        ArgumentNullException.ThrowIfNull(builder);
        ArgumentException.ThrowIfNullOrWhiteSpace(route);
        builder.Add(endpointBuilder => endpointBuilder.Metadata.Add(new EventStorePublicEndpointMetadata(route)));
        return builder.AllowAnonymous();
    }
}
