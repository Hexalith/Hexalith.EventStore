using Hexalith.EventStore.AppHost.Tests.Configuration;
using Hexalith.EventStore.Aspire;

using YamlDotNet.RepresentationModel;

namespace Hexalith.EventStore.AppHost.Tests.TopologyDrift;

/// <summary>Independent expectations for the invocation-only review and its legacy gaps.</summary>
[Collection(AspireEnvironmentMutationCollection.Name)]
public sealed class AdminActivityReplayTests
{
    /// <summary>Only two additional GETs are admissible. Neither inherits a database principal.</summary>
    [Fact]
    public void ReviewPreservesBaseAndSeparatesHumanAndWorkloadAuthority()
    {
        TopologyProjection original = CandidateContractTopologyProjector.ProjectRepositoryContracts();
        TopologyProjection review = AdminActivityReviewProjector.Project(original);
        WorkloadTopologyEntry legacy = original.Workloads.Single(static w => w.AppId == "eventstore-admin");
        legacy.ReaderAndStoreBindings["AdminServer:StateStoreName"].ShouldBe("operational-statestore");
        original.Components.Single(static c => c.Name == "operational-statestore").Scopes.ShouldBe(["eventstore", "eventstore-admin"]);
        original.AclRules.Count.ShouldBe(11);
        original.SourceFileDigests.Count.ShouldBe(4);

        review.ProfileId.ShouldBe("InvocationOnly");
        WorkloadTopologyEntry admin = review.Workloads.Single(static w => w.AppId == "eventstore-admin");
        admin.AdminProfile.ShouldBe("InvocationOnly");
        admin.HasOwnerEndpoint.ShouldBeFalse();
        admin.ReaderAndStoreBindings.ShouldBeEmpty();
        admin.ComponentPathKeys.ShouldBeEmpty();
        admin.ReferencedComponents.ShouldBeEmpty();
        admin.MountedResourceFiles.ShouldBeEmpty();
        admin.PrincipalReferences.ShouldBeEmpty();
        review.Components.Single(static c => c.Name == "operational-statestore").Scopes.ShouldBe(["eventstore"]);
        review.Components.ShouldNotContain(static c => c.Scopes.Contains("eventstore-admin"));
        review.Workloads.Single(static w => w.AppId == "eventstore").ReaderAndStoreBindings["EventStore:CommandStatus:StateStoreName"]
            .ShouldBe("operational-statestore");
        review.Subscriptions.ShouldBeEmpty();
        review.SourceFileDigests.Keys.ShouldContain("docs/architecture/candidates/eventstore-admin-activity.yaml");
        review.LaneStatuses.Single(static l => l.LaneId == "admin-activity-hosted").State.ShouldBe(LaneVerificationState.Unproven);

        TopologyDriftComparisonResult result = TopologyDriftComparer.Compare(ExpectedReview(), review);
        result.IsMatch.ShouldBeTrue(result.FormatUnapprovedReport());
        review.ResiliencyTargets.Select(static t => t.TargetKey).ShouldBe([
            "app:eventstore:default", "component:operational-statestore:default", "component:pubsub:inbound",
            "component:pubsub:outbound", "component:statestore:default", "component:tenants-statestore:default",
        ]);
    }

