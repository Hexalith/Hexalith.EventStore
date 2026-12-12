using Shouldly;

using YamlDotNet.RepresentationModel;

namespace Hexalith.EventStore.Server.Tests.Configuration;

/// <summary>Validates the declared sample subscription and its acknowledgement boundary.</summary>
public sealed class SubscriptionConfigurationTests
{
    [Theory]
    [InlineData("src/Hexalith.EventStore.AppHost/DaprComponents")]
    [InlineData("deploy/dapr")]
    public void SampleSubscriptionUsesStructuredCloudEventsWithoutBrokerExpiryOrDeadLetterForwarding(string componentDirectory)
    {
        string root = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", ".."));
        using var reader = File.OpenText(Path.Combine(root, componentDirectory, "subscription-sample-counter.yaml"));
        var yaml = new YamlStream();
        yaml.Load(reader);

        var document = (YamlMappingNode)yaml.Documents.Single().RootNode;
        var spec = (YamlMappingNode)document.Children["spec"];
        document.Children["kind"].ToString().ShouldBe("Subscription");
        spec.Children["pubsubname"].ToString().ShouldBe("pubsub");
        spec.Children["topic"].ToString().ShouldBe("sample.counter.events");
        ((YamlMappingNode)spec.Children["routes"]).Children["default"].ToString().ShouldBe("/events/idempotency-demo");
        var metadata = (YamlMappingNode)spec.Children["metadata"];
        metadata.Children["rawPayload"].ToString().ShouldBe("false");
        metadata.Children.ContainsKey("ttlInSeconds").ShouldBeFalse();
        spec.Children.ContainsKey("deadLetterTopic").ShouldBeFalse();
    }

    [Theory]
    [InlineData("src/Hexalith.EventStore.AppHost/DaprComponents")]
    [InlineData("deploy/dapr")]
    [InlineData("samples/dapr-components/redis")]
    [InlineData("samples/dapr-components/postgresql")]
    public void PubSubTopologyDeclaresNoBrokerExpiryOrCaptureBypass(string componentDirectory)
    {
        // Application attempt and age limits decide exhaustion. Broker expiry, overflow, delivery-count dead-lettering
        // or a component dead-letter route could remove an unacknowledged event before Operations confirms capture.
        string[] forbidden = ["deadLetterTopic", "ttlInSeconds", "maxLen", "maxLenBytes", "defaultMessageTimeToLiveInSec", "maxDeliveryCount"];
        string repositoryRoot = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", ".."));
        int pubSubComponents = 0;
        foreach (string path in Directory.EnumerateFiles(Path.Combine(repositoryRoot, componentDirectory), "*.yaml", SearchOption.TopDirectoryOnly))
        {
            var yaml = new YamlStream();
            using (StreamReader reader = File.OpenText(path))
            {
                yaml.Load(reader);
            }

            foreach (YamlDocument document in yaml.Documents)
            {
                if (document.RootNode is not YamlMappingNode resource
                    || !resource.Children.TryGetValue("spec", out YamlNode? specNode) || specNode is not YamlMappingNode spec)
                {
                    continue;
                }

                string? kind = resource.Children.TryGetValue("kind", out YamlNode? kindNode) ? kindNode.ToString() : null;
                if (kind == "Component" && spec.Children.TryGetValue("type", out YamlNode? type)
                    && type.ToString().StartsWith("pubsub.", StringComparison.Ordinal))
                {
                    pubSubComponents++;
                    string[] names = spec.Children.TryGetValue("metadata", out YamlNode? metadata) && metadata is YamlSequenceNode items
                        ? [.. items.OfType<YamlMappingNode>().Select(static item => item.Children["name"].ToString())]
                        : [];
                    names.Intersect(forbidden, StringComparer.Ordinal).ShouldBeEmpty(path);
                }
                else if (kind == "Subscription")
                {
                    spec.Children.ContainsKey("deadLetterTopic").ShouldBeFalse(path);
                    if (spec.Children.TryGetValue("metadata", out YamlNode? values) && values is YamlMappingNode subscriptionMetadata)
                    {
                        subscriptionMetadata.Children.ContainsKey("ttlInSeconds").ShouldBeFalse(path);
                    }
                }
            }
        }

        pubSubComponents.ShouldBeGreaterThan(0, componentDirectory);
    }

    [Theory]
    [InlineData("src/Hexalith.EventStore.AppHost/DaprComponents", "30s")]
    [InlineData("deploy/dapr", "60s")]
    public void PubSubTransportKeepsUnretainedDeliveryRetryableWithBackoff(string componentDirectory, string maxInterval)
    {
        string root = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", ".."));
        using var reader = File.OpenText(Path.Combine(root, componentDirectory, "resiliency.yaml"));
        var yaml = new YamlStream();
        yaml.Load(reader);

        YamlNode spec = yaml.Documents.Single().RootNode["spec"];
        YamlNode inbound = spec["targets"]["components"]["pubsub"]["inbound"];
        YamlNode policy = spec["policies"]["retries"][inbound["retry"].ToString()];
        policy["policy"].ToString().ShouldBe("exponential");
        policy["maxInterval"].ToString().ShouldBe(maxInterval);
        policy["maxRetries"].ToString().ShouldBe("-1");
    }

