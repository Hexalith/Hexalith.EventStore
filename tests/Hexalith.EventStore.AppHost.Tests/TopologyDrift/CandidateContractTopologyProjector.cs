using System.Globalization;
using System.Text.Json;

using Hexalith.EventStore.Aspire;

using YamlDotNet.RepresentationModel;

namespace Hexalith.EventStore.AppHost.Tests.TopologyDrift;

/// <summary>
/// Projects the canonical Story 5.16 / 5.17 candidate contracts, module manifest, and Dapr
/// infrastructure inventory into a typed <see cref="TopologyProjection"/> without altering frozen files.
/// </summary>
internal static class CandidateContractTopologyProjector
{
    /// <summary>
    /// Canonical source name for the closed Story 5.16/5.17 candidate projection.
    /// </summary>
    public const string CanonicalSourceName = "candidate-5.16-5.17";

    /// <summary>
    /// Projects the repository's frozen Story 5.16, Story 5.17, module manifest, and inventory files.
    /// </summary>
    /// <returns>The canonical candidate <see cref="TopologyProjection"/>.</returns>
    public static TopologyProjection ProjectRepositoryContracts()
    {
        string repoRoot = RepositoryProjectPaths.GetRepositoryRoot();
        return ProjectFromFiles(
            Path.Combine(repoRoot, "docs", "architecture", "candidates", "eventstore-postgresql-state-stores.yaml"),
            Path.Combine(repoRoot, "docs", "architecture", "candidates", "eventstore-invocation-delivery-policies.yaml"),
            Path.Combine(repoRoot, "module", "hexalith.module-manifest.v2.json"),
            Path.Combine(repoRoot, "docs", "architecture", "dapr-infrastructure-inventory.yaml"),
            repoRoot);
    }

    /// <summary>
    /// Projects a candidate topology from explicit file paths.
    /// </summary>
    /// <param name="stateStoresCandidatePath">Path to Story 5.16 state-stores candidate YAML.</param>
    /// <param name="invocationDeliveryCandidatePath">Path to Story 5.17 invocation/delivery candidate YAML.</param>
    /// <param name="moduleManifestPath">Path to <c>hexalith.module-manifest.v2.json</c>.</param>
    /// <param name="inventoryPath">Path to <c>dapr-infrastructure-inventory.yaml</c>.</param>
    /// <param name="repositoryRoot">Repository root used for relative digest keys.</param>
    /// <returns>The projected <see cref="TopologyProjection"/>.</returns>
    public static TopologyProjection ProjectFromFiles(
        string stateStoresCandidatePath,
        string invocationDeliveryCandidatePath,
        string moduleManifestPath,
        string inventoryPath,
        string repositoryRoot)
    {
        YamlMappingNode stateStoresRoot = StrictTopologyYamlLoader.LoadFile(
            stateStoresCandidatePath,
            CanonicalSourceName,
            "eventstore-postgresql-state-stores.yaml");
        YamlMappingNode invocationRoot = StrictTopologyYamlLoader.LoadFile(
            invocationDeliveryCandidatePath,
            CanonicalSourceName,
            "eventstore-invocation-delivery-policies.yaml");
        YamlMappingNode inventoryRoot = StrictTopologyYamlLoader.LoadFile(
            inventoryPath,
            CanonicalSourceName,
            "dapr-infrastructure-inventory.yaml");
        using JsonDocument manifestDoc = JsonDocument.Parse(File.ReadAllBytes(moduleManifestPath));

        SortedDictionary<string, string> digests = new(StringComparer.Ordinal)
        {
            [ToRelativePath(repositoryRoot, stateStoresCandidatePath)] = StrictTopologyYamlLoader.ComputeFileSha256Hex(stateStoresCandidatePath),
            [ToRelativePath(repositoryRoot, invocationDeliveryCandidatePath)] = StrictTopologyYamlLoader.ComputeFileSha256Hex(invocationDeliveryCandidatePath),
            [ToRelativePath(repositoryRoot, moduleManifestPath)] = StrictTopologyYamlLoader.ComputeFileSha256Hex(moduleManifestPath),
            [ToRelativePath(repositoryRoot, inventoryPath)] = StrictTopologyYamlLoader.ComputeFileSha256Hex(inventoryPath),
        };

        return ProjectParsed(stateStoresRoot, invocationRoot, manifestDoc.RootElement, inventoryRoot, digests);
    }

