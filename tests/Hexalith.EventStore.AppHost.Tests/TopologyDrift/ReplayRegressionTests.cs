using System.Text.Json;
using System.Text.Json.Nodes;

using Hexalith.EventStore.Aspire;
using Hexalith.EventStore.Server.Configuration;

using YamlDotNet.RepresentationModel;

namespace Hexalith.EventStore.AppHost.Tests.TopologyDrift;

/// <summary>Negative fixtures for projection and probe inputs that must never collapse during normalization.</summary>
public sealed class ReplayRegressionTests
{
    /// <summary>All eight closed delivery lists are independently required and deny grants.</summary>
    [Theory]
    [InlineData("topics", "live")]
    [InlineData("topics", "producerDeadLetter")]
    [InlineData("publishingScopes", "live")]
    [InlineData("publishingScopes", "producerDeadLetter")]
    [InlineData("subscriptionScopes", "live")]
    [InlineData("subscriptionScopes", "producerDeadLetter")]
    [InlineData("callbacks", "live")]
    [InlineData("callbacks", "producerDeadLetter")]
    public void DeliveryClassesAreClosed(string section, string name)
    {
        InvalidDataException failure = Should.Throw<InvalidDataException>(() => MutateCandidate((_, policy) =>
        {
            YamlSequenceNode entries = (YamlSequenceNode)policy["delivery"][section][name];
            entries.Add(section == "topics" ? new YamlScalarNode("other")
                : new YamlMappingNode { { "app", "eventstore" }, { "topic", "other" }, { "route", "/projections/changed" } });
        }));
        failure.Message.ShouldContain($"field=delivery.{section}.{name}, expected=[]");
    }

    /// <summary>An open caller cannot vanish when it defines zero operations.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void EmptyCallerStillEnforcesDefault(bool explicitList)
    {
        YamlMappingNode caller = new()
        {
            { "defaultAction", "allow" }, { "namespace", "ns" }, { "trustDomain", "public" },
        };
        if (explicitList)
        {
            caller.Add("operations", new YamlSequenceNode());
        }

        InvalidDataException failure = Should.Throw<InvalidDataException>(() => MutateCandidate((_, policy) =>
            ((YamlMappingNode)policy["invocation"]["receivers"]["eventstore"]["callers"]).Add("intruder", caller)));
        failure.Message.ShouldContain("field=callers.intruder.defaultAction, expected=deny, observed=allow");
        caller.Add("appId", "intruder");
        YamlMappingNode config = StrictTopologyYamlLoader.LoadText("""
            kind: Configuration
            metadata: { name: acl }
            spec:
              accessControl: { defaultAction: deny, trustDomain: public, policies: [] }
            """, "fixture", "acl");
        ((YamlSequenceNode)config["spec"]["accessControl"]["policies"]).Add(caller);
        Should.Throw<InvalidDataException>(() => DaprYamlTopologyParser.ParseAccessControl(config, "fixture", "owner", "acl.yaml"))
            .Message.ShouldBe("source=fixture, resource=acl, field=policies.intruder.defaultAction, expected=deny, observed=allow");
    }

    /// <summary>Repeated configuration keys, canonical entries and orphan targets must produce findings.</summary>
    [Fact]
    public void DuplicateOrUnboundBaselineCannotBeIndexedAway()
    {
        Should.Throw<InvalidDataException>(() => MutateCandidate((state, _) =>
            ((YamlSequenceNode)state["stores"][1]["bindings"]).Add(new YamlMappingNode
            {
                { "appId", "eventstore-admin" }, { "configurationKey", "AdminServer:StateStoreName" },
            }))).Message.ShouldContain("field=bindings.AdminServer:StateStoreName, expected=unique");
        TopologyProjection baseline = CandidateContractTopologyProjector.ProjectRepositoryContracts();
        TopologyProjection duplicate = baseline with { Components = [.. baseline.Components, baseline.Components[0]] };
        TopologyDriftComparer.Compare(duplicate, baseline).UnapprovedFindings.ShouldContain(
            new TopologyDriftFinding("candidate-5.16-5.17", "operational-statestore", "component.name", "unique", "duplicate:operational-statestore"));
        TopologyProjection review = AdminActivityReviewProjector.Project(baseline);
        TopologyProjection orphan = review with
        {
            ResiliencyTargets = [.. review.ResiliencyTargets, new("component", "admin-legacy", "default", null, null, null, null, null, null)],
        };
        TopologyDriftComparer.Compare(review, orphan).UnapprovedFindings.ShouldContain(
            new TopologyDriftFinding("candidate-5.18-review", "component:admin-legacy:default", "targetName", "bound-component", "unbound:admin-legacy"));
    }

