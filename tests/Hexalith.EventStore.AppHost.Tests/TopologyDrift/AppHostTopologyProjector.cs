using System.Globalization;
using System.Xml.Linq;

using CommunityToolkit.Aspire.Hosting.Dapr;

using Hexalith.EventStore.Aspire;

using Microsoft.Extensions.DependencyInjection;

using YamlDotNet.RepresentationModel;

using global::Aspire.Hosting;
using global::Aspire.Hosting.ApplicationModel;
using global::Aspire.Hosting.Eventing;
using global::Aspire.Hosting.Lifecycle;
using global::Aspire.Hosting.Testing;

namespace Hexalith.EventStore.AppHost.Tests.TopologyDrift;

/// <summary>
/// Projects the live Aspire AppHost model, evaluated environment bindings, rendered <c>dapr run</c>
/// CLI arguments, and mounted Dapr YAML resources into a canonical <see cref="TopologyProjection"/>.
/// </summary>
internal static class AppHostTopologyProjector
{
    /// <summary>
    /// Canonical source name for AppHost run-mode projections.
    /// </summary>
    public const string RunModeSourceName = "apphost-run";

    /// <summary>
    /// Canonical source name for AppHost publish-mode projections.
    /// </summary>
    public const string PublishModeSourceName = "apphost-publish";

    /// <summary>
    /// Default deterministic placement address injected when rendering AppHost CLI arguments.
    /// </summary>
    public const string DefaultPlacementAddress = "localhost:6050";

    /// <summary>
    /// Default deterministic scheduler address injected when rendering AppHost CLI arguments.
    /// </summary>
    public const string DefaultSchedulerAddress = "localhost:6060";

    private static readonly string[] ClearedEnvironmentKeys =
    [
        "SKIP_PREREQUISITE_CHECK",
        "EnableKeycloak",
        "EnableOpenBao",
        "OpenBaoHttpPort",
        "EnablePubSubTestSubscriber",
        "Dapr__PlacementHostAddress",
        "Dapr__SchedulerHostAddress",
        "EventStore__StateStoreComponentPath",
        "EventStore__OperationalStateStoreComponentPath",
        "EventStore__PubSubComponentPath",
        "EventStore__SecretStoreComponentPath",
        "EventStore__ResiliencyConfigPath",
        "Authentication__JwtBearer__Authority",
        "Authentication__JwtBearer__Issuer",
        "Authentication__JwtBearer__ValidAudiences__0",
        "Authentication__JwtBearer__AllowedAlgorithms__0",
        "Authentication__JwtBearer__SampleUi__GrantType",
        "Authentication__JwtBearer__SampleUi__Scope",
        "Authentication__JwtBearer__AdminUi__GrantType",
        "Authentication__JwtBearer__AdminUi__Scope",
        "Parameters__external-sample-auth-client-id",
        "Parameters__external-sample-auth-client-secret",
        "Parameters__external-admin-auth-client-id",
        "Parameters__external-admin-auth-client-secret",
        "Parameters__external-eventstore-workload-client-id",
        "Parameters__external-eventstore-workload-client-secret",
    ];

    private static readonly string[] TrackedBindingKeys =
    [
        "EventStore__CommandStatus__StateStoreName",
        "EventStore__Projections__CheckpointStateStoreName",
        "EventStore__Projections__ReadModelStateStoreName",
        "EventStore__Publisher__PubSubName",
        "AdminServer__StateStoreName",
        "EventStore__DataProtection__StateStoreName",
    ];

