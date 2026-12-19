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
    [InlineData("AdminServer:Profile")]
    [InlineData("identity.servers.gateway.enabled")]
    [InlineData("identity.servers.gateway.required")]
    [InlineData("runtime.dapr.EventStore:CommandStatus:StateStoreName.role")]
    [InlineData("configurationInputs.EventStore:DaprConfigPath.reference")]
    [InlineData("configurationInputs.EventStore:DaprConfigPath.source")]
    [InlineData("integration.topics")]
    [InlineData("integration.topics.role")]
    [InlineData("integration.topics.deadLetter.strategy")]
    [InlineData("identityNeeds.roles")]
    [InlineData("identityNeeds.audience")]
    [InlineData("identityNeeds.claims")]
    [InlineData("identityNeeds.applicationPrincipal")]
    [InlineData("configurationInputs.EventStore:Projections:ReadModelStateStoreName.reference")]
    [InlineData("configurationInputs.EventStore:Projections:CheckpointStateStoreName.reference")]
    [InlineData("configurationInputs.Authentication:DaprInternal:AllowedCallers.reference")]
    [InlineData("configurationInputs.Authentication:DaprInternal:AllowedCallers.source")]
    [InlineData("Authentication:DaprInternal:AllowedCallers:0")]
    [InlineData("Authentication__DaprInternal__AllowedCallers__0")]
    [InlineData("interfaces.routePrefix")]
    [InlineData("interfaces.callers")]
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
            case "identity.servers.gateway.enabled":
            case "identity.servers.gateway.required":
                module["identity"]!["servers"]![0]![field.Split('.')[^1]] = false;
                break;
            case "runtime.dapr.EventStore:CommandStatus:StateStoreName.role":
                module["runtime"]!["dapr"]![0]!["role"] = "events";
                break;
            case "configurationInputs.EventStore:DaprConfigPath.reference":
            case "configurationInputs.EventStore:DaprConfigPath.source":
                module["runtime"]!["extensions"]![0]!["configurationInputs"]![0]![field.Split('.')[^1]] = "redirect";
                break;
            case "integration.topics":
                module["integration"]!["topics"]!.AsArray().Add(new JsonObject { ["name"] = "other" });
                break;
            case "integration.topics.role":
                module["integration"]!["topics"]![0]!["role"] = "other";
                break;
            case "integration.topics.deadLetter.strategy":
                module["integration"]!["topics"]![0]!["deadLetter"]!["strategy"] = "redirect";
                break;
            case "configurationInputs.EventStore:Projections:ReadModelStateStoreName.reference":
            case "configurationInputs.EventStore:Projections:CheckpointStateStoreName.reference":
            case "configurationInputs.Authentication:DaprInternal:AllowedCallers.reference":
            case "configurationInputs.Authentication:DaprInternal:AllowedCallers.source":
                string[] binding = field.Split('.');
                module["runtime"]!["extensions"]![0]!["configurationInputs"]!.AsArray()
                    .Single(item => item!["key"]!.GetValue<string>() == binding[1])![binding[2]] = "other";
                break;
            case "identityNeeds.audience":
                module["integration"]!["identityNeeds"]![0]!["audience"] = "other";
                break;
            case "identityNeeds.claims":
                module["integration"]!["identityNeeds"]![0]!["claims"]!.AsArray().Add("other");
                break;
            case "identityNeeds.applicationPrincipal":
                module["integration"]!["identityNeeds"]![0]!["applicationPrincipal"] = false;
                break;
            case "identityNeeds.roles":
                module["integration"]!["identityNeeds"]![0]!["roles"]!.AsArray().Add("other");
                break;
            case "interfaces.routePrefix":
                module["surfaces"]!["interfaces"]![0]!["routePrefix"] = "/other";
                break;
            case "interfaces.callers":
                module["surfaces"]!["interfaces"]![0]!["callers"]!.AsArray().Add("intruder");
                break;
            case "AdminServer:Profile":
            case "AdminServer:StateStoreName":
            case "AdminServer:EventStoreDaprHttpEndpoint":
            case "Authentication:DaprInternal:AllowedCallers:0":
            case "Authentication__DaprInternal__AllowedCallers__0":
                module["runtime"]!["extensions"]![0]!["configurationInputs"]!.AsArray().Add(
                    new JsonObject { ["key"] = field, ["source"] = "configuration", ["reference"] = "indexed" });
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

    /// <summary>Neither GET can overlap an exact channel exclusion or the framework prefix.</summary>
    [Theory]
    [InlineData("subscriptionCallbacks", "/internal/admin/v1/streams/activity")]
    [InlineData("subscriptionCallbacks", "/internal/admin/v1/ready")]
    [InlineData("frameworkHealth", "/internal/admin/v1/ready")]
    [InlineData("frameworkConfiguration", "/internal/admin/v1/streams/activity")]
    [InlineData("subscriptionDiscovery", "/internal/admin/v1/ready")]
    [InlineData("actorRoutePrefix", "/internal/")]
    public void ChannelExclusionsAreClosed(string field, string path)
    {
        Should.Throw<InvalidDataException>(() => AdminActivityReviewProjector.Project(MutateCandidate((_, policy) =>
        {
            YamlMappingNode channel = (YamlMappingNode)policy["invocation"]["channelOnly"];
            if (channel[field] is YamlSequenceNode list)
            {
                list.Add(path);
            }
            else
            {
                channel.Children[field] = path;
            }
        }))).Message.ShouldContain($"resource=invocation.channelOnly, field={field}, expected=");
    }

    /// <summary>A mixed or literal marker declaration cannot impersonate a structured secret binding.</summary>
    [Fact]
    public void CredentialReferenceRequiresStructuredNode()
    {
        YamlMappingNode component = StrictTopologyYamlLoader.LoadText("""
            kind: Component
            metadata: { name: db }
            spec:
              type: state.postgresql
              version: v1
              metadata: [{ name: connectionString, secretKeyRef: { name: vault, key: pg } }]
            """, "fixture", "component");
        ComponentTopologyEntry Parse() => DaprYamlTopologyParser.ParseComponent(component, "fixture", "component");
        Parse().PrincipalRef.ShouldBe("secretKeyRef:vault/pg");
        YamlMappingNode item = (YamlMappingNode)component["spec"]["metadata"][0];
        // Exercise the mixed-binding guard independently with a valid env reference alongside secretKeyRef.
        item.Add("value", "{env:PG_CONNECTION_STRING}");
        Should.Throw<InvalidDataException>(() => Parse()).Message.ShouldBe(
            "source=fixture, resource=db, field=spec.metadata.connectionString, expected=structured-secretKeyRef, observed=<redacted>");
        // Exercise the literal-marker guard independently without secretKeyRef.
        item.Children["value"] = new YamlScalarNode("secretKeyRef:vault/pg");
        item.Children.Remove("secretKeyRef").ShouldBeTrue();
        Should.Throw<InvalidDataException>(() => Parse()).Message.ShouldBe(
            "source=fixture, resource=db, field=spec.metadata.connectionString, expected=structured-secretKeyRef, observed=<redacted>");
    }

    /// <summary>Grant additions remain visible even if a field discrepancy can be waived.</summary>
    [Fact]
    public void PublishTrustWaiverCannotHideAdminWildcard()
    {
        TopologyProjection baseline = CandidateContractTopologyProjector.ProjectRepositoryContracts();
        AclRuleTopologyEntry rule = new("eventstore", "accesscontrol", "allow", "public", "eventstore-admin",
            "deny", "default", "other", "/**", "GET", "allow");
        TopologyProjection publish = baseline with { SourceName = "apphost-publish", AclRules = [.. baseline.AclRules, rule] };
        BoundedTopologyException waiver = new("case", "owner", "reason", "apphost-publish", rule.RuleKey, "callerTrustDomain", "public", "other", "5.7");
        TopologyDriftComparisonResult result = TopologyDriftComparer.Compare(baseline, publish, [waiver]);
        result.MatchedExceptionFindings.ShouldBeEmpty();
        result.UnapprovedFindings.ShouldContain(new TopologyDriftFinding("apphost-publish", rule.RuleKey, "aclRule", "<absent>", rule.RuleKey));
    }

    /// <summary>Same-route identity changes cannot be waived outside the catalogued translations.</summary>
    [Theory]
    [InlineData("production", "callerNamespace")]
    [InlineData("production", "callerTrustDomain")]
    [InlineData("production", "receiverTrustDomain")]
    [InlineData("apphost-publish", "callerTrustDomain")]
    [InlineData("apphost-run", "callerNamespace")]
    public void IdentityChangesRejectWaivers(string source, string field)
    {
        TopologyProjection baseline = CandidateContractTopologyProjector.ProjectRepositoryContracts();
        AclRuleTopologyEntry rule = baseline.AclRules.Single(static r => r.RuleKey == "eventstore<-tenants-api:POST:/api/v1/commands");
        AclRuleTopologyEntry altered = field switch
        {
            "callerNamespace" => rule with { CallerNamespace = "other" },
            "callerTrustDomain" => rule with { CallerTrustDomain = "other" },
            _ => rule with { ReceiverTrustDomain = "other" },
        };
        TopologyProjection observed = baseline with
        {
            SourceName = source,
            AclRules = [.. baseline.AclRules.Select(r => r == rule ? altered : r)],
        };
        string expected = field == "callerNamespace" ? "eventstore-review" : "eventstore-review.invalid";
        BoundedTopologyException waiver = new("case", "owner", "reason", source, rule.RuleKey, field, expected, "other", "5.7");
        TopologyDriftComparisonResult result = TopologyDriftComparer.Compare(baseline, observed, [waiver]);
        result.MatchedExceptionFindings.ShouldBeEmpty();
        result.UnapprovedFindings.ShouldContain(new TopologyDriftFinding(source, rule.RuleKey, field, expected, "other"));
        result.UnapprovedFindings.ShouldContain(static f => f.Field == "production-grant-widening");
    }

    /// <summary>A route-only subscription waiver cannot admit changed delivery effects or literal sentinel strings.</summary>
    [Theory]
    [InlineData("scopes", "sample", "eventstore-admin")]
    [InlineData("name", "sample-counter-events", "alternative")]
    [InlineData("rawPayload", "False", "True")]
    [InlineData("deadLetterTopic", "<null>", "other")]
    [InlineData("deadLetterTopic", "<null>", "<null>")]
    public void SubscriptionGrantIsExact(string field, string expected, string observed)
    {
        TopologyProjection baseline = CandidateContractTopologyProjector.ProjectRepositoryContracts();
        SubscriptionTopologyEntry sample = new("sample-counter-events", "pubsub", "sample.counter.events",
            "/events/idempotency-demo", null, false, ["sample"]);
        SubscriptionTopologyEntry altered = field switch
        {
            "scopes" => sample with { Scopes = [observed] },
            "name" => sample with { Name = observed },
            "rawPayload" => sample with { RawPayload = true },
            _ => sample with { DeadLetterTopic = observed },
        };
        const string Source = "deploy-dapr-postgresql-kafka";
        TopologyProjection deploy = baseline with { SourceName = Source, Subscriptions = [altered] };
        TopologyDriftComparisonResult result = TopologyDriftComparer.Compare(baseline, deploy,
            ApprovedTopologyExceptionCatalog.GetLegacyDeployTemplatesVsCandidateExceptions());
        result.MatchedExceptionFindings.ShouldBeEmpty();
        result.UnapprovedFindings.Count.ShouldBe(2);
        result.UnapprovedFindings.ShouldContain(new TopologyDriftFinding(Source, sample.SubscriptionKey, "subscription", "<absent>", sample.SubscriptionKey));
        result.UnapprovedFindings.ShouldContain(new TopologyDriftFinding(Source, sample.SubscriptionKey, field, expected, observed));
    }

    /// <summary>Conditional callbacks, mismatched apiVersion route syntax, dual routes and malformed payload declarations fail before comparison.</summary>
    [Theory]
    [InlineData("dapr.io/v2alpha1", "routes: { default: /delivery, rules: [{ match: x, path: /secret }] }", "routes")]
    [InlineData("dapr.io/v2alpha1", "route: /delivery", "routes")]
    [InlineData("dapr.io/v2alpha1", "route: /delivery, routes: { default: /delivery }", "routes")]
    [InlineData("dapr.io/v1alpha1", "routes: { default: /delivery }", "routes")]
    [InlineData("dapr.io/v1alpha1", "route: /delivery, routes: { default: /delivery }", "routes")]
    [InlineData("dapr.io/v1alpha1", "route: /delivery, metadata: { rawPayload: invalid }", "rawPayload")]
    [InlineData("dapr.io/v3alpha1", "route: /delivery", "apiVersion")]
    [InlineData(null, "route: /delivery", "apiVersion")]
    public void SubscriptionRoutesCannotHideAdditionalRules(string? apiVersion, string extra, string field)
    {
        string versionLine = apiVersion is null ? string.Empty : $"apiVersion: {apiVersion}\n";
        YamlMappingNode root = StrictTopologyYamlLoader.LoadText($$"""
            {{versionLine}}kind: Subscription
            metadata: { name: sample }
            spec: { pubsubname: pubsub, topic: fixture, {{extra}} }
            """, "fixture", "subscription");
        Should.Throw<InvalidDataException>(() => DaprYamlTopologyParser.ParseSubscription(root, "fixture", "subscription"))
            .Message.ShouldContain($"field={field}, expected=");
    }

    /// <summary>Valid v1alpha1 and v2alpha1 subscription route syntaxes parse when pinned to their declared apiVersion.</summary>
    [Theory]
    [InlineData("dapr.io/v1alpha1", "route: /delivery")]
    [InlineData("dapr.io/v2alpha1", "routes: { default: /delivery }")]
    public void SubscriptionAcceptsVersionMatchedRouteSyntax(string apiVersion, string routeBlock)
    {
        YamlMappingNode root = StrictTopologyYamlLoader.LoadText($$"""
            apiVersion: {{apiVersion}}
            kind: Subscription
            metadata: { name: sample }
            spec: { pubsubname: pubsub, topic: fixture, {{routeBlock}} }
            """, "fixture", "subscription");
        SubscriptionTopologyEntry parsed = DaprYamlTopologyParser.ParseSubscription(root, "fixture", "subscription");
        parsed.Route.ShouldBe("/delivery");
    }

    /// <summary>Only a fresh denial for the full selected topic can prove forwarding was rejected.</summary>
    [Fact]
    public void ForwardingRequiresFreshExactDenial()
    {
        const string Topic = "deadletter.other.domain.events";
        const string Previous = "not allowed on previous\n";
        string current = Previous + $"error sending message to dead letter {Topic}\n";
        RuntimeTopologyLiveDriftTests.HasTopicDenial(current, Previous.Length, Topic).ShouldBeFalse();
        RuntimeTopologyLiveDriftTests.HasTopicDenial(current + $"not allowed {Topic}.more", Previous.Length, Topic).ShouldBeFalse();
        RuntimeTopologyLiveDriftTests.HasTopicDenial(current + $"not allowed prefix.{Topic}", Previous.Length, Topic).ShouldBeFalse();
        RuntimeTopologyLiveDriftTests.HasTopicDenial(current + $"not allowed '{Topic}'", Previous.Length, Topic).ShouldBeTrue();
    }

    /// <summary>Blank endpoints are rejected by the run-mode owner binding validator.</summary>
    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void BlankOwnerEndpointIsUnbound(string value)
    {
        foreach (string key in new[] { "AdminServer__EventStoreDaprHttpEndpoint", "adminserver:eventstoredaprhttpendpoint" })
        {
            Dictionary<string, object> env = new() { [key] = value };
            InvalidDataException failure = Should.Throw<InvalidDataException>(() =>
                AppHostTopologyProjector.ValidateOwnerEndpoint(env, "eventstore-admin", 3501, publish: false));
            failure.Message.ShouldContain("field=hasOwnerEndpoint");
        }
    }

    /// <summary>The owner binding is local to run mode and the selected sidecar listener.</summary>
    [Theory]
    [InlineData("http://localhost:3502", false)]
    [InlineData("http://redirected:3501", false)]
    [InlineData("http://localhost:3501", true)]
    [InlineData(" ", true)]
    public void OwnerBindingCannotRedirectOrPublish(string endpoint, bool publish)
    {
        Dictionary<string, object> env = new() { ["AdminServer__EventStoreDaprHttpEndpoint"] = endpoint };
        InvalidDataException failure = Should.Throw<InvalidDataException>(() =>
            AppHostTopologyProjector.ValidateOwnerEndpoint(env, "eventstore-admin", 3501, publish));
        failure.Message.ShouldContain("field=hasOwnerEndpoint");
        failure.Message.ShouldNotContain("http://");
        env.Clear();
        env.Add("adminserver:eventstoredaprhttpendpoint", endpoint);
        Should.Throw<InvalidDataException>(() => AppHostTopologyProjector.ValidateOwnerEndpoint(env, "eventstore-admin", 3501, publish));
    }

    /// <summary>A generic 403 response is insufficient evidence of Dapr ACL enforcement.</summary>
    [Fact]
    public void PolicyDenialMustIdentifyTheDaprAccessControlPolicy()
    {
        RuntimeTopologyLiveDriftTests.IsPolicyDenial("403 Forbidden").ShouldBeFalse();
        RuntimeTopologyLiveDriftTests.IsPolicyDenial("access control policy has denied access").ShouldBeTrue();
    }

    /// <summary>Gateway transport overrides cannot re-enable retired callback delivery.</summary>
    [Theory]
    [InlineData("EventStore__ProjectionChanges__Transport")]
    [InlineData("eventstore:projectionchanges:transport")]
    public void GatewayTransportRejectsOverrides(string key)
    {
        Dictionary<string, object> env = new() { [key] = "Direct" };
        AppHostTopologyProjector.ValidateProjectionTransport(env, "fixture");
        env[key] = "PubSub";
        Should.Throw<InvalidDataException>(() => AppHostTopologyProjector.ValidateProjectionTransport(env, "fixture"))
            .Message.ShouldContain("field=EventStore:ProjectionChanges:Transport, expected=Direct, observed=PubSub");
    }

    /// <summary>A second sidecar cannot replace an emitted identity by dictionary assignment.</summary>
    [Fact]
    public void RenderedIdentitiesAreUnique()
    {
        Dictionary<string, string[]> rendered = new(StringComparer.Ordinal);
        string[] args = ["--app-id", "app"];
        AppHostTopologyProjector.AddRenderedArgs(rendered, args);
        Should.Throw<InvalidDataException>(() => AppHostTopologyProjector.AddRenderedArgs(rendered, args));
        Should.Throw<InvalidDataException>(() => AppHostTopologyProjector.AddRenderedArgs(rendered, []));
        Should.Throw<InvalidDataException>(() => AppHostTopologyProjector.AddRenderedArgs(rendered, ["--app-id", "one", "--app-id", "two"]));
    }

    /// <summary>Missing and ambiguous emitted options may never fall back to the model.</summary>
    [Theory]
    [InlineData("--app-id")]
    [InlineData("--config")]
    [InlineData("--placement-host-address")]
    [InlineData("--scheduler-host-address")]
    [InlineData("--app-health-check-path")]
    [InlineData("--dapr-http-port")]
    [InlineData("--enable-app-health-check")]
    public void EmittedOptionsAreExact(string flag)
    {
        string[] args = ["--app-id", "app", "--config", "config", "--placement-host-address", "placement",
            "--scheduler-host-address", "scheduler", "--app-health-check-path", "/alive", "--dapr-http-port", "3501", "--enable-app-health-check"];
        int index = Array.IndexOf(args, flag);
        int length = flag == "--enable-app-health-check" ? 1 : 2;
        Validate(args);
        Should.Throw<InvalidDataException>(() => Validate([.. args[..index], .. args[(index + length)..]])).Message.ShouldContain($"field={flag},");
        Should.Throw<InvalidDataException>(() => Validate([.. args, .. args[index..(index + length)]])).Message.ShouldContain($"field={flag},");
        Should.Throw<InvalidDataException>(() => Validate([.. args, flag + "=other"])).Message.ShouldContain($"field={flag},");

        static void Validate(string[] rendered) => AppHostTopologyProjector.ValidateRenderedArgs(
            rendered, "app", "config", true, "/alive", "placement", "scheduler", 3501);
    }

    /// <summary>Dynamic sidecar ports must match their exact allocated endpoint, and flags after '--' are application arguments.</summary>
    [Fact]
    public void RenderedArgsPinAllocatedPortAndStopAtAppSeparator()
    {
        string[] sidecarOne = ["--app-id", "svc-a", "--config", "cfg", "--placement-host-address", "p",
            "--scheduler-host-address", "s", "--app-health-check-path", "/alive", "--dapr-http-port", "46111", "--enable-app-health-check"];
        string[] sidecarTwo = ["--app-id", "svc-b", "--config", "cfg", "--placement-host-address", "p",
            "--scheduler-host-address", "s", "--app-health-check-path", "/alive", "--dapr-http-port", "46111", "--enable-app-health-check"];
        Should.Throw<InvalidDataException>(() => AppHostTopologyProjector.ValidateRenderedArgs(
            sidecarOne, "svc-a", "cfg", true, "/alive", "p", "s", 46001)).Message.ShouldContain("field=--dapr-http-port,");
        Should.Throw<InvalidDataException>(() => AppHostTopologyProjector.ValidateRenderedArgs(
            sidecarTwo, "svc-b", "cfg", true, "/alive", "p", "s", 46002)).Message.ShouldContain("field=--dapr-http-port,");

        // Valid sidecar flags before '--' accept arbitrary application flags after '--'.
        string[] withAppArgs = [.. sidecarOne, "--", "dotnet", "App.dll", "--config", "app-cfg", "--enable-app-health-check"];
        AppHostTopologyProjector.ValidateRenderedArgs(withAppArgs, "svc-a", "cfg", true, "/alive", "p", "s", 46111);

        // Moving --config or --enable-app-health-check after '--' must fail sidecar validation.
        string[] configAfterSeparator = ["--app-id", "svc-a", "--placement-host-address", "p", "--scheduler-host-address", "s",
            "--app-health-check-path", "/alive", "--dapr-http-port", "46111", "--enable-app-health-check", "--", "--config", "cfg"];
        Should.Throw<InvalidDataException>(() => AppHostTopologyProjector.ValidateRenderedArgs(
            configAfterSeparator, "svc-a", "cfg", true, "/alive", "p", "s", 46111)).Message.ShouldContain("field=--config,");

        string[] healthAfterSeparator = ["--app-id", "svc-a", "--config", "cfg", "--placement-host-address", "p", "--scheduler-host-address", "s",
            "--app-health-check-path", "/alive", "--dapr-http-port", "46111", "--", "--enable-app-health-check"];
        Should.Throw<InvalidDataException>(() => AppHostTopologyProjector.ValidateRenderedArgs(
            healthAfterSeparator, "svc-a", "cfg", true, "/alive", "p", "s", 46111)).Message.ShouldContain("field=--enable-app-health-check,");

        Dictionary<string, string[]> rendered = new(StringComparer.Ordinal);
        Should.Throw<InvalidDataException>(() => AppHostTopologyProjector.AddRenderedArgs(rendered, ["--", "--app-id", "svc-a"]))
            .Message.ShouldContain("field=--app-id,");
    }

    /// <summary>Live expectation derivation resolves nested policy and resiliency paths through carried relative keys.</summary>
    [Fact]
    public void LiveExpectationUsesCarriedNestedRelativePaths()
    {
        const string NestedPolicyRel = "src/Hexalith.EventStore.AppHost/DaprComponents/nested/accesscontrol.tenants.yaml";
        const string NestedResiliencyRel = "src/Hexalith.EventStore.AppHost/DaprComponents/nested/resiliency.yaml";
        const string RootPolicyDigest = "0000000000000000000000000000000000000000000000000000000000000001";
        const string NestedPolicyDigest = "0000000000000000000000000000000000000000000000000000000000000002";
        const string RootResiliencyDigest = "0000000000000000000000000000000000000000000000000000000000000003";
        const string NestedResiliencyDigest = "0000000000000000000000000000000000000000000000000000000000000004";

        TopologyProjection synthetic = new(
            SourceName: AppHostTopologyProjector.RunModeSourceName,
            ProfileId: "development-apphost",
            Posture: new("local", "local", "1.19.3", "1.19.1", "17.0.1", "17.0.0", new Dictionary<string, string>(StringComparer.Ordinal)),
            Workloads:
            [
                new WorkloadTopologyEntry(
                    ResourceName: "tenants",
                    AppId: "tenants",
                    ReceivingSidecarConfigName: "accesscontrol-tenants",
                    ReceivingSidecarConfigFile: "accesscontrol.tenants.yaml",
                    AclDefaultAction: "allow",
                    AclTrustDomain: "public",
                    AppHealthEnabled: true,
                    AppHealthPath: "/alive",
                    DaprHttpPort: null,
                    PlacementHostAddress: "localhost:6050",
                    SchedulerHostAddress: "localhost:6060",
                    ReferencedComponents: [],
                    MountedResourceFiles: ["resiliency.yaml"],
                    MountsIsolatedEmptyResourcesDirectory: false,
                    ReaderAndStoreBindings: new Dictionary<string, string>(StringComparer.Ordinal),
                    ComponentPathKeys: [],
                    PrincipalReferences: [],
                    ReceivingSidecarConfigRelativePath: NestedPolicyRel,
                    ResiliencyConfigRelativePath: NestedResiliencyRel),
            ],
            Components: [],
            AclRules: [],
            Subscriptions: [],
            ResiliencyTargets: [],
            LaneStatuses: [],
            SourceFileDigests: new Dictionary<string, string>(StringComparer.Ordinal)
            {
                ["src/Hexalith.EventStore.AppHost/DaprComponents/accesscontrol.tenants.yaml"] = RootPolicyDigest,
                [NestedPolicyRel] = NestedPolicyDigest,
                ["src/Hexalith.EventStore.AppHost/DaprComponents/resiliency.yaml"] = RootResiliencyDigest,
                [NestedResiliencyRel] = NestedResiliencyDigest,
            });

        TopologyProjection expected = RuntimeTopologyLiveDriftTests.DeriveExpectedLiveProjection(synthetic, "tenants", 46001);
        WorkloadTopologyEntry expectedWorkload = expected.Workloads.Single();
        expectedWorkload.ReceivingPolicySha256.ShouldBe(NestedPolicyDigest);
        expectedWorkload.ResiliencyPolicySha256.ShouldBe(NestedResiliencyDigest);
    }

    /// <summary>The selected file and configured file must have identical bytes and names.</summary>
    [Fact]
    public void StagedInputsAreBoundToConfiguredBytes()
    {
        DirectoryInfo directory = Directory.CreateTempSubdirectory();
        try
        {
            string configured = Path.Combine(directory.FullName, "policy.yaml");
            string copy = Path.Combine(directory.CreateSubdirectory("mounted").FullName, "policy.yaml");
            File.WriteAllText(configured, "defaultAction: deny");
            File.Copy(configured, copy);
            AppHostTopologyProjector.VerifySelection(configured, copy, "fixture", "receiver").ShouldBe(File.ReadAllBytes(configured));
            File.WriteAllText(copy, "defaultAction: allow");
            Should.Throw<InvalidDataException>(() => AppHostTopologyProjector.VerifySelection(configured, copy, "fixture", "receiver"))
                .Message.ShouldContain("field=selectedYaml, expected=");
        }
        finally
        {
            directory.Delete(recursive: true);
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
