namespace Hexalith.EventStore.AppHost.Tests.TopologyDrift;

/// <summary>
/// Story 5.8 (R15): verifies identical provider-neutral invariants across all <c>deploy/dapr/*</c>
/// state-store (<c>state.postgresql</c>, <c>state.azure.cosmosdb</c>) and pub/sub
/// (<c>pubsub.kafka</c>, <c>pubsub.rabbitmq</c>, <c>pubsub.azure.servicebus.topics</c>) templates,
/// allows only explicitly declared provider-owned metadata to vary, and asserts every unexecuted
/// hosted production/provider lane reports <see cref="LaneVerificationState.Unproven"/>.
/// </summary>
public sealed class ProviderVariantParityTests
{
    /// <summary>
    /// Verifies that PostgreSQL and Azure Cosmos DB state-store templates share identical
    /// provider-neutral invariants and vary only in explicitly declared provider-owned metadata.
    /// </summary>
    [Fact]
    public void StateStoreDeployTemplates_PostgresqlAndCosmosDb_ShareIdenticalProviderNeutralInvariants()
    {
        IReadOnlyList<ComponentTopologyEntry> variants = DeployTemplateVariantProjector.ProjectStateStoreVariants();
        variants.Count.ShouldBe(2);

        ComponentTopologyEntry postgres = variants.Single(static c => c.Type == "state.postgresql");
        ComponentTopologyEntry cosmos = variants.Single(static c => c.Type == "state.azure.cosmosdb");

        IReadOnlyList<TopologyDriftFinding> findings = DeployTemplateVariantProjector.CompareProviderNeutralInvariants(
            postgres,
            cosmos,
            "deploy-state-variants");
        findings.ShouldBeEmpty(string.Join(Environment.NewLine, findings.Select(static f => f.ToDiagnosticString())));

        // Verify exact declared provider-owned metadata keys and zero literal secrets.
        postgres.ProviderOwnedMetadata.Keys.Order(StringComparer.Ordinal).ShouldBe(["connectionString"]);
        postgres.ProviderOwnedMetadata["connectionString"].ShouldBe("secretKeyRef:eventstore/statestore-postgresql/connectionString");

        cosmos.ProviderOwnedMetadata.Keys.Order(StringComparer.Ordinal).ShouldBe(["collection", "database", "masterKey", "url"]);
        cosmos.ProviderOwnedMetadata["url"].ShouldBe("{env:COSMOSDB_URL}");
        cosmos.ProviderOwnedMetadata["masterKey"].ShouldBe("secretKeyRef:eventstore/statestore-cosmosdb/masterKey");
        cosmos.ProviderOwnedMetadata["database"].ShouldBe("{env:COSMOSDB_DATABASE}");
        cosmos.ProviderOwnedMetadata["collection"].ShouldBe("{env:COSMOSDB_COLLECTION}");
    }

    /// <summary>
    /// Verifies that Kafka, RabbitMQ, and Azure Service Bus pub/sub templates share identical
    /// provider-neutral invariants (name, version, scopes, publishingScopes, subscriptionScopes,
    /// enableDeadLetter) and vary only in explicitly declared provider-owned metadata.
    /// </summary>
    [Fact]
    public void PubSubDeployTemplates_KafkaRabbitMqAndServiceBus_ShareIdenticalProviderNeutralInvariants()
    {
        IReadOnlyList<ComponentTopologyEntry> variants = DeployTemplateVariantProjector.ProjectPubSubVariants();
        variants.Count.ShouldBe(3);

        ComponentTopologyEntry kafka = variants.Single(static c => c.Type == "pubsub.kafka");
        ComponentTopologyEntry rabbitmq = variants.Single(static c => c.Type == "pubsub.rabbitmq");
        ComponentTopologyEntry serviceBus = variants.Single(static c => c.Type == "pubsub.azure.servicebus.topics");

        IReadOnlyList<TopologyDriftFinding> rabbitFindings = DeployTemplateVariantProjector.CompareProviderNeutralInvariants(
            kafka,
            rabbitmq,
            "deploy-pubsub-variants");
        rabbitFindings.ShouldBeEmpty(string.Join(Environment.NewLine, rabbitFindings.Select(static f => f.ToDiagnosticString())));

        IReadOnlyList<TopologyDriftFinding> sbFindings = DeployTemplateVariantProjector.CompareProviderNeutralInvariants(
            kafka,
            serviceBus,
            "deploy-pubsub-variants");
        sbFindings.ShouldBeEmpty(string.Join(Environment.NewLine, sbFindings.Select(static f => f.ToDiagnosticString())));

        // Verify explicit provider-owned metadata and absence of message-dropping settings.
        kafka.ProviderOwnedMetadata.Keys.Order(StringComparer.Ordinal).ShouldBe(["authType", "brokers", "saslPassword", "saslUsername"]);
        kafka.ProviderOwnedMetadata["saslUsername"].ShouldBe("secretKeyRef:eventstore/pubsub-kafka/saslUsername");
        kafka.ProviderOwnedMetadata["saslPassword"].ShouldBe("secretKeyRef:eventstore/pubsub-kafka/saslPassword");
        rabbitmq.ProviderOwnedMetadata.Keys.Order(StringComparer.Ordinal).ShouldBe(["connectionString", "deletedWhenUnused", "durable"]);
        rabbitmq.ProviderOwnedMetadata["connectionString"].ShouldBe("secretKeyRef:eventstore/pubsub-rabbitmq/connectionString");
        serviceBus.ProviderOwnedMetadata.Keys.Order(StringComparer.Ordinal).ShouldBe(["connectionString"]);
        serviceBus.ProviderOwnedMetadata["connectionString"].ShouldBe("secretKeyRef:eventstore/pubsub-servicebus/connectionString");

        foreach (ComponentTopologyEntry variant in variants)
        {
            variant.ProviderOwnedMetadata.ShouldNotContainKey("ttlInSeconds");
            variant.ProviderOwnedMetadata.ShouldNotContainKey("maxLen");
            variant.ProviderOwnedMetadata.ShouldNotContainKey("maxLenBytes");
            variant.ProviderOwnedMetadata.ShouldNotContainKey("maxDeliveryCount");
        }
    }