    private static TopologyProjection ExpectedReview()
    {
        AclRuleTopologyEntry[] rules =
        [
            Allow("eventstore", "tenants-api", "POST", "/api/v1/commands"),
            Allow("eventstore", "tenants-api", "POST", "/api/v1/queries"),
            Allow("eventstore", "tenants-api", "GET", "/ready"),
            Allow("eventstore", "tenants", "POST", "/api/v1/commands"),
            Allow("eventstore", "tenants", "POST", "/api/v1/commands/bound/workload"),
            Allow("tenants", "eventstore", "POST", "/process"),
            Allow("tenants", "eventstore", "POST", "/query"),
            Allow("tenants", "eventstore", "POST", "/replay-state"),
            Allow("tenants", "eventstore", "POST", "/project"),
            Allow("tenants", "eventstore", "POST", "/admin/operational-index-metadata"),
            Allow("tenants", "tenants", "GET", "/alive"),
            Allow("eventstore", "eventstore-admin", "GET", "/internal/admin/v1/streams/activity") with
            {
                AdminPolicy = new("human", "admin:streams:activity:read", null, 2000, 0, true),
            },
            Allow("eventstore", "eventstore-admin", "GET", "/internal/admin/v1/ready") with
            {
                AdminPolicy = new("workload", null, "admin:ready", 1000, 0, true),
            },
        ];
        const string Trust = "eventstore-review.invalid";
        const string Ops = "operational-statestore";
        const string Tenants = "tenants-statestore";
        const string OpsPath = "EventStore:OperationalStateStoreComponentPath";
        const string StatePath = "EventStore:StateStoreComponentPath";
        const string TenantPath = "Tenants:StateStoreComponentPath";
        const string BrokerPath = "EventStore:PubSubComponentPath";
        Dictionary<string, IReadOnlyList<string>> noGrants = new(StringComparer.Ordinal);
        Dictionary<string, string> empty = new(StringComparer.Ordinal);
        return new("review-oracle", "InvocationOnly",
            new("hexalith.eventstore.postgresql-state-stores.v1:path-c1-unqualified",
                "state:authoritative-restore;events:rebuild-only;reopenBeforeReplay:false",
                "1.19.3", "1.19.1", "17.0.2", "17.0.0-preview.1.261120-0454",
                new Dictionary<string, string> { ["state.postgresql"] = "v1", ["pubsub.kafka"] = "v1" }),
            [
                new("eventstore", "eventstore", "accesscontrol", "accesscontrol.yaml", "deny", Trust, true, "/alive",
                    3501, null, null, [Ops, "pubsub", "statestore"], [], false, new Dictionary<string, string>
                    {
                        ["EventStore:CommandStatus:StateStoreName"] = Ops,
                        ["EventStore:Projections:CheckpointStateStoreName"] = Ops,
                        ["EventStore:Projections:ReadModelStateStoreName"] = Ops,
                        ["EventStore:Publisher:PubSubName"] = "pubsub",
                    }, [OpsPath, BrokerPath, "EventStore:ResiliencyConfigPath", StatePath],
                    ["secret:" + "app-channel-token", "secret:" + "gateway-jwt-signing-key", "secret:" + "workload-issuer-client-secret", "workload:gateway-workload"]),
                new("eventstore-admin", "eventstore-admin", "accesscontrol-eventstore-admin", "accesscontrol.eventstore-admin.yaml",
                    "deny", Trust, true, "/alive", null, null, null, [], [], false, empty, [], [], "InvocationOnly"),
                new("tenants", "tenants", "accesscontrol-tenants", "accesscontrol.tenants.yaml", "deny", Trust,
                    true, "/alive", null, null, null, [Tenants], [], false, new Dictionary<string, string>
                    {
                        ["EventStore:Projections:ReadModelStateStoreName"] = Tenants,
                        ["EventStore:DataProtection:StateStoreName"] = Tenants,
                    }, [TenantPath], []),
            ],
            [
                Store("statestore", StatePath, "eventstore", true),
                Store(Ops, OpsPath, "eventstore", false),
                Store(Tenants, TenantPath, "tenants", false),
                new("pubsub", "pubsub.kafka", "v1", BrokerPath, "eventstore-invocation-delivery-policies.yaml",
                    null, null, "candidate-unbound-kafka:pubsub", "openbao-secret-ref:pubsub", ["eventstore"],
                    null, "deny", noGrants, noGrants, empty),
            ],
            rules, [],
            [
                DefaultTarget("app", "eventstore"), DefaultTarget("component", Ops),
                DefaultTarget("component", "statestore"), DefaultTarget("component", Tenants),
                new("component", "pubsub", "inbound", "pubsubRetryInbound", "subscriberTimeout", null, -1, "60s", "30s", "exponential"),
                new("component", "pubsub", "outbound", "pubsubRetryOutbound", "pubsubTimeout", "pubsubBreaker", 5, "10s", "10s",
                    "exponential", 1, "60s", "60s", "consecutiveFailures > 10"),
            ], [], empty);

        ComponentTopologyEntry Store(string name, string key, string owner, bool actor)
            => new(name, "state.postgresql", "v1", key, "eventstore-postgresql-state-stores.yaml", actor, "none",
                $"candidate-unbound-postgresql:{name}", $"openbao-secret-ref:{name}", [owner], null, null, noGrants, noGrants, empty);

        static ResiliencyTargetTopologyEntry DefaultTarget(string kind, string name)
            => new(kind, name, "default", "defaultRetry", "daprSidecar", "defaultBreaker", 10, "15s", "5s", "exponential",
                1, "60s", "60s", "consecutiveFailures > 5");

        static AclRuleTopologyEntry Allow(string receiver, string caller, string verb, string route)
            => new(receiver, receiver == "eventstore" ? "accesscontrol" : "accesscontrol-tenants",
                "deny", "eventstore-review.invalid", caller, "deny", "eventstore-review", "eventstore-review.invalid",
                route, verb, "allow");
    }

