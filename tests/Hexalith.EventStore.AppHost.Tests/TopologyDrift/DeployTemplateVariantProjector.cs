using System.Text.Json;

using Hexalith.EventStore.Aspire;

using YamlDotNet.RepresentationModel;

namespace Hexalith.EventStore.AppHost.Tests.TopologyDrift;

/// <summary>
/// Projects <c>deploy/dapr/*</c> state-store and pub/sub provider variants together with shared
/// deployment ACL, resiliency, and subscription templates, keeping provider-owned metadata explicit
/// and marking unexecuted hosted/provider runtime lanes as <see cref="LaneVerificationState.Unproven"/>.
/// </summary>
internal static class DeployTemplateVariantProjector
{
    /// <summary>
    /// Canonical source name for the primary PostgreSQL + Kafka <c>deploy/dapr/</c> template projection.
    /// </summary>
    public const string PrimaryDeploySourceName = "deploy-dapr-postgresql-kafka";

    /// <summary>
    /// Explicit provider-owned metadata keys permitted to vary per Dapr backend provider.
    /// </summary>
    public static readonly IReadOnlyDictionary<string, IReadOnlySet<string>> DeclaredProviderOwnedMetadataKeys =
        new Dictionary<string, IReadOnlySet<string>>(StringComparer.Ordinal)
        {
            ["state.postgresql"] = new HashSet<string>(StringComparer.Ordinal)
            {
                "connectionString",
            },
            ["state.azure.cosmosdb"] = new HashSet<string>(StringComparer.Ordinal)
            {
                "url",
                "masterKey",
                "database",
                "collection",
            },
            ["pubsub.kafka"] = new HashSet<string>(StringComparer.Ordinal)
            {
                "brokers",
                "authType",
                "saslUsername",
                "saslPassword",
            },
            ["pubsub.rabbitmq"] = new HashSet<string>(StringComparer.Ordinal)
            {
                "connectionString",
                "durable",
                "deletedWhenUnused",
            },
            ["pubsub.azure.servicebus.topics"] = new HashSet<string>(StringComparer.Ordinal)
            {
                "connectionString",
            },
        };

    /// <summary>
    /// Projects all state-store provider variants under <c>deploy/dapr/</c>.
    /// </summary>
    /// <returns>The projected state-store components for <c>state.postgresql</c> and <c>state.azure.cosmosdb</c>.</returns>
    public static IReadOnlyList<ComponentTopologyEntry> ProjectStateStoreVariants()
    {
        string deployDir = Path.Combine(RepositoryProjectPaths.GetRepositoryRoot(), "deploy", "dapr");
        return
        [
            ParseComponentFile(Path.Combine(deployDir, "statestore-postgresql.yaml"), "deploy-state-postgresql"),
            ParseComponentFile(Path.Combine(deployDir, "statestore-cosmosdb.yaml"), "deploy-state-cosmosdb"),
        ];
    }

    /// <summary>
    /// Projects all pub/sub provider variants under <c>deploy/dapr/</c>.
    /// </summary>
    /// <returns>The projected pub/sub components for Kafka, RabbitMQ, and Azure Service Bus.</returns>
    public static IReadOnlyList<ComponentTopologyEntry> ProjectPubSubVariants()
    {
        string deployDir = Path.Combine(RepositoryProjectPaths.GetRepositoryRoot(), "deploy", "dapr");
        return
        [
            ParseComponentFile(Path.Combine(deployDir, "pubsub-kafka.yaml"), "deploy-pubsub-kafka"),
            ParseComponentFile(Path.Combine(deployDir, "pubsub-rabbitmq.yaml"), "deploy-pubsub-rabbitmq"),
            ParseComponentFile(Path.Combine(deployDir, "pubsub-servicebus.yaml"), "deploy-pubsub-servicebus"),
        ];
    }