    /// <summary>
    /// Verifies that legacy <c>deploy/dapr/</c> templates match the closed Story 5.16/5.17 candidate
    /// within explicit pre-5.7 bounded exceptions, and that EVERY unexecuted hosted production or
    /// deferred provider runtime lane explicitly reports <see cref="LaneVerificationState.Unproven"/>.
    /// </summary>
    [Fact]
    public void DeployTemplates_AgainstCandidateContract_KeepPre57DeltasBoundedAndRuntimeLanesUnproven()
    {
        TopologyProjection candidate = CandidateContractTopologyProjector.ProjectRepositoryContracts();
        TopologyProjection deploy = DeployTemplateVariantProjector.ProjectVariantPair();

        IReadOnlyList<BoundedTopologyException> approved = ApprovedTopologyExceptionCatalog.GetLegacyDeployTemplatesVsCandidateExceptions();
        TopologyDriftComparisonResult result = TopologyDriftComparer.Compare(candidate, deploy, approved, rejectPlaceholders: false);

        result.IsMatch.ShouldBeTrue(result.FormatUnapprovedReport());
        result.UnusedExceptions.ShouldBeEmpty(
            $"Stale deploy bounded exceptions detected: {string.Join(", ", result.UnusedExceptions.Select(static e => e.ExceptionId))}");

        // Every hosted/provider runtime lane must be explicitly Unproven (never Verified or skipped).
        string[] unprovenLaneIds =
        [
            "production-postgresql-kafka-v1",
            "deferred-cosmosdb",
            "deferred-rabbitmq",
            "deferred-servicebus",
        ];
        foreach (string laneId in unprovenLaneIds)
        {
            ProviderLaneStatus status = deploy.LaneStatuses.Single(l => l.LaneId == laneId);
            status.State.ShouldBe(
                LaneVerificationState.Unproven,
                $"Unexecuted runtime lane '{laneId}' must report Unproven, never Verified.");
        }
    }