    /// <summary>
    /// Reconciles the hash-pinned Story 3.21 broker-qualification fixture with Story 7.1's subscriber topology contract.
    /// </summary>
    [Fact]
    public void BrokerQualificationSubscriptionsAreIsolatedAndAllowOnlyVerifiedDiversionFixtures()
    {
        // Verified against tools/qualify-dapr-brokers.py (lines 659-668, 898-929) and
        // tools/dapr_platform_broker_configuration.py (apply_resiliency):
        // The Story 3.21 broker-qualification runner renders a disposable resiliency.yaml with bounded inbound retries
        // (policy: constant, duration: 200ms, maxRetries: 2, timeout: 3s; apply_resiliency never alters inbound retries).
        // That bounded policy intentionally exhausts retries on two isolated broker-diversion scenarios:
        //   1. durable-quarantine: qualification-poison -> deadLetterTopic: qualification.quarantine
        //   2. failed-diversion: qualification-failed-diversion -> deadLetterTopic: qualification.quarantine-denied
        // Because deploy/dapr/qualification/subscriptions.yaml, kafka.yaml, rabbitmq.yaml, and README.md are SHA-256
        // hash-pinned in deploy/dapr/qualification/runtime-lock*.json, those two fixtures stay intact while remaining
        // strictly isolated to the disposable qualification-consumer / qualification-publisher probe app-ids.
        string repositoryRoot = GetRepositoryRoot();
        string qualificationDirectory = Path.Combine(repositoryRoot, "deploy", "dapr", "qualification");

        YamlStream subscriptionsYaml = LoadYaml(Path.Combine(qualificationDirectory, "subscriptions.yaml"));
        subscriptionsYaml.Documents.Count.ShouldBeGreaterThan(0);

        Dictionary<string, string?> deadLetterTopicsBySubscription = new(StringComparer.Ordinal);
        foreach (YamlDocument document in subscriptionsYaml.Documents)
        {
            var resource = (YamlMappingNode)document.RootNode;
            resource.Children["kind"].ToString().ShouldBe("Subscription");

            var metadata = (YamlMappingNode)resource.Children["metadata"];
            string subscriptionName = metadata.Children["name"].ToString();

            resource.Children.TryGetValue("scopes", out YamlNode? scopesNode).ShouldBeTrue(subscriptionName);
            string[] scopes = [.. ((YamlSequenceNode)scopesNode!).Children.Select(static node => node.ToString())];
            scopes.ShouldBe(["qualification-consumer"], subscriptionName);

            var spec = (YamlMappingNode)resource.Children["spec"];
            string? deadLetterTopic = spec.Children.TryGetValue("deadLetterTopic", out YamlNode? deadLetterNode)
                ? deadLetterNode.ToString()
                : null;
            deadLetterTopicsBySubscription.Add(subscriptionName, deadLetterTopic);
        }

        string[] expectedSubscriptions =
        [
            "qualification-events",
            "qualification-poison",
            "qualification-quarantine",
            "qualification-failed-diversion",
            "qualification-expiry",
            "qualification-backpressure",
        ];
        deadLetterTopicsBySubscription.Keys.ShouldBe(expectedSubscriptions, ignoreOrder: true);

        deadLetterTopicsBySubscription["qualification-poison"].ShouldBe("qualification.quarantine");
        deadLetterTopicsBySubscription["qualification-failed-diversion"].ShouldBe("qualification.quarantine-denied");
        deadLetterTopicsBySubscription["qualification-events"].ShouldBeNull();
        deadLetterTopicsBySubscription["qualification-quarantine"].ShouldBeNull();
        deadLetterTopicsBySubscription["qualification-expiry"].ShouldBeNull();
        deadLetterTopicsBySubscription["qualification-backpressure"].ShouldBeNull();

        foreach (string componentFile in new[] { "kafka.yaml", "rabbitmq.yaml" })
        {
            string componentPath = Path.Combine(qualificationDirectory, componentFile);
            YamlStream componentYaml = LoadYaml(componentPath);
            var resource = (YamlMappingNode)componentYaml.Documents.Single().RootNode;
            resource.Children["kind"].ToString().ShouldBe("Component", componentPath);

            var spec = (YamlMappingNode)resource.Children["spec"];
            spec.Children["type"].ToString().ShouldStartWith("pubsub.", Case.Sensitive, componentPath);

            string[] metadataNames = GetComponentMetadataNames(spec);
            metadataNames.ShouldNotContain("deadLetterTopic", componentPath);

            resource.Children.TryGetValue("scopes", out YamlNode? scopesNode).ShouldBeTrue(componentPath);
            string[] scopes = [.. ((YamlSequenceNode)scopesNode!).Children.Select(static node => node.ToString())];
            scopes.ShouldBe(["qualification-publisher", "qualification-consumer"], ignoreOrder: true, componentPath);
        }
    }