    /// <summary>Each same-route policy field must independently produce one exact finding.</summary>
    [Theory]
    [InlineData("principalType", "human", "workload")]
    [InlineData("permission", "admin:streams:activity:read", "admin:other")]
    [InlineData("operation", "<null>", "admin:ready")]
    [InlineData("deadlineMs", "2000", "3000")]
    [InlineData("retries", "0", "1")]
    [InlineData("requireAppChannel", "True", "False")]
    public void SameRouteAuthorityChangesAreReported(string field, string expected, string observed)
    {
        TopologyProjection baseline = ExpectedReview();
        AclRuleTopologyEntry activity = baseline.AclRules.Single(static r => r.AdminPolicy?.PrincipalType == "human");
        AdminOperationPolicy policy = activity.AdminPolicy!;
        AdminOperationPolicy changed = field switch
        {
            "principalType" => policy with { PrincipalType = observed },
            "permission" => policy with { Permission = observed },
            "operation" => policy with { Operation = observed },
            "deadlineMs" => policy with { DeadlineMs = 3000 },
            "retries" => policy with { Retries = 1 },
            _ => policy with { RequireAppChannel = false },
        };
        TopologyProjection mutated = baseline with
        {
            SourceName = "fixture",
            AclRules = [.. baseline.AclRules.Select(r => r == activity ? r with { AdminPolicy = changed } : r)],
        };
        TopologyDriftComparer.Compare(baseline, mutated).UnapprovedFindings.Single().ShouldBe(
            new TopologyDriftFinding("fixture", activity.RuleKey, field, expected, observed));
    }

    /// <summary>Inherited health cannot silently change alongside the Admin overlay.</summary>
    [Fact]
    public void ReviewOracleDetectsInheritedHealthChange()
    {
        TopologyProjection baseline = CandidateContractTopologyProjector.ProjectRepositoryContracts();
        TopologyProjection altered = baseline with
        {
            Workloads = [.. baseline.Workloads.Select(static w => w.AppId == "tenants" ? w with { AppHealthPath = "/other" } : w)],
        };
        TopologyProjection review = AdminActivityReviewProjector.Project(altered);
        TopologyDriftComparer.Compare(ExpectedReview(), review).UnapprovedFindings.Single().ShouldBe(
            new TopologyDriftFinding("candidate-5.18-review", "tenants", "appHealthPath", "/alive", "/other"));
    }

