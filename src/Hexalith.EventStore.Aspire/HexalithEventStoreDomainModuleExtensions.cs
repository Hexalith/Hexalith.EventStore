using Aspire.Hosting;
using Aspire.Hosting.ApplicationModel;

using CommunityToolkit.Aspire.Hosting.Dapr;

namespace Hexalith.EventStore.Aspire;

/// <summary>
/// Provides the Aspire hosting extension that wires a Hexalith.EventStore <b>domain module</b> (a domain
/// service such as the Counter sample or the Tenants service) with its DAPR sidecar. A domain module no longer
/// ships its own <c>*.AppHost</c>/<c>*.Aspire</c> project to hand-roll this wiring — the EventStore AppHost
/// adds the module's project and calls <see cref="AddEventStoreDomainModule"/>, which attaches a correctly
/// configured DAPR sidecar (Epic A4).
/// </summary>
public static class HexalithEventStoreDomainModuleExtensions {
    private const string DaprAppHealthCheckPath = "/alive";

    /// <summary>Preserves the pre-app-port hosting contract for existing domain module binaries.</summary>
    public static IResourceBuilder<ProjectResource> AddEventStoreDomainModule(
        this IResourceBuilder<ProjectResource> domainModule,
        HexalithEventStoreResources eventStore,
        string appId,
        string? daprConfigPath,
        string? isolatedDaprResourcesPath,
        string? daprPlacementHostAddress,
        string? daprSchedulerHostAddress)
        => AddEventStoreDomainModule(domainModule, eventStore, appId, daprConfigPath,
            isolatedDaprResourcesPath, daprPlacementHostAddress, daprSchedulerHostAddress, appPort: null);

    /// <summary>
    /// Attaches a DAPR sidecar to a domain-module project so it can run on the Hexalith.EventStore platform.
    /// </summary>
    /// <param name="domainModule">The domain-module project resource builder (from <c>builder.AddProject&lt;T&gt;(name)</c>).</param>
    /// <param name="eventStore">
    /// The EventStore topology resources returned by <c>AddHexalithEventStore</c>.
    /// Its state-store and pub/sub components are referenced when the module is not isolated.
    /// </param>
    /// <param name="appId">The DAPR application id for the module's sidecar (e.g. <c>"tenants"</c>, <c>"sample"</c>).</param>
    /// <param name="daprConfigPath">
    /// Optional path to the module's DAPR access-control (Configuration CRD) YAML governing inbound invocations
    /// to this module. <c>null</c> leaves the sidecar on the DAPR default configuration.
    /// </param>
    /// <param name="isolatedDaprResourcesPath">
    /// Optional path to an empty/isolated DAPR resources directory. When supplied, the sidecar loads <b>only</b>
    /// that directory and the module gets <b>zero infrastructure access</b> — it does not reference the
    /// EventStore state-store or pub/sub components at all (the strongest isolation, used by pure
    /// service-invocation domains like the Counter sample). When <c>null</c>, the module references the shared
    /// EventStore state-store and pub/sub components (used by domains that persist read models / subscribe to
    /// events, like Tenants).
    /// </param>
    /// <param name="daprPlacementHostAddress">
    /// Optional DAPR placement service address, formatted as <c>host</c> or <c>host:port</c>.
    /// Leave <c>null</c> to use the DAPR CLI default.
    /// </param>
    /// <param name="daprSchedulerHostAddress">
    /// Optional DAPR scheduler service address, formatted as <c>host</c> or <c>host:port</c>.
    /// Leave <c>null</c> to use the DAPR CLI default.
    /// </param>
    /// <param name="appPort">Optional DAPR application port for a module with multiple listeners.</param>
    /// <returns>The same domain-module resource builder for chaining.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="domainModule"/> or <paramref name="eventStore"/> is <c>null</c>.</exception>
    /// <exception cref="ArgumentException">Thrown when <paramref name="appId"/> is <c>null</c> or whitespace.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="appPort"/> is outside the TCP port range.</exception>
    public static IResourceBuilder<ProjectResource> AddEventStoreDomainModule(
        this IResourceBuilder<ProjectResource> domainModule,
        HexalithEventStoreResources eventStore,
        string appId,
        string? daprConfigPath = null,
        string? isolatedDaprResourcesPath = null,
        string? daprPlacementHostAddress = null,
        string? daprSchedulerHostAddress = null,
        int? appPort = null) {
        ArgumentNullException.ThrowIfNull(domainModule);
        ArgumentNullException.ThrowIfNull(eventStore);
        ArgumentException.ThrowIfNullOrWhiteSpace(appId);
        if (appPort is < 1 or > 65535) {
            throw new ArgumentOutOfRangeException(nameof(appPort), appPort, "The DAPR application port must be between 1 and 65535.");
        }

        bool isolated = !string.IsNullOrWhiteSpace(isolatedDaprResourcesPath);

        // DAPR app health gates service invocation/pub-sub traffic into the app. Use liveness here, not
        // readiness, so sidecar-dependent readiness checks cannot feed back into DAPR traffic eligibility.
        return domainModule
            .WithEnvironment("EventStore__DomainService__AppId", appId)
            .WithEnvironment("EventStore__DomainService__ServiceVersion", "v1")
            .AddAspireDaprDomainModule(new AspireDaprDomainModuleOptions(
            appId,
            isolated ? AspireDaprInfrastructureMode.Isolated : AspireDaprInfrastructureMode.Shared) {
            Config = daprConfigPath,
            ResourcesPaths = isolated ? [isolatedDaprResourcesPath!] : [],
            SharedComponents = isolated ? null : new AspireDaprSharedComponents(eventStore.StateStore, eventStore.PubSub),
            References = [eventStore.EventStore],
            WaitFor = [eventStore.EventStore],
            EnableAppHealthCheck = true,
            AppHealthCheckPath = DaprAppHealthCheckPath,
            PlacementHostAddress = daprPlacementHostAddress,
            SchedulerHostAddress = daprSchedulerHostAddress,
            AppPort = appPort,
            }).Project;
    }

