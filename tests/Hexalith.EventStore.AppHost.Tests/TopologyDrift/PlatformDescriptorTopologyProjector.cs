using System.Text.Json;

using Hexalith.EventStore.Aspire;

namespace Hexalith.EventStore.AppHost.Tests.TopologyDrift;

/// <summary>
/// Projects the read-only Platform composition descriptor
/// (<c>references/Hexalith.Platform/src/Hexalith.Platform.Composition/Declarations/eventstore.json</c>)
/// and the repository module manifest (<c>module/hexalith.module-manifest.v2.json</c>) into comparable
/// <see cref="TopologyProjection"/> instances without starting a second AppHost.
/// </summary>
internal static class PlatformDescriptorTopologyProjector
{
    /// <summary>
    /// Canonical source name for the read-only Platform descriptor projection.
    /// </summary>
    public const string PlatformSourceName = "platform-descriptor";

    /// <summary>
    /// Canonical source name for the repository module manifest projection.
    /// </summary>
    public const string ModuleManifestSourceName = "module-manifest";

    /// <summary>
    /// Relative path to the read-only Platform EventStore declaration inside the repository.
    /// </summary>
    public const string PlatformDescriptorRelativePath =
        "references/Hexalith.Platform/src/Hexalith.Platform.Composition/Declarations/eventstore.json";

    /// <summary>
    /// Relative path to the repository module manifest.
    /// </summary>
    public const string ModuleManifestRelativePath = "module/hexalith.module-manifest.v2.json";

    /// <summary>
    /// Projects the repository's <c>module/hexalith.module-manifest.v2.json</c>.
    /// </summary>
    /// <returns>The module manifest <see cref="TopologyProjection"/>.</returns>
    public static TopologyProjection ProjectRepositoryModuleManifest()
    {
        string repoRoot = RepositoryProjectPaths.GetRepositoryRoot();
        string fullPath = Path.Combine(repoRoot, "module", "hexalith.module-manifest.v2.json");
        return ProjectManifestFile(fullPath, ModuleManifestSourceName, ModuleManifestRelativePath);
    }

    /// <summary>
    /// Projects the read-only Platform descriptor if present, or returns an explicit
    /// <see cref="LaneVerificationState.Unproven"/> projection if absent.
    /// </summary>
    /// <param name="overridePath">Optional explicit path for negative/absent-file tests.</param>
    /// <returns>The Platform descriptor <see cref="TopologyProjection"/>.</returns>
    public static TopologyProjection ProjectPlatformDescriptor(string? overridePath = null)
    {
        string repoRoot = RepositoryProjectPaths.GetRepositoryRoot();
        string fullPath = overridePath ?? Path.Combine(
            repoRoot,
            "references",
            "Hexalith.Platform",
            "src",
            "Hexalith.Platform.Composition",
            "Declarations",
            "eventstore.json");

        if (!File.Exists(fullPath))
        {
            return new TopologyProjection(
                SourceName: PlatformSourceName,
                ProfileId: "platform-descriptor-absent",
                Posture: new ConflictGuardPosture(
                    ConflictGuardMode: "unproven-platform-descriptor-absent",
                    GuardedInitRestorePosture: "unproven-platform-descriptor-absent",
                    DaprRuntimeVersion: "unproven",
                    DaprSdkVersion: "unproven",
                    AspireAppHostSdkVersion: "unproven",
                    AspireHostingDaprVersion: "unproven",
                    QualifiedComponentVersions: new Dictionary<string, string>(StringComparer.Ordinal)),
                Workloads: [],
                Components: [],
                AclRules: [],
                Subscriptions: [],
                ResiliencyTargets: [],
                LaneStatuses:
                [
                    new ProviderLaneStatus(
                        LaneId: "platform-descriptor-read-only",
                        Provider: "hexalith-platform-declaration",
                        Scope: "read-only-descriptor-parity",
                        State: LaneVerificationState.Unproven,
                        Reason: $"Read-only Platform descriptor not found at '{PlatformDescriptorRelativePath}'.",
                        OwnerStory: "5.8"),
                    new ProviderLaneStatus(
                        LaneId: "platform-hosted-runtime",
                        Provider: "hexalith-platform-composition",
                        Scope: "hosted-platform-runtime",
                        State: LaneVerificationState.Unproven,
                        Reason: "Platform hosted composition runtime is not executed in EventStore unit/AppHost tests.",
                        OwnerStory: "5.7"),
                ],
                SourceFileDigests: new Dictionary<string, string>(StringComparer.Ordinal));
        }

        string relativeKey = overridePath is null
            ? PlatformDescriptorRelativePath
            : Path.GetFileName(overridePath);
        return ProjectManifestFile(fullPath, PlatformSourceName, relativeKey);
    }

