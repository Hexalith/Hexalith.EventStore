using System.Collections.Immutable;

using Aspire.Hosting;
using Aspire.Hosting.ApplicationModel;

using CommunityToolkit.Aspire.Hosting.Dapr;
using YamlDotNet.RepresentationModel;

namespace Hexalith.EventStore.Aspire;

/// <summary>
/// Provides extension methods for adding the Hexalith EventStore topology
/// to an Aspire distributed application.
/// </summary>
public static class HexalithEventStoreExtensions {
    private const string DaprAppHealthCheckPath = "/alive";
    private const string DefaultOperationalStateStoreName = "operational-statestore";
    /// <summary>
    /// Adds the Hexalith EventStore topology to the distributed application builder.
    /// This configures DAPR state store (Redis-backed with actor support), DAPR pub/sub,
    /// and wires the EventStore and Admin.Server services with DAPR sidecars.
    /// Redis is provided externally by <c>dapr init</c> at localhost:6379.
    /// </summary>
    /// <param name="builder">The distributed application builder.</param>
    /// <param name="eventStore">The EventStore project resource builder.</param>
    /// <param name="adminServer">
    /// The Admin.Server.Host project resource builder, or <see langword="null"/> to compose the EventStore
    /// command gateway only (no admin server / admin UI resources are added or wired).
    /// </param>
    /// <param name="adminUI">Optional Admin.UI project resource builder.</param>
    /// <param name="eventStoreDaprConfigPath">
    /// Path to the Dapr access control configuration file loaded by the EventStore sidecar.
    /// This config governs incoming invocations to EventStore.
    /// </param>
    /// <param name="adminServerDaprConfigPath">
    /// Path to the Dapr access control configuration file loaded by the Admin.Server sidecar.
    /// This config governs incoming invocations to Admin.Server.
    /// </param>
    /// <param name="resiliencyConfigPath">
    /// Absolute path to the DAPR resiliency YAML file (typically <c>DaprComponents/resiliency.yaml</c>).
    /// When provided, the path is injected into the Admin.Server as the
    /// <c>AdminServer__ResiliencyConfigPath</c> environment variable so the resiliency viewer
    /// page (<c>/dapr/resiliency</c>) can load and display the active policies without requiring
    /// any manual <c>appsettings.json</c> entry. Should be an absolute path produced by the
    /// AppHost's <c>ResolveDaprConfigPath</c> helper. <c>null</c> leaves the env var unset and
    /// the resiliency page falls back to its "configuration not available" empty state.
    /// Note: this env var (and the localhost-based <c>EventStoreDaprHttpEndpoint</c> /
    /// <c>TraceUrl</c> / <c>MetricsUrl</c> / <c>LogsUrl</c> Aspire-dashboard URLs) is only
    /// injected when the AppHost is in <i>run mode</i>. In <i>publish mode</i> (aspirate,
    /// Aspire publishers) these are skipped so they do not leak host-resolved paths or
    /// dashboard URLs into generated K8s ConfigMaps; operators wire the production values
    /// via their kustomize overlay / Helm values / appsettings.
    /// </param>
    /// <param name="eventStoreDaprHttpPort">
    /// DAPR HTTP port for the EventStore sidecar. Defaults to 3501. This port MUST be free on the host at
    /// startup — DAPR does not error on port conflicts, it silently binds to a different port, which breaks
    /// cross-sidecar metadata queries from Admin.Server. Override this parameter if 3501 is occupied (e.g.,
    /// by a prior daprd process or another DAPR app). Diagnostic: on Windows, run
    /// <c>netstat -ano | findstr :3501</c> before <c>aspire run</c>.
    /// </param>
    /// <param name="daprPlacementHostAddress">
    /// Optional DAPR placement service address, formatted as <c>host</c> or <c>host:port</c>.
    /// Leave <c>null</c> to use the DAPR CLI default.
    /// </param>
    /// <param name="daprSchedulerHostAddress">
    /// Optional DAPR scheduler service address, formatted as <c>host</c> or <c>host:port</c>.
    /// Leave <c>null</c> to use the DAPR CLI default.
    /// </param>
    /// <param name="pubSubComponentPath">
    /// Optional absolute path to a DAPR pub/sub component YAML. When provided, the <c>pubsub</c> component
    /// is sourced from this file (via <c>LocalPath</c>) instead of being generated, which avoids a
    /// duplicate <c>pubsub</c> definition when the same file is also present in a loaded DAPR resources
    /// directory. <c>null</c> generates a default Redis pub/sub component.
    /// </param>
    /// <returns>A <see cref="HexalithEventStoreResources"/> containing the resource builders for further customization.</returns>
    public static HexalithEventStoreResources AddHexalithEventStore(
        this IDistributedApplicationBuilder builder,
        IResourceBuilder<ProjectResource> eventStore,
        IResourceBuilder<ProjectResource>? adminServer,
        IResourceBuilder<ProjectResource>? adminUI = null,
        string? eventStoreDaprConfigPath = null,
        string? adminServerDaprConfigPath = null,
        string? resiliencyConfigPath = null,
        int eventStoreDaprHttpPort = 3501,
        string? daprPlacementHostAddress = null,
        string? daprSchedulerHostAddress = null,
        string? pubSubComponentPath = null)
        => AddHexalithEventStore(
            builder,
            eventStore,
            adminServer,
            adminUI,
            eventStoreDaprConfigPath,
            adminServerDaprConfigPath,
            resiliencyConfigPath,
            stateStoreComponentPath: null,
            eventStoreDaprHttpPort: eventStoreDaprHttpPort,
            daprPlacementHostAddress: daprPlacementHostAddress,
            daprSchedulerHostAddress: daprSchedulerHostAddress,
            pubSubComponentPath: pubSubComponentPath);