    /// <summary>Expanding an allowlist or dropping protection grants additional access.</summary>
    [Theory]
    [InlineData("allowedTopics", "one", "one,two")]
    [InlineData("allowedTopics", "one", "")]
    [InlineData("protectedTopics", "one,two", "two")]
    [InlineData("protectedTopics", "one", "<absent>")]
    public void TopicWideningCannotBeWaived(string field, string expected, string observed)
    {
        BoundedTopologyException waiver = new("case", "owner", "reason", "production", "broker", field, expected, observed, "5.7");
        TopologyDriftComparer.ValidateExceptions([waiver]).Single().Field.ShouldBe("production-grant-widening");
    }

    /// <summary>Server ownership and secret references are exact bindings.</summary>
    [Theory]
    [InlineData("servers")]
    [InlineData("server")]
    [InlineData("configurationKey")]
    [InlineData("identity.servers")]
    [InlineData("AdminServer:StateStoreName")]
    [InlineData("AdminServer:EventStoreDaprHttpEndpoint")]
    public void DescriptorRejectsWrongOwnership(string field)
    {
        string path = Path.Combine(RepositoryProjectPaths.GetRepositoryRoot(), "module/hexalith.module-manifest.v2.json");
        JsonNode root = JsonNode.Parse(File.ReadAllText(path))!;
        JsonNode module = root["modules"]![0]!;
        switch (field)
        {
            case "identity.servers":
                module["identity"]!["servers"]!.AsArray().Add(new JsonObject { ["id"] = "eventstore-admin" });
                break;
            case "AdminServer:StateStoreName":
            case "AdminServer:EventStoreDaprHttpEndpoint":
                module["runtime"]!["extensions"]![0]!["configurationInputs"]!.AsArray().Add(
                    new JsonObject { ["key"] = field, ["value"] = "" });
                break;
            case "servers":
                module["runtime"]!["dapr"]![0]!["servers"]![0] = "eventstore-admin";
                break;
            case "server":
                module["surfaces"]!["interfaces"]![0]!["server"] = "eventstore-admin";
                break;
            default:
                module["integration"]!["secrets"]![0]!["configurationKey"] = "AdminServer:ConnectionString";
                break;
        }

        string file = Path.GetTempFileName();
        try
        {
            File.WriteAllText(file, root.ToJsonString());
            Should.Throw<InvalidDataException>(() => PlatformDescriptorTopologyProjector.ProjectPlatformDescriptor(file))
                .Message.ShouldContain($"{field}, expected=");
        }
        finally
        {
            File.Delete(file);
        }
    }

    /// <summary>Detects redirected mounts or config with the same basename as well as altered port and discovery settings.</summary>
    [Theory]
    [InlineData(3, "3501")]
    [InlineData(5, "somewhere")]
    [InlineData(7, "somewhere")]
    [InlineData(9, "other/acl.yaml")]
    [InlineData(11, "other/staged")]
    public void LaunchArgumentsAreBoundToIndependentInputs(int index, string value)
    {
        string[] args = ["--app-id", "probe", "--dapr-http-port", "3500", "--placement-host-address", "",
            "--scheduler-host-address", "", "--config", "base/acl.yaml", "--resources-path", "base/staged"];
        args[index] = value;
        Should.Throw<InvalidDataException>(() => LiveDaprTopologyHarness.ValidateLaunch(
            args, "probe", 3500, ["base/staged"], "base/acl.yaml", null, false, null))
            .Message.ShouldContain($"field={args[index - 1]}, expected=");
    }