    /// <summary>
    /// Proves that mutating a provider-neutral invariant or adding an undeclared provider metadata key
    /// on an independent variant fixture fails parity with exact <c>(source, resource, field, expected, observed)</c>.
    /// </summary>
    [Fact]
    public void ProviderVariantComparison_DetectsNeutralInvariantAndUndeclaredMetadataDrift()
    {
        ComponentTopologyEntry baseline = new(
            Name: "fixture-pubsub",
            Type: "pubsub.kafka",
            Version: "v1",
            ComponentPathKey: null,
            SourceFileName: "fixture-kafka.yaml",
            ActorStateStore: null,
            KeyPrefix: null,
            PhysicalTarget: "kafka-fixture:9092",
            PrincipalRef: "sasl-ref",
            Scopes: ["fixture-gateway"],
            EnableDeadLetter: true,
            DeliveryDefaultAction: "dapr-unlisted-open",
            PublishingScopes: new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal) { ["fixture-sub"] = [] },
            SubscriptionScopes: new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal) { ["fixture-sub"] = ["t1.d1.events"] },
            ProviderOwnedMetadata: new Dictionary<string, string>(StringComparer.Ordinal)
            {
                ["brokers"] = "kafka-fixture:9092",
                ["authType"] = "mtls",
            });

        ComponentTopologyEntry driftedRabbit = baseline with
        {
            Type = "pubsub.rabbitmq",
            SourceFileName = "fixture-rabbitmq.yaml",
            EnableDeadLetter = false,
            Scopes = ["fixture-gateway", "rogue-app"],
            ProviderOwnedMetadata = new Dictionary<string, string>(StringComparer.Ordinal)
            {
                ["connectionString"] = "{env:RABBIT_CONN}",
                ["durable"] = "true",
                ["deletedWhenUnused"] = "false",
                ["ttlInSeconds"] = "60",
            },
        };

        IReadOnlyList<TopologyDriftFinding> findings = DeployTemplateVariantProjector.CompareProviderNeutralInvariants(
            baseline,
            driftedRabbit,
            "adversarial-variant-check");

        findings.ShouldContain(static f =>
            f.Source == "adversarial-variant-check"
            && f.Resource == "fixture-pubsub(pubsub.rabbitmq)"
            && f.Field == "spec.metadata.enableDeadLetter"
            && f.Expected == "True"
            && f.Observed == "False");
        findings.ShouldContain(static f =>
            f.Source == "adversarial-variant-check"
            && f.Resource == "fixture-pubsub(pubsub.rabbitmq)"
            && f.Field == "scopes"
            && f.Expected == "fixture-gateway"
            && f.Observed == "fixture-gateway,rogue-app");
        findings.ShouldContain(static f =>
            f.Source == "adversarial-variant-check"
            && f.Resource == "fixture-pubsub(pubsub.rabbitmq)"
            && f.Field == "spec.metadata.ttlInSeconds"
            && f.Observed == "ttlInSeconds");

        // Also prove undeclared provider-owned metadata on the BASELINE variant itself fails parity.
        ComponentTopologyEntry taintedBaseline = baseline with
        {
            ProviderOwnedMetadata = new Dictionary<string, string>(StringComparer.Ordinal)
            {
                ["brokers"] = "kafka-fixture:9092",
                ["authType"] = "mtls",
                ["maxLenBytes"] = "1024",
            },
        };
        ComponentTopologyEntry validRabbit = baseline with
        {
            Type = "pubsub.rabbitmq",
            SourceFileName = "fixture-rabbitmq.yaml",
            ProviderOwnedMetadata = new Dictionary<string, string>(StringComparer.Ordinal)
            {
                ["connectionString"] = "{env:RABBIT_CONN}",
                ["durable"] = "true",
                ["deletedWhenUnused"] = "false",
            },
        };

        IReadOnlyList<TopologyDriftFinding> baselineFindings = DeployTemplateVariantProjector.CompareProviderNeutralInvariants(
            taintedBaseline,
            validRabbit,
            "adversarial-baseline-variant-check");
        baselineFindings.ShouldContain(static f =>
            f.Source == "adversarial-baseline-variant-check"
            && f.Resource == "fixture-pubsub(pubsub.kafka)"
            && f.Field == "spec.metadata.maxLenBytes"
            && f.Observed == "maxLenBytes");

        // Also prove pub/sub allowedTopics and protectedTopics drift is never silently dropped.
        ComponentTopologyEntry driftedTopicsRabbit = validRabbit with
        {
            AllowedTopics = ["t1.orders.events"],
            ProtectedTopics = ["t1.secret.events"],
        };
        IReadOnlyList<TopologyDriftFinding> topicFindings = DeployTemplateVariantProjector.CompareProviderNeutralInvariants(
            baseline,
            driftedTopicsRabbit,
            "adversarial-topic-scoping-check");
        topicFindings.ShouldContain(static f =>
            f.Source == "adversarial-topic-scoping-check"
            && f.Resource == "fixture-pubsub(pubsub.rabbitmq)"
            && f.Field == "spec.metadata.allowedTopics"
            && f.Expected == ""
            && f.Observed == "t1.orders.events");
        topicFindings.ShouldContain(static f =>
            f.Source == "adversarial-topic-scoping-check"
            && f.Resource == "fixture-pubsub(pubsub.rabbitmq)"
            && f.Field == "spec.metadata.protectedTopics"
            && f.Expected == ""
            && f.Observed == "t1.secret.events");
    }
}