    /// <summary>
    /// Adds the Hexalith EventStore topology to the distributed application builder.
    /// This overload allows the AppHost to provide an isolated DAPR component YAML for
    /// the local state store while preserving the original public overload for consumers.
    /// </summary>
    /// <param name="builder">The distributed application builder.</param>
    /// <param name="eventStore">The EventStore project resource builder.</param>
    /// <param name="adminServer">
    /// The Admin.Server.Host project resource builder, or <see langword="null"/> to compose the EventStore
    /// command gateway only (no admin server / admin UI resources are added or wired).
    /// </param>
    /// <param name="adminUI">Optional Admin.UI project resource builder.</param>
    /// <param name="eventStoreDaprConfigPath">Path to the Dapr access control configuration file loaded by the EventStore sidecar.</param>
    /// <param name="adminServerDaprConfigPath">Path to the Dapr access control configuration file loaded by the Admin.Server sidecar.</param>
    /// <param name="resiliencyConfigPath">Absolute path to the DAPR resiliency YAML file.</param>
    /// <param name="stateStoreComponentPath">
    /// Absolute path to an isolated DAPR state-store component YAML. When provided, this file is the
    /// source of truth for the local state-store metadata loaded by the DAPR sidecars.
    /// </param>
    /// <param name="eventStoreDaprHttpPort">DAPR HTTP port for the EventStore sidecar. Defaults to 3501.</param>
    /// <param name="daprPlacementHostAddress">
    /// Optional DAPR placement service address, formatted as <c>host</c> or <c>host:port</c>.
    /// Leave <c>null</c> to use the DAPR CLI default.
    /// </param>
    /// <param name="daprSchedulerHostAddress">
    /// Optional DAPR scheduler service address, formatted as <c>host</c> or <c>host:port</c>.
    /// Leave <c>null</c> to use the DAPR CLI default.
    /// </param>
    /// <param name="pubSubComponentPath">
    /// Optional absolute path to a DAPR pub/sub component YAML. When provided, the <c>pubsub</c> component
    /// is sourced from this file (via <c>LocalPath</c>) instead of being generated, which avoids a
    /// duplicate <c>pubsub</c> definition when the same file is also present in a loaded DAPR resources
    /// directory. <c>null</c> generates a default Redis pub/sub component.
    /// </param>
    /// <returns>A <see cref="HexalithEventStoreResources"/> containing the resource builders for further customization.</returns>
    public static HexalithEventStoreResources AddHexalithEventStore(
        this IDistributedApplicationBuilder builder,
        IResourceBuilder<ProjectResource> eventStore,
        IResourceBuilder<ProjectResource>? adminServer,
        IResourceBuilder<ProjectResource>? adminUI,
        string? eventStoreDaprConfigPath,
        string? adminServerDaprConfigPath,
        string? resiliencyConfigPath,
        string? stateStoreComponentPath,
        int eventStoreDaprHttpPort = 3501,
        string? daprPlacementHostAddress = null,
        string? daprSchedulerHostAddress = null,
        string? pubSubComponentPath = null)
        => AddHexalithEventStore(builder, eventStore, adminServer, adminUI, eventStoreDaprConfigPath,
            adminServerDaprConfigPath, resiliencyConfigPath, stateStoreComponentPath, eventStoreDaprHttpPort,
            daprPlacementHostAddress, daprSchedulerHostAddress, pubSubComponentPath, "statestore", "pubsub");