    /// <summary>
    /// Projects the full <c>deploy/dapr/</c> template set for a specific state-store and pub/sub variant pair.
    /// </summary>
    /// <param name="stateStoreFileName">State-store template file name (for example <c>statestore-postgresql.yaml</c>).</param>
    /// <param name="pubSubFileName">Pub/sub template file name (for example <c>pubsub-kafka.yaml</c>).</param>
    /// <param name="sourceName">Canonical source identifier for diagnostics.</param>
    /// <returns>The projected <see cref="TopologyProjection"/> with explicit <see cref="LaneVerificationState.Unproven"/> runtime lanes.</returns>
    public static TopologyProjection ProjectVariantPair(
        string stateStoreFileName = "statestore-postgresql.yaml",
        string pubSubFileName = "pubsub-kafka.yaml",
        string sourceName = PrimaryDeploySourceName)
    {
        string repoRoot = RepositoryProjectPaths.GetRepositoryRoot();
        string deployDir = Path.Combine(repoRoot, "deploy", "dapr");
        string statePath = Path.Combine(deployDir, stateStoreFileName);
        string pubSubPath = Path.Combine(deployDir, pubSubFileName);
        string resiliencyPath = Path.Combine(deployDir, "resiliency.yaml");
        string subscriptionPath = Path.Combine(deployDir, "subscription-sample-counter.yaml");
        string eventStoreAclPath = Path.Combine(deployDir, "accesscontrol.yaml");
        string adminAclPath = Path.Combine(deployDir, "accesscontrol.eventstore-admin.yaml");
        string sampleAclPath = Path.Combine(deployDir, "accesscontrol.sample.yaml");
        string runtimeLockPath = Path.Combine(deployDir, "qualification", "runtime-lock-1.19.3.json");

        SortedDictionary<string, string> digests = new(StringComparer.Ordinal);
        foreach (string path in new[]
        {
            statePath,
            pubSubPath,
            resiliencyPath,
            subscriptionPath,
            eventStoreAclPath,
            adminAclPath,
            sampleAclPath,
        })
        {
            digests[Path.GetRelativePath(repoRoot, path).Replace('\\', '/')] = StrictTopologyYamlLoader.ComputeFileSha256Hex(path);
        }

        ComponentTopologyEntry stateComponent = ParseComponentFile(statePath, sourceName, "EventStore:StateStoreComponentPath");
        ComponentTopologyEntry pubSubComponent = ParseComponentFile(pubSubPath, sourceName, "EventStore:PubSubComponentPath");
        List<ComponentTopologyEntry> components = [pubSubComponent, stateComponent];
        components.Sort(static (a, b) => string.CompareOrdinal(a.Name, b.Name));

        (string esConfigName, string esDefaultAction, string esTrustDomain, IReadOnlyList<AclRuleTopologyEntry> esRules) =
            DaprYamlTopologyParser.ParseAccessControl(
                StrictTopologyYamlLoader.LoadFile(eventStoreAclPath, sourceName, "accesscontrol.yaml"),
                sourceName,
                "eventstore",
                "accesscontrol.yaml");
        (string adminConfigName, string adminDefaultAction, string adminTrustDomain, IReadOnlyList<AclRuleTopologyEntry> adminRules) =
            DaprYamlTopologyParser.ParseAccessControl(
                StrictTopologyYamlLoader.LoadFile(adminAclPath, sourceName, "accesscontrol.eventstore-admin.yaml"),
                sourceName,
                "eventstore-admin",
                "accesscontrol.eventstore-admin.yaml");
        (string sampleConfigName, string sampleDefaultAction, string sampleTrustDomain, IReadOnlyList<AclRuleTopologyEntry> sampleRules) =
            DaprYamlTopologyParser.ParseAccessControl(
                StrictTopologyYamlLoader.LoadFile(sampleAclPath, sourceName, "accesscontrol.sample.yaml"),
                sourceName,
                "sample",
                "accesscontrol.sample.yaml");

        List<AclRuleTopologyEntry> aclRules = [.. esRules, .. adminRules, .. sampleRules];
        aclRules.Sort(static (a, b) => string.CompareOrdinal(a.RuleKey, b.RuleKey));

        IReadOnlyList<ResiliencyTargetTopologyEntry> resiliencyTargets = DaprYamlTopologyParser.ParseResiliencyTargets(
            StrictTopologyYamlLoader.LoadFile(resiliencyPath, sourceName, "resiliency.yaml"),
            sourceName,
            "resiliency.yaml");

        SubscriptionTopologyEntry sampleSubscription = DaprYamlTopologyParser.ParseSubscription(
            StrictTopologyYamlLoader.LoadFile(subscriptionPath, sourceName, "subscription-sample-counter.yaml"),
            sourceName,
            "subscription-sample-counter.yaml");

        static List<string> DeriveReferencedComponents(IReadOnlyList<ComponentTopologyEntry> comps, string appId)
            => comps.Where(c => c.Scopes.Contains(appId, StringComparer.Ordinal))
                .Select(static c => c.Name)
                .Order(StringComparer.Ordinal)
                .ToList();

        static List<string> DerivePrincipalRefs(IReadOnlyList<ComponentTopologyEntry> comps, string appId)
            => comps.Where(c => c.Scopes.Contains(appId, StringComparer.Ordinal))
                .Select(static c => c.PrincipalRef)
                .Distinct(StringComparer.Ordinal)
                .Order(StringComparer.Ordinal)
                .ToList();

        List<WorkloadTopologyEntry> workloads =
        [
            new WorkloadTopologyEntry(
                ResourceName: "eventstore",
                AppId: "eventstore",
                ReceivingSidecarConfigName: esConfigName,
                ReceivingSidecarConfigFile: "accesscontrol.yaml",
                AclDefaultAction: esDefaultAction,
                AclTrustDomain: esTrustDomain,
                AppHealthEnabled: false,
                AppHealthPath: null,
                DaprHttpPort: null,
                PlacementHostAddress: null,
                SchedulerHostAddress: null,
                ReferencedComponents: DeriveReferencedComponents(components, "eventstore"),
                MountedResourceFiles: [],
                MountsIsolatedEmptyResourcesDirectory: false,
                ReaderAndStoreBindings: new Dictionary<string, string>(StringComparer.Ordinal),
                ComponentPathKeys: [],
                PrincipalReferences: DerivePrincipalRefs(components, "eventstore")),
            new WorkloadTopologyEntry(
                ResourceName: "eventstore-admin",
                AppId: "eventstore-admin",
                ReceivingSidecarConfigName: adminConfigName,
                ReceivingSidecarConfigFile: "accesscontrol.eventstore-admin.yaml",
                AclDefaultAction: adminDefaultAction,
                AclTrustDomain: adminTrustDomain,
                AppHealthEnabled: false,
                AppHealthPath: null,
                DaprHttpPort: null,
                PlacementHostAddress: null,
                SchedulerHostAddress: null,
                ReferencedComponents: DeriveReferencedComponents(components, "eventstore-admin"),
                MountedResourceFiles: [],
                MountsIsolatedEmptyResourcesDirectory: false,
                ReaderAndStoreBindings: new Dictionary<string, string>(StringComparer.Ordinal),
                ComponentPathKeys: [],
                PrincipalReferences: DerivePrincipalRefs(components, "eventstore-admin")),
            new WorkloadTopologyEntry(
                ResourceName: "sample",
                AppId: "sample",
                ReceivingSidecarConfigName: sampleConfigName,
                ReceivingSidecarConfigFile: "accesscontrol.sample.yaml",
                AclDefaultAction: sampleDefaultAction,
                AclTrustDomain: sampleTrustDomain,
                AppHealthEnabled: false,
                AppHealthPath: null,
                DaprHttpPort: null,
                PlacementHostAddress: null,
                SchedulerHostAddress: null,
                ReferencedComponents: DeriveReferencedComponents(components, "sample"),
                MountedResourceFiles: [],
                MountsIsolatedEmptyResourcesDirectory: false,
                ReaderAndStoreBindings: new Dictionary<string, string>(StringComparer.Ordinal),
                ComponentPathKeys: [],
                PrincipalReferences: DerivePrincipalRefs(components, "sample")),
        ];
        workloads.Sort(static (a, b) => string.CompareOrdinal(a.AppId, b.AppId));

        string deployRuntimeVersion = "unmodeled-in-deploy-templates";
        if (File.Exists(runtimeLockPath))
        {
            digests[Path.GetRelativePath(repoRoot, runtimeLockPath).Replace('\\', '/')] = StrictTopologyYamlLoader.ComputeFileSha256Hex(runtimeLockPath);
            using JsonDocument lockDoc = JsonDocument.Parse(File.ReadAllBytes(runtimeLockPath));
            deployRuntimeVersion = lockDoc.RootElement.GetProperty("runtime").GetProperty("version").GetString()
                ?? "unmodeled-in-deploy-templates";
        }

        ConflictGuardPosture posture = new(
            ConflictGuardMode: $"deploy-template-unqualified:{stateComponent.Type}",
            GuardedInitRestorePosture: "unmodeled-in-deploy-templates",
            DaprRuntimeVersion: deployRuntimeVersion,
            DaprSdkVersion: "unmodeled-in-deploy-templates",
            AspireAppHostSdkVersion: "unmodeled-in-deploy-templates",
            AspireHostingDaprVersion: "unmodeled-in-deploy-templates",
            QualifiedComponentVersions: new Dictionary<string, string>(StringComparer.Ordinal)
            {
                [stateComponent.Type] = stateComponent.Version,
                [pubSubComponent.Type] = pubSubComponent.Version,
            });

        List<ProviderLaneStatus> lanes =
        [
            new ProviderLaneStatus(
                LaneId: "deploy-template-parse",
                Provider: $"{stateComponent.Type}+{pubSubComponent.Type}",
                Scope: "deterministic-template-parse",
                State: LaneVerificationState.Verified,
                Reason: "Template pair parsed. Provider parity requires a separate comparison.",
                OwnerStory: "5.8"),
            new ProviderLaneStatus(
                LaneId: "production-postgresql-kafka-v1",
                Provider: "state.postgresql+pubsub.kafka",
                Scope: "hosted-production-runtime",
                State: LaneVerificationState.Unproven,
                Reason: "Legacy deploy/dapr templates are unbound pre-5.7 examples; live hosted PostgreSQL/Kafka runtime is not executed here.",
                OwnerStory: "5.7"),
            new ProviderLaneStatus(
                LaneId: "deferred-cosmosdb",
                Provider: "state.azure.cosmosdb",
                Scope: "deferred-provider-runtime",
                State: LaneVerificationState.Unproven,
                Reason: "Cosmos DB live runtime lane is not executed; deferred per AD-26.",
                OwnerStory: "AD-26"),
            new ProviderLaneStatus(
                LaneId: "deferred-rabbitmq",
                Provider: "pubsub.rabbitmq",
                Scope: "deferred-provider-runtime",
                State: LaneVerificationState.Unproven,
                Reason: "RabbitMQ live runtime lane is not executed; deferred per AD-26.",
                OwnerStory: "AD-26"),
            new ProviderLaneStatus(
                LaneId: "deferred-servicebus",
                Provider: "pubsub.azure.servicebus.topics",
                Scope: "deferred-provider-runtime",
                State: LaneVerificationState.Unproven,
                Reason: "Azure Service Bus live runtime lane is not executed; deferred per AD-26.",
                OwnerStory: "AD-26"),
        ];

        return new TopologyProjection(
            SourceName: sourceName,
            ProfileId: $"{stateComponent.Type}+{pubSubComponent.Type}",
            Posture: posture,
            Workloads: workloads,
            Components: components,
            AclRules: aclRules,
            Subscriptions: [sampleSubscription],
            ResiliencyTargets: resiliencyTargets,
            LaneStatuses: lanes,
            SourceFileDigests: digests);
    }

