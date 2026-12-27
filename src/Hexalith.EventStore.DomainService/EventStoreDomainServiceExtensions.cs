using Hexalith.EventStore.ServiceDefaults.Authentication;

using System.Reflection;
using System.Runtime.CompilerServices;

using Hexalith.EventStore.Client.Attributes;
using Hexalith.EventStore.Client.Configuration;
using Hexalith.EventStore.Client.Discovery;
using Hexalith.EventStore.Client.Handlers;
using Hexalith.EventStore.Client.Projections;
using Hexalith.EventStore.Client.Registration;
using Hexalith.EventStore.Client.Secrets;
using Hexalith.EventStore.Client.Subscriptions;
using Hexalith.EventStore.Contracts.Commands;
using Hexalith.EventStore.Contracts.Projections;
using Hexalith.EventStore.Contracts.Queries;
using Hexalith.EventStore.Contracts.Replay;
using Hexalith.EventStore.Contracts.Secrets;
using Hexalith.EventStore.ServiceDefaults;

using Hexalith.EventStore.Contracts.Results;

using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Hexalith.EventStore.DomainService;

/// <summary>
/// One-line hosting extensions that let a domain module run on Hexalith.EventStore with only its domain
/// code plus a two-line host. The SDK provides every piece of infrastructure boilerplate a domain service
/// needs: Aspire service defaults (observability, health, resilience), convention-based discovery and
/// registration of aggregates/projections, runtime activation, and the canonical DAPR-invoked HTTP
/// endpoints (<c>/process</c>, <c>/replay-state</c>, <c>/query</c>, <c>/project</c>, and
/// <c>/project/v2</c>, and <c>/admin/operational-index-metadata</c>).
/// </summary>
/// <remarks>
/// A conforming domain service is:
/// <code>
/// var builder = WebApplication.CreateBuilder(args);
/// builder.AddEventStoreDomainService();
/// var app = builder.Build();
/// app.UseEventStoreDomainService();
/// app.Run();
/// </code>
/// </remarks>
public static class EventStoreDomainServiceExtensions {
    /// <summary>Registers a refusal-only rule for one exact domain and wire command pair.</summary>
    /// <remarks>
    /// Trusted rule code is not sandboxed. Its responsibility is limited to a typed terminal denial or no opinion,
    /// with existing sanitized denial auditing permitted. It must never reserve, read protected state, mutate
    /// precommit state, or perform successful work. Each rule owns its configured bounded V1 rejection producer;
    /// this registration leaves ordinary domain result serialization unchanged.
    /// Registration grants no route, handler, acceptance, administrator or source authority.
    /// The callback and serializer are retained for the service provider lifetime and may run concurrently;
    /// use thread-safe singleton dependencies, never captured scoped services or mutable per-request state.
    /// Configuration is completed once at registration. EventStore:Processes:MaxCommandBytesPerEnvelope
    /// binds the detached input budget without enabling process runtimes. Invocation additionally requires
    /// current transport authorization, schema-three service authority and complete activation binding;
    /// absent refusal capability continues ordinary guards without invoking the callback.
    /// </remarks>
    public static IServiceCollection AddEventStoreDomainServiceTerminalRefusal(
        this IServiceCollection services, string domain, string commandType,
        Func<DomainServiceTerminalRefusalContext, CancellationToken, Task<DomainServiceTerminalRefusal>> evaluateAsync,
        Action<BoundedV1DomainSerializerProfile> configureRejectionSerialization)
    {
        ArgumentNullException.ThrowIfNull(evaluateAsync);
        return AddTerminalRefusal(services, domain, commandType, (_, context, token) => evaluateAsync(context, token),
            configureRejectionSerialization);
    }

    /// <summary>Registers one exact refusal-only rule using an explicitly registered service from the current HTTP request scope.</summary>
    /// <typeparam name="TService">The service type already registered by the host; it is never registered or resolved by this method.</typeparam>
    /// <remarks>
    /// The callback and serializer are retained and may run concurrently; do not capture scoped services or mutable request state.
    /// The SDK resolves TService only after transport, committed scope, activation binding and detached input budgets pass,
    /// inside the existing remote-call lease scope. A missing registration fails closed. Request scope owns service disposal.
    /// Trusted callback code has the same refusal-only responsibility as the singleton overload: only no opinion or a typed rejection,
    /// optionally with existing sanitized denial auditing; no protected reads, reservations, precommit mutation or successful work.
    /// This registration grants no executable route, source or administrator authority and does not alter ordinary serialization.
    /// </remarks>
    public static IServiceCollection AddEventStoreDomainServiceTerminalRefusal<TService>(
        this IServiceCollection services, string domain, string commandType,
        Func<TService, DomainServiceTerminalRefusalContext, CancellationToken, Task<DomainServiceTerminalRefusal>> evaluateAsync,
        Action<BoundedV1DomainSerializerProfile> configureRejectionSerialization) where TService : class
    {
        ArgumentNullException.ThrowIfNull(evaluateAsync);
        return AddTerminalRefusal(services, domain, commandType,
            (provider, context, token) => evaluateAsync(provider.GetRequiredService<TService>(), context, token),
            configureRejectionSerialization);
    }