    /// <summary>Adds the topology with Platform-assigned component names, retaining the isolated overloads.</summary>
    /// <param name="builder">The distributed application builder.</param>
    /// <param name="eventStore">The gateway resource.</param>
    /// <param name="adminServer">The optional admin resource.</param>
    /// <param name="adminUI">The optional admin UI.</param>
    /// <param name="eventStoreDaprConfigPath">The gateway Dapr policy.</param>
    /// <param name="adminServerDaprConfigPath">The optional admin Dapr policy.</param>
    /// <param name="resiliencyConfigPath">The optional resiliency file.</param>
    /// <param name="stateStoreComponentPath">The optional state component file.</param>
    /// <param name="eventStoreDaprHttpPort">The gateway sidecar listener.</param>
    /// <param name="daprPlacementHostAddress">The placement address.</param>
    /// <param name="daprSchedulerHostAddress">The scheduler address.</param>
    /// <param name="pubSubComponentPath">The optional pubsub component file.</param>
    /// <param name="stateStoreComponentName">The assigned state component name.</param>
    /// <param name="pubSubComponentName">The assigned pubsub component name.</param>
    /// <returns>The composed gateway resources.</returns>
    public static HexalithEventStoreResources AddHexalithEventStore(
        this IDistributedApplicationBuilder builder,
        IResourceBuilder<ProjectResource> eventStore,
        IResourceBuilder<ProjectResource>? adminServer,
        IResourceBuilder<ProjectResource>? adminUI,
        string? eventStoreDaprConfigPath,
        string? adminServerDaprConfigPath,
        string? resiliencyConfigPath,
        string? stateStoreComponentPath,
        int eventStoreDaprHttpPort,
        string? daprPlacementHostAddress,
        string? daprSchedulerHostAddress,
        string? pubSubComponentPath,
        string stateStoreComponentName,
        string pubSubComponentName)
        => AddHexalithEventStore(
            builder,
            eventStore,
            adminServer,
            adminUI,
            eventStoreDaprConfigPath,
            adminServerDaprConfigPath,
            resiliencyConfigPath,
            stateStoreComponentPath,
            eventStoreDaprHttpPort,
            daprPlacementHostAddress,
            daprSchedulerHostAddress,
            pubSubComponentPath,
            stateStoreComponentName,
            pubSubComponentName,
            operationalStateStoreComponentPath: null);