    /// <summary>
    /// Projects a candidate topology from parsed YAML and JSON nodes.
    /// </summary>
    /// <param name="stateStoresRoot">Parsed Story 5.16 YAML mapping.</param>
    /// <param name="invocationRoot">Parsed Story 5.17 YAML mapping.</param>
    /// <param name="manifestRoot">Parsed module manifest JSON root element.</param>
    /// <param name="inventoryRoot">Parsed Dapr infrastructure inventory YAML mapping.</param>
    /// <param name="digests">Relative file SHA-256 digests.</param>
    /// <returns>The projected <see cref="TopologyProjection"/>.</returns>
    public static TopologyProjection ProjectParsed(
        YamlMappingNode stateStoresRoot,
        YamlMappingNode invocationRoot,
        JsonElement manifestRoot,
        YamlMappingNode inventoryRoot,
        IReadOnlyDictionary<string, string> digests)
    {
        ArgumentNullException.ThrowIfNull(stateStoresRoot);
        ArgumentNullException.ThrowIfNull(invocationRoot);
        ArgumentNullException.ThrowIfNull(inventoryRoot);
        ArgumentNullException.ThrowIfNull(digests);

        // 1. Posture & bound versions from inventory + manifest.
        RequireFields(stateStoresRoot, "state", "schema", "stores", "resiliency");
        RequireFields(invocationRoot, "policy", "kind", "invocation", "delivery", "appHealth", "resiliency");
        YamlMappingNode boundVersions = StrictTopologyYamlLoader.GetRequiredMapping(
            inventoryRoot,
            "bound_versions",
            CanonicalSourceName,
            "dapr-infrastructure-inventory.yaml");
        string daprRuntime = StrictTopologyYamlLoader.GetRequiredScalar(boundVersions, "dapr_runtime", CanonicalSourceName, "bound_versions");
        string daprSdk = StrictTopologyYamlLoader.GetRequiredScalar(boundVersions, "dapr_sdk", CanonicalSourceName, "bound_versions");
        string aspireAppHostSdk = StrictTopologyYamlLoader.GetRequiredScalar(boundVersions, "aspire_apphost_sdk", CanonicalSourceName, "bound_versions");
        string aspireHostingDapr = StrictTopologyYamlLoader.GetRequiredScalar(boundVersions, "aspire_hosting_dapr", CanonicalSourceName, "bound_versions");

        JsonElement eventStoreModule = manifestRoot.GetProperty("modules").EnumerateArray()
            .Single(static m => string.Equals(m.GetProperty("identity").GetProperty("moduleId").GetString(), "eventstore", StringComparison.Ordinal));
        bool reopenBeforeReplay = eventStoreModule.GetProperty("lifecycle").GetProperty("replay").GetProperty("reopenBeforeReplay").GetBoolean();
        string stateRecovery = eventStoreModule.GetProperty("runtime").GetProperty("dapr").EnumerateArray()
            .Where(static item => string.Equals(item.GetProperty("capability").GetString(), "state", StringComparison.Ordinal))
            .Select(static item => item.GetProperty("recoveryClass").GetString() ?? string.Empty)
            .Distinct(StringComparer.Ordinal)
            .Single();
        string eventsRecovery = eventStoreModule.GetProperty("runtime").GetProperty("dapr").EnumerateArray()
            .Where(static item => string.Equals(item.GetProperty("capability").GetString(), "pubsub", StringComparison.Ordinal))
            .Select(static item => item.GetProperty("recoveryClass").GetString() ?? string.Empty)
            .Distinct(StringComparer.Ordinal)
            .Single();
        string guardedInitRestorePosture = $"state:{stateRecovery};events:{eventsRecovery};reopenBeforeReplay:{reopenBeforeReplay.ToString().ToLowerInvariant()}";

        // 2. State store components + app reader/store bindings from Story 5.16.
        string stateStoresSchema = StrictTopologyYamlLoader.GetRequiredScalar(
            stateStoresRoot,
            "schema",
            CanonicalSourceName,
            "eventstore-postgresql-state-stores.yaml");
        List<ComponentTopologyEntry> components = [];
        Dictionary<string, SortedDictionary<string, string>> bindingsByApp = new(StringComparer.Ordinal);
        Dictionary<string, List<string>> componentPathKeysByApp = new(StringComparer.Ordinal);
        SortedDictionary<string, string> qualifiedComponentVersions = new(StringComparer.Ordinal);

        YamlSequenceNode storesSeq = StrictTopologyYamlLoader.GetOptionalSequence(stateStoresRoot, "stores")
            ?? throw new InvalidDataException($"source={CanonicalSourceName}, resource=stores, field=stores, expected=sequence, observed=<missing>");
        foreach (YamlNode storeNode in storesSeq.Children)
        {
            if (storeNode is not YamlMappingNode storeMap)
            {
                throw new InvalidDataException($"source={CanonicalSourceName}, resource=stores, field=item, expected=mapping, observed={storeNode.NodeType}");
            }

            string storeName = StrictTopologyYamlLoader.GetRequiredScalar(storeMap, "name", CanonicalSourceName, "stores");
            RequireFields(storeMap, storeName, "name", "type", "version", "actorStateStore", "keyPrefix", "componentPathKey", "scopes", "bindings");
            string storeType = StrictTopologyYamlLoader.GetRequiredScalar(storeMap, "type", CanonicalSourceName, storeName);
            string storeVersion = StrictTopologyYamlLoader.GetRequiredScalar(storeMap, "version", CanonicalSourceName, storeName);
            string actorFlagRaw = StrictTopologyYamlLoader.GetRequiredScalar(storeMap, "actorStateStore", CanonicalSourceName, storeName);
            bool actorStateStore = bool.Parse(actorFlagRaw);
            string keyPrefix = StrictTopologyYamlLoader.GetRequiredScalar(storeMap, "keyPrefix", CanonicalSourceName, storeName);
            string componentPathKey = StrictTopologyYamlLoader.GetRequiredScalar(storeMap, "componentPathKey", CanonicalSourceName, storeName);
            List<string> scopes = [.. StrictTopologyYamlLoader.GetUniqueScalarList(storeMap, "scopes", CanonicalSourceName, storeName)];
            scopes.Sort(StringComparer.Ordinal);

            qualifiedComponentVersions[storeType] = storeVersion;

            foreach (string scope in scopes)
            {
                if (!componentPathKeysByApp.TryGetValue(scope, out List<string>? keys))
                {
                    keys = [];
                    componentPathKeysByApp[scope] = keys;
                }

                if (!keys.Contains(componentPathKey, StringComparer.Ordinal))
                {
                    keys.Add(componentPathKey);
                }
            }

            YamlSequenceNode? bindingsSeq = StrictTopologyYamlLoader.GetOptionalSequence(storeMap, "bindings");
            if (bindingsSeq is not null)
            {
                foreach (YamlNode bindingNode in bindingsSeq.Children)
                {
                    if (bindingNode is not YamlMappingNode bindingMap)
                    {
                        throw new InvalidDataException($"source={CanonicalSourceName}, resource={storeName}, field=bindings, expected=mapping, observed={bindingNode.NodeType}");
                    }

                    RequireFields(bindingMap, storeName, "appId", "configurationKey");
                    string appId = StrictTopologyYamlLoader.GetRequiredScalar(bindingMap, "appId", CanonicalSourceName, storeName);
                    string configKey = StrictTopologyYamlLoader.GetRequiredScalar(bindingMap, "configurationKey", CanonicalSourceName, storeName);
                    if (!scopes.Contains(appId, StringComparer.Ordinal))
                    {
                        throw new InvalidDataException($"source={CanonicalSourceName}, resource={storeName}, field=bindings.{configKey}.appId, expected={string.Join(",", scopes)}, observed={appId}");
                    }

                    if (!bindingsByApp.TryGetValue(appId, out SortedDictionary<string, string>? appBindings))
                    {
                        appBindings = new SortedDictionary<string, string>(StringComparer.Ordinal);
                        bindingsByApp[appId] = appBindings;
                    }

                    if (!appBindings.TryAdd(configKey, storeName))
                    {
                        throw new InvalidDataException($"source={CanonicalSourceName}, resource={appId}, field=bindings.{configKey}, expected=unique, observed=duplicate:{storeName}");
                    }
                }
            }

            components.Add(new ComponentTopologyEntry(
                Name: storeName,
                Type: storeType,
                Version: storeVersion,
                ComponentPathKey: componentPathKey,
                SourceFileName: "eventstore-postgresql-state-stores.yaml",
                ActorStateStore: actorStateStore,
                KeyPrefix: keyPrefix,
                PhysicalTarget: $"candidate-unbound-postgresql:{storeName}",
                PrincipalRef: $"openbao-secret-ref:{storeName}",
                Scopes: scopes,
                EnableDeadLetter: null,
                DeliveryDefaultAction: null,
                PublishingScopes: new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal),
                SubscriptionScopes: new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal),
                ProviderOwnedMetadata: new Dictionary<string, string>(StringComparer.Ordinal)));
        }

        // 3. Delivery (pub/sub) component from Story 5.17 (strictly validating producerRole, topics, scopes, callbacks).
        YamlMappingNode delivery = StrictTopologyYamlLoader.GetRequiredMapping(invocationRoot, "delivery", CanonicalSourceName, "delivery");
        RequireFields(delivery, "delivery", "component", "type", "version", "defaultAction", "producerRole", "componentMembers",
            "topics", "publishingScopes", "subscriptionScopes", "callbacks", "enableDeadLetter");
        string pubsubName = StrictTopologyYamlLoader.GetRequiredScalar(delivery, "component", CanonicalSourceName, "delivery");
        string pubsubType = StrictTopologyYamlLoader.GetRequiredScalar(delivery, "type", CanonicalSourceName, pubsubName);
        string pubsubVersion = StrictTopologyYamlLoader.GetRequiredScalar(delivery, "version", CanonicalSourceName, pubsubName);
        string deliveryDefaultAction = StrictTopologyYamlLoader.GetRequiredScalar(delivery, "defaultAction", CanonicalSourceName, pubsubName);
        string producerRole = StrictTopologyYamlLoader.GetRequiredScalar(delivery, "producerRole", CanonicalSourceName, pubsubName);
        List<string> pubsubMembers = [.. StrictTopologyYamlLoader.GetUniqueScalarList(delivery, "componentMembers", CanonicalSourceName, pubsubName)];
        pubsubMembers.Sort(StringComparer.Ordinal);
        if (!pubsubMembers.Contains(producerRole, StringComparer.Ordinal))
        {
            throw new InvalidDataException(
                $"source={CanonicalSourceName}, resource={pubsubName}, field=delivery.producerRole, expected=member-of-componentMembers, observed={producerRole}");
        }

        // Both grant classes in the closed 5.17 declaration must be explicitly empty.
        // Never merge producer drain permissions into live delivery permissions.
        foreach (string section in new[] { "topics", "publishingScopes", "subscriptionScopes", "callbacks" })
        {
            YamlMappingNode classes = StrictTopologyYamlLoader.GetRequiredMapping(delivery, section, CanonicalSourceName, pubsubName);
            foreach (string name in new[] { "live", "producerDeadLetter" })
            {
                YamlSequenceNode? entries = StrictTopologyYamlLoader.GetOptionalSequence(classes, name);
                if (entries is null || entries.Children.Count != 0)
                {
                    throw new InvalidDataException($"source={CanonicalSourceName}, resource={pubsubName}, field=delivery.{section}.{name}, expected=[], observed={entries?.ToString() ?? "<missing>"}");
                }
            }

            if (classes.Children.Count != 2)
            {
                throw new InvalidDataException($"source={CanonicalSourceName}, resource={pubsubName}, field=delivery.{section}, expected=live,producerDeadLetter, observed={classes}");
            }
        }

        string? rawEnableDeadLetter = StrictTopologyYamlLoader.GetOptionalScalar(delivery, "enableDeadLetter");
        bool? candidateEnableDeadLetter = null;
        if (rawEnableDeadLetter is not null)
        {
            if (!bool.TryParse(rawEnableDeadLetter, out bool parsedEnableDlq))
            {
                throw new InvalidDataException(
                    $"source={CanonicalSourceName}, resource={pubsubName}, field=delivery.enableDeadLetter, expected=boolean, observed={rawEnableDeadLetter}");
            }

            candidateEnableDeadLetter = parsedEnableDlq;
        }

        qualifiedComponentVersions[pubsubType] = pubsubVersion;

        if (!bindingsByApp.TryGetValue("eventstore", out SortedDictionary<string, string>? eventStoreBindings))
        {
            eventStoreBindings = new SortedDictionary<string, string>(StringComparer.Ordinal);
            bindingsByApp["eventstore"] = eventStoreBindings;
        }

        if (!eventStoreBindings.TryAdd("EventStore:Publisher:PubSubName", pubsubName))
        {
            throw new InvalidDataException($"source={CanonicalSourceName}, resource=eventstore, field=bindings.EventStore:Publisher:PubSubName, expected=unique, observed=duplicate:{pubsubName}");
        }

        components.Add(new ComponentTopologyEntry(
            Name: pubsubName,
            Type: pubsubType,
            Version: pubsubVersion,
            ComponentPathKey: "EventStore:PubSubComponentPath",
            SourceFileName: "eventstore-invocation-delivery-policies.yaml",
            ActorStateStore: null,
            KeyPrefix: null,
            PhysicalTarget: "candidate-unbound-kafka:pubsub",
            PrincipalRef: "openbao-secret-ref:pubsub",
            Scopes: pubsubMembers,
            EnableDeadLetter: candidateEnableDeadLetter,
            DeliveryDefaultAction: deliveryDefaultAction,
            PublishingScopes: new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal),
            SubscriptionScopes: new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal),
            ProviderOwnedMetadata: new Dictionary<string, string>(StringComparer.Ordinal)));
        components.Sort(static (a, b) => string.CompareOrdinal(a.Name, b.Name));

        // 4. Invocation ACL rules, channelOnly validation & receiver workloads from Story 5.17.
        YamlMappingNode invocation = StrictTopologyYamlLoader.GetRequiredMapping(invocationRoot, "invocation", CanonicalSourceName, "invocation");
        RequireFields(invocation, "invocation", "authority", "namespace", "trustDomain", "receivers", "channelOnly");
        foreach ((string key, string expected) in new[] { ("authority", "transport-only"), ("namespace", "eventstore-review") })
        {
            string value = StrictTopologyYamlLoader.GetRequiredScalar(invocation, key, CanonicalSourceName, "invocation");
            if (value != expected)
            {
                throw new InvalidDataException($"source={CanonicalSourceName}, resource=invocation, field={key}, expected={expected}, observed={value}");
            }
        }

        string reviewTrustDomain = StrictTopologyYamlLoader.GetRequiredScalar(invocation, "trustDomain", CanonicalSourceName, "invocation");
        HashSet<string> channelOnlyExactRoutes = ParseChannelOnlyExactRoutes(invocation, out string actorRoutePrefix);
        YamlMappingNode receivers = StrictTopologyYamlLoader.GetRequiredMapping(invocation, "receivers", CanonicalSourceName, "invocation");
        YamlMappingNode appHealth = StrictTopologyYamlLoader.GetRequiredMapping(invocationRoot, "appHealth", CanonicalSourceName, "appHealth");

        foreach (string app in bindingsByApp.Keys)
        {
            if (!receivers.Children.ContainsKey(app))
            {
                throw new InvalidDataException($"source={CanonicalSourceName}, resource={app}, field=bindings.appId, expected=declared-receiver, observed={app}");
            }
        }

        YamlMappingNode statePolicies = StrictTopologyYamlLoader.GetRequiredMapping(stateStoresRoot, "resiliency", CanonicalSourceName, "state-resiliency");
        string resiliencyKey = StrictTopologyYamlLoader.GetRequiredScalar(statePolicies, "configurationKey", CanonicalSourceName, "state-resiliency");
        List<string> gatewayPrincipals = [];
        foreach (JsonElement secret in eventStoreModule.GetProperty("integration").GetProperty("secrets").EnumerateArray())
        {
            gatewayPrincipals.Add($"secret:{secret.GetProperty("name").GetString()}");
        }

        foreach (JsonElement identity in eventStoreModule.GetProperty("integration").GetProperty("identityNeeds").EnumerateArray())
        {
            gatewayPrincipals.Add($"workload:{identity.GetProperty("name").GetString()}");
        }

        gatewayPrincipals.Sort(StringComparer.Ordinal);

        List<WorkloadTopologyEntry> workloads = [];
        List<AclRuleTopologyEntry> aclRules = [];

        foreach ((YamlNode receiverKeyNode, YamlNode receiverValNode) in receivers.Children)
        {
            string receiverAppId = ((YamlScalarNode)receiverKeyNode).Value ?? string.Empty;
            if (receiverValNode is not YamlMappingNode receiverMap)
            {
                throw new InvalidDataException($"source={CanonicalSourceName}, resource={receiverAppId}, field=receiver, expected=mapping, observed={receiverValNode.NodeType}");
            }

            RequireFields(receiverMap, receiverAppId, "configuration", "defaultAction", "callers");
            string configName = StrictTopologyYamlLoader.GetRequiredScalar(receiverMap, "configuration", CanonicalSourceName, receiverAppId);
            string receiverDefaultAction = StrictTopologyYamlLoader.GetRequiredScalar(receiverMap, "defaultAction", CanonicalSourceName, receiverAppId);

            YamlMappingNode? healthMap = StrictTopologyYamlLoader.GetOptionalMapping(appHealth, receiverAppId);
            bool healthEnabled = healthMap is not null && bool.Parse(StrictTopologyYamlLoader.GetRequiredScalar(healthMap, "enabled", CanonicalSourceName, receiverAppId));
            string? healthPath = healthMap is not null ? StrictTopologyYamlLoader.GetRequiredScalar(healthMap, "path", CanonicalSourceName, receiverAppId) : null;

            List<string> referencedComponents = components
                .Where(c => c.Scopes.Contains(receiverAppId, StringComparer.Ordinal))
                .Select(static c => c.Name)
                .Order(StringComparer.Ordinal)
                .ToList();

            List<string> pathKeys = componentPathKeysByApp.TryGetValue(receiverAppId, out List<string>? appPathKeys)
                ? [.. appPathKeys]
                : [];
            if (string.Equals(receiverAppId, "eventstore", StringComparison.Ordinal))
            {
                pathKeys.Add("EventStore:PubSubComponentPath");
                pathKeys.Add(resiliencyKey);
            }

            pathKeys = [.. pathKeys.Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal)];

            workloads.Add(new WorkloadTopologyEntry(
                ResourceName: receiverAppId,
                AppId: receiverAppId,
                ReceivingSidecarConfigName: configName,
                ReceivingSidecarConfigFile: ToExpectedConfigFileName(configName),
                AclDefaultAction: receiverDefaultAction,
                AclTrustDomain: reviewTrustDomain,
                AppHealthEnabled: healthEnabled,
                AppHealthPath: healthPath,
                DaprHttpPort: string.Equals(receiverAppId, "eventstore", StringComparison.Ordinal) ? 3501 : null,
                PlacementHostAddress: null,
                SchedulerHostAddress: null,
                ReferencedComponents: referencedComponents,
                MountedResourceFiles: [],
                MountsIsolatedEmptyResourcesDirectory: false,
                ReaderAndStoreBindings: bindingsByApp.TryGetValue(receiverAppId, out SortedDictionary<string, string>? wb)
                    ? wb
                    : new Dictionary<string, string>(StringComparer.Ordinal),
                ComponentPathKeys: pathKeys,
                PrincipalReferences: string.Equals(receiverAppId, "eventstore", StringComparison.Ordinal)
                    ? gatewayPrincipals
                    : []));

            YamlMappingNode? callers = StrictTopologyYamlLoader.GetOptionalMapping(receiverMap, "callers");
            if (callers is not null)
            {
                foreach ((YamlNode callerKeyNode, YamlNode callerValNode) in callers.Children)
                {
                    string callerAppId = ((YamlScalarNode)callerKeyNode).Value ?? string.Empty;
                    if (callerValNode is not YamlMappingNode callerMap)
                    {
                        throw new InvalidDataException($"source={CanonicalSourceName}, resource={receiverAppId}, field=callers.{callerAppId}, expected=mapping, observed={callerValNode.NodeType}");
                    }

                    RequireFields(callerMap, callerAppId, "defaultAction", "namespace", "trustDomain", "operations");
                    string callerDefault = StrictTopologyYamlLoader.GetRequiredScalar(callerMap, "defaultAction", CanonicalSourceName, callerAppId);
                    if (callerDefault != "deny")
                    {
                        throw new InvalidDataException($"source={CanonicalSourceName}, resource={receiverAppId}, field=callers.{callerAppId}.defaultAction, expected=deny, observed={callerDefault}");
                    }

                    string callerNs = StrictTopologyYamlLoader.GetRequiredScalar(callerMap, "namespace", CanonicalSourceName, callerAppId);
                    string callerTd = StrictTopologyYamlLoader.GetRequiredScalar(callerMap, "trustDomain", CanonicalSourceName, callerAppId);
                    YamlSequenceNode? ops = StrictTopologyYamlLoader.GetOptionalSequence(callerMap, "operations");
                    if (ops is null)
                    {
                        continue;
                    }

                    foreach (YamlNode opNode in ops.Children)
                    {
                        if (opNode is not YamlMappingNode opMap)
                        {
                            throw new InvalidDataException(
                                $"source={CanonicalSourceName}, resource={receiverAppId}, field=callers.{callerAppId}.operations, expected=mapping, observed={opNode.NodeType}");
                        }

                        RequireFields(opMap, callerAppId, "path", "verb");
                        string path = StrictTopologyYamlLoader.GetRequiredScalar(opMap, "path", CanonicalSourceName, callerAppId);
                        if (channelOnlyExactRoutes.Contains(path) || path.StartsWith(actorRoutePrefix, StringComparison.Ordinal))
                        {
                            throw new InvalidDataException(
                                $"source={CanonicalSourceName}, resource={receiverAppId}, field=callers.{callerAppId}.operations.path, expected=non-channel-only-route, observed={path}");
                        }

                        string verb = StrictTopologyYamlLoader.GetRequiredScalar(opMap, "verb", CanonicalSourceName, callerAppId);
                        aclRules.Add(new AclRuleTopologyEntry(
                            ReceiverAppId: receiverAppId,
                            ConfigurationName: configName,
                            ReceiverDefaultAction: receiverDefaultAction,
                            ReceiverTrustDomain: reviewTrustDomain,
                            CallerAppId: callerAppId,
                            CallerDefaultAction: callerDefault,
                            CallerNamespace: callerNs,
                            CallerTrustDomain: callerTd,
                            OperationPath: path,
                            HttpVerb: verb,
                            Action: "allow"));
                    }
                }
            }
        }

        workloads.Sort(static (a, b) => string.CompareOrdinal(a.AppId, b.AppId));
        aclRules.Sort(static (a, b) => string.CompareOrdinal(a.RuleKey, b.RuleKey));

        // 5. Combined Resiliency targets from Story 5.16 (state stores) + Story 5.17 (app + pubsub).
        List<ResiliencyTargetTopologyEntry> resiliencyTargets = ParseCandidateResiliencyTargets(stateStoresRoot, invocationRoot);

        ConflictGuardPosture posture = new(
            ConflictGuardMode: $"{stateStoresSchema}:path-c1-unqualified",
            GuardedInitRestorePosture: guardedInitRestorePosture,
            DaprRuntimeVersion: daprRuntime,
            DaprSdkVersion: daprSdk,
            AspireAppHostSdkVersion: aspireAppHostSdk,
            AspireHostingDaprVersion: aspireHostingDapr,
            QualifiedComponentVersions: qualifiedComponentVersions);

        List<ProviderLaneStatus> laneStatuses =
        [
            new ProviderLaneStatus(
                LaneId: "candidate-5.16-5.17-deterministic",
                Provider: "state.postgresql+pubsub.kafka",
                Scope: "deterministic-contract-declaration",
                State: LaneVerificationState.Verified,
                Reason: "Closed Story 5.16/5.17 logical declarations parsed and verified deterministically.",
                OwnerStory: "5.8"),
            new ProviderLaneStatus(
                LaneId: "production-postgresql-kafka-v1",
                Provider: "state.postgresql+pubsub.kafka",
                Scope: "hosted-production-runtime",
                State: LaneVerificationState.Unproven,
                Reason: "Hosted PostgreSQL Path C1 trigger, DB role isolation, OpenBao custody, and bound production profile await Story 5.7 and Story 3.21 Phase B.",
                OwnerStory: "5.7"),
            new ProviderLaneStatus(
                LaneId: "deferred-cosmosdb",
                Provider: "state.azure.cosmosdb",
                Scope: "deferred-provider-runtime",
                State: LaneVerificationState.Unproven,
                Reason: "Deferred non-MVP template; live Cosmos DB runtime qualification is not executed.",
                OwnerStory: "AD-26"),
            new ProviderLaneStatus(
                LaneId: "deferred-rabbitmq",
                Provider: "pubsub.rabbitmq",
                Scope: "deferred-provider-runtime",
                State: LaneVerificationState.Unproven,
                Reason: "Deferred non-MVP template; live RabbitMQ runtime qualification is not executed.",
                OwnerStory: "AD-26"),
            new ProviderLaneStatus(
                LaneId: "deferred-servicebus",
                Provider: "pubsub.azure.servicebus.topics",
                Scope: "deferred-provider-runtime",
                State: LaneVerificationState.Unproven,
                Reason: "Deferred non-MVP template; live Azure Service Bus runtime qualification is not executed.",
                OwnerStory: "AD-26"),
        ];

        return new TopologyProjection(
            SourceName: CanonicalSourceName,
            ProfileId: "production-postgresql-kafka-v1",
            Posture: posture,
            Workloads: workloads,
            Components: components,
            AclRules: aclRules,
            Subscriptions: [],
            ResiliencyTargets: resiliencyTargets,
            LaneStatuses: laneStatuses,
            SourceFileDigests: digests);
    }

    private static List<ResiliencyTargetTopologyEntry> ParseCandidateResiliencyTargets(
        YamlMappingNode stateStoresRoot,
        YamlMappingNode invocationRoot)
    {
        YamlMappingNode invResiliency = StrictTopologyYamlLoader.GetRequiredMapping(invocationRoot, "resiliency", CanonicalSourceName, "resiliency");
        YamlMappingNode policies = StrictTopologyYamlLoader.GetRequiredMapping(invResiliency, "policies", CanonicalSourceName, "resiliency");
        YamlMappingNode retries = StrictTopologyYamlLoader.GetRequiredMapping(policies, "retries", CanonicalSourceName, "resiliency");
        YamlMappingNode timeouts = StrictTopologyYamlLoader.GetRequiredMapping(policies, "timeouts", CanonicalSourceName, "resiliency");
        YamlMappingNode circuitBreakers = StrictTopologyYamlLoader.GetRequiredMapping(policies, "circuitBreakers", CanonicalSourceName, "resiliency");
        YamlMappingNode targets = StrictTopologyYamlLoader.GetRequiredMapping(invResiliency, "targets", CanonicalSourceName, "resiliency");

        List<ResiliencyTargetTopologyEntry> entries = [];

        RequireFields(targets, "resiliency.targets", "apps", "components");
        YamlMappingNode apps = StrictTopologyYamlLoader.GetRequiredMapping(targets, "apps", CanonicalSourceName, "resiliency.targets");
        foreach ((YamlNode appKey, YamlNode appVal) in apps.Children)
        {
            string appName = ((YamlScalarNode)appKey).Value ?? string.Empty;
            if (appVal is not YamlMappingNode targetMap)
            {
                throw new InvalidDataException($"source={CanonicalSourceName}, resource={appName}, field=resiliency.targets.apps, expected=mapping, observed={appVal}");
            }
            entries.Add(BuildTarget("app", appName, "default", targetMap, retries, timeouts, circuitBreakers));
        }

        YamlMappingNode compTargets = StrictTopologyYamlLoader.GetRequiredMapping(targets, "components", CanonicalSourceName, "resiliency.targets");
        foreach ((YamlNode compKey, YamlNode compVal) in compTargets.Children)
        {
            string compName = ((YamlScalarNode)compKey).Value ?? string.Empty;
            if (compVal is not YamlMappingNode targetMap || targetMap.Children.Count == 0)
            {
                throw new InvalidDataException($"source={CanonicalSourceName}, resource={compName}, field=resiliency.targets.components, expected=inbound-or-outbound, observed={compVal}");
            }

            RequireFields(targetMap, compName, "inbound", "outbound");
            YamlMappingNode? outbound = StrictTopologyYamlLoader.GetOptionalMapping(targetMap, "outbound");
            YamlMappingNode? inbound = StrictTopologyYamlLoader.GetOptionalMapping(targetMap, "inbound");
            if (targetMap.Children.Count != (outbound is null ? 0 : 1) + (inbound is null ? 0 : 1))
            {
                throw new InvalidDataException($"source={CanonicalSourceName}, resource={compName}, field=resiliency.targets.components, expected=direction-mapping, observed={targetMap}");
            }

            if (outbound is not null)
            {
                entries.Add(BuildTarget("component", compName, "outbound", outbound, retries, timeouts, circuitBreakers));
            }

            if (inbound is not null)
            {
                entries.Add(BuildTarget("component", compName, "inbound", inbound, retries, timeouts, circuitBreakers));
            }
        }

        YamlMappingNode stateResiliency = StrictTopologyYamlLoader.GetRequiredMapping(stateStoresRoot, "resiliency", CanonicalSourceName, "state-resiliency");
        YamlSequenceNode stateTargets = StrictTopologyYamlLoader.GetOptionalSequence(stateResiliency, "targets")
            ?? throw new InvalidDataException($"source={CanonicalSourceName}, resource=state-resiliency, field=targets, expected=sequence, observed=<missing>");
        foreach (YamlNode node in stateTargets.Children)
        {
            YamlMappingNode targetMap = (YamlMappingNode)node;
            string storeName = StrictTopologyYamlLoader.GetRequiredScalar(targetMap, "store", CanonicalSourceName, "state-resiliency");
            entries.Add(BuildTarget("component", storeName, "default", targetMap, retries, timeouts, circuitBreakers));
        }

        entries.Sort(static (a, b) => string.CompareOrdinal(a.TargetKey, b.TargetKey));
        return entries;
    }

    private static ResiliencyTargetTopologyEntry BuildTarget(
        string kind,
        string name,
        string direction,
        YamlMappingNode map,
        YamlMappingNode retries,
        YamlMappingNode timeouts,
        YamlMappingNode circuitBreakers)
    {
        if (kind == "app" || direction != "default")
        {
            RequireFields(map, name, "retry", "timeout", "circuitBreaker");
            if (map.Children.Count == 0 || map.Children.Values.Any(static node => node is not YamlScalarNode))
            {
                throw new InvalidDataException($"source={CanonicalSourceName}, resource={name}, field=resiliency.{direction}, expected=policy-references, observed={map}");
            }
        }

        string? retry = StrictTopologyYamlLoader.GetOptionalScalar(map, "retry");
        string? timeout = StrictTopologyYamlLoader.GetOptionalScalar(map, "timeout");
        string? breaker = StrictTopologyYamlLoader.GetOptionalScalar(map, "circuitBreaker");

        string? retryPolicyMode = null;
        int? maxRetries = null;
        string? maxInterval = null;
        if (retry is not null)
        {
            YamlMappingNode? retryDef = StrictTopologyYamlLoader.GetOptionalMapping(retries, retry);
            if (retryDef is not null)
            {
                retryPolicyMode = StrictTopologyYamlLoader.GetOptionalScalar(retryDef, "policy");
                string? rawMax = StrictTopologyYamlLoader.GetOptionalScalar(retryDef, "maxRetries");
                if (int.TryParse(rawMax, NumberStyles.Integer, CultureInfo.InvariantCulture, out int parsed))
                {
                    maxRetries = parsed;
                }

                maxInterval = StrictTopologyYamlLoader.GetOptionalScalar(retryDef, "maxInterval")
                    ?? StrictTopologyYamlLoader.GetOptionalScalar(retryDef, "duration");
            }
        }

        string? timeoutDuration = timeout is not null
            ? StrictTopologyYamlLoader.GetOptionalScalar(timeouts, timeout)
            : null;

        int? breakerMaxRequests = null;
        string? breakerInterval = null;
        string? breakerTimeout = null;
        string? breakerTrip = null;
        if (breaker is not null)
        {
            YamlMappingNode? breakerDef = StrictTopologyYamlLoader.GetOptionalMapping(circuitBreakers, breaker);
            if (breakerDef is not null)
            {
                string? rawMaxReq = StrictTopologyYamlLoader.GetOptionalScalar(breakerDef, "maxRequests");
                if (int.TryParse(rawMaxReq, NumberStyles.Integer, CultureInfo.InvariantCulture, out int parsedMaxReq))
                {
                    breakerMaxRequests = parsedMaxReq;
                }

                breakerInterval = StrictTopologyYamlLoader.GetOptionalScalar(breakerDef, "interval");
                breakerTimeout = StrictTopologyYamlLoader.GetOptionalScalar(breakerDef, "timeout");
                breakerTrip = StrictTopologyYamlLoader.GetOptionalScalar(breakerDef, "trip");
            }
        }

        return new ResiliencyTargetTopologyEntry(
            TargetKind: kind,
            TargetName: name,
            Direction: direction,
            RetryPolicy: retry,
            TimeoutPolicy: timeout,
            CircuitBreakerPolicy: breaker,
            RetryMaxRetries: maxRetries,
            RetryMaxInterval: maxInterval,
            TimeoutDuration: timeoutDuration,
            RetryPolicyMode: retryPolicyMode,
            CircuitBreakerMaxRequests: breakerMaxRequests,
            CircuitBreakerInterval: breakerInterval,
            CircuitBreakerTimeout: breakerTimeout,
            CircuitBreakerTrip: breakerTrip);
    }

    private static HashSet<string> ParseChannelOnlyExactRoutes(YamlMappingNode invocation, out string actorRoutePrefix)
    {
        YamlMappingNode channelOnly = StrictTopologyYamlLoader.GetRequiredMapping(invocation, "channelOnly", CanonicalSourceName, "invocation");
        RequireFields(channelOnly, "invocation.channelOnly", "subscriptionCallbacks", "subscriptionDiscovery",
            "frameworkConfiguration", "frameworkHealth", "actorRoutePrefix");
        IReadOnlyList<string> callbacks = StrictTopologyYamlLoader.GetUniqueScalarList(channelOnly, "subscriptionCallbacks", CanonicalSourceName, "invocation.channelOnly");
        if (!callbacks.Order(StringComparer.Ordinal).SequenceEqual(["/domain-events", "/projections/changed"]))
        {
            throw new InvalidDataException($"source={CanonicalSourceName}, resource=invocation.channelOnly, field=subscriptionCallbacks, expected=/domain-events,/projections/changed, observed={string.Join(",", callbacks)}");
        }

        actorRoutePrefix = Pin("actorRoutePrefix", "/actors/");
        return [.. callbacks, Pin("subscriptionDiscovery", "/dapr/subscribe"),
            Pin("frameworkConfiguration", "/dapr/config"), Pin("frameworkHealth", "/healthz")];

        string Pin(string field, string expected)
        {
            string value = StrictTopologyYamlLoader.GetRequiredScalar(channelOnly, field, CanonicalSourceName, "invocation.channelOnly");
            return value == expected ? value : throw new InvalidDataException(
                $"source={CanonicalSourceName}, resource=invocation.channelOnly, field={field}, expected={expected}, observed={value}");
        }
    }

    private static void RequireFields(YamlMappingNode map, string resource, params string[] allowed)
    {
        foreach (YamlNode key in map.Children.Keys)
        {
            if (!allowed.Contains(key.ToString(), StringComparer.Ordinal))
            {
                throw new InvalidDataException($"source={CanonicalSourceName}, resource={resource}, field={key}, expected=<absent>, observed=unexpected");
            }
        }
    }

    private static string ToExpectedConfigFileName(string configurationName)
        => configurationName switch
        {
            "accesscontrol" => "accesscontrol.yaml",
            "accesscontrol-eventstore-admin" => "accesscontrol.eventstore-admin.yaml",
            "accesscontrol-tenants" => "accesscontrol.tenants.yaml",
            "accesscontrol-sample" => "accesscontrol.sample.yaml",
            _ => configurationName + ".yaml",
        };

    private static string ToRelativePath(string root, string fullPath)
        => Path.GetRelativePath(root, fullPath).Replace('\\', '/');
}