    /// <summary>
    /// Ensures every YAML file under deploy/dapr outside the isolated qualification subtree satisfies Story 7.1's
    /// no-dead-letter-topic and no-capture-bypass subscriber topology contract.
    /// </summary>
    [Fact]
    public void DeployDaprOutsideQualificationDeclaresNoDeadLetterTopicOrCaptureBypass()
    {
        string[] forbiddenPubSubMetadata =
        [
            "deadLetterTopic",
            "ttlInSeconds",
            "maxLen",
            "maxLenBytes",
            "defaultMessageTimeToLiveInSec",
            "maxDeliveryCount",
        ];

        string repositoryRoot = GetRepositoryRoot();
        string deployDaprDirectory = Path.Combine(repositoryRoot, "deploy", "dapr");
        int inspectedFiles = 0;
        int pubSubComponents = 0;
        int subscriptions = 0;

        foreach (string path in Directory.EnumerateFiles(deployDaprDirectory, "*.*", SearchOption.AllDirectories)
            .Where(static file => file.EndsWith(".yaml", StringComparison.OrdinalIgnoreCase)
                || file.EndsWith(".yml", StringComparison.OrdinalIgnoreCase)))
        {
            string relativePath = Path.GetRelativePath(deployDaprDirectory, path).Replace('\\', '/');
            if (relativePath.Equals("qualification", StringComparison.OrdinalIgnoreCase)
                || relativePath.StartsWith("qualification/", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            inspectedFiles++;
            YamlStream yaml = LoadYaml(path);
            foreach (YamlDocument document in yaml.Documents)
            {
                ContainsMappingKey(document.RootNode, "deadLetterTopic").ShouldBeFalse(path);

                if (document.RootNode is not YamlMappingNode resource
                    || !resource.Children.TryGetValue("spec", out YamlNode? specNode)
                    || specNode is not YamlMappingNode spec)
                {
                    continue;
                }

                string? kind = resource.Children.TryGetValue("kind", out YamlNode? kindNode) ? kindNode.ToString() : null;
                if (kind == "Component"
                    && spec.Children.TryGetValue("type", out YamlNode? type)
                    && type.ToString().StartsWith("pubsub.", StringComparison.Ordinal))
                {
                    pubSubComponents++;
                    string[] names = GetComponentMetadataNames(spec);
                    names.Intersect(forbiddenPubSubMetadata, StringComparer.Ordinal).ShouldBeEmpty(path);
                }
                else if (kind == "Subscription")
                {
                    subscriptions++;
                    spec.Children.ContainsKey("deadLetterTopic").ShouldBeFalse(path);
                    if (spec.Children.TryGetValue("metadata", out YamlNode? values) && values is YamlMappingNode subscriptionMetadata)
                    {
                        subscriptionMetadata.Children.ContainsKey("ttlInSeconds").ShouldBeFalse(path);
                        subscriptionMetadata.Children.ContainsKey("deadLetterTopic").ShouldBeFalse(path);
                    }
                }
            }
        }

        inspectedFiles.ShouldBeGreaterThan(0);
        pubSubComponents.ShouldBeGreaterThan(0);
        subscriptions.ShouldBeGreaterThan(0);
    }

    private static string GetRepositoryRoot()
        => Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", ".."));

    private static YamlStream LoadYaml(string path)
    {
        var yaml = new YamlStream();
        using StreamReader reader = File.OpenText(path);
        yaml.Load(reader);
        return yaml;
    }

    private static string[] GetComponentMetadataNames(YamlMappingNode spec)
        => spec.Children.TryGetValue("metadata", out YamlNode? metadata) && metadata is YamlSequenceNode items
            ? [.. items.OfType<YamlMappingNode>().Select(static item => item.Children["name"].ToString())]
            : [];

    private static bool ContainsMappingKey(YamlNode? node, string key)
    {
        switch (node)
        {
            case YamlMappingNode mapping:
                foreach (KeyValuePair<YamlNode, YamlNode> entry in mapping.Children)
                {
                    if (string.Equals(entry.Key.ToString(), key, StringComparison.Ordinal)
                        || ContainsMappingKey(entry.Value, key))
                    {
                        return true;
                    }
                }

                return false;

            case YamlSequenceNode sequence:
                return sequence.Children.Any(child => ContainsMappingKey(child, key));

            default:
                return false;
        }
    }
}