    /// <summary>
    /// Adds the Hexalith EventStore topology with isolated actor state (<c>statestore</c>), separate
    /// non-actor operational state (<c>operational-statestore</c>), mounted DAPR resiliency, and isolated
    /// empty resource paths for service-invocation-only sidecars while preserving backward-compatible overloads.
    /// </summary>
    /// <param name="builder">The distributed application builder.</param>
    /// <param name="eventStore">The gateway resource.</param>
    /// <param name="adminServer">The optional admin resource.</param>
    /// <param name="adminUI">The optional admin UI.</param>
    /// <param name="eventStoreDaprConfigPath">The gateway Dapr policy.</param>
    /// <param name="adminServerDaprConfigPath">The optional admin Dapr policy.</param>
    /// <param name="resiliencyConfigPath">The optional resiliency file path for Admin.Server inspection.</param>
    /// <param name="stateStoreComponentPath">The optional actor state component file.</param>
    /// <param name="eventStoreDaprHttpPort">The gateway sidecar listener port.</param>
    /// <param name="daprPlacementHostAddress">The validated placement address.</param>
    /// <param name="daprSchedulerHostAddress">The validated scheduler address.</param>
    /// <param name="pubSubComponentPath">The optional pubsub component file.</param>
    /// <param name="stateStoreComponentName">The assigned actor state component name.</param>
    /// <param name="pubSubComponentName">The assigned pubsub component name.</param>
    /// <param name="operationalStateStoreComponentPath">
    /// Optional isolated DAPR YAML for non-actor operational/read-model/Admin state (<c>actorStateStore: "false"</c>).
    /// When supplied, <c>eventstore-admin</c> mounts only this store and never mounts <paramref name="stateStoreComponentName"/>.
    /// </param>
    /// <param name="operationalStateStoreComponentName">
    /// Optional component name for the non-actor operational state store. Defaults to <c>"operational-statestore"</c>
    /// when <paramref name="operationalStateStoreComponentPath"/> is provided, or aliases <paramref name="stateStoreComponentName"/>
    /// in legacy single-store overloads.
    /// </param>
    /// <param name="resiliencyResourcesPath">
    /// Optional isolated directory containing <c>resiliency.yaml</c>, mounted into owning sidecars via <c>--resources-path</c>.
    /// </param>
    /// <param name="emptyResourcesPath">
    /// Optional isolated empty directory mounted into service-invocation-only sidecars (such as <c>eventstore-admin-ui</c>)
    /// to prevent ambient <c>~/.dapr/components</c> discovery.
    /// </param>
    /// <returns>The composed gateway resources.</returns>
    public static HexalithEventStoreResources AddHexalithEventStore(
        this IDistributedApplicationBuilder builder,
        IResourceBuilder<ProjectResource> eventStore,
        IResourceBuilder<ProjectResource>? adminServer,
        IResourceBuilder<ProjectResource>? adminUI,
        string? eventStoreDaprConfigPath,
        string? adminServerDaprConfigPath,
        string? resiliencyConfigPath,
        string? stateStoreComponentPath,
        int eventStoreDaprHttpPort,
        string? daprPlacementHostAddress,
        string? daprSchedulerHostAddress,
        string? pubSubComponentPath,
        string stateStoreComponentName,
        string pubSubComponentName,
        string? operationalStateStoreComponentPath,
        string? operationalStateStoreComponentName = null,
        string? resiliencyResourcesPath = null,
        string? emptyResourcesPath = null) {
        ArgumentNullException.ThrowIfNull(builder);
        ArgumentNullException.ThrowIfNull(eventStore);
        ArgumentException.ThrowIfNullOrWhiteSpace(stateStoreComponentName);
        ArgumentException.ThrowIfNullOrWhiteSpace(pubSubComponentName);

        // adminServer (and adminUI) may be null for a gateway-only composition — the EventStore command
        // gateway is added without the admin server / admin UI surface. All admin wiring below is guarded
        // behind an `adminServer is not null` check, so passing null simply skips it.
        ArgumentOutOfRangeException.ThrowIfLessThan(eventStoreDaprHttpPort, 1024);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(eventStoreDaprHttpPort, 65535);

        (string? normalizedPlacementHostAddress, string? normalizedSchedulerHostAddress) =
            AspireDaprLocalServiceEndpoints.ValidateConfiguredEndpoints(daprPlacementHostAddress, daprSchedulerHostAddress);

        if (string.Equals(stateStoreComponentName, pubSubComponentName, StringComparison.Ordinal)) {
            throw new InvalidDataException(
                $"Resource 'eventstore' option '{nameof(pubSubComponentName)}' duplicates actor state store component name '{stateStoreComponentName}'.");
        }

        // Must match the authoritative statestore.yaml redisHost value (DaprComponentValidationTests
        // .StateStoreFallbackMetadata_MatchesAuthoritativeYaml enforces this). DAPR does not interpolate
        // the {env:VAR|default} template for redisHost, so the YAML pins the literal dapr-init host.
        const string LocalDaprRedisHost = "localhost:6379";

        string? resolvedEventStoreDaprConfigPath = ValidateOptionalReadableFile(
            eventStoreDaprConfigPath,
            "eventstore",
            nameof(eventStoreDaprConfigPath));
        string? resolvedAdminServerDaprConfigPath = ValidateOptionalReadableFile(
            adminServerDaprConfigPath,
            "eventstore-admin",
            nameof(adminServerDaprConfigPath));
        string? resolvedResiliencyConfigPath = ValidateOptionalReadableFile(
            resiliencyConfigPath,
            "eventstore-admin",
            nameof(resiliencyConfigPath));

        // Redis is provided by `dapr init` at localhost:6379, not managed by Aspire.
        // The checked-in statestore.yaml is the preferred local source of truth. The
        // fallback below exists for external consumers that use this hosting extension
        // without an AppHost-owned DAPR components directory.
        string? resolvedStateStoreComponentPath = NormalizeOptionalPath(
            stateStoreComponentPath,
            "eventstore",
            nameof(stateStoreComponentPath));
        if (resolvedStateStoreComponentPath is not null) {
            if (!File.Exists(resolvedStateStoreComponentPath)) {
                throw new FileNotFoundException(
                    $"Resource 'eventstore' option '{nameof(stateStoreComponentPath)}': DAPR state-store component YAML not found at '{resolvedStateStoreComponentPath}'.",
                    resolvedStateStoreComponentPath);
            }

            EnsureFileReadable(resolvedStateStoreComponentPath, "eventstore", nameof(stateStoreComponentPath));
        }

        // When a pub/sub component YAML is supplied, source the "pubsub" component from that file via
        // LocalPath instead of generating one. Generating a second "pubsub" while the same-named file is
        // also loaded from the DAPR resources directory makes daprd fail component validation with a
        // "duplicate definition of Component name pubsub" error and the sidecar never starts.
        string? resolvedPubSubComponentPath = NormalizeOptionalPath(
            pubSubComponentPath,
            "eventstore",
            nameof(pubSubComponentPath));
        if (resolvedPubSubComponentPath is not null) {
            if (!File.Exists(resolvedPubSubComponentPath)) {
                throw new FileNotFoundException(
                    $"Resource 'eventstore' option '{nameof(pubSubComponentPath)}': DAPR pub/sub component YAML not found at '{resolvedPubSubComponentPath}'.",
                    resolvedPubSubComponentPath);
            }

            EnsureFileReadable(resolvedPubSubComponentPath, "eventstore", nameof(pubSubComponentPath));
        }

        string? resolvedOperationalStateStoreComponentPath = NormalizeOptionalPath(
            operationalStateStoreComponentPath,
            "eventstore",
            nameof(operationalStateStoreComponentPath));
        if (resolvedOperationalStateStoreComponentPath is not null) {
            if (!File.Exists(resolvedOperationalStateStoreComponentPath)) {
                throw new FileNotFoundException(
                    $"Resource 'eventstore' option '{nameof(operationalStateStoreComponentPath)}': DAPR operational state-store component YAML not found at '{resolvedOperationalStateStoreComponentPath}'.",
                    resolvedOperationalStateStoreComponentPath);
            }

            EnsureFileReadable(resolvedOperationalStateStoreComponentPath, "eventstore", nameof(operationalStateStoreComponentPath));
        }

        if (operationalStateStoreComponentName is not null && string.IsNullOrWhiteSpace(operationalStateStoreComponentName)) {
            throw new ArgumentException(
                $"Resource 'eventstore' option '{nameof(operationalStateStoreComponentName)}' must not be whitespace-only.",
                nameof(operationalStateStoreComponentName));
        }

        bool hasSeparateOperationalStore = resolvedOperationalStateStoreComponentPath is not null
            || (!string.IsNullOrWhiteSpace(operationalStateStoreComponentName)
                && !string.Equals(operationalStateStoreComponentName.Trim(), stateStoreComponentName, StringComparison.Ordinal));
        string effectiveOperationalStateStoreName = hasSeparateOperationalStore
            ? (operationalStateStoreComponentName?.Trim() ?? DefaultOperationalStateStoreName)
            : stateStoreComponentName;

        if (resolvedOperationalStateStoreComponentPath is not null
            && string.Equals(effectiveOperationalStateStoreName, stateStoreComponentName, StringComparison.Ordinal)) {
            throw new InvalidDataException(
                $"Resource 'eventstore' option '{nameof(operationalStateStoreComponentName)}' must differ from actor state store '{stateStoreComponentName}' when an isolated operational state-store component path is supplied.");
        }

        if (hasSeparateOperationalStore
            && string.Equals(effectiveOperationalStateStoreName, pubSubComponentName, StringComparison.Ordinal)) {
            throw new InvalidDataException(
                $"Resource 'eventstore' option '{nameof(operationalStateStoreComponentName)}' duplicates pub/sub component name '{pubSubComponentName}'.");
        }

        ValidateComponentName(resolvedStateStoreComponentPath, stateStoreComponentName, "eventstore", nameof(stateStoreComponentPath));
        ValidateComponentName(resolvedPubSubComponentPath, pubSubComponentName, "eventstore", nameof(pubSubComponentPath));
        if (hasSeparateOperationalStore) {
            ValidateComponentName(
                resolvedOperationalStateStoreComponentPath,
                effectiveOperationalStateStoreName,
                "eventstore",
                nameof(operationalStateStoreComponentPath));
        }

        string? resolvedResiliencyResourcesPath = ValidateOptionalResiliencyDirectory(
            resiliencyResourcesPath,
            "eventstore",
            nameof(resiliencyResourcesPath));
        string? resolvedEmptyResourcesPath = ValidateOptionalEmptyDirectory(
            emptyResourcesPath,
            "eventstore-admin-ui",
            nameof(emptyResourcesPath));

        IResourceBuilder<IDaprComponentResource> stateStore = resolvedStateStoreComponentPath is null
            ? builder
                .AddDaprComponent(stateStoreComponentName, "state.redis")
                .WithMetadata("actorStateStore", "true")
                .WithMetadata("redisHost", LocalDaprRedisHost)
                .WithMetadata("redisDB", "0")
                .WithMetadata("keyPrefix", "none")
            : builder.AddDaprComponent(
                stateStoreComponentName,
                "state.redis",
                new DaprComponentOptions { LocalPath = resolvedStateStoreComponentPath });

        IResourceBuilder<IDaprComponentResource>? operationalStateStore = !hasSeparateOperationalStore
            ? null
            : resolvedOperationalStateStoreComponentPath is null
                ? builder
                    .AddDaprComponent(effectiveOperationalStateStoreName, "state.redis")
                    .WithMetadata("actorStateStore", "false")
                    .WithMetadata("redisHost", LocalDaprRedisHost)
                    .WithMetadata("redisDB", "1")
                    .WithMetadata("keyPrefix", "none")
                : builder.AddDaprComponent(
                    effectiveOperationalStateStoreName,
                    "state.redis",
                    new DaprComponentOptions { LocalPath = resolvedOperationalStateStoreComponentPath });

        IResourceBuilder<IDaprComponentResource> pubSub = resolvedPubSubComponentPath is null
            ? builder
                .AddDaprPubSub(pubSubComponentName)
                .WithMetadata("redisHost", LocalDaprRedisHost)
            : builder.AddDaprComponent(
                pubSubComponentName,
                "pubsub.redis",
                new DaprComponentOptions { LocalPath = resolvedPubSubComponentPath });

        stateStore.Resource.Annotations.Add(new EventStoreRedisBackendAnnotation(resolvedStateStoreComponentPath, LocalDaprRedisHost));

        _ = eventStore.WithEnvironment("EventStore__CommandStatus__StateStoreName", effectiveOperationalStateStoreName)
            .WithEnvironment("EventStore__Projections__CheckpointStateStoreName", effectiveOperationalStateStoreName)
            .WithEnvironment("EventStore__Projections__ReadModelStateStoreName", effectiveOperationalStateStoreName)
            .WithEnvironment("EventStore__Publisher__PubSubName", pubSubComponentName)
            .WithEnvironment("EventStore__ProjectionChanges__PubSubName", pubSubComponentName);

        ImmutableHashSet<string> resiliencyPaths = resolvedResiliencyResourcesPath is not null
            ? ImmutableHashSet.Create(StringComparer.Ordinal, resolvedResiliencyResourcesPath)
            : ImmutableHashSet<string>.Empty;

        // Wire up EventStore with DAPR sidecar and component references.
        // AppPort is intentionally omitted so the CommunityToolkit auto-detects
        // the app's actual port from the Aspire resource model. Hardcoding AppPort
        // breaks Aspire Testing, which randomizes project ports.
        // DaprHttpPort is fixed (3501) so Admin.Server can query the EventStore
        // sidecar's metadata endpoint for actor type discovery (story 19-2).
        // /alive is used for DAPR app-health checks under Story 5.3's explicit anonymous/support-safe contract.
        _ = eventStore
            .WithDaprSidecar(sidecar => {
                IResourceBuilder<IDaprSidecarResource> configured = sidecar
                    .WithOptions(new DaprSidecarOptions {
                        AppId = "eventstore",
                        DaprHttpPort = eventStoreDaprHttpPort,
                        Config = resolvedEventStoreDaprConfigPath,
                        PlacementHostAddress = normalizedPlacementHostAddress,
                        SchedulerHostAddress = normalizedSchedulerHostAddress,
                        EnableAppHealthCheck = true,
                        AppHealthCheckPath = DaprAppHealthCheckPath,
                        ResourcesPaths = resiliencyPaths,
                    })
                    .WithReference(stateStore);
                if (operationalStateStore is not null) {
                    configured = configured.WithReference(operationalStateStore);
                }

                _ = configured.WithReference(pubSub);
            });

        // The owning topology wires callbacks through an authenticated application channel. Deployment
        // targets supply their token from their own secret store, as for the other application resources.
        if (builder.ExecutionContext.IsRunMode)
        {
            _ = eventStore.WithGeneratedEventStoreAppChannelToken();
        }

        // Admin server / admin UI are optional (gateway-only composition passes null). All admin wiring is
        // gated here so a null adminServer simply yields a command-gateway-only topology with no
        // eventstore-admin / eventstore-admin-ui resources.
        if (adminServer is not null) {
            // Wire Admin.Server with DAPR sidecar.
            // Admin.Server accesses ONLY the non-actor operational state store (never eventstore's
            // actorStateStore=true statestore when isolated) and does not publish or subscribe directly.
            _ = adminServer.WithReference(eventStore)
                .WithEnvironment("AdminServer__Profile", "Compatibility")
                .WithEnvironment("AdminServer__StateStoreName", effectiveOperationalStateStoreName);

            if (!builder.ExecutionContext.IsPublishMode) {
                const string AspireDashboardBaseUrl = "https://localhost:17017";
                string eventStoreEndpointUrl = "http://localhost:" + eventStoreDaprHttpPort.ToString(System.Globalization.CultureInfo.InvariantCulture);
                _ = adminServer
                    .WithEnvironment("AdminServer__EventStoreDaprHttpEndpoint", eventStoreEndpointUrl)
                    .WithEnvironment("AdminServer__TraceUrl", AspireDashboardBaseUrl + "/traces")
                    .WithEnvironment("AdminServer__MetricsUrl", AspireDashboardBaseUrl + "/metrics")
                    .WithEnvironment("AdminServer__LogsUrl", AspireDashboardBaseUrl + "/structuredlogs");
            }

            _ = adminServer.WithDaprSidecar(sidecar => sidecar
                .WithOptions(new DaprSidecarOptions {
                    AppId = "eventstore-admin",
                    Config = resolvedAdminServerDaprConfigPath,
                    PlacementHostAddress = normalizedPlacementHostAddress,
                    SchedulerHostAddress = normalizedSchedulerHostAddress,
                    EnableAppHealthCheck = true,
                    AppHealthCheckPath = DaprAppHealthCheckPath,
                    ResourcesPaths = resiliencyPaths,
                })
                .WithReference(operationalStateStore ?? stateStore));

            if (!builder.ExecutionContext.IsPublishMode && resolvedResiliencyConfigPath is not null) {
                _ = adminServer.WithEnvironment("AdminServer__ResiliencyConfigPath", resolvedResiliencyConfigPath);
            }

            // Wire Admin.UI. It invokes Admin.Server via DAPR service invocation (D13) and mounts
            // an isolated empty resources directory (when supplied) so ambient ~/.dapr/components
            // cannot be discovered.
            if (adminUI is not null) {
                ImmutableHashSet<string> emptyPaths = resolvedEmptyResourcesPath is not null
                    ? ImmutableHashSet.Create(StringComparer.Ordinal, resolvedEmptyResourcesPath)
                    : ImmutableHashSet<string>.Empty;

                _ = adminUI
                    .WithReference(adminServer)
                    .WaitFor(adminServer)
                    .WithExternalHttpEndpoints()
                    .WithDaprSidecar(sidecar => sidecar
                        .WithOptions(new DaprSidecarOptions {
                            AppId = "eventstore-admin-ui",
                            PlacementHostAddress = normalizedPlacementHostAddress,
                            SchedulerHostAddress = normalizedSchedulerHostAddress,
                            ResourcesPaths = emptyPaths,
                        }));
            }
        }

        return new HexalithEventStoreResources(stateStore, pubSub, eventStore, adminServer, adminUI) {
            OperationalStateStore = operationalStateStore,
        };
    }

