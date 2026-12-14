namespace Hexalith.EventStore.AppHost.Tests.TopologyDrift;

/// <summary>
/// Story 5.8 (R6 / R9 / R15): independent adversarial negative fixtures proving that every high-risk
/// topology mapping class and all 8 drift modes (missing, extra, duplicate, conflicting, placeholder,
/// default-open, unbound, case-mismatched) plus grant-widening exceptions fail independently with
/// exact <c>(source, resource, field, expected, observed)</c> diagnostics.
/// </summary>
public sealed class AdversarialTopologyDriftTests
{
    private const string FixtureSource = "adversarial-fixture";

    /// <summary>
    /// Verifies that the unmodified independent synthetic baseline produces zero findings against itself.
    /// </summary>
    [Fact]
    public void IndependentBaseline_MatchesItselfWithZeroFindings()
    {
        TopologyProjection expected = CreateIndependentBaseline("baseline-expected");
        TopologyProjection observed = CreateIndependentBaseline(FixtureSource);

        TopologyDriftComparisonResult result = TopologyDriftComparer.Compare(expected, observed);

        result.IsMatch.ShouldBeTrue(result.FormatUnapprovedReport());
        result.UnapprovedFindings.ShouldBeEmpty();
    }

    /// <summary>
    /// Mode 1 (Missing): proves missing workloads, components, scopes, ACL rules, resiliency targets,
    /// reader bindings, health paths, and subscriptions each fail independently with exact coordinates.
    /// </summary>
    [Theory]
    [InlineData("workload", "alpha-admin", "workload", "alpha-admin", "<missing>")]
    [InlineData("component", "alpha-ops-store", "component", "alpha-ops-store", "<missing>")]
    [InlineData("scope", "alpha-ops-store", "scopes", "alpha-admin,alpha-gateway", "alpha-gateway")]
    [InlineData("acl", "alpha-gateway<-alpha-api:POST:/v1/cmd", "aclRule", "alpha-gateway<-alpha-api:POST:/v1/cmd", "<missing>")]
    [InlineData("resiliency", "component:alpha-pubsub:inbound", "resiliencyTarget", "component:alpha-pubsub:inbound", "<missing>")]
    [InlineData("reader-binding", "alpha-gateway", "readerAndStoreBindings.Alpha:StatusStore", "alpha-ops-store", "<missing>")]
    [InlineData("health-path", "alpha-gateway", "appHealthPath", "/alive", "<null>")]
    [InlineData("subscription", "alpha-pubsub:alpha.orders.events:/events/orders", "subscription", "alpha-pubsub:alpha.orders.events:/events/orders", "<missing>")]
    public void MissingIdentityOrField_FailsIndependentlyWithExactDiagnostic(
        string mutationKind,
        string expectedResource,
        string expectedField,
        string expectedValue,
        string observedValue)
    {
        TopologyProjection expected = CreateIndependentBaseline("baseline-expected");
        TopologyProjection baseline = CreateIndependentBaseline(FixtureSource);

        TopologyProjection mutated = mutationKind switch
        {
            "workload" => baseline with { Workloads = baseline.Workloads.Where(static w => w.AppId != "alpha-admin").ToList() },
            "component" => baseline with { Components = baseline.Components.Where(static c => c.Name != "alpha-ops-store").ToList() },
            "scope" => baseline with
            {
                Components = baseline.Components.Select(static c => c.Name == "alpha-ops-store"
                    ? c with { Scopes = ["alpha-gateway"] }
                    : c).ToList(),
            },
            "acl" => baseline with { AclRules = baseline.AclRules.Where(static r => r.RuleKey != "alpha-gateway<-alpha-api:POST:/v1/cmd").ToList() },
            "resiliency" => baseline with { ResiliencyTargets = baseline.ResiliencyTargets.Where(static t => t.TargetKey != "component:alpha-pubsub:inbound").ToList() },
            "reader-binding" => baseline with
            {
                Workloads = baseline.Workloads.Select(static w => w.AppId == "alpha-gateway"
                    ? w with { ReaderAndStoreBindings = new Dictionary<string, string>(StringComparer.Ordinal) { ["Alpha:PubSub"] = "alpha-pubsub" } }
                    : w).ToList(),
            },
            "health-path" => baseline with
            {
                Workloads = baseline.Workloads.Select(static w => w.AppId == "alpha-gateway"
                    ? w with { AppHealthPath = null }
                    : w).ToList(),
            },
            "subscription" => baseline with { Subscriptions = [] },
            _ => throw new ArgumentOutOfRangeException(nameof(mutationKind)),
        };

        TopologyDriftComparisonResult result = TopologyDriftComparer.Compare(expected, mutated);

        result.IsMatch.ShouldBeFalse();
        AssertExactFinding(result.UnapprovedFindings, FixtureSource, expectedResource, expectedField, expectedValue, observedValue);
    }

