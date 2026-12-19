using System.Globalization;
using System.Text.RegularExpressions;

using YamlDotNet.RepresentationModel;

namespace Hexalith.EventStore.AppHost.Tests.TopologyDrift;

/// <summary>
/// Parses standard Dapr Component, Configuration (accessControl), Resiliency, and Subscription YAML
/// documents into canonical typed topology entries.
/// </summary>
internal static partial class DaprYamlTopologyParser
{
    private static readonly HashSet<string> StateNeutralMetadataKeys = new(StringComparer.Ordinal)
    {
        "actorStateStore",
        "keyPrefix",
    };

    private static readonly HashSet<string> PubSubNeutralMetadataKeys = new(StringComparer.Ordinal)
    {
        "enableDeadLetter",
        "publishingScopes",
        "subscriptionScopes",
        "allowedTopics",
        "protectedTopics",
    };

    /// <summary>
    /// Parses a Dapr <c>Component</c> YAML document into a <see cref="ComponentTopologyEntry"/>.
    /// </summary>
    /// <param name="root">The validated root YAML mapping node.</param>
    /// <param name="sourceName">The diagnostic source identifier.</param>
    /// <param name="sourceFileName">The canonical file name of the component YAML.</param>
    /// <param name="componentPathKey">Optional configuration key naming this component path.</param>
    /// <returns>The projected <see cref="ComponentTopologyEntry"/>.</returns>
    public static ComponentTopologyEntry ParseComponent(
        YamlMappingNode root,
        string sourceName,
        string sourceFileName,
        string? componentPathKey = null)
    {
        ArgumentNullException.ThrowIfNull(root);
        string kind = StrictTopologyYamlLoader.GetRequiredScalar(root, "kind", sourceName, sourceFileName);
        if (!string.Equals(kind, "Component", StringComparison.Ordinal))
        {
            throw new InvalidDataException(
                $"source={sourceName}, resource={sourceFileName}, field=kind, expected=Component, observed={kind}");
        }

        YamlMappingNode metadata = StrictTopologyYamlLoader.GetRequiredMapping(root, "metadata", sourceName, sourceFileName);
        string name = StrictTopologyYamlLoader.GetRequiredScalar(metadata, "name", sourceName, sourceFileName);
        YamlMappingNode spec = StrictTopologyYamlLoader.GetRequiredMapping(root, "spec", sourceName, name);
        string type = StrictTopologyYamlLoader.GetRequiredScalar(spec, "type", sourceName, name);
        string version = StrictTopologyYamlLoader.GetRequiredScalar(spec, "version", sourceName, name);

        IReadOnlyDictionary<string, string> meta = StrictTopologyYamlLoader.GetDaprMetadataEntries(spec, sourceName, name);
        foreach ((string key, string value) in meta)
        {
            if (CredentialKey().IsMatch(key)
                && !(key == "redisPassword" && value.Length == 0 && type is "state.redis" or "pubsub.redis")
                && !ValueFreeReference().IsMatch(value))
            {
                throw new InvalidDataException($"source={sourceName}, resource={name}, field=spec.metadata.{key}, expected=value-free-reference, observed=<redacted>");
            }
        }

        List<string> scopes = [.. StrictTopologyYamlLoader.GetUniqueScalarList(root, "scopes", sourceName, name)];
        scopes.Sort(StringComparer.Ordinal);

        bool isState = type.StartsWith("state.", StringComparison.Ordinal);
        bool isPubSub = type.StartsWith("pubsub.", StringComparison.Ordinal);

        bool? actorStateStore = null;
        string? keyPrefix = null;
        bool? enableDeadLetter = null;
        string? deliveryDefaultAction = null;
        IReadOnlyDictionary<string, IReadOnlyList<string>> publishingScopes = new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal);
        IReadOnlyDictionary<string, IReadOnlyList<string>> subscriptionScopes = new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal);
        List<string> allowedTopics = [];
        List<string> protectedTopics = [];

        if (isState)
        {
            if (meta.TryGetValue("actorStateStore", out string? actorFlagRaw))
            {
                if (!bool.TryParse(actorFlagRaw, out bool parsedActorFlag))
                {
                    throw new InvalidDataException(
                        $"source={sourceName}, resource={name}, field=spec.metadata.actorStateStore, expected=boolean, observed={actorFlagRaw}");
                }

                actorStateStore = parsedActorFlag;
            }

            if (meta.TryGetValue("keyPrefix", out string? prefixRaw))
            {
                keyPrefix = prefixRaw;
            }
        }
        else if (isPubSub)
        {
            if (meta.TryGetValue("enableDeadLetter", out string? dlqRaw))
            {
                if (!bool.TryParse(dlqRaw, out bool parsedDlq))
                {
                    throw new InvalidDataException(
                        $"source={sourceName}, resource={name}, field=spec.metadata.enableDeadLetter, expected=boolean, observed={dlqRaw}");
                }

                enableDeadLetter = parsedDlq;
            }

            bool hasPubScopes = meta.TryGetValue("publishingScopes", out string? pubRaw);
            bool hasSubScopes = meta.TryGetValue("subscriptionScopes", out string? subRaw);
            publishingScopes = hasPubScopes
                ? StrictTopologyYamlLoader.ParseDaprScopeMap(pubRaw, sourceName, name, "spec.metadata.publishingScopes")
                : new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal);
            subscriptionScopes = hasSubScopes
                ? StrictTopologyYamlLoader.ParseDaprScopeMap(subRaw, sourceName, name, "spec.metadata.subscriptionScopes")
                : new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal);
            deliveryDefaultAction = hasPubScopes && hasSubScopes
                ? "dapr-unlisted-open"
                : "default-open-omitted-scoping";

            if (meta.TryGetValue("allowedTopics", out string? allowedRaw))
            {
                allowedTopics = ParseUniqueTopicCsv(allowedRaw, sourceName, name, "spec.metadata.allowedTopics");
            }

            if (meta.TryGetValue("protectedTopics", out string? protectedRaw))
            {
                protectedTopics = ParseUniqueTopicCsv(protectedRaw, sourceName, name, "spec.metadata.protectedTopics");
            }
        }

        (string physicalTarget, string principalRef) = ExtractPhysicalTargetAndPrincipal(type, meta);

        HashSet<string> neutralKeys = isState
            ? StateNeutralMetadataKeys
            : isPubSub
                ? PubSubNeutralMetadataKeys
                : [];
        SortedDictionary<string, string> providerOwned = new(StringComparer.Ordinal);
        foreach ((string k, string v) in meta)
        {
            if (!neutralKeys.Contains(k))
            {
                providerOwned[k] = v;
            }
        }

        return new ComponentTopologyEntry(
            Name: name,
            Type: type,
            Version: version,
            ComponentPathKey: componentPathKey,
            SourceFileName: sourceFileName,
            ActorStateStore: actorStateStore,
            KeyPrefix: keyPrefix,
            PhysicalTarget: physicalTarget,
            PrincipalRef: principalRef,
            Scopes: scopes,
            EnableDeadLetter: enableDeadLetter,
            DeliveryDefaultAction: deliveryDefaultAction,
            PublishingScopes: publishingScopes,
            SubscriptionScopes: subscriptionScopes,
            ProviderOwnedMetadata: providerOwned,
            AllowedTopics: allowedTopics,
            ProtectedTopics: protectedTopics);
    }

    /// <summary>
    /// Parses a Dapr <c>Configuration</c> YAML document with <c>spec.accessControl</c>.
    /// </summary>
    /// <param name="root">The validated root YAML mapping node.</param>
    /// <param name="sourceName">The diagnostic source identifier.</param>
    /// <param name="receiverAppId">The receiving workload's Dapr app ID.</param>
    /// <param name="sourceFileName">The canonical configuration file name.</param>
    /// <returns>A tuple containing the configuration name, receiver defaultAction, trustDomain, and expanded ACL rules.</returns>
    public static (string ConfigurationName, string DefaultAction, string TrustDomain, IReadOnlyList<AclRuleTopologyEntry> Rules) ParseAccessControl(
        YamlMappingNode root,
        string sourceName,
        string receiverAppId,
        string sourceFileName)
    {
        ArgumentNullException.ThrowIfNull(root);
        string kind = StrictTopologyYamlLoader.GetRequiredScalar(root, "kind", sourceName, sourceFileName);
        if (!string.Equals(kind, "Configuration", StringComparison.Ordinal))
        {
            throw new InvalidDataException(
                $"source={sourceName}, resource={sourceFileName}, field=kind, expected=Configuration, observed={kind}");
        }

        YamlMappingNode metadata = StrictTopologyYamlLoader.GetRequiredMapping(root, "metadata", sourceName, sourceFileName);
        string configName = StrictTopologyYamlLoader.GetRequiredScalar(metadata, "name", sourceName, sourceFileName);
        YamlMappingNode spec = StrictTopologyYamlLoader.GetRequiredMapping(root, "spec", sourceName, configName);
        YamlMappingNode accessControl = StrictTopologyYamlLoader.GetRequiredMapping(spec, "accessControl", sourceName, configName);

        string defaultAction = StrictTopologyYamlLoader.GetRequiredScalar(accessControl, "defaultAction", sourceName, configName);
        string trustDomain = StrictTopologyYamlLoader.GetRequiredScalar(accessControl, "trustDomain", sourceName, configName);

        List<AclRuleTopologyEntry> rules = [];
        YamlSequenceNode? policies = StrictTopologyYamlLoader.GetOptionalSequence(accessControl, "policies");
        if (policies is not null)
        {
            HashSet<string> seenCallers = new(StringComparer.Ordinal);
            foreach (YamlNode policyNode in policies.Children)
            {
                if (policyNode is not YamlMappingNode policyMap)
                {
                    throw new InvalidDataException(
                        $"source={sourceName}, resource={configName}, field=spec.accessControl.policies, expected=mapping, observed={policyNode.NodeType}");
                }

                string callerAppId = StrictTopologyYamlLoader.GetRequiredScalar(policyMap, "appId", sourceName, configName);
                if (!seenCallers.Add(callerAppId))
                {
                    throw new InvalidDataException(
                        $"source={sourceName}, resource={configName}, field=spec.accessControl.policies.{callerAppId}, expected=unique-caller, observed=duplicate:{callerAppId}");
                }

                string callerDefaultAction = StrictTopologyYamlLoader.GetRequiredScalar(policyMap, "defaultAction", sourceName, configName);
                if (callerDefaultAction != "deny")
                {
                    throw new InvalidDataException($"source={sourceName}, resource={configName}, field=policies.{callerAppId}.defaultAction, expected=deny, observed={callerDefaultAction}");
                }

                string callerNamespace = StrictTopologyYamlLoader.GetRequiredScalar(policyMap, "namespace", sourceName, configName);
                string callerTrustDomain = StrictTopologyYamlLoader.GetRequiredScalar(policyMap, "trustDomain", sourceName, configName);

                YamlSequenceNode? operations = StrictTopologyYamlLoader.GetOptionalSequence(policyMap, "operations");
                if (operations is null)
                {
                    continue;
                }

                foreach (YamlNode opNode in operations.Children)
                {
                    if (opNode is not YamlMappingNode opMap)
                    {
                        throw new InvalidDataException(
                            $"source={sourceName}, resource={configName}, field=spec.accessControl.policies.{callerAppId}.operations, expected=mapping, observed={opNode.NodeType}");
                    }

                    string opPath = StrictTopologyYamlLoader.GetRequiredScalar(opMap, "name", sourceName, configName);
                    string action = StrictTopologyYamlLoader.GetRequiredScalar(opMap, "action", sourceName, configName);
                    IReadOnlyList<string> verbs = StrictTopologyYamlLoader.GetUniqueScalarList(opMap, "httpVerb", sourceName, configName);
                    if (verbs.Count == 0)
                    {
                        throw new InvalidDataException(
                            $"source={sourceName}, resource={configName}, field=spec.accessControl.policies.{callerAppId}.operations.{opPath}.httpVerb, expected=non-empty-list, observed=<empty>");
                    }

                    foreach (string verb in verbs)
                    {
                        rules.Add(new AclRuleTopologyEntry(
                            ReceiverAppId: receiverAppId,
                            ConfigurationName: configName,
                            ReceiverDefaultAction: defaultAction,
                            ReceiverTrustDomain: trustDomain,
                            CallerAppId: callerAppId,
                            CallerDefaultAction: callerDefaultAction,
                            CallerNamespace: callerNamespace,
                            CallerTrustDomain: callerTrustDomain,
                            OperationPath: opPath,
                            HttpVerb: verb,
                            Action: action));
                    }
                }
            }
        }

        rules.Sort(static (a, b) => string.CompareOrdinal(a.RuleKey, b.RuleKey));
        return (configName, defaultAction, trustDomain, rules);
    }

    /// <summary>
    /// Parses a Dapr <c>Resiliency</c> YAML document into normalized <see cref="ResiliencyTargetTopologyEntry"/> targets.
    /// </summary>
    /// <param name="root">The validated root YAML mapping node.</param>
    /// <param name="sourceName">The diagnostic source identifier.</param>
    /// <param name="sourceFileName">The canonical resiliency file name.</param>
    /// <returns>The sorted list of normalized resiliency targets.</returns>
    public static IReadOnlyList<ResiliencyTargetTopologyEntry> ParseResiliencyTargets(
        YamlMappingNode root,
        string sourceName,
        string sourceFileName)
    {
        ArgumentNullException.ThrowIfNull(root);
        string kind = StrictTopologyYamlLoader.GetRequiredScalar(root, "kind", sourceName, sourceFileName);
        if (!string.Equals(kind, "Resiliency", StringComparison.Ordinal))
        {
            throw new InvalidDataException(
                $"source={sourceName}, resource={sourceFileName}, field=kind, expected=Resiliency, observed={kind}");
        }

        YamlMappingNode spec = StrictTopologyYamlLoader.GetRequiredMapping(root, "spec", sourceName, sourceFileName);
        YamlMappingNode policies = StrictTopologyYamlLoader.GetRequiredMapping(spec, "policies", sourceName, sourceFileName);
        YamlMappingNode? retries = StrictTopologyYamlLoader.GetOptionalMapping(policies, "retries");
        YamlMappingNode? timeouts = StrictTopologyYamlLoader.GetOptionalMapping(policies, "timeouts");
        YamlMappingNode? circuitBreakers = StrictTopologyYamlLoader.GetOptionalMapping(policies, "circuitBreakers");
        YamlMappingNode targets = StrictTopologyYamlLoader.GetRequiredMapping(spec, "targets", sourceName, sourceFileName);

        List<ResiliencyTargetTopologyEntry> result = [];

        YamlMappingNode? apps = StrictTopologyYamlLoader.GetOptionalMapping(targets, "apps");
        if (apps is not null)
        {
            foreach ((YamlNode keyNode, YamlNode valueNode) in apps.Children)
            {
                string appName = ((YamlScalarNode)keyNode).Value ?? string.Empty;
                if (valueNode is not YamlMappingNode targetMap)
                {
                    throw new InvalidDataException(
                        $"source={sourceName}, resource=resiliency.apps.{appName}, field=target, expected=mapping, observed={valueNode.NodeType}");
                }

                result.Add(BuildResiliencyTarget("app", appName, "default", targetMap, retries, timeouts, circuitBreakers));
            }
        }

        YamlMappingNode? components = StrictTopologyYamlLoader.GetOptionalMapping(targets, "components");
        if (components is not null)
        {
            foreach ((YamlNode keyNode, YamlNode valueNode) in components.Children)
            {
                string componentName = ((YamlScalarNode)keyNode).Value ?? string.Empty;
                if (valueNode is not YamlMappingNode targetMap)
                {
                    throw new InvalidDataException(
                        $"source={sourceName}, resource=resiliency.components.{componentName}, field=target, expected=mapping, observed={valueNode.NodeType}");
                }

                YamlMappingNode? outbound = StrictTopologyYamlLoader.GetOptionalMapping(targetMap, "outbound");
                YamlMappingNode? inbound = StrictTopologyYamlLoader.GetOptionalMapping(targetMap, "inbound");
                if (outbound is not null || inbound is not null)
                {
                    if (outbound is not null)
                    {
                        result.Add(BuildResiliencyTarget("component", componentName, "outbound", outbound, retries, timeouts, circuitBreakers));
                    }

                    if (inbound is not null)
                    {
                        result.Add(BuildResiliencyTarget("component", componentName, "inbound", inbound, retries, timeouts, circuitBreakers));
                    }
                }
                else
                {
                    result.Add(BuildResiliencyTarget("component", componentName, "default", targetMap, retries, timeouts, circuitBreakers));
                }
            }
        }

        result.Sort(static (a, b) => string.CompareOrdinal(a.TargetKey, b.TargetKey));
        return result;
    }

    /// <summary>
    /// Parses a Dapr <c>Subscription</c> YAML document into a <see cref="SubscriptionTopologyEntry"/>.
    /// </summary>
    /// <param name="root">The validated root YAML mapping node.</param>
    /// <param name="sourceName">The diagnostic source identifier.</param>
    /// <param name="sourceFileName">The canonical subscription file name.</param>
    /// <returns>The projected <see cref="SubscriptionTopologyEntry"/>.</returns>
    public static SubscriptionTopologyEntry ParseSubscription(
        YamlMappingNode root,
        string sourceName,
        string sourceFileName)
    {
        ArgumentNullException.ThrowIfNull(root);
        string apiVersion = StrictTopologyYamlLoader.GetRequiredScalar(root, "apiVersion", sourceName, sourceFileName);
        if (apiVersion is not ("dapr.io/v1alpha1" or "dapr.io/v2alpha1"))
        {
            throw new InvalidDataException(
                $"source={sourceName}, resource={sourceFileName}, field=apiVersion, expected=dapr.io/v1alpha1 or dapr.io/v2alpha1, observed={apiVersion}");
        }

        string kind = StrictTopologyYamlLoader.GetRequiredScalar(root, "kind", sourceName, sourceFileName);
        if (!string.Equals(kind, "Subscription", StringComparison.Ordinal))
        {
            throw new InvalidDataException(
                $"source={sourceName}, resource={sourceFileName}, field=kind, expected=Subscription, observed={kind}");
        }

        YamlMappingNode metadata = StrictTopologyYamlLoader.GetRequiredMapping(root, "metadata", sourceName, sourceFileName);
        string name = StrictTopologyYamlLoader.GetRequiredScalar(metadata, "name", sourceName, sourceFileName);
        YamlMappingNode spec = StrictTopologyYamlLoader.GetRequiredMapping(root, "spec", sourceName, name);
        string pubsubName = StrictTopologyYamlLoader.GetRequiredScalar(spec, "pubsubname", sourceName, name);
        string topic = StrictTopologyYamlLoader.GetRequiredScalar(spec, "topic", sourceName, name);
        string? deadLetterTopic = StrictTopologyYamlLoader.GetOptionalScalar(spec, "deadLetterTopic");

        bool hasRoute = spec.Children.ContainsKey("route");
        bool hasRoutes = spec.Children.ContainsKey("routes");
        bool isV1 = string.Equals(apiVersion, "dapr.io/v1alpha1", StringComparison.Ordinal);
        if (isV1 ? (!hasRoute || hasRoutes) : (hasRoute || !hasRoutes))
        {
            string expectedForm = isV1 ? "route" : "routes.default";
            string observedForm = hasRoute && hasRoutes
                ? "route+routes"
                : hasRoute
                    ? "route"
                    : hasRoutes
                        ? "routes"
                        : "<missing>";
            throw new InvalidDataException(
                $"source={sourceName}, resource={name}, field=routes, expected={expectedForm} for {apiVersion}, observed={observedForm}");
        }

        YamlMappingNode routes = isV1 ? spec : StrictTopologyYamlLoader.GetRequiredMapping(spec, "routes", sourceName, name);
        if (!isV1 && routes.Children.Count != 1)
        {
            throw new InvalidDataException($"source={sourceName}, resource={name}, field=routes, expected=one unconditional route, observed={string.Join(",", routes.Children.Keys)}");
        }

        string route = StrictTopologyYamlLoader.GetRequiredScalar(routes, isV1 ? "route" : "default", sourceName, name);
        bool rawPayload = false;
        if (spec.Children.ContainsKey("metadata"))
        {
            YamlMappingNode specMeta = StrictTopologyYamlLoader.GetRequiredMapping(spec, "metadata", sourceName, name);
            if (specMeta.Children.ContainsKey("rawPayload")
                && !bool.TryParse(StrictTopologyYamlLoader.GetOptionalScalar(specMeta, "rawPayload"), out rawPayload))
            {
                throw new InvalidDataException($"source={sourceName}, resource={name}, field=rawPayload, expected=boolean, observed=invalid");
            }
        }

        if (spec.Children.ContainsKey("deadLetterTopic"))
        {
            deadLetterTopic = StrictTopologyYamlLoader.GetRequiredScalar(spec, "deadLetterTopic", sourceName, name);
        }

        List<string> scopes = [.. StrictTopologyYamlLoader.GetUniqueScalarList(root, "scopes", sourceName, name)];
        scopes.Sort(StringComparer.Ordinal);

        return new SubscriptionTopologyEntry(
            Name: name,
            PubSubName: pubsubName,
            Topic: topic,
            Route: route,
            DeadLetterTopic: deadLetterTopic,
            RawPayload: rawPayload,
            Scopes: scopes);
    }

    private static ResiliencyTargetTopologyEntry BuildResiliencyTarget(
        string targetKind,
        string targetName,
        string direction,
        YamlMappingNode targetMap,
        YamlMappingNode? retries,
        YamlMappingNode? timeouts,
        YamlMappingNode? circuitBreakers)
    {
        string? retryPolicy = StrictTopologyYamlLoader.GetOptionalScalar(targetMap, "retry");
        string? timeoutPolicy = StrictTopologyYamlLoader.GetOptionalScalar(targetMap, "timeout");
        string? breakerPolicy = StrictTopologyYamlLoader.GetOptionalScalar(targetMap, "circuitBreaker");

        string? retryPolicyMode = null;
        int? maxRetries = null;
        string? maxInterval = null;
        if (retryPolicy is not null && retries is not null)
        {
            YamlMappingNode? retryDef = StrictTopologyYamlLoader.GetOptionalMapping(retries, retryPolicy);
            if (retryDef is not null)
            {
                retryPolicyMode = StrictTopologyYamlLoader.GetOptionalScalar(retryDef, "policy");
                string? maxRetriesRaw = StrictTopologyYamlLoader.GetOptionalScalar(retryDef, "maxRetries");
                if (int.TryParse(maxRetriesRaw, NumberStyles.Integer, CultureInfo.InvariantCulture, out int parsed))
                {
                    maxRetries = parsed;
                }

                maxInterval = StrictTopologyYamlLoader.GetOptionalScalar(retryDef, "maxInterval")
                    ?? StrictTopologyYamlLoader.GetOptionalScalar(retryDef, "duration");
            }
        }

        string? timeoutDuration = null;
        if (timeoutPolicy is not null && timeouts is not null)
        {
            timeoutDuration = StrictTopologyYamlLoader.GetOptionalScalar(timeouts, timeoutPolicy);
        }

        int? breakerMaxRequests = null;
        string? breakerInterval = null;
        string? breakerTimeout = null;
        string? breakerTrip = null;
        if (breakerPolicy is not null && circuitBreakers is not null)
        {
            YamlMappingNode? breakerDef = StrictTopologyYamlLoader.GetOptionalMapping(circuitBreakers, breakerPolicy);
            if (breakerDef is not null)
            {
                string? maxReqRaw = StrictTopologyYamlLoader.GetOptionalScalar(breakerDef, "maxRequests");
                if (int.TryParse(maxReqRaw, NumberStyles.Integer, CultureInfo.InvariantCulture, out int parsedMaxReq))
                {
                    breakerMaxRequests = parsedMaxReq;
                }

                breakerInterval = StrictTopologyYamlLoader.GetOptionalScalar(breakerDef, "interval");
                breakerTimeout = StrictTopologyYamlLoader.GetOptionalScalar(breakerDef, "timeout");
                breakerTrip = StrictTopologyYamlLoader.GetOptionalScalar(breakerDef, "trip");
            }
        }

        return new ResiliencyTargetTopologyEntry(
            TargetKind: targetKind,
            TargetName: targetName,
            Direction: direction,
            RetryPolicy: retryPolicy,
            TimeoutPolicy: timeoutPolicy,
            CircuitBreakerPolicy: breakerPolicy,
            RetryMaxRetries: maxRetries,
            RetryMaxInterval: maxInterval,
            TimeoutDuration: timeoutDuration,
            RetryPolicyMode: retryPolicyMode,
            CircuitBreakerMaxRequests: breakerMaxRequests,
            CircuitBreakerInterval: breakerInterval,
            CircuitBreakerTimeout: breakerTimeout,
            CircuitBreakerTrip: breakerTrip);
    }

    [GeneratedRegex(@"(?:password|passwd|connectionString|masterKey|accountKey|sharedAccessKey|apiKey|secret|token|privateKey|accessKey|saslUsername|redisUsername)$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex CredentialKey();

    [GeneratedRegex(@"\A(?:\{env:[A-Za-z_][A-Za-z0-9_]*\}|secretKeyRef:[A-Za-z0-9_./-]+/[A-Za-z0-9_.-]*)\z", RegexOptions.CultureInvariant)]
    private static partial Regex ValueFreeReference();

    private static (string PhysicalTarget, string PrincipalRef) ExtractPhysicalTargetAndPrincipal(
        string componentType,
        IReadOnlyDictionary<string, string> meta)
    {
        return componentType switch
        {
            "state.redis" => (
                $"{meta.GetValueOrDefault("redisHost", "<missing>")}/db{meta.GetValueOrDefault("redisDB", "0")}",
                string.IsNullOrEmpty(meta.GetValueOrDefault("redisPassword", string.Empty))
                    ? "unauthenticated-local-redis"
                    : meta["redisPassword"]),
            "pubsub.redis" => (
                meta.GetValueOrDefault("redisHost", "<missing>"),
                string.IsNullOrEmpty(meta.GetValueOrDefault("redisPassword", string.Empty))
                    ? "unauthenticated-local-redis"
                    : meta["redisPassword"]),
            "state.postgresql" => (
                meta.GetValueOrDefault("connectionString", "<missing>"),
                meta.GetValueOrDefault("connectionString", "<missing>")),
            "state.azure.cosmosdb" => (
                $"{meta.GetValueOrDefault("url", "<missing>")}/{meta.GetValueOrDefault("database", "<missing>")}/{meta.GetValueOrDefault("collection", "<missing>")}",
                meta.GetValueOrDefault("masterKey", "<missing>")),
            "pubsub.kafka" => (
                meta.GetValueOrDefault("brokers", "<missing>"),
                meta.TryGetValue("saslPassword", out string? saslRef) && saslRef.StartsWith("secretKeyRef:", StringComparison.Ordinal)
                    ? saslRef
                    : meta.GetValueOrDefault("authType", "<missing>")),
            "pubsub.rabbitmq" => (
                meta.GetValueOrDefault("connectionString", "<missing>"),
                meta.GetValueOrDefault("connectionString", "<missing>")),
            "pubsub.azure.servicebus.topics" => (
                meta.GetValueOrDefault("connectionString", "<missing>"),
                meta.GetValueOrDefault("connectionString", "<missing>")),
            _ => (
                meta.GetValueOrDefault("connectionString", "<unspecified>"),
                meta.GetValueOrDefault("authType", "<unspecified>")),
        };
    }

    private static List<string> ParseUniqueTopicCsv(
        string? raw,
        string sourceName,
        string resourceName,
        string fieldName)
    {
        List<string> topics = [];
        if (string.IsNullOrWhiteSpace(raw))
        {
            return topics;
        }

        HashSet<string> seen = new(StringComparer.Ordinal);
        foreach (string part in raw.Split(',', StringSplitOptions.TrimEntries))
        {
            if (string.IsNullOrWhiteSpace(part))
            {
                throw new InvalidDataException(
                    $"source={sourceName}, resource={resourceName}, field={fieldName}, expected=non-empty-topic, observed=<empty>");
            }

            if (!seen.Add(part))
            {
                throw new InvalidDataException(
                    $"source={sourceName}, resource={resourceName}, field={fieldName}, expected=unique-topic, observed=duplicate:{part}");
            }

            topics.Add(part);
        }

        topics.Sort(StringComparer.Ordinal);
        return topics;
    }
}