    /// <summary>Each mutation independently invalidates the closed review input.</summary>
    [Theory]
    [InlineData("phaseB", "enabled")]
    [InlineData("profile", "Compatibility")]
    [InlineData("handoff.hostedParity", "5.8")]
    [InlineData("state.scopes", "eventstore-admin")]
    [InlineData("state.removeBindings", "other")]
    [InlineData("state.adminDatabaseRoles", "reader")]
    [InlineData("state.adminDatabaseSecrets", "password-ref")]
    [InlineData("state.adminComponents", "statestore")]
    [InlineData("state.adminStateResiliencyTargets", "operational-statestore")]
    [InlineData("invocation.receiver", "eventstore-admin")]
    [InlineData("invocation.caller", "EventStore-Admin")]
    [InlineData("invocation.authority", "human")]
    [InlineData("invocation.defaultAction", "allow")]
    [InlineData("invocation.callerDefaultAction", "allow")]
    [InlineData("invocation.requireAppChannel", "false")]
    [InlineData("invocation.retries", "1")]
    [InlineData("invocation.operations.0.path", "/projections/changed")]
    [InlineData("invocation.operations.0.verb", "POST")]
    [InlineData("invocation.operations.0.permission", "admin:ready")]
    [InlineData("invocation.operations.0.deadlineMs", "1000")]
    [InlineData("invocation.operations.1.principalType", "human")]
    [InlineData("invocation.operations.1.operation", "admin:streams:activity:read")]
    [InlineData("invocation.operations.1.deadlineMs", "2000")]
    [InlineData("invocation.operations", "extra")]
    [InlineData("invocation.callbacks", "/domain-events")]
    public void MalformedDeltaFailsClosed(string path, string value)
    {
        YamlMappingNode delta = StrictTopologyYamlLoader.LoadFile(Path.Combine(RepositoryProjectPaths.GetRepositoryRoot(),
            "docs/architecture/candidates/eventstore-admin-activity.yaml"), "fixture", "review");
        ArgumentNullException.ThrowIfNull(path);
        string[] fields = path.Split('.');
        YamlNode parent = delta;
        foreach (string field in fields[..^1])
        {
            parent = int.TryParse(field, out int index) ? parent[index] : parent[field];
        }

        YamlMappingNode mapping = (YamlMappingNode)parent;
        if (mapping.Children.TryGetValue(fields[^1], out YamlNode? current) && current is YamlSequenceNode list)
        {
            list.Add(value);
        }
        else
        {
            mapping.Children[fields[^1]] = value;
        }

        TopologyProjection baseline = CandidateContractTopologyProjector.ProjectRepositoryContracts();
        InvalidDataException failure = Should.Throw<InvalidDataException>(() => AdminActivityReviewProjector.Apply(baseline, delta));
        failure.Message.ShouldStartWith("source=candidate-5.18-review, resource=eventstore-admin, field=");
    }

