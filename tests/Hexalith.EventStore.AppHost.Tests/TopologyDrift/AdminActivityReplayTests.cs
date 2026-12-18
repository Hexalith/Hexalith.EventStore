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
        TopologyDriftComparisonResult result = TopologyDriftComparer.Compare(review with { AclRules = rules }, review);
        result.IsMatch.ShouldBeTrue(result.FormatUnapprovedReport());
        review.ResiliencyTargets.Select(static t => t.TargetKey).ShouldBe([
            "app:eventstore:default", "component:operational-statestore:default", "component:pubsub:inbound",
            "component:pubsub:outbound", "component:statestore:default", "component:tenants-statestore:default",
        ]);

        static AclRuleTopologyEntry Allow(string receiver, string caller, string verb, string route)
            => new(receiver, receiver == "eventstore" ? "accesscontrol" : "accesscontrol-tenants",
                "deny", "eventstore-review.invalid", caller, "deny", "eventstore-review", "eventstore-review.invalid",
                route, verb, "allow");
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
            Check(model, "eventstore-admin", "adminProfile", "InvocationOnly", "Compatibility");
            Check(model, "operational-statestore", "scopes", "eventstore", "eventstore,eventstore-admin");
        }

        foreach (ComponentTopologyEntry state in DeployTemplateVariantProjector.ProjectStateStoreVariants())
        {
            foreach (ComponentTopologyEntry broker in DeployTemplateVariantProjector.ProjectPubSubVariants())
            {
                TopologyProjection deploy = DeployTemplateVariantProjector.ProjectVariantPair(state.SourceFileName!, broker.SourceFileName!);
                Check(deploy, "eventstore-admin", "referencedComponents", "", "statestore");
            }
        }

        TopologyProjection platform = PlatformDescriptorTopologyProjector.ProjectPlatformDescriptor();
        Check(platform, "eventstore-admin", "workload", "eventstore-admin", "<missing>");
        platform.LaneStatuses.Single(static l => l.LaneId == "platform-hosted-runtime").State.ShouldBe(LaneVerificationState.Unproven);

        void Check(TopologyProjection source, string resource, string field, string expected, string observed)
        {
            BoundedTopologyException waiver = new("fixture", "owner", "legacy", source.SourceName, resource, field, expected, observed, "5.7");
            TopologyDriftComparisonResult diff = TopologyDriftComparer.Compare(review, source, [waiver]);
            diff.MatchedExceptionFindings.ShouldBeEmpty();
            diff.UnapprovedFindings.ShouldContain(new TopologyDriftFinding(source.SourceName, resource, field, expected, observed));
        }
    }
}