    /// <summary>
    /// Attaches a DAPR sidecar to a domain-module project with an isolated per-module non-actor state store
    /// component (for example <c>tenants-statestore</c>), ensuring the module receives neither EventStore's
    /// actor <c>statestore</c> nor <c>pubsub</c>.
    /// </summary>
    /// <param name="domainModule">The domain-module project resource builder.</param>
    /// <param name="eventStore">The EventStore topology resources.</param>
    /// <param name="appId">The DAPR application id for the module's sidecar.</param>
    /// <param name="daprConfigPath">Optional path to the module's DAPR access-control YAML.</param>
    /// <param name="dedicatedStateStore">The isolated per-module state-store component resource builder.</param>
    /// <param name="resiliencyResourcesPath">Optional isolated directory containing <c>resiliency.yaml</c>.</param>
    /// <param name="daprPlacementHostAddress">Optional validated DAPR placement host address.</param>
    /// <param name="daprSchedulerHostAddress">Optional validated DAPR scheduler host address.</param>
    /// <param name="appPort">Optional DAPR application port.</param>
    /// <returns>The same domain-module resource builder for chaining.</returns>
    public static IResourceBuilder<ProjectResource> AddEventStoreDomainModule(
        this IResourceBuilder<ProjectResource> domainModule,
        HexalithEventStoreResources eventStore,
        string appId,
        string? daprConfigPath,
        IResourceBuilder<IDaprComponentResource> dedicatedStateStore,
        string? resiliencyResourcesPath = null,
        string? daprPlacementHostAddress = null,
        string? daprSchedulerHostAddress = null,
        int? appPort = null) {
        ArgumentNullException.ThrowIfNull(domainModule);
        ArgumentNullException.ThrowIfNull(eventStore);
        ArgumentException.ThrowIfNullOrWhiteSpace(appId);
        ArgumentNullException.ThrowIfNull(dedicatedStateStore);
        if (appPort is < 1 or > 65535) {
            throw new ArgumentOutOfRangeException(nameof(appPort), appPort, "The DAPR application port must be between 1 and 65535.");
        }

        if (string.Equals(dedicatedStateStore.Resource.Name, eventStore.StateStore.Resource.Name, StringComparison.Ordinal)) {
            throw new InvalidDataException(
                $"Resource '{appId}' option '{nameof(dedicatedStateStore)}' must not reference EventStore's actor state store '{eventStore.StateStore.Resource.Name}'.");
        }

        if (eventStore.OperationalStateStore is not null
            && string.Equals(dedicatedStateStore.Resource.Name, eventStore.OperationalStateStore.Resource.Name, StringComparison.Ordinal)) {
            throw new InvalidDataException(
                $"Resource '{appId}' option '{nameof(dedicatedStateStore)}' must not reference EventStore's operational state store '{eventStore.OperationalStateStore.Resource.Name}'.");
        }

        if (string.Equals(dedicatedStateStore.Resource.Name, eventStore.PubSub.Resource.Name, StringComparison.Ordinal)) {
            throw new InvalidDataException(
                $"Resource '{appId}' option '{nameof(dedicatedStateStore)}' must not reference pub/sub component '{eventStore.PubSub.Resource.Name}'.");
        }

        string? resolvedDaprConfigPath = HexalithEventStoreExtensions.ValidateOptionalReadableFile(
            daprConfigPath,
            appId,
            nameof(daprConfigPath));
        string? resolvedResiliencyResourcesPath = HexalithEventStoreExtensions.ValidateOptionalResiliencyDirectory(
            resiliencyResourcesPath,
            appId,
            nameof(resiliencyResourcesPath));

        string[] resourcesPaths = resolvedResiliencyResourcesPath is null
            ? []
            : [resolvedResiliencyResourcesPath];
        string stateStoreName = dedicatedStateStore.Resource.Name;

        return domainModule
            .WithEnvironment("EventStore__DomainService__AppId", appId)
            .WithEnvironment("EventStore__DomainService__ServiceVersion", "v1")
            .WithEnvironment("EventStore__Projections__ReadModelStateStoreName", stateStoreName)
            .WithEnvironment("EventStore__DataProtection__StateStoreName", stateStoreName)
            .AddAspireDaprDomainModule(new AspireDaprDomainModuleOptions(
                appId,
                AspireDaprInfrastructureMode.Isolated) {
                Config = resolvedDaprConfigPath,
                ResourcesPaths = resourcesPaths,
                ComponentReferences = [dedicatedStateStore],
                References = [eventStore.EventStore],
                WaitFor = [eventStore.EventStore],
                EnableAppHealthCheck = true,
                AppHealthCheckPath = DaprAppHealthCheckPath,
                PlacementHostAddress = daprPlacementHostAddress,
                SchedulerHostAddress = daprSchedulerHostAddress,
                AppPort = appPort,
            }).Project;
    }
}