    /// <summary>
    /// Validates an optional DAPR file path, rejecting non-empty whitespace-only values, missing files,
    /// and unreadable files.
    /// </summary>
    /// <param name="path">The optional file path.</param>
    /// <param name="resourceName">The owning resource name for diagnostics.</param>
    /// <param name="optionName">The parameter or option name for diagnostics.</param>
    /// <returns>The full validated file path, or <c>null</c> when omitted.</returns>
    internal static string? ValidateOptionalReadableFile(string? path, string resourceName, string optionName)
    {
        string? resolved = NormalizeOptionalPath(path, resourceName, optionName);
        if (resolved is null)
        {
            return null;
        }

        if (!File.Exists(resolved))
        {
            throw new FileNotFoundException(
                $"Resource '{resourceName}' option '{optionName}': DAPR configuration file not found at '{resolved}'.",
                resolved);
        }

        EnsureFileReadable(resolved, resourceName, optionName);
        return resolved;
    }

    /// <summary>
    /// Validates an optional isolated DAPR resiliency directory, rejecting non-empty whitespace-only values,
    /// missing directories, broad directories containing multiple entries, and non-<c>Resiliency</c> YAML files.
    /// </summary>
    /// <param name="directoryPath">The optional resiliency directory path.</param>
    /// <param name="resourceName">The owning resource name for diagnostics.</param>
    /// <param name="optionName">The parameter or option name for diagnostics.</param>
    /// <returns>The full validated directory path, or <c>null</c> when omitted.</returns>
    internal static string? ValidateOptionalResiliencyDirectory(string? directoryPath, string resourceName, string optionName)
    {
        string? resolved = NormalizeOptionalPath(directoryPath, resourceName, optionName);
        if (resolved is null)
        {
            return null;
        }

        if (!Directory.Exists(resolved))
        {
            throw new DirectoryNotFoundException(
                $"Resource '{resourceName}' option '{optionName}': DAPR resiliency resources directory not found at '{resolved}'.");
        }

        string[] entries = Directory.GetFileSystemEntries(resolved);
        if (entries.Length != 1 || !File.Exists(entries[0]))
        {
            throw new InvalidDataException(
                $"Resource '{resourceName}' option '{optionName}': resiliency resources directory '{resolved}' must contain exactly one resiliency YAML file (found {entries.Length} entries).");
        }

        string yamlPath = entries[0];
        EnsureFileReadable(yamlPath, resourceName, optionName);
        try
        {
            YamlStream yaml = new();
            yaml.Load(new StringReader(File.ReadAllText(yamlPath)));
            if (yaml.Documents.Count != 1
                || yaml.Documents[0].RootNode is not YamlMappingNode root
                || !root.Children.TryGetValue(new YamlScalarNode("kind"), out YamlNode? kindNode)
                || kindNode is not YamlScalarNode kindScalar
                || !string.Equals(kindScalar.Value, "Resiliency", StringComparison.Ordinal))
            {
                throw new InvalidDataException("YAML must contain a single 'kind: Resiliency' document.");
            }
        }
        catch (Exception exception) when (exception is YamlDotNet.Core.YamlException or InvalidDataException)
        {
            throw new InvalidDataException(
                $"Resource '{resourceName}' option '{optionName}' ('{yamlPath}'): {exception.Message}",
                exception);
        }

        return resolved;
    }