    /// <summary>
    /// Validates that two or more provider variants of the same component class share identical
    /// provider-neutral invariants and vary only in explicitly declared provider-owned metadata.
    /// </summary>
    /// <param name="baseline">The reference provider variant component.</param>
    /// <param name="candidate">The comparison provider variant component.</param>
    /// <param name="sourceName">Diagnostic source identifier.</param>
    /// <returns>Exact drift findings if any provider-neutral invariant or undeclared provider metadata diverges.</returns>
    public static IReadOnlyList<TopologyDriftFinding> CompareProviderNeutralInvariants(
        ComponentTopologyEntry baseline,
        ComponentTopologyEntry candidate,
        string sourceName)
    {
        ArgumentNullException.ThrowIfNull(baseline);
        ArgumentNullException.ThrowIfNull(candidate);

        List<TopologyDriftFinding> findings = [];
        string resource = $"{candidate.Name}({candidate.Type})";

        if (!string.Equals(baseline.Name, candidate.Name, StringComparison.Ordinal))
        {
            findings.Add(new TopologyDriftFinding(sourceName, resource, "metadata.name", baseline.Name, candidate.Name));
        }

        if (!string.Equals(baseline.Version, candidate.Version, StringComparison.Ordinal))
        {
            findings.Add(new TopologyDriftFinding(sourceName, resource, "spec.version", baseline.Version, candidate.Version));
        }

        if (baseline.ActorStateStore != candidate.ActorStateStore)
        {
            findings.Add(new TopologyDriftFinding(
                sourceName,
                resource,
                "spec.metadata.actorStateStore",
                baseline.ActorStateStore?.ToString() ?? "<null>",
                candidate.ActorStateStore?.ToString() ?? "<null>"));
        }

        if (!string.Equals(baseline.KeyPrefix, candidate.KeyPrefix, StringComparison.Ordinal))
        {
            findings.Add(new TopologyDriftFinding(
                sourceName,
                resource,
                "spec.metadata.keyPrefix",
                baseline.KeyPrefix ?? "<null>",
                candidate.KeyPrefix ?? "<null>"));
        }

        if (baseline.EnableDeadLetter != candidate.EnableDeadLetter)
        {
            findings.Add(new TopologyDriftFinding(
                sourceName,
                resource,
                "spec.metadata.enableDeadLetter",
                baseline.EnableDeadLetter?.ToString() ?? "<null>",
                candidate.EnableDeadLetter?.ToString() ?? "<null>"));
        }

        if (!string.Equals(baseline.DeliveryDefaultAction, candidate.DeliveryDefaultAction, StringComparison.Ordinal))
        {
            findings.Add(new TopologyDriftFinding(
                sourceName,
                resource,
                "deliveryDefaultAction",
                baseline.DeliveryDefaultAction ?? "<null>",
                candidate.DeliveryDefaultAction ?? "<null>"));
        }

        string expectedScopes = string.Join(",", baseline.Scopes);
        string observedScopes = string.Join(",", candidate.Scopes);
        if (!string.Equals(expectedScopes, observedScopes, StringComparison.Ordinal))
        {
            findings.Add(new TopologyDriftFinding(sourceName, resource, "scopes", expectedScopes, observedScopes));
        }

        string expectedPubScopes = FormatScopeMap(baseline.PublishingScopes);
        string observedPubScopes = FormatScopeMap(candidate.PublishingScopes);
        if (!string.Equals(expectedPubScopes, observedPubScopes, StringComparison.Ordinal))
        {
            findings.Add(new TopologyDriftFinding(sourceName, resource, "spec.metadata.publishingScopes", expectedPubScopes, observedPubScopes));
        }

        string expectedSubScopes = FormatScopeMap(baseline.SubscriptionScopes);
        string observedSubScopes = FormatScopeMap(candidate.SubscriptionScopes);
        if (!string.Equals(expectedSubScopes, observedSubScopes, StringComparison.Ordinal))
        {
            findings.Add(new TopologyDriftFinding(sourceName, resource, "spec.metadata.subscriptionScopes", expectedSubScopes, observedSubScopes));
        }

        string expectedAllowedTopics = string.Join(",", (baseline.AllowedTopics ?? []).Order(StringComparer.Ordinal));
        string observedAllowedTopics = string.Join(",", (candidate.AllowedTopics ?? []).Order(StringComparer.Ordinal));
        if (!string.Equals(expectedAllowedTopics, observedAllowedTopics, StringComparison.Ordinal))
        {
            findings.Add(new TopologyDriftFinding(sourceName, resource, "spec.metadata.allowedTopics", expectedAllowedTopics, observedAllowedTopics));
        }

        string expectedProtectedTopics = string.Join(",", (baseline.ProtectedTopics ?? []).Order(StringComparer.Ordinal));
        string observedProtectedTopics = string.Join(",", (candidate.ProtectedTopics ?? []).Order(StringComparer.Ordinal));
        if (!string.Equals(expectedProtectedTopics, observedProtectedTopics, StringComparison.Ordinal))
        {
            findings.Add(new TopologyDriftFinding(sourceName, resource, "spec.metadata.protectedTopics", expectedProtectedTopics, observedProtectedTopics));
        }

        // Verify BOTH baseline and candidate use ONLY explicitly declared provider-owned metadata keys.
        ValidateProviderOwnedMetadata(baseline, sourceName, findings);
        ValidateProviderOwnedMetadata(candidate, sourceName, findings);

        return findings;
    }