    /// <summary>Metadata cannot silently discard a component, route or payload mode.</summary>
    [Fact]
    public void MetadataRejectsAmbiguousComponentsAndRoutesAndPreservesRawMode()
    {
        JsonNode snapshot = JsonNode.Parse("""
            {"id":"probe","components":[{"name":"broker","type":"pubsub.redis","version":"v1"}],
            "subscriptions":[{"pubsubname":"broker","topic":"fixture","rules":[{"path":"/domain-events"}],"metadata":{"rawPayload":"true"}}]}
            """)!;
        Observe().LoadedSubscriptions.Single().RawPayload.ShouldBeTrue();
        JsonArray components = snapshot["components"]!.AsArray();
        components.Add(components[0]!.DeepClone());
        Should.Throw<InvalidDataException>(() => Observe()).Message.ShouldContain("field=component.name, expected=unique");
        components.RemoveAt(1);
        snapshot["subscriptions"]![0]!["rules"]!.AsArray().Add(new JsonObject { ["path"] = "/projections/changed" });
        Should.Throw<InvalidDataException>(() => Observe()).Message.ShouldContain("field=broker.fixture.rules, expected=one unconditional route");

        LiveSidecarObservation Observe() => LiveDaprSidecarHandle.ParseMetadata(JsonSerializer.SerializeToElement(snapshot), [], true, false);
    }

    /// <summary>The projection notifier allows Direct only, separately from domain event subscriptions.</summary>
    [Fact]
    public void RetiredProjectionCallbackCannotReplaceDirect()
    {
        ProjectionChangeNotifierOptions options = new();
        options.Transport.ShouldBe(ProjectionChangeTransport.Direct);
        ValidateProjectionChangeNotifierOptions validator = new();
        validator.Validate(null, options).Succeeded.ShouldBeTrue();
        validator.Validate(null, new() { Transport = ProjectionChangeTransport.PubSub }).Failed.ShouldBeTrue();
    }

    /// <summary>A binding must match both its component scope and an exact receiver.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void BindingMustResolveCaseSensitively(bool addScope)
    {
        InvalidDataException failure = Should.Throw<InvalidDataException>(() => MutateCandidate((state, _) =>
        {
            YamlNode store = state["stores"][1];
            if (addScope)
            {
                ((YamlSequenceNode)store["scopes"]).Add("EventStore-Admin");
            }

            ((YamlSequenceNode)store["bindings"]).Add(new YamlMappingNode
            {
                { "appId", "EventStore-Admin" }, { "configurationKey", "extra" },
            });
        }));
        failure.Message.ShouldEndWith("observed=EventStore-Admin");
        failure.Message.ShouldContain(addScope ? "expected=declared-receiver" : "expected=eventstore,eventstore-admin");
    }

    /// <summary>Reads the actual state path and rejects dropped or malformed component directions.</summary>
    [Fact]
    public void ResiliencyRequiresExplicitKeyAndValidDirections()
    {
        TopologyProjection altered = MutateCandidate((state, _) =>
            ((YamlMappingNode)state["resiliency"]).Children["configurationKey"] = "EventStore:OtherPath");
        altered.Workloads.Single(static w => w.AppId == "eventstore").ComponentPathKeys.ShouldContain("EventStore:OtherPath");
        Should.Throw<InvalidDataException>(() => MutateCandidate((state, _) =>
            ((YamlMappingNode)state["resiliency"]).Children.Remove("configurationKey"))).Message.ShouldContain("field=configurationKey");
        foreach (YamlMappingNode orphan in new YamlMappingNode[]
        {
            new(), new() { { "inbound", "invalid" } }, new() { { "retry", "defaultRetry" } },
        })
        {
            Should.Throw<InvalidDataException>(() => MutateCandidate((_, policy) =>
                ((YamlMappingNode)policy["resiliency"]["targets"]["components"]).Add("orphan", orphan)))
                .Message.ShouldContain("resource=orphan");
        }
    }