    /// <summary>Hosted gaps stay visible even when the legacy exception catalog is supplied.</summary>
    [Fact]
    public async Task LegacySourcesCannotWaiveReviewDifferences()
    {
        TopologyProjection review = AdminActivityReviewProjector.Project(CandidateContractTopologyProjector.ProjectRepositoryContracts());
        TopologyProjection run = await AppHostTopologyProjector.ProjectRunModeAsync(false, TestContext.Current.CancellationToken).ConfigureAwait(true);
        TopologyProjection publish = await AppHostTopologyProjector.ProjectPublishModeAsync(TestContext.Current.CancellationToken).ConfigureAwait(true);
        foreach (TopologyProjection model in new[] { run, publish })
        {
            WorkloadTopologyEntry admin = model.Workloads.Single(static w => w.AppId == "eventstore-admin");
            admin.AdminProfile.ShouldBe("Compatibility");
            admin.HasOwnerEndpoint.ShouldBe(model == run);
            VerifyAppHostGaps(model, model == run);
            Check(model, "eventstore-admin", "adminProfile", "InvocationOnly", "Compatibility");
            Check(model, "operational-statestore", "scopes", "eventstore", "eventstore,eventstore-admin");
        }

        TopologyProjection primary = DeployTemplateVariantProjector.ProjectVariantPair();
        TopologyDriftComparisonResult legacy = TopologyDriftComparer.Compare(
            CandidateContractTopologyProjector.ProjectRepositoryContracts(), primary,
            ApprovedTopologyExceptionCatalog.GetLegacyDeployTemplatesVsCandidateExceptions(), rejectPlaceholders: false);
        legacy.IsMatch.ShouldBeTrue(legacy.FormatUnapprovedReport());
        legacy.UnusedExceptions.ShouldBeEmpty();
        foreach (ComponentTopologyEntry state in DeployTemplateVariantProjector.ProjectStateStoreVariants())
        {
            foreach (ComponentTopologyEntry broker in DeployTemplateVariantProjector.ProjectPubSubVariants())
            {
                TopologyProjection deploy = DeployTemplateVariantProjector.ProjectVariantPair(state.SourceFileName!, broker.SourceFileName!);
                VerifyCompleteSet(ExpectedVariant(primary, state.Type, broker.Type), deploy);
                Check(deploy, "eventstore-admin", "referencedComponents", "", "statestore");
            }
        }

        TopologyProjection platform = PlatformDescriptorTopologyProjector.ProjectPlatformDescriptor();
        if (platform.ProfileId == "platform-descriptor-absent")
        {
            platform.LaneStatuses.ShouldAllBe(static lane => lane.State == LaneVerificationState.Unproven);
        }
        else
        {
            // Reconstruct the released 7.5.1 expectation independently of the exception catalog.
            // Require the complete new grant in the owner manifest and its absence on Platform.
            TopologyProjection manifest = PlatformDescriptorTopologyProjector.ProjectRepositoryModuleManifest();
            var read = new AclRuleTopologyEntry(
                "eventstore", "manifest-interface", "deny", "manifest-logical", "memories",
                "deny", "manifest-logical", "manifest-logical", "/api/v1/streams/read/workload", "POST", "allow");
            List<AclRuleTopologyEntry> releasedRules = [.. manifest.AclRules];
            releasedRules.Remove(read).ShouldBeTrue();
            platform.AclRules.ShouldNotContain(rule => rule.RuleKey == read.RuleKey);
            VerifyCompleteSet(manifest with
            {
                SourceName = "platform-descriptor",
                AclRules = releasedRules,
            }, platform);
        }

        Check(platform, "eventstore-admin", "workload", "eventstore-admin", "<missing>");
        platform.LaneStatuses.Single(static l => l.LaneId == "platform-hosted-runtime").State.ShouldBe(LaneVerificationState.Unproven);

        void VerifyCompleteSet(TopologyProjection reference, TopologyProjection actual)
        {
            TopologyDriftComparisonResult expected = TopologyDriftComparer.Compare(ExpectedReview(), reference);
            TopologyDriftComparisonResult observed = TopologyDriftComparer.Compare(review, actual);
            observed.MatchedExceptionFindings.ShouldBeEmpty();
            observed.UnapprovedFindings.ShouldBe(expected.UnapprovedFindings, ignoreOrder: true);
        }

        void VerifyAppHostGaps(TopologyProjection model, bool isRun)
        {
            // The existing baseline catalogs describe unchanged fields. Never apply them as waivers.
            IReadOnlyList<BoundedTopologyException> catalog = isRun
                ? ApprovedTopologyExceptionCatalog.GetAppHostRunVsCandidateExceptions()
                : ApprovedTopologyExceptionCatalog.GetAppHostPublishVsCandidateExceptions();
            List<string> expected = [.. catalog.Where(static e => e.Field != "adminProfile")
                .Select(static e => new TopologyDriftFinding(e.Source, e.Resource, e.Field, e.Expected, e.Observed).ToDiagnosticString())];
            if (!isRun)
            {
                expected.AddRange(DeterministicTopologyDriftTests.ExpectedPublishGaps.Where(static gap =>
                    gap != "source=apphost-publish, resource=eventstore-admin, field=adminProfile, expected=<null>, observed=Compatibility"));
            }

            Add("eventstore-admin", "adminProfile", "InvocationOnly", "Compatibility");
            Add("eventstore-admin", "readerAndStoreBindings.AdminServer:StateStoreName", "<absent>", "operational-statestore");
            Add("eventstore-admin", "componentPathKeys", "", "EventStore:OperationalStateStoreComponentPath");
            Add("eventstore-admin", "referencedComponents", "", "operational-statestore");
            Add("operational-statestore", "scopes", "eventstore", "eventstore,eventstore-admin");
            foreach (string route in new[] { "ready", "streams/activity" })
            {
                string key = $"eventstore<-eventstore-admin:GET:/internal/admin/v1/{route}";
                Add(key, "aclRule", key, "<missing>");
            }

            TopologyDriftComparisonResult observed = TopologyDriftComparer.Compare(review, model);
            observed.MatchedExceptionFindings.ShouldBeEmpty();
            observed.UnapprovedFindings.Select(static f => f.ToDiagnosticString()).Order(StringComparer.Ordinal)
                .ShouldBe(expected.Order(StringComparer.Ordinal));

            void Add(string resource, string field, string before, string after)
                => expected.Add(new TopologyDriftFinding(model.SourceName, resource, field, before, after).ToDiagnosticString());
        }

        void Check(TopologyProjection source, string resource, string field, string expected, string observed)
        {
            BoundedTopologyException waiver = new("fixture", "owner", "legacy", source.SourceName, resource, field, expected, observed, "5.7");
            TopologyDriftComparisonResult diff = TopologyDriftComparer.Compare(review, source, [waiver]);
            diff.MatchedExceptionFindings.ShouldBeEmpty();
            diff.UnapprovedFindings.ShouldContain(new TopologyDriftFinding(source.SourceName, resource, field, expected, observed));
        }
    }