    private static string? ValidateOptionalEmptyDirectory(string? directoryPath, string resourceName, string optionName)
    {
        string? resolved = NormalizeOptionalPath(directoryPath, resourceName, optionName);
        if (resolved is null)
        {
            return null;
        }

        if (!Directory.Exists(resolved))
        {
            throw new DirectoryNotFoundException(
                $"Resource '{resourceName}' option '{optionName}': empty DAPR resources directory not found at '{resolved}'.");
        }

        string[] entries = Directory.GetFileSystemEntries(resolved);
        if (entries.Length > 0)
        {
            throw new InvalidDataException(
                $"Resource '{resourceName}' option '{optionName}': empty DAPR resources directory '{resolved}' must contain zero files (found {entries.Length} entries).");
        }

        return resolved;
    }

    private static string? NormalizeOptionalPath(string? path, string resourceName, string optionName)
    {
        if (path is null || path.Length == 0)
        {
            return null;
        }

        string trimmed = path.Trim();
        if (trimmed.Length == 0)
        {
            throw new ArgumentException(
                $"Resource '{resourceName}' option '{optionName}': DAPR path must not be whitespace-only.",
                optionName);
        }

        return Path.GetFullPath(trimmed);
    }

    private static void EnsureFileReadable(string path, string resourceName, string optionName)
    {
        try
        {
            using FileStream stream = new(path, FileMode.Open, FileAccess.Read, FileShare.Read);
            _ = stream.ReadByte();
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            throw new IOException(
                $"Resource '{resourceName}' option '{optionName}': DAPR file '{path}' is not readable ({exception.GetType().Name}).",
                exception);
        }
    }

    private static void ValidateComponentName(string? path, string expectedName, string resourceName, string optionName)
    {
        if (path is null) return;
        EnsureFileReadable(path, resourceName, optionName);
        try
        {
            YamlStream yaml = new();
            yaml.Load(new StringReader(File.ReadAllText(path)));
            if (yaml.Documents.Count != 1 || yaml.Documents[0].RootNode is not YamlMappingNode root
                || !root.Children.TryGetValue(new YamlScalarNode("metadata"), out YamlNode? metadata) || metadata is not YamlMappingNode mapping
                || !mapping.Children.TryGetValue(new YamlScalarNode("name"), out YamlNode? name) || name is not YamlScalarNode scalar
                || scalar.Value != expectedName)
                throw new InvalidDataException($"metadata.name must match assigned component '{expectedName}'.");
        }
        catch (Exception exception) when (exception is YamlDotNet.Core.YamlException or InvalidDataException)
        {
            throw new InvalidDataException(
                $"Resource '{resourceName}' option '{optionName}' ({path}): metadata.name: {exception.Message}",
                exception);
        }
    }

}