    /// <summary>Opaque credentials must fail before a principal or drift finding can retain them.</summary>
    [Theory]
    [InlineData("redisPassword")]
    [InlineData("connectionString")]
    [InlineData("masterKey")]
    [InlineData("saslPassword")]
    public void RawCredentialsNeverReachTheProjection(string key)
    {
        YamlMappingNode component = StrictTopologyYamlLoader.LoadText($$"""
            kind: Component
            metadata: { name: fixture }
            spec:
              type: state.redis
              version: v1
              metadata: [{ name: {{key}}, value: opaque-literal }]
            """, "fixture", "component");
        Should.Throw<InvalidDataException>(() => DaprYamlTopologyParser.ParseComponent(component, "fixture", "component"))
            .Message.ShouldBe($"source=fixture, resource=fixture, field=spec.metadata.{key}, expected=value-free-reference, observed=<redacted>");
        ((YamlMappingNode)component["spec"]["metadata"][0]).Children["value"] = "{env:STORE_SECRET}";
        DaprYamlTopologyParser.ParseComponent(component, "fixture", "component").ProviderOwnedMetadata[key].ShouldBe("{env:STORE_SECRET}");
    }

    /// <summary>Local wildcard ACL exceptions cannot hide a change to the typed grant.</summary>
    [Theory]
    [InlineData("apphost-run")]
    [InlineData("apphost-publish")]
    public void LocalAdminWildcardRetainsTypedRuleChecks(string source)
    {
        TopologyProjection baseline = CandidateContractTopologyProjector.ProjectRepositoryContracts();
        AclRuleTopologyEntry rule = new("eventstore", "accesscontrol", "allow", "public", "eventstore-admin",
            "deny", "default", "public", "/**", "GET", "allow");
        foreach ((string field, AclRuleTopologyEntry altered) in new[]
        {
            ("callerTrustDomain", rule with { CallerTrustDomain = "other" }),
            ("callerNamespace", rule with { CallerNamespace = "other" }),
            ("callerDefaultAction", rule with { CallerDefaultAction = "allow" }),
            ("receiverDefaultAction", rule with { ReceiverDefaultAction = "deny" }),
            ("action", rule with { Action = "deny" }),
        })
        {
            TopologyProjection local = baseline with { SourceName = source, AclRules = [.. baseline.AclRules, altered] };
            TopologyDriftComparisonResult result = TopologyDriftComparer.Compare(baseline, local,
                ApprovedTopologyExceptionCatalog.GetAppHostRunVsCandidateExceptions());
            result.MatchedExceptionFindings.ShouldBeEmpty();
            result.UnapprovedFindings.ShouldContain(f => f.Field == field && f.Resource == rule.RuleKey);
        }
    }

    private static TopologyProjection MutateCandidate(Action<YamlMappingNode, YamlMappingNode> edit)
    {
        string root = RepositoryProjectPaths.GetRepositoryRoot();
        YamlMappingNode state = Load("candidates/eventstore-postgresql-state-stores.yaml");
        YamlMappingNode policy = Load("candidates/eventstore-invocation-delivery-policies.yaml");
        edit(state, policy);
        using JsonDocument manifest = JsonDocument.Parse(File.ReadAllBytes(Path.Combine(root, "module/hexalith.module-manifest.v2.json")));
        return CandidateContractTopologyProjector.ProjectParsed(state, policy, manifest.RootElement,
            Load("dapr-infrastructure-inventory.yaml"), new Dictionary<string, string>(StringComparer.Ordinal));

        YamlMappingNode Load(string file) => StrictTopologyYamlLoader.LoadFile(Path.Combine(root, "docs/architecture", file), "fixture", file);
    }
}