    private static TopologyProjection ExpectedVariant(TopologyProjection primary, string storeType, string brokerType)
    {
        ComponentTopologyEntry store = primary.Components.Single(static c => c.Name == "statestore");
        ComponentTopologyEntry broker = primary.Components.Single(static c => c.Name == "pubsub");
        if (storeType == "state.azure.cosmosdb")
        {
            const string cosmosMasterKeyRef = "secretKeyRef:eventstore/statestore-cosmosdb/masterKey";
            store = store with
            {
                Type = storeType,
                SourceFileName = "statestore-cosmosdb.yaml",
                PhysicalTarget = "{env:COSMOSDB_URL}/{env:COSMOSDB_DATABASE}/{env:COSMOSDB_COLLECTION}",
                PrincipalRef = cosmosMasterKeyRef,
                ProviderOwnedMetadata = new Dictionary<string, string>
                {
                    ["url"] = "{env:COSMOSDB_URL}", ["database"] = "{env:COSMOSDB_DATABASE}",
                    ["collection"] = "{env:COSMOSDB_COLLECTION}", ["masterKey"] = cosmosMasterKeyRef,
                },
            };
        }

        if (brokerType != "pubsub.kafka")
        {
            bool rabbit = brokerType == "pubsub.rabbitmq";
            string connection = rabbit
                ? "secretKeyRef:eventstore/pubsub-rabbitmq/connectionString"
                : "secretKeyRef:eventstore/pubsub-servicebus/connectionString";
            Dictionary<string, string> metadata = new() { ["connectionString"] = connection };
            if (rabbit)
            {
                metadata.Add("deletedWhenUnused", "false");
                metadata.Add("durable", "true");
            }

            broker = broker with
            {
                Type = rabbit ? "pubsub.rabbitmq" : "pubsub.azure.servicebus.topics",
                SourceFileName = rabbit ? "pubsub-rabbitmq.yaml" : "pubsub-servicebus.yaml",
                PhysicalTarget = connection,
                PrincipalRef = connection,
                ProviderOwnedMetadata = metadata,
            };
        }

        return primary with
        {
            Components = [broker, store],
            Workloads = [.. primary.Workloads.Select(w => w.AppId switch
            {
                "eventstore" => w with { PrincipalReferences = [.. new[] { store.PrincipalRef, broker.PrincipalRef }.Order(StringComparer.Ordinal)] },
                "eventstore-admin" => w with { PrincipalReferences = [store.PrincipalRef] },
                _ => w,
            })],
            Posture = primary.Posture with
            {
                ConflictGuardMode = $"deploy-template-unqualified:{store.Type}",
                QualifiedComponentVersions = new Dictionary<string, string> { [store.Type] = "v1", [broker.Type] = "v1" },
            },
        };
    }
}