    private static IServiceCollection AddTerminalRefusal(IServiceCollection services, string domain, string commandType,
        Func<IServiceProvider, DomainServiceTerminalRefusalContext, CancellationToken, Task<DomainServiceTerminalRefusal>> evaluateAsync,
        Action<BoundedV1DomainSerializerProfile> configureRejectionSerialization)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentException.ThrowIfNullOrWhiteSpace(domain);
        ArgumentException.ThrowIfNullOrWhiteSpace(commandType);
        ArgumentNullException.ThrowIfNull(evaluateAsync);
        ArgumentNullException.ThrowIfNull(configureRejectionSerialization);
        DomainServiceTerminalRefusalRule[] rules = services.Where(item => item.ServiceType == typeof(DomainServiceTerminalRefusalRule))
            .Select(item => (DomainServiceTerminalRefusalRule)item.ImplementationInstance!).ToArray();
        if (rules.Length >= 1024 || rules.Any(rule => rule.Domain == domain && rule.CommandType == commandType)
            || System.Text.Encoding.UTF8.GetByteCount(domain) > 1024 || System.Text.Encoding.UTF8.GetByteCount(commandType) > 4096)
            throw new ArgumentException("CapabilityMismatch: duplicate or unbounded terminal refusal registration.");
        var profile = new BoundedV1DomainSerializerProfile();
        configureRejectionSerialization(profile);
        var producer = profile.Build(1024 * 1024);
        AddTerminalRefusalOptions(services);
        if (rules.Length == 0)
            services.AddOptions<EventStoreProcessOptions>()
                .Validate(options => options.MaxCommandBytesPerEnvelope is >= 1 and <= 1024 * 1024,
                    "Terminal refusal MaxCommandBytesPerEnvelope must be 1..1048576.")
                .ValidateOnStart();
        services.AddSingleton(new DomainServiceTerminalRefusalRule(domain, commandType, evaluateAsync, producer));
        return services;
    }

    private static void AddTerminalRefusalOptions(IServiceCollection services)
    {
        services.AddOptions<EventStoreProcessOptions>();
        // A default budget must precede all existing explicit callbacks, including process registration.
        if (!services.Any(descriptor => descriptor.ServiceType == typeof(IConfigureOptions<EventStoreProcessOptions>)
            && descriptor.ImplementationType == typeof(DomainServiceTerminalRefusalOptionsSetup)))
            services.Insert(0, ServiceDescriptor.Singleton<IConfigureOptions<EventStoreProcessOptions>, DomainServiceTerminalRefusalOptionsSetup>());
    }

    /// <summary>Enrolls a reviewed profile on the actor host without a domain state assembly dependency.</summary>
    /// <param name="services">The actor host service collection.</param>
    /// <param name="domain">The exact domain.</param>
    /// <param name="aggregateType">The exact aggregate type.</param>
    /// <param name="profileId">The profile identifier shared with the domain host.</param>
    /// <param name="parityEvidenceId">The reviewed round-trip and canonical-event parity evidence identifier.</param>
    /// <param name="limits">The finite capture limits shared with the domain host.</param>
    /// <returns>The service collection for chaining.</returns>
    /// <remarks>Domain hosts must use the typed qualification registration. This enrollment declares actor-side eligibility only.</remarks>
    public static IServiceCollection AddEventStoreFoldedSnapshotActorQualification(
        this IServiceCollection services,
        string domain,
        string aggregateType,
        string profileId,
        string parityEvidenceId,
        Hexalith.EventStore.Contracts.Snapshots.FoldedSnapshotCaptureLimits limits)
    {
        ArgumentNullException.ThrowIfNull(services);
        services.AddSingleton(new FoldedSnapshotQualification(
            domain, aggregateType, typeof(object), profileId, parityEvidenceId, limits));
        services.TryAddSingleton<FoldedSnapshotQualificationRegistry>();
        return services;
    }

    /// <summary>Enrolls one reviewed aggregate/state capture profile in the serving deployment.</summary>
    public static IServiceCollection AddEventStoreFoldedSnapshotQualification<TState>(
        this IServiceCollection services,
        string domain,
        string aggregateType,
        string profileId,
        string parityEvidenceId,
        Hexalith.EventStore.Contracts.Snapshots.FoldedSnapshotCaptureLimits limits) where TState : class
    {
        ArgumentNullException.ThrowIfNull(services);
        services.AddSingleton(new FoldedSnapshotQualification(
            domain, aggregateType, typeof(TState), profileId, parityEvidenceId, limits));
        services.TryAddSingleton<FoldedSnapshotQualificationRegistry>();
        return services;
    }

    /// <summary>Opts one domain into bounded V1 result serialization using an exact, declared profile.</summary>
    /// <remarks>The readable ceiling remains 1 MiB until a separately measured capability is admitted.</remarks>
    public static IServiceCollection AddEventStoreBoundedV1DomainSerialization(
        this IServiceCollection services,
        string domain,
        Action<BoundedV1DomainSerializerProfile> configure) {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentException.ThrowIfNullOrWhiteSpace(domain);
        ArgumentNullException.ThrowIfNull(configure);
        if (services.Any(descriptor => descriptor.ServiceType == typeof(BoundedV1DomainResultProducer)
            && descriptor.IsKeyedService && string.Equals(descriptor.ServiceKey as string, domain, StringComparison.Ordinal))) {
            throw new ArgumentException("CapabilityMismatch: a bounded V1 serializer profile is already registered for this domain.", nameof(domain));
        }

        var profile = new BoundedV1DomainSerializerProfile();
        configure(profile);
        BoundedV1DomainResultProducer producer = profile.Build(1024 * 1024);
        services.AddKeyedSingleton<BoundedV1DomainResultProducer>(domain, (_, _) => producer);
        return services;
    }

    /// <summary>
    /// The DAPR topic-discovery route the sidecar reads to learn a service's subscriptions, stored without a
    /// leading slash because that is the form DAPR's own MapSubscribeHandler registers.
    /// </summary>
    private const string DaprSubscribeRoute = "dapr/subscribe";

    /// <summary>
    /// Marks CloudEvents unwrapping as already registered on this application, so a second activation call
    /// cannot add the middleware twice. Middleware exposes no route to inspect, unlike the mapped endpoints.
    /// </summary>
    private const string CloudEventsRegisteredKey = "Hexalith.EventStore.DomainService.CloudEventsRegistered";

    /// <summary>
    /// Configures the host to run the EventStore domain types discovered in the <b>calling assembly</b>:
    /// wires Aspire service defaults and registers the discovered aggregates and projections.
    /// </summary>
    /// <param name="builder">The web application builder.</param>
    /// <returns>The builder for chaining.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="builder"/> is <c>null</c>.</exception>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static WebApplicationBuilder AddEventStoreDomainService(this WebApplicationBuilder builder)
        => AddEventStoreDomainServiceCore(builder, configureOptions: null, Assembly.GetCallingAssembly());

    /// <summary>
    /// Configures the host to run the EventStore domain types discovered in the <b>calling assembly</b>,
    /// applying the supplied global <see cref="EventStoreOptions"/>.
    /// </summary>
    /// <param name="builder">The web application builder.</param>
    /// <param name="configureOptions">A delegate to configure global EventStore options.</param>
    /// <returns>The builder for chaining.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="builder"/> or <paramref name="configureOptions"/> is <c>null</c>.</exception>
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static WebApplicationBuilder AddEventStoreDomainService(this WebApplicationBuilder builder, Action<EventStoreOptions> configureOptions) {
        ArgumentNullException.ThrowIfNull(configureOptions);
        return AddEventStoreDomainServiceCore(builder, configureOptions, Assembly.GetCallingAssembly());
    }

    /// <summary>
    /// Configures the host to run the EventStore domain types discovered in the <b>specified assemblies</b>.
    /// Use this overload when the domain logic lives in a separate library from the host (for example a
    /// <c>*.Server</c> project), passing a marker type's assembly such as
    /// <c>typeof(MyAggregate).Assembly</c>.
    /// </summary>
    /// <param name="builder">The web application builder.</param>
    /// <param name="domainAssemblies">The assemblies to scan for aggregate and projection types.</param>
    /// <returns>The builder for chaining.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="builder"/> or <paramref name="domainAssemblies"/> is <c>null</c>.</exception>
    /// <exception cref="ArgumentException">Thrown when <paramref name="domainAssemblies"/> is empty.</exception>
    public static WebApplicationBuilder AddEventStoreDomainService(this WebApplicationBuilder builder, params Assembly[] domainAssemblies)
        => AddEventStoreDomainServiceCore(builder, configureOptions: null, domainAssemblies);

    /// <summary>
    /// Configures the host to run the EventStore domain types discovered in the <b>specified assemblies</b>,
    /// applying the supplied global <see cref="EventStoreOptions"/>.
    /// </summary>
    /// <param name="builder">The web application builder.</param>
    /// <param name="configureOptions">A delegate to configure global EventStore options.</param>
    /// <param name="domainAssemblies">The assemblies to scan for aggregate and projection types.</param>
    /// <returns>The builder for chaining.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="builder"/>, <paramref name="configureOptions"/>, or <paramref name="domainAssemblies"/> is <c>null</c>.</exception>
    /// <exception cref="ArgumentException">Thrown when <paramref name="domainAssemblies"/> is empty.</exception>
    public static WebApplicationBuilder AddEventStoreDomainService(this WebApplicationBuilder builder, Action<EventStoreOptions> configureOptions, params Assembly[] domainAssemblies) {
        ArgumentNullException.ThrowIfNull(configureOptions);
        return AddEventStoreDomainServiceCore(builder, configureOptions, domainAssemblies);
    }

    /// <summary>
    /// Activates the EventStore runtime and maps every endpoint a domain service exposes: the default
    /// health endpoints plus the canonical DAPR-invoked domain-service endpoints
    /// (see <see cref="MapEventStoreDomainService"/>).
    /// </summary>
    /// <param name="app">The web application.</param>
    /// <returns>The application for chaining.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="app"/> is <c>null</c>.</exception>
    /// <exception cref="InvalidOperationException">Thrown when <c>AddEventStoreDomainService()</c> was not called during service registration.</exception>
    public static WebApplication UseEventStoreDomainService(this WebApplication app) {
        ArgumentNullException.ThrowIfNull(app);

        // Populate the activation manifest (cascade-resolved DAPR resource names) from discovered domains.
        _ = app.UseEventStore();

        // DAPR pub/sub delivery for consumed domain events. Event-subscription plumbing is generic host
        // capability a domain module must not re-implement, so the canonical activation owns it instead of
        // leaving every module to rediscover the same gap: DAPR publishes application/cloudevents+json by
        // default, so a consumed envelope cannot bind without CloudEvents unwrapping, and the sidecar never
        // learns the topic exists without /dapr/subscribe. A module that registers a consumer and omits any
        // of the three has an unreachable consumer, an empty access projection, and — where that projection
        // gates authorization — every authorized read failing closed indefinitely.
        //
        // Wired only when a consumer is actually registered. EventStoreDomainEventProcessor is the singleton
        // the consumer registration adds, so a domain service that consumes nothing gains no routes and no
        // middleware, and its composed pipeline is unchanged.
        bool consumesDomainEvents = app.Services.GetService<EventStoreDomainEventProcessor>() is not null;

        // Unwrapping is middleware, so it must be registered before endpoint execution — hence here, ahead
        // of the mapping calls below rather than beside them.
        // WebApplication implements IApplicationBuilder explicitly, so the shared property bag — the only
        // place a middleware registration can leave a marker — is reached through the interface.
        IDictionary<string, object?> applicationProperties = ((IApplicationBuilder)app).Properties;

        if (consumesDomainEvents && !applicationProperties.ContainsKey(CloudEventsRegisteredKey)) {
            applicationProperties[CloudEventsRegisteredKey] = true;
            // Dapr never forwards pubsubname as a header, so forward it first for the callback's component check.
            _ = app.UseCloudEventPubSubNameForwarding();
            _ = app.UseCloudEvents(new Dapr.CloudEventsMiddlewareOptions
            {
                ForwardCloudEventPropertiesAsHeaders = true,
                IncludedCloudEventPropertiesAsHeaders = ["id", "source", "topic", "pubsubname", "type", "specversion"],
            });
        }

        // Health endpoints (/health, /alive, /ready) from ServiceDefaults.
        _ = app.MapDefaultEndpoints();

        // Canonical domain-service endpoints invoked by the EventStore gateway.
        _ = app.MapEventStoreDomainService();

        var finiteInvocationScope = app.Services.GetService<DevelopmentDomainRouteCatalogInvocationScope>();
        _ = Hexalith.EventStore.ServiceDefaults.Routing.FiniteRouteCatalogReceiver.UseFiniteDevelopmentRouteCatalogReceiver(app,
            // SDK domain-event deliveries are sidecar-originated and cannot carry a POST invocation grant.
            endpoint => finiteInvocationScope is not null && endpoint.Metadata.GetMetadata<DomainRouteCatalogSidecarMetadata>() is null
                && !finiteInvocationScope.PostRoutes.Contains(EventStoreDomainServiceRoutes.Normalize(endpoint.RoutePattern.RawText))
                ? null : endpoint.Metadata.GetMetadata<DomainRouteCatalogAuxiliaryMetadata>() is { } auxiliary
                ? auxiliary.Route.Operation : endpoint.Metadata.GetMetadata<DomainRouteCatalogSidecarMetadata>() is not null
                    ? DomainRouteCatalogSidecarMetadata.Operation
                    : EventStoreDomainServiceRoutes.Operational.SingleOrDefault(route => route.Route == endpoint.RoutePattern.RawText)?.Operation,
            DomainRouteCatalogAuxiliaryMetadata.ObserveEndpoint, DomainRouteCatalogSidecarMetadata.ObserveEndpoint);

        // Typed-reminder actor routes (AD-20 R6), wired only when AddEventStoreReminders registered the runtime.
        // MapEventStoreReminders skips the Dapr actor handlers when the host already mapped them; the
        // app-channel token filter is installed by the registration itself.
        if (app.Services.GetService<ReminderIntentIndex>() is not null) {
            _ = app.MapEventStoreReminders();
        }

        if (consumesDomainEvents) {
            EventStoreDomainEventsOptions domainEvents = app.Services
                .GetRequiredService<IOptions<EventStoreDomainEventsOptions>>()
                .Value;

            // Single-subscription hosts stay authoritative when they already mapped the route.
            // Multi-domain subscriptions always delegate to MapEventStoreDomainEvents, which accepts an
            // already-mapped SDK set and rejects conflicting or partially mapped host callbacks.
            if (domainEvents.HasAdditionalSubscriptions || !IsRouteMapped(app, domainEvents.SubscriptionRoute, HttpMethods.Post)) {
                _ = app.MapEventStoreDomainEvents();
            }

            if (!app.Configuration.GetValue<bool>("Dapr:DeclarativeSubscriptions") && !IsDaprSubscribeMapped(app)) {
                // Subscription discovery is a sidecar-originated call: it carries the app-channel token only.
                _ = app.MapSubscribeHandler().RequireEventStoreSidecarChannel();
            }
        }

        return app;
    }

    /// <summary>
    /// Maps the protected status root and the canonical HTTP endpoints the EventStore gateway invokes on a domain
    /// service. Every route requires the Dapr application-channel token plus a validated EventStore workload
    /// assertion. The status root uses <see cref="EventStoreDomainServicePolicies.AnyWorkload"/>; operational routes
    /// additionally require their catalog operation (see <see cref="EventStoreDomainServiceRoutes"/>):
    /// <list type="bullet">
    /// <item><description><c>GET /</c> — returns the constant <c>Hexalith EventStore domain service</c> label for any authenticated workload.</description></item>
    /// <item><description><c>POST /process</c> — routes a command to the keyed domain processor.</description></item>
    /// <item><description><c>POST /replay-state</c> — reconstructs aggregate state through the Apply convention.</description></item>
    /// <item><description><c>POST /query</c> — dispatches a query to the matching <see cref="IDomainQueryHandler"/>.</description></item>
    /// <item><description><c>POST /project</c> — dispatches a full-replay projection to the matching <see cref="IDomainProjectionHandler"/> (skipped when the app already mapped its own <c>/project</c>).</description></item>
    /// <item><description><c>POST /project/v2</c> — dispatches an admitted set to exact named async projection handlers.</description></item>
    /// <item><description><c>POST /project/rebuild/v1</c> — coordinates full-prefix named rebuild candidates as one durable batch.</description></item>
    /// <item><description><c>POST /project/rebuild/stage/v1</c> — stages named rebuild candidates without changing the visible view.</description></item>
    /// <item><description><c>POST /project/rebuild/commit/v1</c> — commits and reads back staged named rebuild candidates.</description></item>
    /// <item><description><c>POST /project/rebuild/abort/v1</c> — compensates an uncommitted named rebuild batch.</description></item>
    /// <item><description><c>POST /project/rebuild/verify/v1</c> — verifies staged or committed named rebuild evidence.</description></item>
    /// <item><description><c>POST /project/rebuild/shared/v1</c> — advances an additive tenant/domain shared rebuild session.</description></item>
    /// <item><description><c>POST /admin/operational-index-metadata</c> — returns the domain's command/event/projection catalog.</description></item>
    /// </list>
    /// </summary>
    /// <param name="app">The web application.</param>
    /// <returns>The application for chaining.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="app"/> is <c>null</c>.</exception>
    public static WebApplication MapEventStoreDomainService(this WebApplication app) {
        ArgumentNullException.ThrowIfNull(app);

        ValidateDomainQueryHandlerRoutes(app.Services);
        app.Services.GetService<EventStoreDomainServiceEndpointSource>()?.Capture(app);
        app.UseEventStoreDomainServiceEndpointSecurity();
        // Preserve the status-root contract without adding an anonymous endpoint (AD-16).
        _ = app.MapGet("/", () => "Hexalith EventStore domain service")
            .RequireAuthorization(EventStoreDomainServicePolicies.AnyWorkload);

        _ = app.MapPost(
            "/process",
            async (DomainServiceRequest request, HttpContext httpContext, IServiceProvider serviceProvider, CancellationToken cancellationToken) => {
                if (!DomainCommandActorBinding.TryValidateSuppliedBindings(httpContext.User, request, out string? actorBindingDenial))
                {
                    DomainCommandActorBinding.RecordDenial(httpContext, actorBindingDenial!, StatusCodes.Status403Forbidden);
                    return Results.StatusCode(StatusCodes.Status403Forbidden);
                }

                // Wire administrator flags are untrusted: rebuild them from the domain's current authorization only
                // after authenticating the acting user's binding to this request. An unavailable verifier is a
                // bounded 503 before any domain work, never a raw server error.
                DomainServiceRequest verified;
                CompleteCommandSource? completeSource;
                string admissionBoundary = "domain-complete-source";
                try {
                    // Authenticate the original wire request before trusted administrator normalization changes its digest.
                    completeSource = DomainServiceRequestRouter.AdmitCompleteSource(serviceProvider, request);
                    admissionBoundary = "domain-administrator-normalization";
                    verified = await DomainServiceAdministratorAssertions
                        .RebuildAsync(serviceProvider, request, completeSource, httpContext, cancellationToken)
                        .ConfigureAwait(false);
                }
                catch (DomainServiceAdministratorVerificationException) {
                    return DomainServiceAdministratorAssertions.VerifierUnavailable(httpContext);
                }
                catch (UnauthorizedAccessException exception) {
                    Hexalith.EventStore.ServiceDefaults.Routing.RouteCatalogRefusalDiagnostics.Report(
                        serviceProvider.GetService<ILoggerFactory>()?.CreateLogger("Hexalith.EventStore.DomainService.Receiver"), admissionBoundary, exception);
                    return Results.StatusCode(StatusCodes.Status403Forbidden);
                }

                DomainServiceWireResult result;
                try
                {
                    result = await DomainServiceRequestRouter.ProcessAdmittedSourceAsync(serviceProvider, verified, completeSource, cancellationToken).ConfigureAwait(false);
                }
                catch (DomainServiceTrustedEffectAuditUnavailableException)
                {
                    httpContext.Response.Headers.RetryAfter = "1";
                    httpContext.Response.ContentLength = 0;
                    return Results.StatusCode(StatusCodes.Status503ServiceUnavailable);
                }
                catch (Exception exception) when (exception is UnauthorizedAccessException
                    or System.Reflection.TargetInvocationException { InnerException: UnauthorizedAccessException })
                {
                    Hexalith.EventStore.ServiceDefaults.Routing.RouteCatalogRefusalDiagnostics.Report(
                        serviceProvider.GetService<ILoggerFactory>()?.CreateLogger("Hexalith.EventStore.DomainService.Receiver"), "domain-command", exception);
                    httpContext.Response.ContentLength = 0;
                    return Results.StatusCode(StatusCodes.Status403Forbidden);
                }
                return DomainServiceRequestRouter.HasBoundedV1Producer(serviceProvider, verified.Command.Domain)
                    ? (IResult)new BoundedV1WireResultResponse(result)
                    : Results.Ok(result);
            })
            .RequireEventStoreDomainServicePolicy("/process");

        _ = app.MapEventStoreDomainCommandAuthorization();

        _ = app.MapPost(
            "/replay-state",
            async (AggregateReconstructionRequest request, HttpContext httpContext, IServiceProvider serviceProvider, CancellationToken cancellationToken) =>
            {
                if (!DomainReplayTenantBinding.TryMatchTenant(httpContext.User, request, out string? denialReason))
                {
                    DomainReplayTenantBinding.RecordDenial(httpContext, denialReason!);
                    return Results.StatusCode(StatusCodes.Status403Forbidden);
                }

                return Results.Ok(await DomainServiceRequestRouter.ReplayAsync(serviceProvider, request, cancellationToken).ConfigureAwait(false));
            })
            .RequireEventStoreDomainServicePolicy("/replay-state");

        _ = app.MapPost(
            "/query",
            async (QueryEnvelope query, HttpContext httpContext, IServiceProvider serviceProvider, CancellationToken cancellationToken) => {
                bool hasQueryAuthorityBinding = query.CallerAuthority is not null
                    || httpContext.User.HasClaim(static claim => string.Equals(claim.Type, QueryCallerAuthorityBinding.DigestClaim, StringComparison.Ordinal));
                if (!hasQueryAuthorityBinding
                    && !DomainQueryActorBinding.TryValidateSuppliedBindings(httpContext.User, query, out string? queryBindingDenial))
                {
                    DomainQueryActorBinding.RecordDenial(httpContext, queryBindingDenial!, StatusCodes.Status403Forbidden);
                    return Results.StatusCode(StatusCodes.Status403Forbidden);
                }

                QueryResult result;
                try {
                    result = await DomainQueryDispatcher.ExecuteWithAdministratorVerificationAsync(
                        serviceProvider, query, cancellationToken).ConfigureAwait(false);
                }
                catch (DomainServiceAdministratorVerificationException) {
                    return DomainServiceAdministratorAssertions.VerifierUnavailable(httpContext);
                }
                return serviceProvider.GetService<IDomainQueryResponsePolicy>()?.CreateResponse(query, result)
                    ?? Results.Ok(result);
            })
            .RequireEventStoreDomainServicePolicy("/query");

        _ = app.MapEventStoreDomainProjectionEndpoints();
        _ = app.MapEventStoreDomainProjectionMetadataEndpoint();

        return app;
    }

    /// <summary>
    /// Maps the canonical pre-admission command authorization route (<c>POST /process/authorize</c>) when not
    /// already mapped by the host. Evaluates admission stages only without executing any domain processor.
    /// </summary>
    /// <param name="app">The domain host application.</param>
    /// <returns>The application for chaining.</returns>
    public static WebApplication MapEventStoreDomainCommandAuthorization(this WebApplication app)
    {
        ArgumentNullException.ThrowIfNull(app);
        app.Services.GetService<EventStoreDomainServiceEndpointSource>()?.Capture(app);
        app.UseEventStoreDomainServiceEndpointSecurity();
        if (IsRouteMapped(app, CommandPreAdmissionAuthorizationContract.Route, HttpMethods.Post))
        {
            return app;
        }

        _ = app.MapPost(
            CommandPreAdmissionAuthorizationContract.Route,
            async (DomainServiceRequest request, HttpContext httpContext, IServiceProvider serviceProvider, CancellationToken cancellationToken) =>
            {
                if (!DomainCommandActorBinding.TryValidateSuppliedBindings(httpContext.User, request, out string? actorBindingDenial))
                {
                    DomainCommandActorBinding.RecordDenial(httpContext, actorBindingDenial!, StatusCodes.Status403Forbidden);
                    httpContext.Response.Headers[CommandPreAdmissionAuthorizationContract.DenialHeaderName] =
                        CommandPreAdmissionAuthorizationContract.DenialHeaderValue;
                    httpContext.Response.ContentLength = 0;
                    return Results.StatusCode(StatusCodes.Status403Forbidden);
                }

                DomainServiceRequest verified;
                CompleteCommandSource? completeSource;
                string admissionBoundary = "domain-complete-source";
                try
                {
                    completeSource = DomainServiceRequestRouter.AdmitCompleteSource(serviceProvider, request);
                    admissionBoundary = "domain-administrator-normalization";
                    verified = await DomainServiceAdministratorAssertions
                        .RebuildAsync(serviceProvider, request, completeSource, httpContext, cancellationToken)
                        .ConfigureAwait(false);
                }
                catch (DomainServiceAdministratorVerificationException)
                {
                    httpContext.Response.Headers[CommandPreAdmissionAuthorizationContract.DenialHeaderName] =
                        CommandPreAdmissionAuthorizationContract.DenialHeaderValue;
                    return DomainServiceAdministratorAssertions.VerifierUnavailable(httpContext);
                }
                catch (UnauthorizedAccessException exception)
                {
                    Hexalith.EventStore.ServiceDefaults.Routing.RouteCatalogRefusalDiagnostics.Report(
                        serviceProvider.GetService<ILoggerFactory>()?.CreateLogger("Hexalith.EventStore.DomainService.Receiver"),
                        admissionBoundary,
                        exception);
                    httpContext.Response.Headers[CommandPreAdmissionAuthorizationContract.DenialHeaderName] =
                        CommandPreAdmissionAuthorizationContract.DenialHeaderValue;
                    httpContext.Response.ContentLength = 0;
                    return Results.StatusCode(StatusCodes.Status403Forbidden);
                }

                DomainServiceAdmissionResult result;
                try
                {
                    result = await DomainServiceRequestRouter
                        .AuthorizeAdmittedSourceAsync(serviceProvider, verified, completeSource, cancellationToken)
                        .ConfigureAwait(false);
                }
                catch (DomainServiceTrustedEffectAuditUnavailableException)
                {
                    httpContext.Response.Headers[CommandPreAdmissionAuthorizationContract.DenialHeaderName] =
                        CommandPreAdmissionAuthorizationContract.DenialHeaderValue;
                    httpContext.Response.Headers.RetryAfter = "1";
                    httpContext.Response.ContentLength = 0;
                    return Results.StatusCode(StatusCodes.Status503ServiceUnavailable);
                }
                catch (Exception exception) when (exception is UnauthorizedAccessException
                    or System.Reflection.TargetInvocationException { InnerException: UnauthorizedAccessException })
                {
                    Hexalith.EventStore.ServiceDefaults.Routing.RouteCatalogRefusalDiagnostics.Report(
                        serviceProvider.GetService<ILoggerFactory>()?.CreateLogger("Hexalith.EventStore.DomainService.Receiver"),
                        "domain-command-authorization",
                        exception);
                    httpContext.Response.Headers[CommandPreAdmissionAuthorizationContract.DenialHeaderName] =
                        CommandPreAdmissionAuthorizationContract.DenialHeaderValue;
                    httpContext.Response.ContentLength = 0;
                    return Results.StatusCode(StatusCodes.Status403Forbidden);
                }

                if (result.IsRejected)
                {
                    httpContext.Response.Headers[CommandPreAdmissionAuthorizationContract.DenialHeaderName] =
                        CommandPreAdmissionAuthorizationContract.DenialHeaderValue;
                    httpContext.Response.ContentLength = 0;
                    return Results.StatusCode(StatusCodes.Status403Forbidden);
                }

                httpContext.Response.Headers[CommandPreAdmissionAuthorizationContract.DecisionHeaderName] =
                    CommandPreAdmissionAuthorizationContract.AllowedDecisionValue;
                return Results.NoContent();
            })
            .RequireEventStoreDomainServicePolicy(CommandPreAdmissionAuthorizationContract.Route);

        return app;
    }

    /// <summary>Maps the canonical projection, rebuild and source-guard routes while retaining routes already supplied by the host.</summary>
    /// <param name="app">The domain host application.</param>
    /// <returns>The application for chaining.</returns>
    public static WebApplication MapEventStoreDomainProjectionEndpoints(this WebApplication app)
    {
        ArgumentNullException.ThrowIfNull(app);
        app.Services.GetService<EventStoreDomainServiceEndpointSource>()?.Capture(app);
        app.UseEventStoreDomainServiceEndpointSecurity();
        bool mapProjectionEndpoint = !IsRouteMapped(app, "/project", HttpMethods.Post);
        bool mapNamedProjectionEndpoint = !IsRouteMapped(app, "/project/v2", HttpMethods.Post);
        if (mapProjectionEndpoint)
        {
            ValidateDomainProjectionHandlerRoutes(app.Services);
        }
        ValidateNamedDomainProjectionHandlerRoutes(app.Services);

        // /project — the stateless full-replay projection endpoint (Model a). Dispatches to the matching
        // IDomainProjectionHandler. Skipped when the app already mapped its own /project so a domain with
        // bespoke projection wire behavior (e.g. a Tier-3 fault injector) takes precedence — registering the
        // SDK route on top of an existing one would make the request matcher ambiguous.
        if (mapProjectionEndpoint) {
            _ = app.MapPost(
                "/project",
                (ProjectionRequest request, IServiceProvider serviceProvider, CancellationToken cancellationToken) => {
                    cancellationToken.ThrowIfCancellationRequested();
                    ProjectionResponse? response = DomainProjectionDispatcher.Project(serviceProvider, request, cancellationToken);
                    cancellationToken.ThrowIfCancellationRequested();
                    return response is null ? Results.NotFound() : Results.Ok(response);
                })
                .RequireEventStoreDomainServicePolicy("/project");
        }

        if (mapNamedProjectionEndpoint) {
            _ = app.MapPost(
                "/project/v2",
                async (ProjectionDispatchRequest request,
                       IServiceProvider serviceProvider,
                       IOptions<ProjectionDispatchOptions> projectionDispatchOptions,
                       IOptions<DomainProjectionIdentityOptions> projectionIdentityOptions,
                       CancellationToken cancellationToken) => {
                    try {
                        ProjectionDispatchResponse response = await DomainProjectionDispatcher
                            .DispatchAsync(
                                serviceProvider,
                                request,
                                projectionDispatchOptions.Value,
                                projectionIdentityOptions.Value,
                                cancellationToken)
                            .ConfigureAwait(false);
                        return (IResult)Results.Ok(response);
                    }
                    catch (ProjectionDispatchValidationException exception) {
                        return Results.BadRequest(exception.ReasonCode);
                    }
                })
                .RequireEventStoreDomainServicePolicy("/project/v2");

            _ = app.MapPost(
                "/project/v2/reconcile",
                async (ProjectionDispatchRequest request,
                       IServiceProvider serviceProvider,
                       IOptions<ProjectionDispatchOptions> projectionDispatchOptions,
                       IOptions<DomainProjectionIdentityOptions> projectionIdentityOptions,
                       CancellationToken cancellationToken) => {
                    try {
                        ProjectionDispatchResponse response = await DomainProjectionDispatcher
                            .ReconcileAsync(
                                serviceProvider,
                                request,
                                projectionDispatchOptions.Value,
                                projectionIdentityOptions.Value,
                                cancellationToken)
                            .ConfigureAwait(false);
                        return (IResult)Results.Ok(response);
                    }
                    catch (ProjectionDispatchValidationException exception) {
                        return Results.BadRequest(exception.ReasonCode);
                    }
                })
                .RequireEventStoreDomainServicePolicy("/project/v2/reconcile");
        }

        MapNamedProjectionRebuildEndpoint(app, "/project/rebuild/v1", DomainProjectionRebuildBatchAction.Execute);
        if (!IsRouteMapped(app, "/project/rebuild/part/v1", HttpMethods.Post))
        {
            _ = app.MapPost(
                "/project/rebuild/part/v1",
                async (ProjectionRebuildTransportPartRequest part,
                       HttpContext context,
                       IServiceProvider serviceProvider,
                       IOptions<ProjectionDispatchOptions> projectionDispatchOptions,
                       IOptions<DomainProjectionIdentityOptions> projectionIdentityOptions,
                       CancellationToken cancellationToken) =>
                {
                    try
                    {
                        if (part is null)
                        {
                            throw new ProjectionDispatchValidationException(ProjectionDispatchReasonCodes.MalformedOutcome);
                        }

                        part = part with { Header = DomainProjectionReplayContext.Bind(part.Header, context.Request.Headers) };
                        await DomainProjectionRebuildTransport.StoreAsync(serviceProvider, part,
                            projectionDispatchOptions.Value, projectionIdentityOptions.Value,
                            cancellationToken).ConfigureAwait(false);
                        return (IResult)Results.Ok();
                    }
                    catch (ProjectionDispatchValidationException exception)
                    {
                        return Results.BadRequest(exception.ReasonCode);
                    }
                })
                .RequireEventStoreDomainServicePolicy("/project/rebuild/part/v1");
        }
        MapNamedProjectionRebuildEndpoint(app, "/project/rebuild/stage/v1", DomainProjectionRebuildBatchAction.Stage);
        MapNamedProjectionRebuildEndpoint(app, "/project/rebuild/commit/v1", DomainProjectionRebuildBatchAction.Commit);
        MapNamedProjectionRebuildEndpoint(app, "/project/rebuild/abort/v1", DomainProjectionRebuildBatchAction.Abort);
        MapNamedProjectionRebuildEndpoint(app, "/project/rebuild/verify/v1", DomainProjectionRebuildBatchAction.Verify);
        MapNamedProjectionRebuildEndpoint(app, "/project/rebuild/reclaim-recovery/v1", DomainProjectionRebuildBatchAction.Reclaim);
        if (!IsRouteMapped(app, "/project/rebuild/reclaim-guarded/v1", HttpMethods.Post))
        {
            _ = app.MapPost("/project/rebuild/reclaim-guarded/v1", async (ProjectionDispatchRequest request,
                HttpContext context,
                IServiceProvider services, IOptions<ProjectionDispatchOptions> options,
                IOptions<DomainProjectionIdentityOptions> identity, CancellationToken cancellationToken) =>
            {
                try
                {
                    request = DomainProjectionReplayContext.Bind(request, context.Request.Headers);
                    return (IResult)Results.Ok(await DomainProjectionGuardedReplay.ReclaimAsync(services, request,
                        options.Value, identity.Value, cancellationToken).ConfigureAwait(false));
                }
                catch (ProjectionDispatchValidationException exception) { return Results.BadRequest(exception.ReasonCode); }
            }).RequireEventStoreDomainServicePolicy("/project/rebuild/reclaim-guarded/v1");
        }
        MapSharedProjectionRebuildEndpoint(app);

        if (!IsRouteMapped(app, "/project/source-guard/reconcile-applied-receipt/v1", HttpMethods.Post))
        {
            _ = app.MapPost("/project/source-guard/reconcile-applied-receipt/v1", async (ProjectionAppliedReceiptRequest request,
                IServiceProvider services, [FromServices] DomainProjectionCatalogRegistry catalog, CancellationToken token) =>
                    Results.Ok(await DomainProjectionOwnerProof.ReconcileAppliedReceiptAsync(services, request, catalog, token).ConfigureAwait(false)))
                .RequireEventStoreDomainServicePolicy("/project/source-guard/reconcile-applied-receipt/v1");
        }
        if (!IsRouteMapped(app, "/project/source-guard/applied-receipt/v1", HttpMethods.Post))
        {
            _ = app.MapPost("/project/source-guard/applied-receipt/v1", async (ProjectionAppliedReceiptRequest request,
                IServiceProvider services, [FromServices] DomainProjectionCatalogRegistry catalog, CancellationToken token) =>
                    Results.Ok(await DomainProjectionOwnerProof.ReadAppliedReceiptAsync(services, request, catalog, token).ConfigureAwait(false)))
                .RequireEventStoreDomainServicePolicy("/project/source-guard/applied-receipt/v1");
        }
        if (!IsRouteMapped(app, "/project/source-guard/owner-proof/v1", HttpMethods.Post))
        {
            _ = app.MapPost("/project/source-guard/owner-proof/v1", async (ProjectionOwnerProofRequest request,
                IServiceProvider services, [FromServices] DomainProjectionCatalogRegistry catalog, CancellationToken cancellationToken) =>
                Results.Ok(await DomainProjectionOwnerProof.ReadAsync(services, request, catalog, cancellationToken).ConfigureAwait(false)))
                .RequireEventStoreDomainServicePolicy("/project/source-guard/owner-proof/v1");
        }

        return app;
    }

    /// <summary>Maps the SDK projection catalog using the canonical metadata policy without replacing a host route.</summary>
    /// <param name="app">The domain host application.</param>
    /// <returns>The application for chaining.</returns>
    public static WebApplication MapEventStoreDomainProjectionMetadataEndpoint(this WebApplication app)
    {
        ArgumentNullException.ThrowIfNull(app);
        if (IsRouteMapped(app, "/admin/operational-index-metadata", HttpMethods.Post))
        {
            return app;
        }
        _ = app.MapPost(
            "/admin/operational-index-metadata",
            (AdminOperationalIndexMetadata.Request request,
             DiscoveryResult discovery,
             IEnumerable<IDomainQueryHandler> queryHandlers,
             IEnumerable<IAsyncDomainProjectionHandler> namedProjectionHandlers,
             IEnumerable<IDomainProjectionHandler> legacyProjectionHandlers,
             IOptions<ProjectionDispatchOptions> projectionDispatchOptions,
             IOptions<DomainProjectionIdentityOptions> projectionIdentityOptions,
             IServiceProviderIsKeyedService keyedServices,
             [FromServices] DomainProjectionCatalogRegistry catalogRegistry,
             IEnumerable<DomainProjectionOwnerProofRegistration> ownerProofRegistrations,
             IEnumerable<LegacyProjectionCatalogRegistration> legacyCatalogRegistrations) => {
                DomainProjectionIdentityOptions identity = projectionIdentityOptions.Value;
                AdminOperationalIndexMetadata.Response response;
                if (string.IsNullOrWhiteSpace(request.AppId) || string.IsNullOrWhiteSpace(request.ServiceVersion)) {
                    response = AdminOperationalIndexMetadata.Create(discovery, request.Domains, queryHandlers,
                        (request.Domains ?? [])
                            .Where(domain => !string.IsNullOrWhiteSpace(domain)
                                && (keyedServices.IsKeyedService(typeof(IDomainProcessor), domain)
                                    || keyedServices.IsKeyedService(typeof(IAsyncDomainProcessor), domain)))
                            .ToArray());
                }
                else {
                    if (!string.Equals(request.AppId, identity.AppId, StringComparison.Ordinal)
                        || !string.Equals(request.ServiceVersion, identity.ServiceVersion, StringComparison.Ordinal)
                        || request.Domains is not [{ } requestedDomain]
                        || string.IsNullOrWhiteSpace(requestedDomain)) {
                        return Results.BadRequest(ProjectionDispatchReasonCodes.UnsupportedCapability);
                    }

                    response = AdminOperationalIndexMetadata.Create(
                        discovery,
                        request.Domains,
                        queryHandlers,
                        namedProjectionHandlers,
                        identity.AppId,
                        identity.ServiceVersion,
                        projectionDispatchOptions.Value,
                        request.Domains
                            .Where(domain => keyedServices.IsKeyedService(typeof(IDomainProcessor), domain)
                                || keyedServices.IsKeyedService(typeof(IAsyncDomainProcessor), domain))
                            .ToArray(),
                        legacyProjectionHandlers);
                }

                if (request.ProjectionSourceGuardVersion is not null and not 1)
                    return Results.BadRequest(ProjectionDispatchReasonCodes.UnsupportedCapability);
                if (request.ProjectionSourceGuardVersion == 1)
                {
                    response = DomainProjectionOwnerProof.BindMetadata(response, ownerProofRegistrations, legacyProjectionHandlers, namedProjectionHandlers);
                    response = DomainProjectionReplayRecovery.BindMetadata(app.Services, response, namedProjectionHandlers);
                }
                response = LegacyProjectionCatalogRegistration.Bind(response, legacyCatalogRegistrations);
                RegisterNamedProjectionCatalog(response, catalogRegistry);
                return Results.Ok(response);
            })
            .RequireEventStoreDomainServicePolicy("/admin/operational-index-metadata");

        return app;
    }

    private static void MapNamedProjectionRebuildEndpoint(
        WebApplication app,
        string route,
        DomainProjectionRebuildBatchAction action) {
        if (IsRouteMapped(app, route, HttpMethods.Post)) {
            return;
        }

        _ = app.MapPost(
            route,
            async (ProjectionDispatchRequest request,
                   HttpContext context,
                   IServiceProvider serviceProvider,
                   IOptions<ProjectionDispatchOptions> projectionDispatchOptions,
                   IOptions<DomainProjectionIdentityOptions> projectionIdentityOptions,
                   CancellationToken cancellationToken) => {
                try {
                    request = DomainProjectionReplayContext.Bind(request, context.Request.Headers);
                    if (context.Request.Headers.TryGetValue(ProjectionReplayRecoveryBinding.HeaderName, out var bindings))
                    {
                        if (bindings.Count != 1 || string.IsNullOrEmpty(bindings[0]))
                            return (IResult)Results.BadRequest(ProjectionDispatchReasonCodes.UnsupportedCapability);
                        return (IResult)Results.Ok(await DomainProjectionReplayRecovery.ExecuteAsync(serviceProvider, request,
                            projectionDispatchOptions.Value, projectionIdentityOptions.Value, action, bindings[0]!, cancellationToken).ConfigureAwait(false));
                    }
                    if (action == DomainProjectionRebuildBatchAction.Reclaim)
                        return (IResult)Results.BadRequest(ProjectionDispatchReasonCodes.UnsupportedCapability);
                    ProjectionDispatchResponse response = action switch {
                        DomainProjectionRebuildBatchAction.Stage => await DomainProjectionDispatcher
                            .StageRebuildAsync(serviceProvider, request, projectionDispatchOptions.Value, projectionIdentityOptions.Value, cancellationToken)
                            .ConfigureAwait(false),
                        DomainProjectionRebuildBatchAction.Commit => await DomainProjectionDispatcher
                            .CommitRebuildAsync(serviceProvider, request, projectionDispatchOptions.Value, projectionIdentityOptions.Value, cancellationToken)
                            .ConfigureAwait(false),
                        DomainProjectionRebuildBatchAction.Abort => await DomainProjectionDispatcher
                            .AbortRebuildAsync(serviceProvider, request, projectionDispatchOptions.Value, projectionIdentityOptions.Value, cancellationToken)
                            .ConfigureAwait(false),
                        DomainProjectionRebuildBatchAction.Verify => await DomainProjectionDispatcher
                            .VerifyRebuildAsync(serviceProvider, request, projectionDispatchOptions.Value, projectionIdentityOptions.Value, cancellationToken)
                            .ConfigureAwait(false),
                        _ => await DomainProjectionDispatcher
                            .RebuildAsync(serviceProvider, request, projectionDispatchOptions.Value, projectionIdentityOptions.Value, cancellationToken)
                            .ConfigureAwait(false),
                    };
                    return (IResult)Results.Ok(response);
                }
                catch (ProjectionDispatchValidationException exception) {
                    return Results.BadRequest(exception.ReasonCode);
                }
            })
            .RequireEventStoreDomainServicePolicy(route);
    }

    private static void MapSharedProjectionRebuildEndpoint(WebApplication app) {
        const string route = "/project/rebuild/shared/v1";
        if (IsRouteMapped(app, route, HttpMethods.Post)) {
            return;
        }

        _ = app.MapPost(
            route,
            async (DomainSharedProjectionRebuildRequest request,
                   IServiceProvider serviceProvider,
                   IOptions<ProjectionDispatchOptions> projectionDispatchOptions,
                   IOptions<DomainProjectionIdentityOptions> projectionIdentityOptions,
                   CancellationToken cancellationToken) => {
                try {
                    DomainSharedProjectionRebuildResponse response = await DomainSharedProjectionRebuildDispatcher
                        .DispatchAsync(
                            serviceProvider,
                            request,
                            projectionDispatchOptions.Value,
                            projectionIdentityOptions.Value,
                            cancellationToken)
                        .ConfigureAwait(false);
                    return (IResult)Results.Ok(response);
                }
                catch (ProjectionDispatchValidationException exception) {
                    return Results.BadRequest(exception.ReasonCode);
                }
            })
            .RequireEventStoreDomainServicePolicy(route);
    }

    private static WebApplicationBuilder AddEventStoreDomainServiceCore(
        WebApplicationBuilder builder,
        Action<EventStoreOptions>? configureOptions,
        params Assembly[] domainAssemblies) {
        ArgumentNullException.ThrowIfNull(builder);
        ArgumentNullException.ThrowIfNull(domainAssemblies);
        AddTerminalRefusalOptions(builder.Services);
        if (domainAssemblies.Length == 0) {
            throw new ArgumentException("At least one domain assembly must be specified.", nameof(domainAssemblies));
        }

        // Observability, health checks, service discovery, and HTTP resilience.
        _ = builder.AddServiceDefaults();
        _ = builder.Services.AddEventStoreDaprReadiness();

        // The gateway admits each command once per idempotency key. A shorter attempt followed by a
        // transport retry resubmits a command that is still executing, and that duplicate admission answers
        // Pending (202) in place of the original synchronous outcome. One attempt owns the whole budget for
        // every call on the client registered by AddEventStoreGatewayClient; early transient replies still retry.
        _ = builder.Services.AddHttpClient(nameof(Hexalith.EventStore.Client.Gateway.IEventStoreGatewayClient))
            .AddEventStoreBoundedInvocationResilience();

        // Domain hosts receive catalog-fenced dispatch, so they opt in to the route catalog explicitly.
        _ = builder.Services.AddEventStoreDomainServiceSecurity(builder.Configuration);

        // Internal trust boundary (FR28): app-channel token + trusted-issuer workload assertion on every
        // operational route, sidecar-channel token on sidecar-originated deliveries, and an authenticated
        // fallback for every other endpoint. Only /health, /alive, and /ready stay anonymous.
        _ = builder.Services.AddHttpContextAccessor();

        // Domain services use DAPR-backed SDK facilities such as persisted read models. Keep this canonical
        // registration idempotent so a host-supplied client remains authoritative.
        if (!builder.Services.Any(static service => service.ServiceType == typeof(Dapr.Client.DaprClient))) {
            builder.Services.AddDaprClient();
        }

        // EventStore-owned DAPR OpenBao secret provider and readiness check for domain-service OIDC/runtime secrets (AD-24).
        _ = builder.Services.AddEventStoreDaprSecrets();
        _ = builder.Services.AddHealthChecks().Add(new HealthCheckRegistration(
            DomainServiceDaprSecretStoreHealthCheck.HealthCheckName,
            static sp => new DomainServiceDaprSecretStoreHealthCheck(
                sp.GetService<IApplicationSecretProvider>(),
                sp.GetService<IOptions<DaprOpenBaoSecretProviderOptions>>(),
                sp.GetService<IOptionsMonitor<WorkloadAssertionIssuerOptions>>()),
            failureStatus: HealthStatus.Unhealthy,
            tags: ["ready"],
            timeout: TimeSpan.FromSeconds(3)));

        _ = builder.Services.AddOptions<EventStoreDomainEventsOptions>()
            .Bind(builder.Configuration.GetSection("EventStore:SubscriberDelivery"));
        if (builder.Environment.IsDevelopment()
            && builder.Configuration["EventStore:SubscriberDelivery:DevelopmentOperationsAppId"] is { Length: > 0 } operationsAppId)
        {
            _ = builder.Services.AddHttpClient(nameof(DevelopmentSubscriberPoisonSink),
                client => client.Timeout = TimeSpan.FromSeconds(10));
            _ = builder.Services.AddSingleton<IEventStoreSubscriberPoisonSink>(services => new DevelopmentSubscriberPoisonSink(
                services.GetRequiredService<Dapr.Client.DaprClient>(), services.GetRequiredService<IHttpClientFactory>(), operationsAppId));
        }

        // The query dispatch path constructs the platform-owned IQueryCursorCodec, whose cursor integrity is
        // Data Protection backed. That provider is generic host capability, so the canonical domain-service
        // registration owns it here rather than leaving every domain module to discover the gap and patch it
        // in its own composition root. Idempotent for the same reason as the DAPR client above: a host that
        // has already configured a key ring (persistence, protection at rest) stays authoritative.
        if (!builder.Services.Any(static service => service.ServiceType == typeof(IDataProtectionProvider))) {
            _ = builder.Services.AddDataProtection();
        }

        // Convention discovery + keyed IDomainProcessor registration for the domain assemblies.
        // The explicit-assemblies overload is used (never the calling-assembly one) so discovery targets
        // the domain — not this SDK assembly.
        _ = configureOptions is not null
            ? builder.Services.AddEventStore(configureOptions, domainAssemblies)
            : builder.Services.AddEventStore(domainAssemblies);

        // Discover and register IDomainQueryHandler implementations for the /query endpoint.
        AddDomainQueryHandlers(builder.Services, domainAssemblies);

        // Discover and register IDomainProjectionHandler implementations for the /project endpoint.
        AddDomainProjectionHandlers(builder.Services, domainAssemblies);
        _ = builder.Services.AddSingleton<DomainProjectionCatalogRegistry>();
        _ = builder.Services.AddOptions<ProjectionDispatchOptions>()
            .BindConfiguration("EventStore:ProjectionDispatch");
        _ = builder.Services.AddHostedService<DomainSharedProjectionScratchCleanupService>();
        _ = builder.Services.AddOptions<DomainProjectionIdentityOptions>()
            .BindConfiguration("EventStore:DomainService")
            .PostConfigure(options => {
                options.AppId = string.IsNullOrWhiteSpace(options.AppId)
                    ? Environment.GetEnvironmentVariable("DAPR_APP_ID") ?? builder.Environment.ApplicationName
                    : options.AppId;
                options.ServiceVersion = string.IsNullOrWhiteSpace(options.ServiceVersion)
                    ? "v1"
                    : options.ServiceVersion;
            })
            .Validate(options => !string.IsNullOrWhiteSpace(options.AppId)
                && !string.IsNullOrWhiteSpace(options.ServiceVersion));

        DiscoveryResult discovery = GetRegisteredDiscoveryResult(builder.Services);
        _ = builder.Services.AddEventStoreDomainTelemetry(
            discovery.Aggregates.Concat(discovery.Projections).Select(static domain => domain.DomainName)
                .Concat(GetHandlerDomainNames(builder.Services)));

        return builder;
    }

    private static DiscoveryResult GetRegisteredDiscoveryResult(IServiceCollection services)
        => services.LastOrDefault(static descriptor => descriptor.ServiceType == typeof(DiscoveryResult))?.ImplementationInstance as DiscoveryResult
            ?? throw new InvalidOperationException("AddEventStore did not register domain discovery results.");

    private static IEnumerable<string> GetHandlerDomainNames(IServiceCollection services) {
        Type[] handlers = services
            .Where(static descriptor => !descriptor.IsKeyedService
                && (descriptor.ServiceType == typeof(IDomainQueryHandler)
                    || descriptor.ServiceType == typeof(IDomainProjectionHandler)
                    || descriptor.ServiceType == typeof(IAsyncDomainProjectionHandler)))
            .Select(static descriptor => descriptor.ImplementationType ?? descriptor.ImplementationInstance?.GetType())
            .OfType<Type>()
            .Distinct()
            .ToArray();
        var missing = new List<Type>();
        foreach (Type type in handlers) {
            if (type.GetCustomAttribute<EventStoreDomainAttribute>() is { } attribute) {
                yield return attribute.DomainName;
            }
            else {
                missing.Add(type);
            }
        }

        if (missing.Count > 0) {
            _ = services.AddSingleton(new MissingHandlerTelemetryAttributes(missing));
            services.TryAddEnumerable(ServiceDescriptor.Singleton<IHostedService, DomainHandlerTelemetryDiagnostics>());
        }
    }

    private static void AddDomainQueryHandlers(IServiceCollection services, Assembly[] domainAssemblies) {
        // Idempotent: skip if query handlers are already registered (e.g. a second call on the same services).
        if (services.Any(static s => s.ServiceType == typeof(IDomainQueryHandler))) {
            return;
        }

        foreach (Assembly assembly in domainAssemblies) {
            foreach (Type type in assembly.GetTypes()) {
                if (type is { IsClass: true, IsAbstract: false } && typeof(IDomainQueryHandler).IsAssignableFrom(type)) {
                    _ = services.AddScoped(typeof(IDomainQueryHandler), type);
                }
            }
        }
    }

    private static void AddDomainProjectionHandlers(IServiceCollection services, Assembly[] domainAssemblies) {
        bool registerLegacyHandlers = !services.Any(static service => service.ServiceType == typeof(IDomainProjectionHandler));
        bool registerAsyncHandlers = !services.Any(static service => service.ServiceType == typeof(IAsyncDomainProjectionHandler));

        foreach (Assembly assembly in domainAssemblies) {
            foreach (Type type in assembly.GetTypes()) {
                if (registerLegacyHandlers
                    && type is { IsClass: true, IsAbstract: false, IsNestedPrivate: false }
                    && typeof(IDomainProjectionHandler).IsAssignableFrom(type)) {
                    // Full-replay projection handlers are stateless (Model a) — registered as singletons so the
                    // /project endpoint can resolve them without a request scope.
                    _ = services.AddSingleton(typeof(IDomainProjectionHandler), type);
                }

                if (registerAsyncHandlers
                    && type is { IsClass: true, IsAbstract: false, IsNestedPrivate: false }
                    && typeof(IAsyncDomainProjectionHandler).IsAssignableFrom(type)) {
                    // Named projection handlers own persistence resources and therefore resolve per request scope.
                    _ = services.AddScoped(typeof(IAsyncDomainProjectionHandler), type);
                }

                RegisterDeclaredProjectionReadModelSlots(services, type);
            }
        }
    }

    // A domain declares its aggregate-owned vs shared read-model slots by implementing the static
    // IDeclaresProjectionReadModelSlots contract (a Client-package type — no raw DAPR plumbing, AD-2).
    // Each declaration is registered as a DI singleton; the platform slot registry absorbs them all when
    // it is resolved. The static declaration is read without instantiating the type.
    private static void RegisterDeclaredProjectionReadModelSlots(IServiceCollection services, Type type) {
        if (type is not { IsClass: true, IsAbstract: false }
            || !typeof(IDeclaresProjectionReadModelSlots).IsAssignableFrom(type)) {
            return;
        }

        PropertyInfo? property = type.GetProperty(
            nameof(IDeclaresProjectionReadModelSlots.ProjectionReadModelSlots),
            BindingFlags.Public | BindingFlags.Static);
        if (property?.GetValue(null) is not IReadOnlyList<ProjectionReadModelSlotDeclaration> slots) {
            return;
        }

        foreach (ProjectionReadModelSlotDeclaration slot in slots) {
            _ = services.AddSingleton(slot);
        }
    }

    /// <summary>
    /// Detects an already-mapped DAPR topic-discovery endpoint, tolerating both spellings of the pattern.
    /// DAPR's own <c>MapSubscribeHandler</c> registers <c>dapr/subscribe</c> with no leading slash, while a
    /// host mapping its own handler typically writes <c>/dapr/subscribe</c> — verified against both, because
    /// an exact-text comparison silently misses one form and double-maps the route.
    /// </summary>
    private static bool IsDaprSubscribeMapped(IEndpointRouteBuilder endpoints) {
        foreach (EndpointDataSource dataSource in endpoints.DataSources) {
            foreach (Endpoint endpoint in dataSource.Endpoints) {
                if (endpoint is RouteEndpoint routeEndpoint
                    && string.Equals(
                        routeEndpoint.RoutePattern.RawText?.TrimStart('/'),
                        DaprSubscribeRoute,
                        StringComparison.OrdinalIgnoreCase)) {
                    return true;
                }
            }
        }

        return false;
    }

    /// <summary>Checks whether the host has already mapped a route and HTTP method.</summary>
    private static bool IsRouteMapped(IEndpointRouteBuilder endpoints, string route, string httpMethod) {
        foreach (EndpointDataSource dataSource in endpoints.DataSources) {
            foreach (Endpoint endpoint in dataSource.Endpoints) {
                if (endpoint is RouteEndpoint routeEndpoint
                    && string.Equals(routeEndpoint.RoutePattern.RawText, route, StringComparison.OrdinalIgnoreCase)
                    && MatchesHttpMethod(routeEndpoint, httpMethod)) {
                    return true;
                }
            }
        }

        return false;
    }

    /// <summary>Includes routes that accept every HTTP method.</summary>
    internal static bool MatchesHttpMethod(RouteEndpoint endpoint, string httpMethod) {
        IHttpMethodMetadata? metadata = endpoint.Metadata.GetMetadata<IHttpMethodMetadata>();
        return metadata is null || metadata.HttpMethods.Count == 0
            || metadata.HttpMethods.Contains(httpMethod, StringComparer.OrdinalIgnoreCase);
    }

    private static void ValidateDomainQueryHandlerRoutes(IServiceProvider serviceProvider) {
        using IServiceScope scope = serviceProvider.CreateScope();
        _ = DomainQueryHandlerRouteValidator.MaterializeAndValidate(scope.ServiceProvider.GetServices<IDomainQueryHandler>());
    }

    private static void ValidateDomainProjectionHandlerRoutes(IServiceProvider serviceProvider) {
        using IServiceScope scope = serviceProvider.CreateScope();
        _ = DomainProjectionHandlerRouteValidator.MaterializeAndValidate(scope.ServiceProvider.GetServices<IDomainProjectionHandler>());
    }

    private static void ValidateNamedDomainProjectionHandlerRoutes(IServiceProvider serviceProvider) {
        using IServiceScope scope = serviceProvider.CreateScope();
        ProjectionDispatchOptions options = scope.ServiceProvider
            .GetService<IOptions<ProjectionDispatchOptions>>()
            ?.Value
            ?? new ProjectionDispatchOptions();
        _ = DomainProjectionHandlerRouteValidator.MaterializeAndValidateNamed(
            scope.ServiceProvider.GetServices<IAsyncDomainProjectionHandler>(),
            options);
    }

    private static void RegisterNamedProjectionCatalog(
        AdminOperationalIndexMetadata.Response response,
        DomainProjectionCatalogRegistry catalogRegistry) {
        if (string.IsNullOrWhiteSpace(response.CatalogFingerprint)) {
            return;
        }

        catalogRegistry.Register(
            response.CatalogFingerprint,
            response.Domains
                .Where(static domain => domain.NamedProjectionTypes is { Count: > 0 })
                .SelectMany(domain => domain.NamedProjectionTypes!
                    .Select(projectionType => new ProjectionDispatchRoute(domain.Domain, projectionType)
                    {
                        SourceGuard = domain.SourceGuardCapabilities?.GetValueOrDefault(projectionType),
                    })));
    }
}