    private static TopologyProjection ProjectManifestFile(string fullPath, string sourceName, string relativeDigestKey)
    {
        using JsonDocument doc = JsonDocument.Parse(File.ReadAllBytes(fullPath));
        JsonElement root = doc.RootElement;
        JsonElement module = root.GetProperty("modules").EnumerateArray()
            .Single(static m => string.Equals(m.GetProperty("identity").GetProperty("moduleId").GetString(), "eventstore", StringComparison.Ordinal));

        JsonElement serversByModule = module.GetProperty("identity").GetProperty("servers");
        if (serversByModule.GetArrayLength() != 1 || serversByModule[0].GetProperty("id").GetString() != "gateway")
        {
            string ids = string.Join(",", serversByModule.EnumerateArray().Select(static s => s.GetProperty("id").GetString()));
            throw new InvalidDataException($"source={sourceName}, resource=eventstore, field=identity.servers, expected=gateway, observed={ids}");
        }

        JsonElement gatewayServer = serversByModule[0];
        string appId = gatewayServer.GetProperty("appId").GetString() ?? string.Empty;
        string resourceId = gatewayServer.GetProperty("resourceId").GetString() ?? string.Empty;

        SortedDictionary<string, string> readerBindings = new(StringComparer.Ordinal);
        HashSet<string> stateRecoveryClasses = new(StringComparer.Ordinal);
        HashSet<string> eventsRecoveryClasses = new(StringComparer.Ordinal);
        foreach (JsonElement daprEntry in module.GetProperty("runtime").GetProperty("dapr").EnumerateArray())
        {
            string capability = daprEntry.GetProperty("capability").GetString() ?? string.Empty;
            string configKey = daprEntry.GetProperty("configurationKey").GetString() ?? string.Empty;
            string recoveryClass = daprEntry.GetProperty("recoveryClass").GetString() ?? string.Empty;
            if (!readerBindings.TryAdd(configKey, $"{capability}:{recoveryClass}"))
            {
                throw new InvalidDataException(
                    $"source={sourceName}, resource={appId}, field=runtime.dapr.{configKey}, expected=unique-configurationKey, observed=duplicate:{configKey}");
            }

            if (string.Equals(capability, "state", StringComparison.Ordinal))
            {
                _ = stateRecoveryClasses.Add(recoveryClass);
            }
            else if (string.Equals(capability, "pubsub", StringComparison.Ordinal))
            {
                _ = eventsRecoveryClasses.Add(recoveryClass);
            }
        }

        if (stateRecoveryClasses.Count != 1)
        {
            throw new InvalidDataException(
                $"source={sourceName}, resource={appId}, field=runtime.dapr.state.recoveryClass, expected=single-consistent-recoveryClass, observed={string.Join(",", stateRecoveryClasses.Order(StringComparer.Ordinal))}");
        }

        if (eventsRecoveryClasses.Count != 1)
        {
            throw new InvalidDataException(
                $"source={sourceName}, resource={appId}, field=runtime.dapr.pubsub.recoveryClass, expected=single-consistent-recoveryClass, observed={string.Join(",", eventsRecoveryClasses.Order(StringComparer.Ordinal))}");
        }

        foreach (JsonElement entry in module.GetProperty("runtime").GetProperty("dapr").EnumerateArray())
        {
            string key = entry.GetProperty("configurationKey").GetString()!;
            if (!entry.TryGetProperty("servers", out JsonElement servers)
                || servers.ValueKind != JsonValueKind.Array || servers.GetArrayLength() != 1
                || servers[0].GetString() != "gateway")
            {
                throw new InvalidDataException($"source={sourceName}, resource={appId}, field=runtime.dapr.{key}.servers, expected=[gateway], observed={servers}");
            }
        }

        string stateRecovery = stateRecoveryClasses.Single();
        string eventsRecovery = eventsRecoveryClasses.Single();

        List<string> componentPathKeys = [];
        Dictionary<string, string> secretKeys = new(StringComparer.Ordinal);
        foreach (JsonElement ext in module.GetProperty("runtime").GetProperty("extensions").EnumerateArray())
        {
            foreach (JsonElement input in ext.GetProperty("configurationInputs").EnumerateArray())
            {
                string key = input.GetProperty("key").GetString() ?? string.Empty;
                string normalized = key.Replace("__", ":", StringComparison.Ordinal);
                if (normalized.Equals("AdminServer:StateStoreName", StringComparison.OrdinalIgnoreCase)
                    || normalized.Equals("AdminServer:EventStoreDaprHttpEndpoint", StringComparison.OrdinalIgnoreCase))
                {
                    throw new InvalidDataException($"source={sourceName}, resource={appId}, field=configurationInputs.{key}, expected=<absent>, observed=present");
                }

                if (input.GetProperty("source").GetString() == "secret"
                    && !secretKeys.TryAdd(input.GetProperty("reference").GetString()!, key))
                {
                    throw new InvalidDataException($"source={sourceName}, resource={appId}, field=secretInput, expected=unique, observed={key}");
                }

                if (key.EndsWith("Path", StringComparison.Ordinal))
                {
                    componentPathKeys.Add(key);
                }
            }
        }

        componentPathKeys.Sort(StringComparer.Ordinal);

        List<string> principals = [];
        foreach (JsonElement secret in module.GetProperty("integration").GetProperty("secrets").EnumerateArray())
        {
            string name = secret.GetProperty("name").GetString()!;
            string? configurationKey = secret.GetProperty("configurationKey").GetString();
            if (!secretKeys.Remove(name, out string? expectedKey) || configurationKey != expectedKey)
            {
                throw new InvalidDataException($"source={sourceName}, resource={appId}, field=secret.{name}.configurationKey, expected={expectedKey ?? "<missing>"}, observed={configurationKey}");
            }

            principals.Add($"secret:{name}={configurationKey}");
        }

        if (secretKeys.Count > 0)
        {
            throw new InvalidDataException($"source={sourceName}, resource={appId}, field=secretInputs, expected=bound, observed={string.Join(",", secretKeys.Keys)}");
        }

        foreach (JsonElement identity in module.GetProperty("integration").GetProperty("identityNeeds").EnumerateArray())
        {
            principals.Add($"workload:{identity.GetProperty("name").GetString()}");
        }

        principals.Sort(StringComparer.Ordinal);

        List<AclRuleTopologyEntry> aclRules = [];
        foreach (JsonElement iface in module.GetProperty("surfaces").GetProperty("interfaces").EnumerateArray())
        {
            if (!iface.TryGetProperty("server", out JsonElement receiver) || receiver.GetString() != "gateway")
            {
                throw new InvalidDataException($"source={sourceName}, resource={appId}, field=interfaces.server, expected=gateway, observed={receiver}");
            }

            foreach (JsonElement rule in iface.GetProperty("invocationRules").EnumerateArray())
            {
                string caller = rule.GetProperty("caller").GetString() ?? string.Empty;
                string path = rule.GetProperty("path").GetString() ?? string.Empty;
                foreach (JsonElement verbEl in rule.GetProperty("verbs").EnumerateArray())
                {
                    string verb = verbEl.GetString() ?? string.Empty;
                    aclRules.Add(new AclRuleTopologyEntry(
                        ReceiverAppId: appId,
                        ConfigurationName: "manifest-interface",
                        ReceiverDefaultAction: "deny",
                        ReceiverTrustDomain: "manifest-logical",
                        CallerAppId: caller,
                        CallerDefaultAction: "deny",
                        CallerNamespace: "manifest-logical",
                        CallerTrustDomain: "manifest-logical",
                        OperationPath: path,
                        HttpVerb: verb,
                        Action: "allow"));
                }
            }
        }

        aclRules.Sort(static (a, b) => string.CompareOrdinal(a.RuleKey, b.RuleKey));

        List<SubscriptionTopologyEntry> subscriptions = [];
        foreach (JsonElement topicEl in module.GetProperty("integration").GetProperty("topics").EnumerateArray())
        {
            string topicName = topicEl.GetProperty("name").GetString() ?? string.Empty;
            if (topicEl.TryGetProperty("subscription", out JsonElement subEl) && subEl.ValueKind == JsonValueKind.Object)
            {
                string subTopic = subEl.GetProperty("topic").GetString() ?? topicName;
                string route = subEl.GetProperty("route").GetString() ?? string.Empty;
                string server = subEl.GetProperty("server").GetString() ?? string.Empty;
                subscriptions.Add(new SubscriptionTopologyEntry(
                    Name: topicName,
                    PubSubName: "pubsub",
                    Topic: subTopic,
                    Route: route,
                    DeadLetterTopic: null,
                    RawPayload: false,
                    Scopes: [server]));
            }
        }

        subscriptions.Sort(static (a, b) => string.CompareOrdinal(a.SubscriptionKey, b.SubscriptionKey));

        string readinessEndpoint = module.GetProperty("lifecycle").GetProperty("readiness").EnumerateArray()
            .Single(static r => string.Equals(r.GetProperty("server").GetString(), "gateway", StringComparison.Ordinal))
            .GetProperty("endpoint").GetString() ?? string.Empty;
        bool reopenBeforeReplay = module.GetProperty("lifecycle").GetProperty("replay").GetProperty("reopenBeforeReplay").GetBoolean();

        WorkloadTopologyEntry gatewayWorkload = new(
            ResourceName: resourceId,
            AppId: appId,
            ReceivingSidecarConfigName: "manifest-interface",
            ReceivingSidecarConfigFile: null,
            AclDefaultAction: "deny",
            AclTrustDomain: "manifest-logical",
            AppHealthEnabled: true,
            AppHealthPath: readinessEndpoint,
            DaprHttpPort: null,
            PlacementHostAddress: null,
            SchedulerHostAddress: null,
            ReferencedComponents: [],
            MountedResourceFiles: [],
            MountsIsolatedEmptyResourcesDirectory: false,
            ReaderAndStoreBindings: readerBindings,
            ComponentPathKeys: componentPathKeys,
            PrincipalReferences: principals);

        ConflictGuardPosture posture = new(
            ConflictGuardMode: "manifest-v2-logical-declaration",
            GuardedInitRestorePosture: $"state:{stateRecovery};events:{eventsRecovery};reopenBeforeReplay:{reopenBeforeReplay.ToString().ToLowerInvariant()}",
            DaprRuntimeVersion: "manifest-agnostic",
            DaprSdkVersion: "manifest-agnostic",
            AspireAppHostSdkVersion: "manifest-agnostic",
            AspireHostingDaprVersion: "manifest-agnostic",
            QualifiedComponentVersions: new Dictionary<string, string>(StringComparer.Ordinal));

        List<ProviderLaneStatus> lanes =
        [
            new ProviderLaneStatus(
                LaneId: string.Equals(sourceName, PlatformSourceName, StringComparison.Ordinal)
                    ? "platform-descriptor-read-only"
                    : "module-manifest-v2",
                Provider: "hexalith-module-manifest-v2",
                Scope: "read-only-descriptor-parity",
                State: LaneVerificationState.Verified,
                Reason: "Read-only manifest/descriptor parsed and compared deterministically without launching a second AppHost.",
                OwnerStory: "5.8"),
            new ProviderLaneStatus(
                LaneId: "platform-hosted-runtime",
                Provider: "hexalith-platform-composition",
                Scope: "hosted-platform-runtime",
                State: LaneVerificationState.Unproven,
                Reason: "Hosted Platform composition runtime is outside Story 5.8 local verification scope.",
                OwnerStory: "5.7"),
        ];

        return new TopologyProjection(
            SourceName: sourceName,
            ProfileId: "module-manifest-v2",
            Posture: posture,
            Workloads: [gatewayWorkload],
            Components: [],
            AclRules: aclRules,
            Subscriptions: subscriptions,
            ResiliencyTargets: [],
            LaneStatuses: lanes,
            SourceFileDigests: new Dictionary<string, string>(StringComparer.Ordinal)
            {
                [relativeDigestKey] = StrictTopologyYamlLoader.ComputeFileSha256Hex(fullPath),
            });
    }
}