    /// <summary>
    /// Renders and projects the live AppHost run-mode topology.
    /// </summary>
    /// <param name="includeTestSubscriber">Whether to enable the dev-only test subscriber cohort.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The projected run-mode <see cref="TopologyProjection"/>.</returns>
    public static async Task<TopologyProjection> ProjectRunModeAsync(
        bool includeTestSubscriber = false,
        CancellationToken cancellationToken = default)
    {
        Dictionary<string, string?> saved = CaptureAndClearEnvironment();
        try
        {
            Environment.SetEnvironmentVariable("SKIP_PREREQUISITE_CHECK", "true");
            Environment.SetEnvironmentVariable("EnableKeycloak", "false");
            Environment.SetEnvironmentVariable("EnableOpenBao", "false");
            Environment.SetEnvironmentVariable("Dapr__PlacementHostAddress", DefaultPlacementAddress);
            Environment.SetEnvironmentVariable("Dapr__SchedulerHostAddress", DefaultSchedulerAddress);
            string[] appHostArgs = includeTestSubscriber
                ? ["--environment=Development"]
                : [];
            if (includeTestSubscriber)
            {
                Environment.SetEnvironmentVariable("EnablePubSubTestSubscriber", "true");
            }

            await using IDistributedApplicationTestingBuilder builder = await DistributedApplicationTestingBuilder
                .CreateAsync<Projects.Hexalith_EventStore_AppHost>(appHostArgs)
                .ConfigureAwait(false);

            (Dictionary<string, string[]> sidecarArgs, Dictionary<string, int> allocatedHttpPorts) =
                await RenderDaprRunArgsAsync(builder, cancellationToken).ConfigureAwait(false);
            return await BuildProjectionFromBuilderAsync(
                builder,
                RunModeSourceName,
                profileId: "development-apphost",
                sidecarArgs: sidecarArgs,
                allocatedHttpPorts: allocatedHttpPorts,
                isPublishMode: false,
                cancellationToken: cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            RestoreEnvironment(saved);
        }
    }

    /// <summary>
    /// Renders and projects the live AppHost publish-mode topology.
    /// </summary>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>The projected publish-mode <see cref="TopologyProjection"/>.</returns>
    public static async Task<TopologyProjection> ProjectPublishModeAsync(CancellationToken cancellationToken = default)
    {
        Dictionary<string, string?> saved = CaptureAndClearEnvironment();
        try
        {
            Environment.SetEnvironmentVariable("SKIP_PREREQUISITE_CHECK", "true");
            Environment.SetEnvironmentVariable("EnableKeycloak", "false");
            Environment.SetEnvironmentVariable("EnableOpenBao", "false");
            Environment.SetEnvironmentVariable("Dapr__PlacementHostAddress", DefaultPlacementAddress);
            Environment.SetEnvironmentVariable("Dapr__SchedulerHostAddress", DefaultSchedulerAddress);
            Environment.SetEnvironmentVariable("Authentication__JwtBearer__Authority", "https://identity.example.test/tenant");
            Environment.SetEnvironmentVariable("Authentication__JwtBearer__Issuer", "https://identity.example.test/tenant");
            Environment.SetEnvironmentVariable("Authentication__JwtBearer__ValidAudiences__0", "primary-api");
            Environment.SetEnvironmentVariable("Authentication__JwtBearer__AllowedAlgorithms__0", "RS256");
            Environment.SetEnvironmentVariable("Authentication__JwtBearer__SampleUi__GrantType", "client_credentials");
            Environment.SetEnvironmentVariable("Authentication__JwtBearer__SampleUi__Scope", "sample.read");
            Environment.SetEnvironmentVariable("Authentication__JwtBearer__AdminUi__GrantType", "client_credentials");
            Environment.SetEnvironmentVariable("Authentication__JwtBearer__AdminUi__Scope", "admin.read");
            Environment.SetEnvironmentVariable("Parameters__external-sample-auth-client-id", "sample-ui");
            Environment.SetEnvironmentVariable("Parameters__external-sample-auth-client-secret", Guid.NewGuid().ToString("N"));
            Environment.SetEnvironmentVariable("Parameters__external-admin-auth-client-id", "admin-ui");
            Environment.SetEnvironmentVariable("Parameters__external-admin-auth-client-secret", Guid.NewGuid().ToString("N"));
            Environment.SetEnvironmentVariable("Parameters__external-eventstore-workload-client-id", "eventstore");
            Environment.SetEnvironmentVariable("Parameters__external-eventstore-workload-client-secret", Guid.NewGuid().ToString("N"));

            await using IDistributedApplicationTestingBuilder builder = await DistributedApplicationTestingBuilder
                .CreateAsync<Projects.Hexalith_EventStore_AppHost>(["--AppHost:Operation=publish"])
                .ConfigureAwait(false);

            return await BuildProjectionFromBuilderAsync(
                builder,
                PublishModeSourceName,
                profileId: "apphost-publish-model",
                sidecarArgs: null,
                allocatedHttpPorts: null,
                isPublishMode: true,
                cancellationToken: cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            RestoreEnvironment(saved);
        }
    }

    private static async Task<TopologyProjection> BuildProjectionFromBuilderAsync(
        IDistributedApplicationTestingBuilder builder,
        string sourceName,
        string profileId,
        Dictionary<string, string[]>? sidecarArgs,
        Dictionary<string, int>? allocatedHttpPorts,
        bool isPublishMode,
        CancellationToken cancellationToken)
    {
        string repoRoot = RepositoryProjectPaths.GetRepositoryRoot();
        string daprComponentsDir = Path.Combine(repoRoot, "src", "Hexalith.EventStore.AppHost", "DaprComponents");
        SortedDictionary<string, string> digests = new(StringComparer.Ordinal);
        string ConfiguredPath(string key, string fallback, string resource)
            => DaprComponentPathResolver.ResolveConfiguredOrDefaultPath(daprComponentsDir, builder.Configuration[key], fallback, resource, key);

        (YamlMappingNode Root, string RelativePath) ReadSelected(string selected, string key, string fallback, string resource)
        {
            string configured = ConfiguredPath(key, fallback, resource);
            byte[] content = VerifySelection(configured, selected, sourceName, resource);
            string relative = Path.GetRelativePath(repoRoot, configured).Replace('\\', '/');
            digests[relative] = Convert.ToHexStringLower(System.Security.Cryptography.SHA256.HashData(content));
            using StreamReader reader = new(new MemoryStream(content));
            return (StrictTopologyYamlLoader.LoadText(reader.ReadToEnd(), sourceName, resource), relative);
        }

        // Read bound SDK/runtime/Aspire versions strictly from build files (never from dapr-infrastructure-inventory.yaml).
        (string daprRuntimeVersion, string daprSdkVersion, string aspireAppHostSdkVersion, string aspireHostingDaprVersion) =
            ReadBuildToolingVersions(repoRoot);

        // Parse DaprComponentResource entries from the live Aspire model.
        Dictionary<string, ComponentTopologyEntry> componentsByName = new(StringComparer.Ordinal);
        SortedDictionary<string, string> qualifiedComponentVersions = new(StringComparer.Ordinal);
        foreach (DaprComponentResource daprComponent in builder.Resources.OfType<DaprComponentResource>())
        {
            string? localPath = daprComponent.Options?.LocalPath;
            if (string.IsNullOrWhiteSpace(localPath) || !File.Exists(localPath))
            {
                throw new InvalidDataException(
                    $"source={sourceName}, resource={daprComponent.Name}, field=LocalPath, expected=existing-isolated-yaml, observed={localPath ?? "<missing>"}");
            }

            string key = ResolveComponentPathKey(daprComponent.Name)
                ?? throw new InvalidDataException($"source={sourceName}, resource={daprComponent.Name}, field=componentPathKey, expected=known, observed=unbound");
            string fallback = daprComponent.Name switch
            {
                "tenants-statestore" => "statestore-tenants.yaml",
                "subscriber-proof-state" => "statestore-subscriber-proof.yaml",
                _ => daprComponent.Name + ".yaml",
            };
            (YamlMappingNode root, _) = ReadSelected(localPath, key, fallback, daprComponent.Name);
            ComponentTopologyEntry entry = DaprYamlTopologyParser.ParseComponent(root, sourceName, Path.GetFileName(localPath), key);
            if (entry.Name != daprComponent.Name)
            {
                throw new InvalidDataException($"source={sourceName}, resource={daprComponent.Name}, field=component.name, expected={daprComponent.Name}, observed={entry.Name}");
            }

            if (componentsByName.ContainsKey(entry.Name))
            {
                throw new InvalidDataException(
                    $"source={sourceName}, resource={entry.Name}, field=component.name, expected=unique, observed=duplicate:{entry.Name}");
            }

            componentsByName[entry.Name] = entry;
            qualifiedComponentVersions[entry.Type] = entry.Version;
        }

        // Project every ProjectResource that has a Dapr sidecar, collecting actually mounted resiliency.yaml paths.
        int? ownerPort = null;
        List<WorkloadTopologyEntry> workloads = [];
        List<AclRuleTopologyEntry> aclRules = [];
        List<string> mountedResiliencyPaths = [];

        foreach (ProjectResource project in builder.Resources.OfType<ProjectResource>().OrderBy(static p => p.Name, StringComparer.Ordinal))
        {
            if (!project.TryGetLastAnnotation(out DaprSidecarAnnotation? sidecarAnnotation) || sidecarAnnotation is null)
            {
                continue;
            }

            DaprSidecarOptions? options = sidecarAnnotation.Sidecar.TryGetLastAnnotation(out DaprSidecarOptionsAnnotation? optionsAnnotation)
                ? optionsAnnotation?.Options
                : null;
            string appId = options?.AppId ?? project.Name;

            IReadOnlyDictionary<string, object> env = await EvaluateEnvironmentAsync(builder, project, cancellationToken).ConfigureAwait(false);
            SortedDictionary<string, string> readerAndStoreBindings = new(StringComparer.Ordinal);
            foreach (string envKey in TrackedBindingKeys)
            {
                if (env.TryGetValue(envKey, out object? rawValue))
                {
                    readerAndStoreBindings[envKey.Replace("__", ":", StringComparison.Ordinal)] = rawValue as string ?? "<invalid>";
                }
            }

            string? configPath = options?.Config;
            bool healthEnabled = options?.EnableAppHealthCheck == true;
            string? healthPath = options?.AppHealthCheckPath;
            int? daprHttpPort = options?.DaprHttpPort;
            string? placementAddress = options?.PlacementHostAddress;
            string? schedulerAddress = options?.SchedulerHostAddress;
            List<string> mountedFiles = [];
            bool mountsIsolatedEmpty = false;

            List<string> resourceDirs = [.. options?.ResourcesPaths ?? []];
            if (!isPublishMode)
            {
                if (sidecarArgs is null
                    || !sidecarArgs.Remove(appId, out string[]? cli)
                    || allocatedHttpPorts is null
                    || !allocatedHttpPorts.Remove(appId, out int allocatedPort))
                {
                    throw new InvalidDataException($"source={sourceName}, resource={appId}, field=--app-id, expected={appId}, observed=<missing>");
                }

                if (daprHttpPort.HasValue && daprHttpPort.Value != allocatedPort)
                {
                    throw new InvalidDataException($"source={sourceName}, resource={appId}, field=--dapr-http-port, expected={daprHttpPort.Value.ToString(CultureInfo.InvariantCulture)}, observed={allocatedPort.ToString(CultureInfo.InvariantCulture)}");
                }

                ValidateRenderedArgs(cli, appId, configPath, healthEnabled, healthPath, placementAddress, schedulerAddress, daprHttpPort ?? allocatedPort);
                resourceDirs = [.. GetFlagValues(cli, "--resources-path")];
                string[] expectedDirs = [.. options?.ResourcesPaths ?? [], .. sidecarAnnotation.Sidecar.Annotations
                    .OfType<DaprComponentReferenceAnnotation>().Select(static rel => Path.GetDirectoryName(rel.Component.Options!.LocalPath!)!)];
                if (!resourceDirs.Order(StringComparer.Ordinal).SequenceEqual(expectedDirs.Order(StringComparer.Ordinal)))
                {
                    throw new InvalidDataException($"source={sourceName}, resource={appId}, field=--resources-path, expected={string.Join(",", expectedDirs)}, observed={string.Join(",", resourceDirs)}");
                }
            }

            if (appId == "eventstore")
            {
                // Projects are sorted by name, so the verified gateway listener precedes Admin.
                ownerPort = daprHttpPort;
                ValidateProjectionTransport(env, sourceName);
            }

            foreach (string dir in resourceDirs)
            {
                if (!Directory.Exists(dir))
                {
                    throw new InvalidDataException($"source={sourceName}, resource={appId}, field=--resources-path, expected=existing-directory, observed={dir}");
                }

                foreach (string file in Directory.EnumerateFileSystemEntries(dir))
                {
                    string fileName = Path.GetFileName(file);
                    mountedFiles.Add(fileName);
                    if (fileName == "resiliency.yaml")
                    {
                        mountedResiliencyPaths.Add(file);
                    }
                }
            }

            mountsIsolatedEmpty = resourceDirs.Count > 0 && mountedFiles.Count == 0;
            mountedFiles.Sort(StringComparer.Ordinal);

            List<string> referencedComponents = sidecarAnnotation.Sidecar.Annotations
                .OfType<DaprComponentReferenceAnnotation>()
                .Select(static rel => rel.Component.Name)
                .Distinct(StringComparer.Ordinal)
                .Order(StringComparer.Ordinal)
                .ToList();

            string? configName = null;
            string? configFile = null;
            string? configRelativePath = null;
            string? aclDefaultAction = null;
            string? aclTrustDomain = null;
            (string Key, string File)? policy = appId switch
            {
                "eventstore" => ("EventStore:DaprConfigPath", "accesscontrol.yaml"),
                "eventstore-admin" => ("AdminServer:DaprConfigPath", "accesscontrol.eventstore-admin.yaml"),
                "tenants" => ("Tenants:DaprConfigPath", "accesscontrol.tenants.yaml"),
                "sample" => ("Sample:DaprConfigPath", "accesscontrol.sample.yaml"),
                _ => null,
            };
            string? expectedConfig = policy is { } binding ? ConfiguredPath(binding.Key, binding.File, appId) : null;
            if (configPath != expectedConfig)
            {
                throw new InvalidDataException($"source={sourceName}, resource={appId}, field=--config, expected={expectedConfig}, observed={configPath}");
            }

            if (configPath is not null && policy is { } acl)
            {
                configFile = Path.GetFileName(configPath);
                (YamlMappingNode aclRoot, configRelativePath) = ReadSelected(configPath, acl.Key, acl.File, appId);
                (configName, aclDefaultAction, aclTrustDomain, IReadOnlyList<AclRuleTopologyEntry> rules) =
                    DaprYamlTopologyParser.ParseAccessControl(aclRoot, sourceName, appId, configFile);
                aclRules.AddRange(rules);
            }

            string? resiliencyRelativePath = mountedFiles.Contains("resiliency.yaml", StringComparer.Ordinal)
                ? Path.GetRelativePath(repoRoot, ConfiguredPath("EventStore:ResiliencyConfigPath", "resiliency.yaml", "resiliency")).Replace('\\', '/')
                : null;
            List<string> pathKeys = ResolveWorkloadPathKeys(appId, referencedComponents, mountedFiles);
            List<string> principals = ResolveWorkloadPrincipalReferences(project, env);

            workloads.Add(new WorkloadTopologyEntry(
                ResourceName: project.Name,
                AppId: appId,
                ReceivingSidecarConfigName: configName,
                ReceivingSidecarConfigFile: configFile,
                AclDefaultAction: aclDefaultAction,
                AclTrustDomain: aclTrustDomain,
                AppHealthEnabled: healthEnabled,
                AppHealthPath: healthPath,
                DaprHttpPort: daprHttpPort,
                PlacementHostAddress: placementAddress,
                SchedulerHostAddress: schedulerAddress,
                ReferencedComponents: referencedComponents,
                MountedResourceFiles: mountedFiles,
                MountsIsolatedEmptyResourcesDirectory: mountsIsolatedEmpty,
                ReaderAndStoreBindings: readerAndStoreBindings,
                ComponentPathKeys: pathKeys,
                PrincipalReferences: principals,
                AdminProfile: env.TryGetValue("AdminServer__Profile", out object? profile) ? profile as string ?? "<invalid>" : null,
                HasOwnerEndpoint: ValidateOwnerEndpoint(env, appId, ownerPort, isPublishMode),
                ReceivingSidecarConfigRelativePath: configRelativePath,
                ResiliencyConfigRelativePath: resiliencyRelativePath));
        }

        if (sidecarArgs?.Count > 0 || allocatedHttpPorts?.Count > 0)
        {
            throw new InvalidDataException($"source={sourceName}, resource=sidecars, field=--app-id, expected=<absent>, observed={string.Join(",", (sidecarArgs?.Keys ?? Enumerable.Empty<string>()).Union(allocatedHttpPorts?.Keys ?? Enumerable.Empty<string>(), StringComparer.Ordinal))}");
        }

        // Parse resiliency strictly from ALL mounted sidecar --resources-path files and assert parity across sidecars.
        IReadOnlyList<ResiliencyTargetTopologyEntry> resiliencyTargets = [];
        if (mountedResiliencyPaths.Count > 0)
        {
            string primaryResiliencyPath = mountedResiliencyPaths[0];
            (YamlMappingNode primaryRoot, _) = ReadSelected(primaryResiliencyPath, "EventStore:ResiliencyConfigPath", "resiliency.yaml", "resiliency");
            resiliencyTargets = DaprYamlTopologyParser.ParseResiliencyTargets(primaryRoot, sourceName, "resiliency.yaml");

            for (int i = 1; i < mountedResiliencyPaths.Count; i++)
            {
                string additionalPath = mountedResiliencyPaths[i];
                (YamlMappingNode additionalRoot, _) = ReadSelected(additionalPath, "EventStore:ResiliencyConfigPath", "resiliency.yaml", "resiliency");
                IReadOnlyList<ResiliencyTargetTopologyEntry> additionalTargets = DaprYamlTopologyParser.ParseResiliencyTargets(additionalRoot, sourceName, "resiliency.yaml");
                if (!resiliencyTargets.SequenceEqual(additionalTargets))
                {
                    throw new InvalidDataException(
                        $"source={sourceName}, resource=resiliency.yaml, field=mountedResiliencyParity, expected={string.Join(",", resiliencyTargets.Select(static t => t.TargetKey))}, observed={string.Join(",", additionalTargets.Select(static t => t.TargetKey))}");
                }
            }
        }

        workloads.Sort(static (a, b) => string.CompareOrdinal(a.AppId, b.AppId));
        aclRules.Sort(static (a, b) => string.CompareOrdinal(a.RuleKey, b.RuleKey));
        List<ComponentTopologyEntry> components = [.. componentsByName.Values.OrderBy(static c => c.Name, StringComparer.Ordinal)];

        string conflictGuardMode = componentsByName.TryGetValue("statestore", out ComponentTopologyEntry? actorStore)
            ? string.Equals(actorStore.Type, "state.redis", StringComparison.Ordinal)
                ? "local-redis-dev-no-path-c1-guard"
                : $"apphost-state-store:{actorStore.Type}"
            : "apphost-missing-actor-statestore";

        ConflictGuardPosture posture = new(
            ConflictGuardMode: conflictGuardMode,
            GuardedInitRestorePosture: "unmodeled-in-apphost",
            DaprRuntimeVersion: daprRuntimeVersion,
            DaprSdkVersion: daprSdkVersion,
            AspireAppHostSdkVersion: aspireAppHostSdkVersion,
            AspireHostingDaprVersion: aspireHostingDaprVersion,
            QualifiedComponentVersions: qualifiedComponentVersions);

        List<ProviderLaneStatus> lanes =
        [
            new ProviderLaneStatus(
                LaneId: isPublishMode ? "apphost-publish-model" : "apphost-run-model",
                Provider: "state.redis+pubsub.redis",
                Scope: "deterministic-apphost-model",
                State: LaneVerificationState.Verified,
                Reason: "Live Aspire AppHost model, sidecar CLI arguments, environment bindings, and isolated component staging verified.",
                OwnerStory: "5.8"),
            new ProviderLaneStatus(
                LaneId: "production-postgresql-kafka-v1",
                Provider: "state.postgresql+pubsub.kafka",
                Scope: "hosted-production-runtime",
                State: LaneVerificationState.Unproven,
                Reason: "Local AppHost uses Redis dev components; hosted PostgreSQL/Kafka production qualification remains owned by Story 5.7.",
                OwnerStory: "5.7"),
        ];

        return new TopologyProjection(
            SourceName: sourceName,
            ProfileId: profileId,
            Posture: posture,
            Workloads: workloads,
            Components: components,
            AclRules: aclRules,
            Subscriptions: [],
            ResiliencyTargets: resiliencyTargets,
            LaneStatuses: lanes,
            SourceFileDigests: digests);
    }

    private static async Task<(Dictionary<string, string[]> Args, Dictionary<string, int> AllocatedHttpPorts)> RenderDaprRunArgsAsync(
        IDistributedApplicationTestingBuilder builder,
        CancellationToken cancellationToken)
    {
        await using ServiceProvider services = builder.Services.BuildServiceProvider();
        DistributedApplicationEventing eventing = new();
        DistributedApplicationModel model = new(builder.Resources);

        foreach (IDistributedApplicationEventingSubscriber subscriber in services
            .GetServices<IDistributedApplicationEventingSubscriber>()
            .Where(static s => string.Equals(s.GetType().Name, "DaprDistributedApplicationLifecycleHook", StringComparison.Ordinal)))
        {
            await subscriber.SubscribeAsync(eventing, builder.ExecutionContext, cancellationToken).ConfigureAwait(false);
        }

        await eventing.PublishAsync(new BeforeStartEvent(services, model), cancellationToken).ConfigureAwait(false);

        Dictionary<string, string[]> result = new(StringComparer.Ordinal);
        Dictionary<string, int> allocatedHttpPorts = new(StringComparer.Ordinal);
        HashSet<int> usedHttpPorts = [];
        int syntheticPort = 46000;
        foreach (ExecutableResource executable in model.Resources
            .OfType<ExecutableResource>()
            .Where(static resource => resource.Name.EndsWith("-dapr-cli", StringComparison.Ordinal)))
        {
            int? allocatedHttpPort = null;
            foreach (EndpointAnnotation endpoint in executable.Annotations.OfType<EndpointAnnotation>())
            {
                int selected = endpoint.Port ?? endpoint.TargetPort ?? syntheticPort++;
                int targetPort = endpoint.TargetPort ?? selected;
                endpoint.AllocatedEndpoint = new AllocatedEndpoint(
                    endpoint,
                    "127.0.0.1",
                    selected,
                    targetPortExpression: targetPort.ToString(CultureInfo.InvariantCulture));
                if (string.Equals(endpoint.Name, "http", StringComparison.Ordinal))
                {
                    if (allocatedHttpPort.HasValue)
                    {
                        throw new InvalidDataException($"source={RunModeSourceName}, resource={executable.Name}, field=--dapr-http-port, expected=single-http-endpoint, observed=duplicate");
                    }

                    allocatedHttpPort = targetPort;
                }
            }

            if (!allocatedHttpPort.HasValue || !usedHttpPorts.Add(allocatedHttpPort.Value))
            {
                throw new InvalidDataException($"source={RunModeSourceName}, resource={executable.Name}, field=--dapr-http-port, expected=unique-allocated-http-port, observed={allocatedHttpPort?.ToString(CultureInfo.InvariantCulture) ?? "<missing>"}");
            }

            List<object> rawArgs = [];
            foreach (CommandLineArgsCallbackAnnotation callback in executable.Annotations.OfType<CommandLineArgsCallbackAnnotation>())
            {
                await callback.Callback(new CommandLineArgsCallbackContext(rawArgs, executable, cancellationToken)).ConfigureAwait(false);
            }

            string[] args = new string[rawArgs.Count];
            for (int i = 0; i < rawArgs.Count; i++)
            {
                args[i] = rawArgs[i] is IValueProvider provider
                    ? (await provider.GetValueAsync(cancellationToken).ConfigureAwait(false)) ?? string.Empty
                    : rawArgs[i]?.ToString() ?? string.Empty;
            }

            string appId = AddRenderedArgs(result, args);
            allocatedHttpPorts[appId] = allocatedHttpPort.Value;
        }

        return (result, allocatedHttpPorts);
    }

    private static async Task<IReadOnlyDictionary<string, object>> EvaluateEnvironmentAsync(
        IDistributedApplicationTestingBuilder builder,
        ProjectResource project,
        CancellationToken cancellationToken)
    {
        Dictionary<string, object> env = new(StringComparer.Ordinal);
        foreach (EnvironmentCallbackAnnotation callback in project.Annotations.OfType<EnvironmentCallbackAnnotation>())
        {
            await callback.Callback(new EnvironmentCallbackContext(builder.ExecutionContext, project, env, cancellationToken))
                .ConfigureAwait(false);
        }

        return env;
    }

    private static string? ResolveComponentPathKey(string componentName)
        => componentName switch
        {
            "statestore" => "EventStore:StateStoreComponentPath",
            "operational-statestore" => "EventStore:OperationalStateStoreComponentPath",
            "tenants-statestore" => "Tenants:StateStoreComponentPath",
            "pubsub" => "EventStore:PubSubComponentPath",
            "subscriber-proof-state" => "TestSubscriber:StateStoreComponentPath",
            _ => null,
        };

    private static List<string> ResolveWorkloadPathKeys(
        string appId,
        IReadOnlyList<string> referencedComponents,
        IReadOnlyList<string> mountedFiles)
    {
        List<string> keys = [];
        foreach (string component in referencedComponents)
        {
            string? key = ResolveComponentPathKey(component);
            if (key is not null)
            {
                keys.Add(key);
            }
        }

        if (string.Equals(appId, "eventstore", StringComparison.Ordinal)
            && mountedFiles.Contains("resiliency.yaml", StringComparer.Ordinal))
        {
            keys.Add("EventStore:ResiliencyConfigPath");
        }

        return [.. keys.Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal)];
    }

    private static (string DaprRuntime, string DaprSdk, string AspireAppHostSdk, string AspireHostingDapr) ReadBuildToolingVersions(string repoRoot)
    {
        string appHostCsprojPath = Path.Combine(repoRoot, "src", "Hexalith.EventStore.AppHost", "Hexalith.EventStore.AppHost.csproj");
        XDocument appHostDoc = XDocument.Load(appHostCsprojPath);
        string sdkAttr = appHostDoc.Root?.Attribute("Sdk")?.Value ?? string.Empty;
        string aspireAppHostSdk = sdkAttr.Contains('/', StringComparison.Ordinal)
            ? sdkAttr.Split('/', 2)[1]
            : "<missing>";

        string packagesPropsPath = Path.Combine(repoRoot, "references", "Hexalith.Builds", "Props", "Directory.Packages.props");
        XDocument propsDoc = XDocument.Load(packagesPropsPath);
        string daprRuntime = propsDoc.Descendants("HexalithDaprRuntimeVersion").FirstOrDefault()?.Value.Trim() ?? "<missing>";
        string aspireHostingDapr = propsDoc.Descendants("HexalithAspireHostingDaprVersion").FirstOrDefault()?.Value.Trim() ?? "<missing>";
        string daprSdk = propsDoc.Descendants("PackageVersion")
            .FirstOrDefault(static e => string.Equals(e.Attribute("Include")?.Value, "Dapr.Client", StringComparison.Ordinal))
            ?.Attribute("Version")?.Value.Trim() ?? "<missing>";

        return (daprRuntime, daprSdk, aspireAppHostSdk, aspireHostingDapr);
    }

    private static List<string> ResolveWorkloadPrincipalReferences(ProjectResource project, IReadOnlyDictionary<string, object> env)
    {
        HashSet<string> principals = new(StringComparer.Ordinal);
        if (HasConfiguredEnvValue(env, "Authentication__JwtBearer__SigningKey"))
        {
            _ = principals.Add("secret:gateway-jwt-signing-key");
        }

        if (HasConfiguredEnvValue(env, "APP_API_TOKEN")
            || HasConfiguredEnvValue(env, "EventStore__AppChannelToken")
            || project.Annotations.OfType<EventStoreAppChannelTokenBindingAnnotation>().Any())
        {
            _ = principals.Add("secret:app-channel-token");
        }

        if (HasConfiguredEnvValue(env, "Authentication__WorkloadIssuer__ClientSecret"))
        {
            _ = principals.Add("secret:workload-issuer-client-secret");
        }

        if (HasConfiguredEnvValue(env, "Authentication__WorkloadIssuer__ClientId")
            || HasConfiguredEnvValue(env, "Authentication__WorkloadIssuer__Workload"))
        {
            _ = principals.Add("workload:gateway-workload");
        }

        return [.. principals.Order(StringComparer.Ordinal)];
    }

    /// <summary>Validates the local Admin binding without retaining or logging the endpoint.</summary>
    internal static bool ValidateOwnerEndpoint(IReadOnlyDictionary<string, object> env, string appId, int? ownerPort, bool publish)
    {
        const string Key = "AdminServer:EventStoreDaprHttpEndpoint";
        bool required = !publish && appId == "eventstore-admin";
        object[] bindings = [.. env.Where(static pair => pair.Key.Replace("__", ":", StringComparison.Ordinal)
            .Equals(Key, StringComparison.OrdinalIgnoreCase)).Select(static pair => pair.Value)];
        bool present = bindings.Length > 0;
        if (present != required || (required && (ownerPort is null || bindings is not [string value]
            || value != $"http://localhost:{ownerPort.Value.ToString(CultureInfo.InvariantCulture)}")))
        {
            string expected = required ? "gateway-sidecar" : "<absent>";
            throw new InvalidDataException($"source={(publish ? PublishModeSourceName : RunModeSourceName)}, resource={appId}, field=hasOwnerEndpoint, expected={expected}, observed={(present ? "<invalid>" : "<missing>")}");
        }

        return present;
    }

    /// <summary>Checks only the effective gateway transport override emitted by the AppHost.</summary>
    internal static void ValidateProjectionTransport(IReadOnlyDictionary<string, object> env, string source)
    {
        foreach ((string key, object value) in env)
        {
            if (key.Replace("__", ":", StringComparison.Ordinal).Equals("EventStore:ProjectionChanges:Transport", StringComparison.OrdinalIgnoreCase)
                && value is not "Direct")
            {
                throw new InvalidDataException($"source={source}, resource=eventstore, field=EventStore:ProjectionChanges:Transport, expected=Direct, observed={value as string ?? "<invalid>"}");
            }
        }
    }

    /// <summary>Tests binding presence without retaining any endpoint or credential value.</summary>
    internal static bool HasConfiguredEnvValue(IReadOnlyDictionary<string, object> env, string key)
        => env.TryGetValue(key, out object? value)
            && value is not null
            && (value is not string s || !string.IsNullOrWhiteSpace(s));

    /// <summary>Validates staged bytes against the exact configured resource before parsing or hashing.</summary>
    internal static byte[] VerifySelection(string configured, string selected, string source, string resource)
    {
        byte[] content = File.ReadAllBytes(selected);
        if (Path.GetFileName(configured) != Path.GetFileName(selected) || !content.AsSpan().SequenceEqual(File.ReadAllBytes(configured)))
        {
            throw new InvalidDataException($"source={source}, resource={resource}, field=selectedYaml, expected={Path.GetFileName(configured)}:{StrictTopologyYamlLoader.ComputeFileSha256Hex(configured)}, observed={Path.GetFileName(selected)}:{StrictTopologyYamlLoader.ComputeFileSha256Hex(selected)}");
        }

        return content;
    }

    /// <summary>Rejects missing, duplicate and ambiguous rendered identities.</summary>
    internal static string AddRenderedArgs(Dictionary<string, string[]> rendered, string[] args)
    {
        string[] ids = GetFlagValues(args, "--app-id");
        if (ids.Length != 1 || !rendered.TryAdd(ids[0], args))
        {
            throw new InvalidDataException($"source={RunModeSourceName}, resource=sidecars, field=--app-id, expected=one unique identity, observed={string.Join(",", ids)}");
        }

        return ids[0];
    }

    /// <summary>Requires the emitted arguments to agree with every pinned option.</summary>
    internal static void ValidateRenderedArgs(string[] args, string appId, string? config, bool health, string? healthPath,
        string? placement, string? scheduler, int port)
    {
        int separator = Array.IndexOf(args, "--");
        string[] sidecarArgs = separator >= 0 ? args[..separator] : args;

        Require("--app-id", appId);
        Require("--config", config);
        Require("--app-health-check-path", healthPath);
        Require("--placement-host-address", placement);
        Require("--scheduler-host-address", scheduler);
        int healthFlags = sidecarArgs.Count(static arg => arg == "--enable-app-health-check");
        if (healthFlags != (health ? 1 : 0) || sidecarArgs.Any(static arg => arg.StartsWith("--enable-app-health-check=", StringComparison.Ordinal)))
        {
            throw new InvalidDataException($"source={RunModeSourceName}, resource={appId}, field=--enable-app-health-check, expected={health}, observed={healthFlags}");
        }

        string[] ports = GetFlagValues(sidecarArgs, "--dapr-http-port");
        if (ports.Length != 1 || !int.TryParse(ports[0], NumberStyles.None, CultureInfo.InvariantCulture, out int actual)
            || actual is < 1 or > 65535 || port != actual)
        {
            throw new InvalidDataException($"source={RunModeSourceName}, resource={appId}, field=--dapr-http-port, expected={port.ToString(CultureInfo.InvariantCulture)}, observed={string.Join(",", ports)}");
        }

        void Require(string flag, string? expected)
        {
            string[] values = GetFlagValues(sidecarArgs, flag);
            if (expected is null ? values.Length != 0 : values.Length != 1 || values[0] != expected)
            {
                throw new InvalidDataException($"source={RunModeSourceName}, resource={appId}, field={flag}, expected={expected ?? "<absent>"}, observed={string.Join(",", values)}");
            }
        }
    }

    private static string[] GetFlagValues(string[] args, string flag)
    {
        List<string> values = [];
        for (int i = 0; i < args.Length; i++)
        {
            if (args[i] == "--")
            {
                break;
            }

            if (args[i].StartsWith(flag + "=", StringComparison.Ordinal)
                || (args[i] == flag && (i + 1 == args.Length || string.IsNullOrWhiteSpace(args[i + 1]) || args[i + 1].StartsWith("--", StringComparison.Ordinal))))
            {
                throw new InvalidDataException($"source={RunModeSourceName}, resource=sidecars, field={flag}, expected=separate non-empty value, observed=malformed");
            }

            if (args[i] == flag)
            {
                values.Add(args[i + 1]);
                i++;
            }
        }

        return [.. values];
    }

    private static Dictionary<string, string?> CaptureAndClearEnvironment()
    {
        Dictionary<string, string?> saved = new(StringComparer.Ordinal);
        foreach (string key in ClearedEnvironmentKeys)
        {
            saved[key] = Environment.GetEnvironmentVariable(key);
            Environment.SetEnvironmentVariable(key, null);
        }

        return saved;
    }

    private static void RestoreEnvironment(IReadOnlyDictionary<string, string?> saved)
    {
        foreach ((string key, string? value) in saved)
        {
            Environment.SetEnvironmentVariable(key, value);
        }
    }
}