    private static void ValidateProviderOwnedMetadata(
        ComponentTopologyEntry component,
        string sourceName,
        List<TopologyDriftFinding> findings)
    {
        string resource = $"{component.Name}({component.Type})";
        if (!DeclaredProviderOwnedMetadataKeys.TryGetValue(component.Type, out IReadOnlySet<string>? allowedKeys))
        {
            findings.Add(new TopologyDriftFinding(sourceName, resource, "spec.type", "declared-provider-type", component.Type));
            return;
        }

        foreach (string key in component.ProviderOwnedMetadata.Keys.Order(StringComparer.Ordinal))
        {
            if (!allowedKeys.Contains(key))
            {
                findings.Add(new TopologyDriftFinding(
                    sourceName,
                    resource,
                    $"spec.metadata.{key}",
                    $"declared-provider-metadata[{string.Join(",", allowedKeys.Order(StringComparer.Ordinal))}]",
                    key));
            }
        }
    }

    private static ComponentTopologyEntry ParseComponentFile(string filePath, string sourceName, string? componentPathKey = null)
    {
        string fileName = Path.GetFileName(filePath);
        YamlMappingNode root = StrictTopologyYamlLoader.LoadFile(filePath, sourceName, fileName);
        return DaprYamlTopologyParser.ParseComponent(root, sourceName, fileName, componentPathKey);
    }

    private static string FormatScopeMap(IReadOnlyDictionary<string, IReadOnlyList<string>> map)
        => string.Join(";", map.OrderBy(static kv => kv.Key, StringComparer.Ordinal)
            .Select(static kv => $"{kv.Key}={string.Join(",", kv.Value)}"));
}