    /// <summary>
    /// Mode 2 (Extra): proves extra workloads, components, actor-store scopes, ACL rules, subscriptions,
    /// and resiliency targets each fail independently with exact coordinates.
    /// </summary>
    [Theory]
    [InlineData("workload", "rogue-worker", "workload", "<absent>", "rogue-worker")]
    [InlineData("component", "rogue-store", "component", "<absent>", "rogue-store")]
    [InlineData("actor-scope", "alpha-actor-store", "scopes", "alpha-gateway", "alpha-admin,alpha-gateway")]
    [InlineData("acl", "alpha-gateway<-rogue-caller:DELETE:/v1/admin", "aclRule", "<absent>", "alpha-gateway<-rogue-caller:DELETE:/v1/admin")]
    [InlineData("subscription", "alpha-pubsub:rogue.topic:/rogue", "subscription", "<absent>", "alpha-pubsub:rogue.topic:/rogue")]
    [InlineData("resiliency", "app:rogue-app:default", "resiliencyTarget", "<absent>", "app:rogue-app:default")]
    public void ExtraIdentityOrGrant_FailsIndependentlyWithExactDiagnostic(
        string mutationKind,
        string expectedResource,
        string expectedField,
        string expectedValue,
        string observedValue)
    {
        TopologyProjection expected = CreateIndependentBaseline("baseline-expected");
        TopologyProjection baseline = CreateIndependentBaseline(FixtureSource);

        TopologyProjection mutated = mutationKind switch
        {
            "workload" => baseline with
            {
                Workloads =
                [
                    .. baseline.Workloads,
                    new WorkloadTopologyEntry("rogue-worker", "rogue-worker", null, null, null, null, false, null, null, null, null, [], [], true,
                        new Dictionary<string, string>(StringComparer.Ordinal), [], []),
                ],
            },
            "component" => baseline with
            {
                Components =
                [
                    .. baseline.Components,
                    new ComponentTopologyEntry("rogue-store", "state.postgresql", "v1", null, "rogue.yaml", false, "none", "pg-rogue:5432/db", "vault:rogue",
                        ["alpha-gateway"], null, null, new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal),
                        new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal), new Dictionary<string, string>(StringComparer.Ordinal)),
                ],
            },
            "actor-scope" => baseline with
            {
                Components = baseline.Components.Select(static c => c.Name == "alpha-actor-store"
                    ? c with { Scopes = ["alpha-admin", "alpha-gateway"] }
                    : c).ToList(),
            },
            "acl" => baseline with
            {
                AclRules =
                [
                    .. baseline.AclRules,
                    new AclRuleTopologyEntry("alpha-gateway", "alpha-acl", "deny", "alpha-review.invalid", "rogue-caller", "deny", "alpha-ns", "alpha-review.invalid", "/v1/admin", "DELETE", "allow"),
                ],
            },
            "subscription" => baseline with
            {
                Subscriptions =
                [
                    .. baseline.Subscriptions,
                    new SubscriptionTopologyEntry("rogue-sub", "alpha-pubsub", "rogue.topic", "/rogue", null, false, ["alpha-admin"]),
                ],
            },
            "resiliency" => baseline with
            {
                ResiliencyTargets =
                [
                    .. baseline.ResiliencyTargets,
                    new ResiliencyTargetTopologyEntry("app", "rogue-app", "default", "r1", "t1", "cb1", 3, "5s", "5s"),
                ],
            },
            _ => throw new ArgumentOutOfRangeException(nameof(mutationKind)),
        };

        TopologyDriftComparisonResult result = TopologyDriftComparer.Compare(expected, mutated);

        result.IsMatch.ShouldBeFalse();
        AssertExactFinding(result.UnapprovedFindings, FixtureSource, expectedResource, expectedField, expectedValue, observedValue);
    }

    /// <summary>
    /// Mode 3 (Duplicate): proves duplicate YAML keys, duplicate metadata keys, duplicate scope entries,
    /// and duplicate projected workload/component/ACL/resiliency entries each fail independently.
    /// </summary>
    [Fact]
    public void DuplicateYamlAndProjectionIdentities_FailIndependently()
    {
        // 1. Duplicate YAML mapping key rejected by StrictTopologyYamlLoader.
        const string duplicateKeyYaml = "kind: Component\nmetadata:\n  name: alpha\n  name: beta\n";
        InvalidDataException yamlError = Should.Throw<InvalidDataException>(
            () => StrictTopologyYamlLoader.LoadText(duplicateKeyYaml, FixtureSource, "dup-key"));
        yamlError.Message.ShouldStartWith($"source={FixtureSource}, resource=dup-key, field=yaml,");

        // 2. Duplicate spec.metadata name key rejected by DaprYamlTopologyParser.
        const string duplicateMetaYaml = """
            apiVersion: dapr.io/v1alpha1
            kind: Component
            metadata:
              name: alpha-store
            spec:
              type: state.postgresql
              version: v1
              metadata:
                - name: keyPrefix
                  value: none
                - name: keyPrefix
                  value: appid
            scopes:
              - alpha-gateway
            """;
        InvalidDataException metaError = Should.Throw<InvalidDataException>(() =>
        {
            var root = StrictTopologyYamlLoader.LoadText(duplicateMetaYaml, FixtureSource, "alpha-store");
            _ = DaprYamlTopologyParser.ParseComponent(root, FixtureSource, "alpha-store.yaml");
        });
        metaError.Message.ShouldBe($"source={FixtureSource}, resource=alpha-store, field=spec.metadata.keyPrefix, expected=unique-metadata-key, observed=duplicate:keyPrefix");

        // 3. Duplicate scope entry rejected by DaprYamlTopologyParser.
        const string duplicateScopeYaml = """
            apiVersion: dapr.io/v1alpha1
            kind: Component
            metadata:
              name: alpha-store
            spec:
              type: state.postgresql
              version: v1
              metadata:
                - name: keyPrefix
                  value: none
            scopes:
              - alpha-gateway
              - alpha-gateway
            """;
        InvalidDataException scopeError = Should.Throw<InvalidDataException>(() =>
        {
            var root = StrictTopologyYamlLoader.LoadText(duplicateScopeYaml, FixtureSource, "alpha-store");
            _ = DaprYamlTopologyParser.ParseComponent(root, FixtureSource, "alpha-store.yaml");
        });
        scopeError.Message.ShouldBe($"source={FixtureSource}, resource=alpha-store, field=scopes, expected=unique-entries, observed=duplicate:alpha-gateway");

        // 4. Duplicate projected workload, component, ACL rule, and resiliency target rejected by comparer.
        TopologyProjection expected = CreateIndependentBaseline("baseline-expected");
        TopologyProjection baseline = CreateIndependentBaseline(FixtureSource);

        TopologyDriftComparisonResult dupWorkload = TopologyDriftComparer.Compare(expected, baseline with { Workloads = [.. baseline.Workloads, baseline.Workloads[0]] });
        AssertExactFinding(dupWorkload.UnapprovedFindings, FixtureSource, baseline.Workloads[0].AppId, "workload.appId", "unique", $"duplicate:{baseline.Workloads[0].AppId}");

        TopologyDriftComparisonResult dupComponent = TopologyDriftComparer.Compare(expected, baseline with { Components = [.. baseline.Components, baseline.Components[0]] });
        AssertExactFinding(dupComponent.UnapprovedFindings, FixtureSource, baseline.Components[0].Name, "component.name", "unique", $"duplicate:{baseline.Components[0].Name}");

        TopologyDriftComparisonResult dupAcl = TopologyDriftComparer.Compare(expected, baseline with { AclRules = [.. baseline.AclRules, baseline.AclRules[0]] });
        AssertExactFinding(dupAcl.UnapprovedFindings, FixtureSource, baseline.AclRules[0].RuleKey, "aclRule", "unique", $"duplicate:{baseline.AclRules[0].RuleKey}");

        TopologyDriftComparisonResult dupResiliency = TopologyDriftComparer.Compare(expected, baseline with { ResiliencyTargets = [.. baseline.ResiliencyTargets, baseline.ResiliencyTargets[0]] });
        AssertExactFinding(dupResiliency.UnapprovedFindings, FixtureSource, baseline.ResiliencyTargets[0].TargetKey, "resiliencyTarget", "unique", $"duplicate:{baseline.ResiliencyTargets[0].TargetKey}");
    }

    /// <summary>
    /// Mode 4 (Conflicting): proves conflicting component type/version, actor flag, keyPrefix, physical
    /// target, principal ref, posture/runtime versions, placement/scheduler args, reader binding,
    /// inbound retry count, and dead-letter topic each fail independently with exact coordinates.
    /// </summary>
    [Theory]
    [InlineData("component-type", "alpha-actor-store", "type", "state.postgresql", "state.redis")]
    [InlineData("component-version", "alpha-actor-store", "version", "v1", "v2")]
    [InlineData("actor-flag", "alpha-actor-store", "actorStateStore", "True", "False")]
    [InlineData("key-prefix", "alpha-ops-store", "keyPrefix", "none", "appid")]
    [InlineData("physical-target", "alpha-actor-store", "physicalTarget", "pg-alpha:5432/actor", "pg-beta:5432/actor")]
    [InlineData("principal-ref", "alpha-actor-store", "principalRef", "vault:alpha-actor-dml", "vault:shared-superuser")]
    [InlineData("runtime-version", "posture", "daprRuntimeVersion", "1.19.3", "1.18.0")]
    [InlineData("conflict-guard", "posture", "conflictGuardMode", "path-c1-trigger", "none")]
    [InlineData("restore-posture", "posture", "guardedInitRestorePosture", "state:authoritative-restore;reopenBeforeReplay:false", "state:ephemeral;reopenBeforeReplay:true")]
    [InlineData("placement-arg", "alpha-gateway", "placementHostAddress", "127.0.0.1:6050", "127.0.0.1:50005")]
    [InlineData("scheduler-arg", "alpha-gateway", "schedulerHostAddress", "127.0.0.1:6060", "127.0.0.1:50006")]
    [InlineData("reader-binding", "alpha-gateway", "readerAndStoreBindings.Alpha:StatusStore", "alpha-ops-store", "alpha-actor-store")]
    [InlineData("inbound-retries", "component:alpha-pubsub:inbound", "retryMaxRetries", "-1", "3")]
    [InlineData("dlq-topic", "alpha-pubsub:alpha.orders.events:/events/orders", "deadLetterTopic", "deadletter.alpha.orders.events", "wrong.dlq")]
    public void ConflictingValues_FailIndependentlyWithExactDiagnostic(
        string mutationKind,
        string expectedResource,
        string expectedField,
        string expectedValue,
        string observedValue)
    {
        TopologyProjection expected = CreateIndependentBaseline("baseline-expected");
        TopologyProjection baseline = CreateIndependentBaseline(FixtureSource);

        TopologyProjection mutated = mutationKind switch
        {
            "component-type" => baseline with { Components = baseline.Components.Select(static c => c.Name == "alpha-actor-store" ? c with { Type = "state.redis" } : c).ToList() },
            "component-version" => baseline with { Components = baseline.Components.Select(static c => c.Name == "alpha-actor-store" ? c with { Version = "v2" } : c).ToList() },
            "actor-flag" => baseline with { Components = baseline.Components.Select(static c => c.Name == "alpha-actor-store" ? c with { ActorStateStore = false } : c).ToList() },
            "key-prefix" => baseline with { Components = baseline.Components.Select(static c => c.Name == "alpha-ops-store" ? c with { KeyPrefix = "appid" } : c).ToList() },
            "physical-target" => baseline with { Components = baseline.Components.Select(static c => c.Name == "alpha-actor-store" ? c with { PhysicalTarget = "pg-beta:5432/actor" } : c).ToList() },
            "principal-ref" => baseline with { Components = baseline.Components.Select(static c => c.Name == "alpha-actor-store" ? c with { PrincipalRef = "vault:shared-superuser" } : c).ToList() },
            "runtime-version" => baseline with { Posture = baseline.Posture with { DaprRuntimeVersion = "1.18.0" } },
            "conflict-guard" => baseline with { Posture = baseline.Posture with { ConflictGuardMode = "none" } },
            "restore-posture" => baseline with { Posture = baseline.Posture with { GuardedInitRestorePosture = "state:ephemeral;reopenBeforeReplay:true" } },
            "placement-arg" => baseline with { Workloads = baseline.Workloads.Select(static w => w.AppId == "alpha-gateway" ? w with { PlacementHostAddress = "127.0.0.1:50005" } : w).ToList() },
            "scheduler-arg" => baseline with { Workloads = baseline.Workloads.Select(static w => w.AppId == "alpha-gateway" ? w with { SchedulerHostAddress = "127.0.0.1:50006" } : w).ToList() },
            "reader-binding" => baseline with
            {
                Workloads = baseline.Workloads.Select(static w => w.AppId == "alpha-gateway"
                    ? w with
                    {
                        ReaderAndStoreBindings = new Dictionary<string, string>(StringComparer.Ordinal)
                        {
                            ["Alpha:StatusStore"] = "alpha-actor-store",
                            ["Alpha:PubSub"] = "alpha-pubsub",
                        },
                    }
                    : w).ToList(),
            },
            "inbound-retries" => baseline with
            {
                ResiliencyTargets = baseline.ResiliencyTargets.Select(static t => t.TargetKey == "component:alpha-pubsub:inbound"
                    ? t with { RetryMaxRetries = 3 }
                    : t).ToList(),
            },
            "dlq-topic" => baseline with
            {
                Subscriptions = baseline.Subscriptions.Select(static s => s with { DeadLetterTopic = "wrong.dlq" }).ToList(),
            },
            _ => throw new ArgumentOutOfRangeException(nameof(mutationKind)),
        };

        TopologyDriftComparisonResult result = TopologyDriftComparer.Compare(expected, mutated);

        result.IsMatch.ShouldBeFalse();
        AssertExactFinding(result.UnapprovedFindings, FixtureSource, expectedResource, expectedField, expectedValue, observedValue);
    }

    /// <summary>
    /// Mode 5 (Placeholder): proves unresolved environment placeholders and template tokens fail drift
    /// even if both sides carry the placeholder.
    /// </summary>
    [Theory]
    [InlineData("physical-target", "alpha-actor-store", "physicalTarget.placeholder", "resolved-non-placeholder", "{env:ALPHA_DB_CONN}")]
    [InlineData("embedded-angle-bracket", "alpha-actor-store", "physicalTarget.placeholder", "resolved-non-placeholder", "host=<db-host>;dbname=alpha")]
    [InlineData("scope", "alpha-pubsub", "scopes.placeholder", "resolved-non-placeholder", "{env:ALPHA_SUBSCRIBER}")]
    [InlineData("trust-domain", "alpha-gateway", "aclTrustDomain.placeholder", "resolved-non-placeholder", "{env:ALPHA_TRUST_DOMAIN}")]
    [InlineData("principal-ref", "alpha-ops-store", "principalRef.placeholder", "resolved-non-placeholder", "TODO-bind-secret")]
    [InlineData("workload-principal", "alpha-gateway", "principalReferences.placeholder", "resolved-non-placeholder", "{env:WORKLOAD_SECRET}")]
    [InlineData("reader-binding", "alpha-admin", "readerAndStoreBindings.Alpha:AdminStore.placeholder", "resolved-non-placeholder", "<ops-store>")]
    [InlineData("subscription-topic", "alpha-pubsub:{env:TOPIC}:/events/orders", "topic.placeholder", "resolved-non-placeholder", "{env:TOPIC}")]
    [InlineData("acl-operation-path", "alpha-gateway<-alpha-api:POST:/v1/<route>", "operationPath.placeholder", "resolved-non-placeholder", "/v1/<route>")]
    [InlineData("provider-metadata", "alpha-actor-store", "providerOwnedMetadata.connectionString.placeholder", "resolved-non-placeholder", "host=<pg-host> port=5432")]
    public void UnresolvedPlaceholders_FailIndependentlyWithExactDiagnostic(
        string mutationKind,
        string expectedResource,
        string expectedField,
        string expectedValue,
        string observedValue)
    {
        TopologyProjection expected = CreateIndependentBaseline("baseline-expected");
        TopologyProjection baseline = CreateIndependentBaseline(FixtureSource);

        TopologyProjection mutated = mutationKind switch
        {
            "physical-target" => baseline with { Components = baseline.Components.Select(static c => c.Name == "alpha-actor-store" ? c with { PhysicalTarget = "{env:ALPHA_DB_CONN}" } : c).ToList() },
            "embedded-angle-bracket" => baseline with { Components = baseline.Components.Select(static c => c.Name == "alpha-actor-store" ? c with { PhysicalTarget = "host=<db-host>;dbname=alpha" } : c).ToList() },
            "scope" => baseline with { Components = baseline.Components.Select(static c => c.Name == "alpha-pubsub" ? c with { Scopes = ["alpha-gateway", "{env:ALPHA_SUBSCRIBER}"] } : c).ToList() },
            "trust-domain" => baseline with { Workloads = baseline.Workloads.Select(static w => w.AppId == "alpha-gateway" ? w with { AclTrustDomain = "{env:ALPHA_TRUST_DOMAIN}" } : w).ToList() },
            "principal-ref" => baseline with { Components = baseline.Components.Select(static c => c.Name == "alpha-ops-store" ? c with { PrincipalRef = "TODO-bind-secret" } : c).ToList() },
            "workload-principal" => baseline with { Workloads = baseline.Workloads.Select(static w => w.AppId == "alpha-gateway" ? w with { PrincipalReferences = ["{env:WORKLOAD_SECRET}"] } : w).ToList() },
            "reader-binding" => baseline with
            {
                Workloads = baseline.Workloads.Select(static w => w.AppId == "alpha-admin"
                    ? w with { ReaderAndStoreBindings = new Dictionary<string, string>(StringComparer.Ordinal) { ["Alpha:AdminStore"] = "<ops-store>" } }
                    : w).ToList(),
            },
            "subscription-topic" => baseline with { Subscriptions = baseline.Subscriptions.Select(static s => s with { Topic = "{env:TOPIC}" }).ToList() },
            "acl-operation-path" => baseline with { AclRules = baseline.AclRules.Select(static r => r with { OperationPath = "/v1/<route>" }).ToList() },
            "provider-metadata" => baseline with
            {
                Components = baseline.Components.Select(static c => c.Name == "alpha-actor-store"
                    ? c with { ProviderOwnedMetadata = new Dictionary<string, string>(StringComparer.Ordinal) { ["connectionString"] = "host=<pg-host> port=5432" } }
                    : c).ToList(),
            },
            _ => throw new ArgumentOutOfRangeException(nameof(mutationKind)),
        };

        TopologyDriftComparisonResult result = TopologyDriftComparer.Compare(expected, mutated, rejectPlaceholders: true);

        result.IsMatch.ShouldBeFalse();
        AssertExactFinding(result.UnapprovedFindings, FixtureSource, expectedResource, expectedField, expectedValue, observedValue);
    }

    /// <summary>
    /// Mode 5 (Dual-side Placeholder): proves unresolved placeholders fail even when BOTH expected and
    /// observed carry the exact same placeholder string.
    /// </summary>
    [Fact]
    public void IdenticalPlaceholderOnBothExpectedAndObserved_StillFailsDrift()
    {
        TopologyProjection expectedWithPlaceholder = CreateIndependentBaseline("baseline-expected") with
        {
            Components = CreateIndependentBaseline("baseline-expected").Components
                .Select(static c => c.Name == "alpha-actor-store" ? c with { PhysicalTarget = "{env:ALPHA_DB_CONN}" } : c)
                .ToList(),
        };
        TopologyProjection observedWithSamePlaceholder = CreateIndependentBaseline(FixtureSource) with
        {
            Components = CreateIndependentBaseline(FixtureSource).Components
                .Select(static c => c.Name == "alpha-actor-store" ? c with { PhysicalTarget = "{env:ALPHA_DB_CONN}" } : c)
                .ToList(),
        };

        TopologyDriftComparisonResult result = TopologyDriftComparer.Compare(
            expectedWithPlaceholder,
            observedWithSamePlaceholder,
            rejectPlaceholders: true);

        result.IsMatch.ShouldBeFalse();
        AssertExactFinding(
            result.UnapprovedFindings,
            FixtureSource,
            "alpha-actor-store",
            "physicalTarget.placeholder",
            "resolved-non-placeholder",
            "{env:ALPHA_DB_CONN}");
    }

    /// <summary>
    /// Mode 6 (Default-Open): proves permissive <c>defaultAction: allow</c>, wildcard ACL paths, and
    /// omitted pub/sub scoping metadata fail independently with exact coordinates.
    /// </summary>
    [Fact]
    public void DefaultOpenConfigurations_FailIndependentlyWithExactDiagnostic()
    {
        TopologyProjection expected = CreateIndependentBaseline("baseline-expected");
        TopologyProjection baseline = CreateIndependentBaseline(FixtureSource);

        // 1. Receiver defaultAction: allow.
        TopologyProjection receiverAllow = baseline with
        {
            Workloads = baseline.Workloads.Select(static w => w.AppId == "alpha-gateway" ? w with { AclDefaultAction = "allow" } : w).ToList(),
        };
        TopologyDriftComparisonResult r1 = TopologyDriftComparer.Compare(expected, receiverAllow);
        AssertExactFinding(r1.UnapprovedFindings, FixtureSource, "alpha-gateway", "aclDefaultAction", "deny", "allow");

        // 2. Caller policy defaultAction: allow.
        TopologyProjection callerAllow = baseline with
        {
            AclRules = baseline.AclRules.Select(static r => r.RuleKey == "alpha-gateway<-alpha-api:POST:/v1/cmd"
                ? r with { CallerDefaultAction = "allow" }
                : r).ToList(),
        };
        TopologyDriftComparisonResult r2 = TopologyDriftComparer.Compare(expected, callerAllow);
        AssertExactFinding(r2.UnapprovedFindings, FixtureSource, "alpha-gateway<-alpha-api:POST:/v1/cmd", "callerDefaultAction", "deny", "allow");

        // 3. Wildcard ACL operation path /** instead of exact route.
        TopologyProjection wildcardAcl = baseline with
        {
            AclRules = baseline.AclRules.Select(static r => r.RuleKey == "alpha-gateway<-alpha-api:POST:/v1/cmd"
                ? r with { OperationPath = "/**" }
                : r).ToList(),
        };
        TopologyDriftComparisonResult r3 = TopologyDriftComparer.Compare(expected, wildcardAcl);
        AssertExactFinding(r3.UnapprovedFindings, FixtureSource, "alpha-gateway<-alpha-api:POST:/**", "aclRule", "<absent>", "alpha-gateway<-alpha-api:POST:/**");

        // 4. Omitted pub/sub scoping fields parsed from raw YAML produce default-open-omitted-scoping.
        const string omittedScopingPubSub = """
            apiVersion: dapr.io/v1alpha1
            kind: Component
            metadata:
              name: alpha-pubsub
            spec:
              type: pubsub.kafka
              version: v1
              metadata:
                - name: brokers
                  value: kafka-alpha:9092
                - name: authType
                  value: mtls
                - name: enableDeadLetter
                  value: "true"
            scopes:
              - alpha-gateway
            """;
        ComponentTopologyEntry parsedOpenPubSub = DaprYamlTopologyParser.ParseComponent(
            StrictTopologyYamlLoader.LoadText(omittedScopingPubSub, FixtureSource, "alpha-pubsub.yaml"),
            FixtureSource,
            "alpha-pubsub.yaml");
        parsedOpenPubSub.DeliveryDefaultAction.ShouldBe("default-open-omitted-scoping");

        TopologyProjection openPubSubProj = baseline with
        {
            Components = baseline.Components.Select(c => c.Name == "alpha-pubsub" ? parsedOpenPubSub : c).ToList(),
        };
        TopologyDriftComparisonResult r4 = TopologyDriftComparer.Compare(expected, openPubSubProj);
        AssertExactFinding(r4.UnapprovedFindings, FixtureSource, "alpha-pubsub", "deliveryDefaultAction", "deny", "default-open-omitted-scoping");
    }

    /// <summary>
    /// Mode 7 (Unbound): proves resiliency targets, subscriptions, component references, and reader
    /// bindings pointing to missing or unscoped components fail independently with exact coordinates.
    /// </summary>
    [Theory]
    [InlineData("resiliency-unbound", "component:ghost-store:default", "targetName", "bound-component", "unbound:ghost-store")]
    [InlineData("resiliency-app-unbound", "app:ghost-app:default", "targetName", "bound-workload", "unbound:ghost-app")]
    [InlineData("subscription-unbound", "ghost-pubsub:alpha.orders.events:/events/orders", "pubsubName", "bound-component", "unbound:ghost-pubsub")]
    [InlineData("subscription-non-pubsub", "alpha-actor-store:alpha.orders.events:/events/orders", "pubsubName.type", "pubsub.*", "state.postgresql")]
    [InlineData("workload-ref-unbound", "alpha-admin", "referencedComponents", "bound-component", "unbound:ghost-store")]
    [InlineData("reader-unscoped", "alpha-admin", "readerBindings.Alpha:AdminStore.scope", "alpha-admin", "alpha-gateway")]
    public void UnboundReferencesAndTargets_FailIndependentlyWithExactDiagnostic(
        string mutationKind,
        string expectedResource,
        string expectedField,
        string expectedValue,
        string observedValue)
    {
        TopologyProjection expected = CreateIndependentBaseline("baseline-expected");
        TopologyProjection baseline = CreateIndependentBaseline(FixtureSource);

        TopologyProjection mutated = mutationKind switch
        {
            "resiliency-unbound" => baseline with
            {
                ResiliencyTargets =
                [
                    .. baseline.ResiliencyTargets,
                    new ResiliencyTargetTopologyEntry("component", "ghost-store", "default", "r1", "t1", "cb1", 3, "5s", "5s"),
                ],
            },
            "resiliency-app-unbound" => baseline with
            {
                ResiliencyTargets =
                [
                    .. baseline.ResiliencyTargets,
                    new ResiliencyTargetTopologyEntry("app", "ghost-app", "default", "r1", "t1", "cb1", 3, "5s", "5s"),
                ],
            },
            "subscription-unbound" => baseline with
            {
                Subscriptions = [baseline.Subscriptions[0] with { PubSubName = "ghost-pubsub" }],
            },
            "subscription-non-pubsub" => baseline with
            {
                Subscriptions = [baseline.Subscriptions[0] with { PubSubName = "alpha-actor-store" }],
            },
            "workload-ref-unbound" => baseline with
            {
                Workloads = baseline.Workloads.Select(static w => w.AppId == "alpha-admin"
                    ? w with { ReferencedComponents = ["alpha-ops-store", "ghost-store"] }
                    : w).ToList(),
            },
            "reader-unscoped" => baseline with
            {
                Workloads = baseline.Workloads.Select(static w => w.AppId == "alpha-admin"
                    ? w with { ReaderAndStoreBindings = new Dictionary<string, string>(StringComparer.Ordinal) { ["Alpha:AdminStore"] = "alpha-actor-store" } }
                    : w).ToList(),
            },
            _ => throw new ArgumentOutOfRangeException(nameof(mutationKind)),
        };

        TopologyDriftComparisonResult result = TopologyDriftComparer.Compare(expected, mutated);

        result.IsMatch.ShouldBeFalse();
        AssertExactFinding(result.UnapprovedFindings, FixtureSource, expectedResource, expectedField, expectedValue, observedValue);
    }

    /// <summary>
    /// Mode 8 (Case-Mismatched): proves strict ordinal sensitivity across app IDs, component names,
    /// versions, key prefixes, ACL paths, HTTP verbs, and scopes.
    /// </summary>
    [Theory]
    [InlineData("app-id", "Alpha-Gateway", "workload", "<absent>", "Alpha-Gateway")]
    [InlineData("component-name", "Alpha-Actor-Store", "component", "<absent>", "Alpha-Actor-Store")]
    [InlineData("component-version", "alpha-actor-store", "version", "v1", "V1")]
    [InlineData("key-prefix", "alpha-ops-store", "keyPrefix", "none", "None")]
    [InlineData("acl-path", "alpha-gateway<-alpha-api:POST:/V1/cmd", "aclRule", "<absent>", "alpha-gateway<-alpha-api:POST:/V1/cmd")]
    [InlineData("acl-verb", "alpha-gateway<-alpha-api:post:/v1/cmd", "aclRule", "<absent>", "alpha-gateway<-alpha-api:post:/v1/cmd")]
    [InlineData("scope-case", "alpha-actor-store", "scopes", "alpha-gateway", "Alpha-Gateway")]
    public void CaseMismatchedIdentities_FailIndependentlyWithExactDiagnostic(
        string mutationKind,
        string expectedResource,
        string expectedField,
        string expectedValue,
        string observedValue)
    {
        TopologyProjection expected = CreateIndependentBaseline("baseline-expected");
        TopologyProjection baseline = CreateIndependentBaseline(FixtureSource);

        TopologyProjection mutated = mutationKind switch
        {
            "app-id" => baseline with { Workloads = baseline.Workloads.Select(static w => w.AppId == "alpha-gateway" ? w with { AppId = "Alpha-Gateway" } : w).ToList() },
            "component-name" => baseline with { Components = baseline.Components.Select(static c => c.Name == "alpha-actor-store" ? c with { Name = "Alpha-Actor-Store" } : c).ToList() },
            "component-version" => baseline with { Components = baseline.Components.Select(static c => c.Name == "alpha-actor-store" ? c with { Version = "V1" } : c).ToList() },
            "key-prefix" => baseline with { Components = baseline.Components.Select(static c => c.Name == "alpha-ops-store" ? c with { KeyPrefix = "None" } : c).ToList() },
            "acl-path" => baseline with { AclRules = baseline.AclRules.Select(static r => r.RuleKey == "alpha-gateway<-alpha-api:POST:/v1/cmd" ? r with { OperationPath = "/V1/cmd" } : r).ToList() },
            "acl-verb" => baseline with { AclRules = baseline.AclRules.Select(static r => r.RuleKey == "alpha-gateway<-alpha-api:POST:/v1/cmd" ? r with { HttpVerb = "post" } : r).ToList() },
            "scope-case" => baseline with { Components = baseline.Components.Select(static c => c.Name == "alpha-actor-store" ? c with { Scopes = ["Alpha-Gateway"] } : c).ToList() },
            _ => throw new ArgumentOutOfRangeException(nameof(mutationKind)),
        };

        TopologyDriftComparisonResult result = TopologyDriftComparer.Compare(expected, mutated);

        result.IsMatch.ShouldBeFalse();
        AssertExactFinding(result.UnapprovedFindings, FixtureSource, expectedResource, expectedField, expectedValue, observedValue);
    }

    /// <summary>
    /// Proves that production grant-widening exceptions, wildcard/ignore exceptions, and exceptions
    /// missing owner/rationale are rejected and never suppress real drift findings.
    /// </summary>
    [Theory]
    [InlineData("prod-default-allow", "production-profile", "alpha-gateway", "aclDefaultAction", "deny", "allow", "owner-a", "rationale-a", false, "production-grant-widening")]
    [InlineData("prod-actor-scope-widen", "production-profile", "statestore", "scopes", "eventstore", "eventstore,eventstore-admin", "owner-a", "rationale-a", false, "production-grant-widening")]
    [InlineData("prod-ops-scope-widen", "k8s-prod", "operational-statestore", "scopes", "eventstore,eventstore-admin", "eventstore,eventstore-admin,tenants", "owner-a", "rationale-a", false, "production-grant-widening")]
    [InlineData("prod-tenants-scope-widen", "apphost-publish", "tenants-statestore", "scopes", "tenants", "eventstore,tenants", "owner-a", "rationale-a", false, "production-grant-widening")]
    [InlineData("prod-pubsub-scope-widen", "k8s-prod", "pubsub", "scopes", "eventstore", "eventstore,rogue-app", "owner-a", "rationale-a", false, "production-grant-widening")]
    [InlineData("prod-scopes-omitted-empty", "prod-eu", "statestore", "scopes", "eventstore", "", "owner-a", "rationale-a", false, "production-grant-widening")]
    [InlineData("prod-scopes-omitted-absent", "aks-prod", "pubsub", "scopes", "eventstore", "<absent>", "owner-a", "rationale-a", false, "production-grant-widening")]
    [InlineData("prod-pubscopes-widen", "production-profile", "pubsub", "publishingScopes", "sample=", "sample=t1.d1.events", "owner-a", "rationale-a", false, "production-grant-widening")]
    [InlineData("prod-pubscopes-drop-restricted-app", "prod-eu", "pubsub", "publishingScopes", "worker=t1.d1.events", "", "owner-a", "rationale-a", false, "production-grant-widening")]
    [InlineData("prod-subscopes-widen", "k8s-prod", "pubsub", "subscriptionScopes", "", "rogue=t1.d1.events", "owner-a", "rationale-a", false, "production-grant-widening")]
    [InlineData("prod-subscopes-drop-restricted-app", "aks-prod", "pubsub", "subscriptionScopes", "worker=t1.d1.events", "", "owner-a", "rationale-a", false, "production-grant-widening")]
    [InlineData("prod-acl-action-allow", "production-profile", "alpha-gateway<-alpha-api:POST:/v1/cmd", "action", "deny", "allow", "owner-a", "rationale-a", false, "production-grant-widening")]
    [InlineData("prod-actor-flag-promote", "apphost-publish", "operational-statestore", "actorStateStore", "False", "True", "owner-a", "rationale-a", false, "production-grant-widening")]
    [InlineData("prod-extra-workload", "k8s-prod", "rogue-worker", "workload", "<absent>", "rogue-worker", "owner-a", "rationale-a", false, "production-grant-widening")]
    [InlineData("prod-extra-component", "apphost-publish", "rogue-store", "component", "<absent>", "rogue-store", "owner-a", "rationale-a", false, "production-grant-widening")]
    [InlineData("prod-wildcard-acl", "production-profile", "alpha-gateway<-alpha-api:POST:/**", "aclRule", "<absent>", "alpha-gateway<-alpha-api:POST:/**", "owner-a", "rationale-a", false, "production-grant-widening")]
    [InlineData("prod-finite-inbound-retry", "production-profile", "component:pubsub:inbound", "retryMaxRetries", "-1", "5", "owner-a", "rationale-a", false, "production-grant-widening")]
    [InlineData("explicit-widening-flag", "apphost-run", "alpha-gateway", "appHealthPath", "/alive", "/healthz", "owner-a", "rationale-a", true, "production-grant-widening")]
    [InlineData("wildcard-ignore-source", "*", "alpha-gateway", "appHealthPath", "/alive", "/ready", "owner-a", "rationale-a", false, "wildcard-or-ignore")]
    [InlineData("wildcard-ignore-field", "apphost-run", "alpha-gateway", "*", "deny", "allow", "owner-a", "rationale-a", false, "wildcard-or-ignore")]
    [InlineData("ignore-token-observed", "apphost-run", "alpha-gateway", "aclDefaultAction", "deny", "IGNORE", "owner-a", "rationale-a", false, "wildcard-or-ignore")]
    [InlineData("missing-owner", "apphost-run", "alpha-gateway", "appHealthPath", "/alive", "/ready", "", "rationale-a", false, "owner")]
    [InlineData("missing-rationale", "apphost-run", "alpha-gateway", "appHealthPath", "/alive", "/ready", "owner-a", "", false, "rationale")]
    public void GrantWideningOrMalformedException_IsRejectedAndDoesNotSuppressDrift(
        string exceptionId,
        string source,
        string resource,
        string field,
        string expectedValue,
        string observedValue,
        string owner,
        string rationale,
        bool explicitWideningFlag,
        string expectedPolicyViolationField)
    {
        BoundedTopologyException badException = new(
            ExceptionId: exceptionId,
            Owner: owner,
            Rationale: rationale,
            Source: source,
            Resource: resource,
            Field: field,
            Expected: expectedValue,
            Observed: observedValue,
            ClosureStory: "5.7",
            IsProductionGrantWidening: explicitWideningFlag);

        TopologyProjection expected = CreateIndependentBaseline("baseline-expected");
        TopologyProjection drifted = CreateIndependentBaseline(source) with
        {
            Workloads = CreateIndependentBaseline(source).Workloads
                .Select(static w => w.AppId == "alpha-gateway" ? w with { AclDefaultAction = "allow" } : w)
                .ToList(),
        };

        TopologyDriftComparisonResult result = TopologyDriftComparer.Compare(expected, drifted, [badException]);

        result.IsMatch.ShouldBeFalse();
        result.UnapprovedFindings.ShouldContain(f =>
            f.Source == "exception-policy"
            && f.Resource == exceptionId
            && f.Field == expectedPolicyViolationField);
        // The underlying drift must NOT have been suppressed by the rejected exception.
        AssertExactFinding(result.UnapprovedFindings, source, "alpha-gateway", "aclDefaultAction", "deny", "allow");
    }

    /// <summary>
    /// Proves that pub/sub <c>allowedTopics</c>/<c>protectedTopics</c>, undeclared
    /// <c>providerOwnedMetadata</c> (such as <c>ttlInSeconds</c>/<c>maxLenBytes</c>), and malformed
    /// ACL operations missing <c>httpVerb</c> are never silently dropped.
    /// </summary>
    [Fact]
    public void ComponentTopicMetadata_ProviderMetadata_AndMalformedAclOperation_AreNeverSilentlyDropped()
    {
        TopologyProjection expected = CreateIndependentBaseline("baseline-expected");
        TopologyProjection baseline = CreateIndependentBaseline(FixtureSource);

        // 1. Pub/sub YAML with allowedTopics, protectedTopics, and extra ttlInSeconds metadata.
        const string pubsubWithExtraMetadata = """
            apiVersion: dapr.io/v1alpha1
            kind: Component
            metadata:
              name: alpha-pubsub
            spec:
              type: pubsub.kafka
              version: v1
              metadata:
                - name: brokers
                  value: kafka-alpha:9092
                - name: authType
                  value: mtls
                - name: enableDeadLetter
                  value: "true"
                - name: publishingScopes
                  value: ""
                - name: subscriptionScopes
                  value: ""
                - name: allowedTopics
                  value: "alpha.orders.events"
                - name: protectedTopics
                  value: "alpha.secret.events"
                - name: ttlInSeconds
                  value: "60"
            scopes:
              - alpha-gateway
            """;

        ComponentTopologyEntry parsed = DaprYamlTopologyParser.ParseComponent(
            StrictTopologyYamlLoader.LoadText(pubsubWithExtraMetadata, FixtureSource, "alpha-pubsub.yaml"),
            FixtureSource,
            "alpha-pubsub.yaml",
            componentPathKey: "Alpha:PubSubPath");
        TopologyProjection mutated = baseline with
        {
            Components = baseline.Components.Select(c => c.Name == "alpha-pubsub" ? parsed : c).ToList(),
        };

        TopologyDriftComparisonResult diff = TopologyDriftComparer.Compare(expected, mutated);
        diff.IsMatch.ShouldBeFalse();
        AssertExactFinding(diff.UnapprovedFindings, FixtureSource, "alpha-pubsub", "allowedTopics", "", "alpha.orders.events");
        AssertExactFinding(diff.UnapprovedFindings, FixtureSource, "alpha-pubsub", "protectedTopics", "", "alpha.secret.events");
        AssertExactFinding(diff.UnapprovedFindings, FixtureSource, "alpha-pubsub", "providerOwnedMetadata.ttlInSeconds", "<absent>", "60");

        // 2. Malformed ACL operation omitting httpVerb must throw InvalidDataException.
        const string aclMissingHttpVerb = """
            apiVersion: dapr.io/v1alpha1
            kind: Configuration
            metadata:
              name: alpha-acl
            spec:
              accessControl:
                defaultAction: deny
                trustDomain: alpha-review.invalid
                policies:
                  - appId: alpha-api
                    defaultAction: deny
                    trustDomain: alpha-review.invalid
                    namespace: alpha-ns
                    operations:
                      - name: /v1/cmd
                        action: allow
            """;
        InvalidDataException aclEx = Should.Throw<InvalidDataException>(
            () => DaprYamlTopologyParser.ParseAccessControl(
                StrictTopologyYamlLoader.LoadText(aclMissingHttpVerb, FixtureSource, "alpha-acl.yaml"),
                FixtureSource,
                "alpha-gateway",
                "alpha-acl.yaml"));
        aclEx.Message.ShouldContain("httpVerb");
    }

    private static void AssertExactFinding(
        IReadOnlyList<TopologyDriftFinding> findings,
        string source,
        string resource,
        string field,
        string expected,
        string observed)
    {
        findings.ShouldContain(
            f => string.Equals(f.Source, source, StringComparison.Ordinal)
                && string.Equals(f.Resource, resource, StringComparison.Ordinal)
                && string.Equals(f.Field, field, StringComparison.Ordinal)
                && string.Equals(f.Expected, expected, StringComparison.Ordinal)
                && string.Equals(f.Observed, observed, StringComparison.Ordinal),
            $"Expected finding ({source}, {resource}, {field}, {expected}, {observed}) not found. Observed findings:{Environment.NewLine}"
            + string.Join(Environment.NewLine, findings.Select(static f => f.ToDiagnosticString())));
    }

    private static TopologyProjection CreateIndependentBaseline(string sourceName)
        => new(
            SourceName: sourceName,
            ProfileId: "alpha-synthetic-profile",
            Posture: new ConflictGuardPosture(
                ConflictGuardMode: "path-c1-trigger",
                GuardedInitRestorePosture: "state:authoritative-restore;reopenBeforeReplay:false",
                DaprRuntimeVersion: "1.19.3",
                DaprSdkVersion: "1.19.1",
                AspireAppHostSdkVersion: "17.0.1",
                AspireHostingDaprVersion: "17.0.0",
                QualifiedComponentVersions: new Dictionary<string, string>(StringComparer.Ordinal)
                {
                    ["state.postgresql"] = "v1",
                    ["pubsub.kafka"] = "v1",
                }),
            Workloads:
            [
                new WorkloadTopologyEntry(
                    ResourceName: "alpha-admin",
                    AppId: "alpha-admin",
                    ReceivingSidecarConfigName: "alpha-admin-acl",
                    ReceivingSidecarConfigFile: "alpha-admin-acl.yaml",
                    AclDefaultAction: "deny",
                    AclTrustDomain: "alpha-review.invalid",
                    AppHealthEnabled: true,
                    AppHealthPath: "/alive",
                    DaprHttpPort: null,
                    PlacementHostAddress: "127.0.0.1:6050",
                    SchedulerHostAddress: "127.0.0.1:6060",
                    ReferencedComponents: ["alpha-ops-store"],
                    MountedResourceFiles: ["alpha-ops-store.yaml", "alpha-resiliency.yaml"],
                    MountsIsolatedEmptyResourcesDirectory: false,
                    ReaderAndStoreBindings: new Dictionary<string, string>(StringComparer.Ordinal)
                    {
                        ["Alpha:AdminStore"] = "alpha-ops-store",
                    },
                    ComponentPathKeys: ["Alpha:OpsStorePath"],
                    PrincipalReferences: ["vault:alpha-admin-ro"]),
                new WorkloadTopologyEntry(
                    ResourceName: "alpha-gateway",
                    AppId: "alpha-gateway",
                    ReceivingSidecarConfigName: "alpha-acl",
                    ReceivingSidecarConfigFile: "alpha-acl.yaml",
                    AclDefaultAction: "deny",
                    AclTrustDomain: "alpha-review.invalid",
                    AppHealthEnabled: true,
                    AppHealthPath: "/alive",
                    DaprHttpPort: 3501,
                    PlacementHostAddress: "127.0.0.1:6050",
                    SchedulerHostAddress: "127.0.0.1:6060",
                    ReferencedComponents: ["alpha-actor-store", "alpha-ops-store", "alpha-pubsub"],
                    MountedResourceFiles: ["alpha-actor-store.yaml", "alpha-ops-store.yaml", "alpha-pubsub.yaml", "alpha-resiliency.yaml"],
                    MountsIsolatedEmptyResourcesDirectory: false,
                    ReaderAndStoreBindings: new Dictionary<string, string>(StringComparer.Ordinal)
                    {
                        ["Alpha:StatusStore"] = "alpha-ops-store",
                        ["Alpha:PubSub"] = "alpha-pubsub",
                    },
                    ComponentPathKeys: ["Alpha:ActorStorePath", "Alpha:OpsStorePath", "Alpha:PubSubPath"],
                    PrincipalReferences: ["vault:alpha-actor-dml", "workload:alpha-gateway"]),
            ],
            Components:
            [
                new ComponentTopologyEntry(
                    Name: "alpha-actor-store",
                    Type: "state.postgresql",
                    Version: "v1",
                    ComponentPathKey: "Alpha:ActorStorePath",
                    SourceFileName: "alpha-actor-store.yaml",
                    ActorStateStore: true,
                    KeyPrefix: "none",
                    PhysicalTarget: "pg-alpha:5432/actor",
                    PrincipalRef: "vault:alpha-actor-dml",
                    Scopes: ["alpha-gateway"],
                    EnableDeadLetter: null,
                    DeliveryDefaultAction: null,
                    PublishingScopes: new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal),
                    SubscriptionScopes: new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal),
                    ProviderOwnedMetadata: new Dictionary<string, string>(StringComparer.Ordinal)),
                new ComponentTopologyEntry(
                    Name: "alpha-ops-store",
                    Type: "state.postgresql",
                    Version: "v1",
                    ComponentPathKey: "Alpha:OpsStorePath",
                    SourceFileName: "alpha-ops-store.yaml",
                    ActorStateStore: false,
                    KeyPrefix: "none",
                    PhysicalTarget: "pg-alpha:5432/ops",
                    PrincipalRef: "vault:alpha-ops-dml",
                    Scopes: ["alpha-admin", "alpha-gateway"],
                    EnableDeadLetter: null,
                    DeliveryDefaultAction: null,
                    PublishingScopes: new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal),
                    SubscriptionScopes: new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal),
                    ProviderOwnedMetadata: new Dictionary<string, string>(StringComparer.Ordinal)),
                new ComponentTopologyEntry(
                    Name: "alpha-pubsub",
                    Type: "pubsub.kafka",
                    Version: "v1",
                    ComponentPathKey: "Alpha:PubSubPath",
                    SourceFileName: "alpha-pubsub.yaml",
                    ActorStateStore: null,
                    KeyPrefix: null,
                    PhysicalTarget: "kafka-alpha:9092",
                    PrincipalRef: "vault:alpha-kafka-mtls",
                    Scopes: ["alpha-gateway"],
                    EnableDeadLetter: true,
                    DeliveryDefaultAction: "deny",
                    PublishingScopes: new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal),
                    SubscriptionScopes: new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal),
                    ProviderOwnedMetadata: new Dictionary<string, string>(StringComparer.Ordinal)),
            ],
            AclRules:
            [
                new AclRuleTopologyEntry(
                    ReceiverAppId: "alpha-gateway",
                    ConfigurationName: "alpha-acl",
                    ReceiverDefaultAction: "deny",
                    ReceiverTrustDomain: "alpha-review.invalid",
                    CallerAppId: "alpha-api",
                    CallerDefaultAction: "deny",
                    CallerNamespace: "alpha-ns",
                    CallerTrustDomain: "alpha-review.invalid",
                    OperationPath: "/v1/cmd",
                    HttpVerb: "POST",
                    Action: "allow"),
            ],
            Subscriptions:
            [
                new SubscriptionTopologyEntry(
                    Name: "alpha-orders-sub",
                    PubSubName: "alpha-pubsub",
                    Topic: "alpha.orders.events",
                    Route: "/events/orders",
                    DeadLetterTopic: "deadletter.alpha.orders.events",
                    RawPayload: false,
                    Scopes: ["alpha-gateway"]),
            ],
            ResiliencyTargets:
            [
                new ResiliencyTargetTopologyEntry("app", "alpha-gateway", "default", "r1", "t1", "cb1", 10, "15s", "5s"),
                new ResiliencyTargetTopologyEntry("component", "alpha-actor-store", "default", "r1", "t1", "cb1", 10, "15s", "5s"),
                new ResiliencyTargetTopologyEntry("component", "alpha-ops-store", "default", "r1", "t1", "cb1", 10, "15s", "5s"),
                new ResiliencyTargetTopologyEntry("component", "alpha-pubsub", "inbound", "rIn", "tIn", null, -1, "60s", "30s"),
                new ResiliencyTargetTopologyEntry("component", "alpha-pubsub", "outbound", "rOut", "tOut", "cbOut", 5, "10s", "10s"),
            ],
            LaneStatuses:
            [
                new ProviderLaneStatus("alpha-synthetic", "state.postgresql+pubsub.kafka", "unit-fixture", LaneVerificationState.Verified, "Synthetic unit test baseline.", "5.8"),
            ],
            SourceFileDigests: new Dictionary<string, string>(StringComparer.Ordinal));
}
