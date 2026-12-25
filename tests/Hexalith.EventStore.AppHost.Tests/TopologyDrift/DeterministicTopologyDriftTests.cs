using System.Text.Json;

using Hexalith.EventStore.AppHost.Tests.Configuration;
using Hexalith.EventStore.Aspire;

namespace Hexalith.EventStore.AppHost.Tests.TopologyDrift;

/// <summary>
/// Story 5.8 (R6 / R9 / R15): deterministic cross-source parity tests comparing the live Aspire AppHost
/// run/publish models, closed Story 5.16/5.17 candidate contracts, module manifest, Dapr infrastructure
/// inventory, and read-only Platform composition descriptor with explicit non-widening bounded exceptions.
/// </summary>
[Collection(AspireEnvironmentMutationCollection.Name)]
public sealed class DeterministicTopologyDriftTests
{
    /// <summary>Exact publish discrepancies shared by the baseline and the separate Admin replay.</summary>
    internal static string[] ExpectedPublishGaps =>
        [
            "source=apphost-publish, resource=eventstore, field=aclDefaultAction, expected=deny, observed=allow",
            "source=apphost-publish, resource=eventstore-admin, field=adminProfile, expected=<null>, observed=Compatibility",
            "source=apphost-publish, resource=eventstore-admin, field=aclDefaultAction, expected=deny, observed=allow",
            "source=apphost-publish, resource=eventstore-admin-ui, field=workload, expected=<absent>, observed=eventstore-admin-ui",
            "source=apphost-publish, resource=sample, field=workload, expected=<absent>, observed=sample",
            "source=apphost-publish, resource=sample-api, field=workload, expected=<absent>, observed=sample-api",
            "source=apphost-publish, resource=sample-blazor-ui, field=workload, expected=<absent>, observed=sample-blazor-ui",
            "source=apphost-publish, resource=pubsub, field=scopes, expected=eventstore, observed=eventstore,eventstore-test-subscriber,example-subscriber,ops-monitor,works",
            "source=apphost-publish, resource=pubsub, field=deliveryDefaultAction, expected=deny, observed=dapr-unlisted-open",
            "source=apphost-publish, resource=pubsub, field=subscriptionScopes, expected=, observed=eventstore-test-subscriber=tenant-a.counter.events;example-subscriber=acme.inventory.events,acme.orders.events;ops-monitor=deadletter.acme.inventory.events,deadletter.acme.orders.events;sample=;works=work.events",
            "source=apphost-publish, resource=eventstore<-eventstore-admin:DELETE:/**, field=aclRule, expected=<absent>, observed=eventstore<-eventstore-admin:DELETE:/**",
            "source=apphost-publish, resource=eventstore<-eventstore-admin:GET:/**, field=aclRule, expected=<absent>, observed=eventstore<-eventstore-admin:GET:/**",
            "source=apphost-publish, resource=eventstore<-eventstore-admin:POST:/**, field=aclRule, expected=<absent>, observed=eventstore<-eventstore-admin:POST:/**",
            "source=apphost-publish, resource=eventstore<-eventstore-admin:PUT:/**, field=aclRule, expected=<absent>, observed=eventstore<-eventstore-admin:PUT:/**",
            "source=apphost-publish, resource=eventstore<-sample-api:POST:/api/v1/commands, field=aclRule, expected=<absent>, observed=eventstore<-sample-api:POST:/api/v1/commands",
            "source=apphost-publish, resource=eventstore<-sample-api:POST:/api/v1/queries, field=aclRule, expected=<absent>, observed=eventstore<-sample-api:POST:/api/v1/queries",
            "source=apphost-publish, resource=eventstore<-sample-blazor-ui:GET:/**, field=aclRule, expected=<absent>, observed=eventstore<-sample-blazor-ui:GET:/**",
            "source=apphost-publish, resource=eventstore<-sample-blazor-ui:POST:/**, field=aclRule, expected=<absent>, observed=eventstore<-sample-blazor-ui:POST:/**",
            "source=apphost-publish, resource=eventstore<-tenants-api:POST:/api/v1/commands, field=receiverDefaultAction, expected=deny, observed=allow",
            "source=apphost-publish, resource=eventstore<-tenants-api:POST:/api/v1/queries, field=receiverDefaultAction, expected=deny, observed=allow",
            "source=apphost-publish, resource=eventstore-admin<-eventstore-admin-ui:DELETE:/**, field=aclRule, expected=<absent>, observed=eventstore-admin<-eventstore-admin-ui:DELETE:/**",
            "source=apphost-publish, resource=eventstore-admin<-eventstore-admin-ui:GET:/**, field=aclRule, expected=<absent>, observed=eventstore-admin<-eventstore-admin-ui:GET:/**",
            "source=apphost-publish, resource=eventstore-admin<-eventstore-admin-ui:POST:/**, field=aclRule, expected=<absent>, observed=eventstore-admin<-eventstore-admin-ui:POST:/**",
            "source=apphost-publish, resource=eventstore-admin<-eventstore-admin-ui:PUT:/**, field=aclRule, expected=<absent>, observed=eventstore-admin<-eventstore-admin-ui:PUT:/**",
            "source=apphost-publish, resource=sample<-eventstore:POST:/**, field=aclRule, expected=<absent>, observed=sample<-eventstore:POST:/**",
        ];

    /// <summary>
    /// Verifies that the live AppHost run-mode topology matches the closed Story 5.16/5.17 candidate
    /// contract across every typed field, with all local-dev deltas bound to explicit non-widening exceptions
    /// and production runtime lanes explicitly reported as <see cref="LaneVerificationState.Unproven"/>.
    /// </summary>
    [Fact]
    public async Task AppHostRunMode_MatchesCandidateContractWithinApprovedBoundedExceptions()
    {
        TopologyProjection candidate = CandidateContractTopologyProjector.ProjectRepositoryContracts();
        TopologyProjection appHostRun = await AppHostTopologyProjector
            .ProjectRunModeAsync(includeTestSubscriber: false, TestContext.Current.CancellationToken)
            .ConfigureAwait(true);

        IReadOnlyList<BoundedTopologyException> approved = ApprovedTopologyExceptionCatalog.GetAppHostRunVsCandidateExceptions();
        TopologyDriftComparisonResult result = TopologyDriftComparer.Compare(candidate, appHostRun, approved, rejectPlaceholders: true);

        result.IsMatch.ShouldBeTrue(result.FormatUnapprovedReport());
        result.UnusedExceptions.ShouldBeEmpty(
            $"Stale bounded exceptions detected: {string.Join(", ", result.UnusedExceptions.Select(static e => e.ExceptionId))}");

        // Verify unexecuted hosted production/provider lanes report Unproven explicitly.
        ProviderLaneStatus prodLane = appHostRun.LaneStatuses.Single(static l => l.LaneId == "production-postgresql-kafka-v1");
        prodLane.State.ShouldBe(LaneVerificationState.Unproven);

        candidate.LaneStatuses.Single(static l => l.LaneId == "production-postgresql-kafka-v1").State.ShouldBe(LaneVerificationState.Unproven);
        candidate.LaneStatuses.Single(static l => l.LaneId == "deferred-cosmosdb").State.ShouldBe(LaneVerificationState.Unproven);
        candidate.LaneStatuses.Single(static l => l.LaneId == "deferred-rabbitmq").State.ShouldBe(LaneVerificationState.Unproven);
        candidate.LaneStatuses.Single(static l => l.LaneId == "deferred-servicebus").State.ShouldBe(LaneVerificationState.Unproven);

        // Verify every invocation-only sidecar mounts an isolated empty directory with zero YAML files.
        foreach (string appId in new[] { "eventstore-admin-ui", "sample", "sample-api", "sample-blazor-ui", "tenants-api" })
        {
            WorkloadTopologyEntry workload = appHostRun.Workloads.Single(w => w.AppId == appId);
            workload.MountsIsolatedEmptyResourcesDirectory.ShouldBeTrue($"Invocation-only sidecar '{appId}' must mount an empty resources dir.");
            workload.MountedResourceFiles.ShouldBeEmpty();
            workload.ReferencedComponents.ShouldBeEmpty();
        }
    }

    /// <summary>
    /// Verifies that enabling the opt-in dev test subscriber adds only the isolated
    /// <c>eventstore-test-subscriber</c> workload and <c>subscriber-proof-state</c> component (Redis DB 3,
    /// <c>keyPrefix=appid</c>) without mutating any core workload or store scope.
    /// </summary>
    [Fact]
    public async Task AppHostRunMode_WithTestSubscriber_IsolatesProofStateWithoutCoreBleed()
    {
        TopologyProjection withSubscriber = await AppHostTopologyProjector
            .ProjectRunModeAsync(includeTestSubscriber: true, TestContext.Current.CancellationToken)
            .ConfigureAwait(true);

        ComponentTopologyEntry proofState = withSubscriber.Components.Single(static c => c.Name == "subscriber-proof-state");
        proofState.Type.ShouldBe("state.redis");
        proofState.Version.ShouldBe("v1");
        proofState.ActorStateStore.ShouldBe(false);
        proofState.KeyPrefix.ShouldBe("appid");
        proofState.PhysicalTarget.ShouldBe("localhost:6379/db3");
        proofState.Scopes.ShouldBe(["eventstore-test-subscriber"]);

        WorkloadTopologyEntry subscriber = withSubscriber.Workloads.Single(static w => w.AppId == "eventstore-test-subscriber");
        subscriber.ReferencedComponents.ShouldBe(["pubsub", "subscriber-proof-state"]);
        subscriber.MountedResourceFiles.ShouldBe(["pubsub.yaml", "resiliency.yaml", "statestore-subscriber-proof.yaml"]);

        // Core actor statestore must remain strictly scoped to eventstore only.
        ComponentTopologyEntry actorStore = withSubscriber.Components.Single(static c => c.Name == "statestore");
        actorStore.Scopes.ShouldBe(["eventstore"]);
        actorStore.ActorStateStore.ShouldBe(true);
    }

    /// <summary>
    /// Verifies that AppHost publish mode excludes dev-only Tenants resources, stages only canonical
    /// isolated components (<c>operational-statestore</c>, <c>pubsub</c>, <c>statestore</c>), keeps
    /// invocation-only sidecars isolated with empty resource paths, and compares against the closed
    /// Story 5.16/5.17 candidate via <see cref="TopologyDriftComparer.Compare"/>: all non-widening
    /// publish deltas bind cleanly to <see cref="ApprovedTopologyExceptionCatalog.GetAppHostPublishVsCandidateExceptions"/>
    /// with zero unused exceptions, while pre-5.7 publish-overlay grant-widening gaps in frozen
    /// <c>DaprComponents/</c> remain explicitly unapproved until Story 5.7 strips them.
    /// </summary>
    [Fact]
    public async Task AppHostPublishMode_MatchesCanonicalCoreComponentsAndIsolatesInvocationOnlySidecars()
    {
        TopologyProjection candidate = CandidateContractTopologyProjector.ProjectRepositoryContracts();
        TopologyProjection publish = await AppHostTopologyProjector
            .ProjectPublishModeAsync(TestContext.Current.CancellationToken)
            .ConfigureAwait(true);

        IReadOnlyList<BoundedTopologyException> approvedPublish =
            ApprovedTopologyExceptionCatalog.GetAppHostPublishVsCandidateExceptions();
        TopologyDriftComparisonResult result = TopologyDriftComparer.Compare(
            candidate,
            publish,
            approvedPublish,
            rejectPlaceholders: true);

        result.UnusedExceptions.ShouldBeEmpty(
            $"Stale publish-mode bounded exceptions detected: {string.Join(", ", result.UnusedExceptions.Select(static e => e.ExceptionId))}");

        // Because `apphost-publish` is enforced as a production-source prefix in `IsStructuralProductionGrantWidening`,
        // pre-5.7 dev grant-widening deltas in frozen `src/Hexalith.EventStore.AppHost/DaprComponents/` and `Program.cs`
        // (allow-by-default ACLs, dev pubsub scopes, dev wildcard ACL rules, and dev sample/UI workloads) cannot be
        // exempted as production exceptions and must remain explicitly reported as unapproved until Story 5.7 closes them.
        string[] observedUnapproved = result.UnapprovedFindings
            .Select(static f => f.ToDiagnosticString())
            .Order(StringComparer.Ordinal)
            .ToArray();
        observedUnapproved.ShouldBe(ExpectedPublishGaps.Order(StringComparer.Ordinal).ToArray());

        foreach (string appId in new[] { "eventstore-admin-ui", "sample", "sample-api", "sample-blazor-ui" })
        {
            WorkloadTopologyEntry workload = publish.Workloads.Single(w => w.AppId == appId);
            workload.MountsIsolatedEmptyResourcesDirectory.ShouldBeTrue();
            workload.ReferencedComponents.ShouldBeEmpty();
        }

        publish.LaneStatuses.Single(static l => l.LaneId == "production-postgresql-kafka-v1")
            .State.ShouldBe(LaneVerificationState.Unproven);
    }

    /// <summary>
    /// Verifies the pinned release without waivers and requires the precise, still-unapproved
    /// difference from the working manifest. Retire this gap when Platform takes the new release.
    /// </summary>
    [Fact]
    public void PlatformDescriptor_MatchesPinnedRelease_AndReportsOnlyMissingMemoriesRead()
    {
        TopologyProjection repoManifest = PlatformDescriptorTopologyProjector.ProjectRepositoryModuleManifest();
        TopologyProjection platformDescriptor = PlatformDescriptorTopologyProjector.ProjectPlatformDescriptor();

        ProviderLaneStatus descriptorLane = platformDescriptor.LaneStatuses.Single(static l => l.LaneId == "platform-descriptor-read-only");
        if (descriptorLane.State == LaneVerificationState.Unproven)
        {
            // When submodule declaration is absent, it must explicitly report Unproven (never Verified).
            descriptorLane.Reason.ShouldContain(PlatformDescriptorTopologyProjector.PlatformDescriptorRelativePath);
            return;
        }

        descriptorLane.State.ShouldBe(LaneVerificationState.Verified);
        platformDescriptor.LaneStatuses.Single(static l => l.LaneId == "platform-hosted-runtime")
            .State.ShouldBe(LaneVerificationState.Unproven);

        // Platform imports released manifests. Bind both inputs, including configuration references
        // that are outside the projection, so an unrelated change cannot inherit this expectation.
        const string releasedDigest = "3ab802e96e18a7fa1160f4d7a2c6a13953e02eecad6c913f8c058881f069780a";
        string declaration = Path.Combine(RepositoryProjectPaths.GetRepositoryRoot(), PlatformDescriptorTopologyProjector.PlatformDescriptorRelativePath);
        using JsonDocument provenance = JsonDocument.Parse(File.ReadAllBytes(Path.Combine(Path.GetDirectoryName(declaration)!, "provenance.json")));
        JsonElement release = provenance.RootElement.GetProperty("eventstore");
        release.GetProperty("repository").GetString().ShouldBe("Hexalith.EventStore");
        release.GetProperty("version").GetString().ShouldBe("7.5.1");
        release.GetProperty("commit").GetString().ShouldBe("964bf9c0576b0918533f045e5fd0177106a284df");
        release.GetProperty("source").GetString().ShouldBe(PlatformDescriptorTopologyProjector.ModuleManifestRelativePath);
        release.GetProperty("sha256").GetString().ShouldBe(releasedDigest);
        platformDescriptor.SourceFileDigests[PlatformDescriptorTopologyProjector.PlatformDescriptorRelativePath].ShouldBe(releasedDigest);
        repoManifest.SourceFileDigests[PlatformDescriptorTopologyProjector.ModuleManifestRelativePath]
            .ShouldBe("cc81780f0d8343e67387ee916c824df08f9a7eb0c805cedb8accd9de6c26bb53");

        const string key = "eventstore<-memories:POST:/api/v1/streams/read/workload";
        TopologyDriftComparisonResult current = TopologyDriftComparer.Compare(repoManifest, platformDescriptor, rejectPlaceholders: true);
        current.MatchedExceptionFindings.ShouldBeEmpty();
        current.UnapprovedFindings.ShouldHaveSingleItem().ShouldBe(
            new TopologyDriftFinding("platform-descriptor", key, "aclRule", key, "<missing>"));

        // The released rules plus the one new, deny-by-default rule must reconstruct the owner manifest.
        var read = new AclRuleTopologyEntry(
            "eventstore", "manifest-interface", "deny", "manifest-logical", "memories",
            "deny", "manifest-logical", "manifest-logical", "/api/v1/streams/read/workload", "POST", "allow");
        read.RuleKey.ShouldBe(key);
        platformDescriptor.AclRules.ShouldNotContain(rule => rule.RuleKey == key);
        TopologyProjection candidate = platformDescriptor with { AclRules = [.. platformDescriptor.AclRules, read] };
        IReadOnlyList<BoundedTopologyException> approved = ApprovedTopologyExceptionCatalog.GetPlatformDescriptorVsManifestExceptions();
        approved.ShouldBeEmpty();
        TopologyDriftComparisonResult result = TopologyDriftComparer.Compare(repoManifest, candidate, approved, rejectPlaceholders: true);

        result.IsMatch.ShouldBeTrue(result.FormatUnapprovedReport());
        result.UnusedExceptions.ShouldBeEmpty(
            $"Stale Platform bounded exceptions detected: {string.Join(", ", result.UnusedExceptions.Select(static e => e.ExceptionId))}");
    }

    /// <summary>
    /// Verifies that an absent read-only Platform descriptor reports <see cref="LaneVerificationState.Unproven"/>
    /// explicitly rather than passing silently or throwing an unexpected skip.
    /// </summary>
    [Fact]
    public void PlatformDescriptor_WhenAbsent_ReportsExplicitUnprovenLane()
    {
        string missingPath = Path.Combine(Path.GetTempPath(), $"missing-platform-descriptor-{Guid.NewGuid():N}.json");
        TopologyProjection absent = PlatformDescriptorTopologyProjector.ProjectPlatformDescriptor(missingPath);

        ProviderLaneStatus lane = absent.LaneStatuses.Single(static l => l.LaneId == "platform-descriptor-read-only");
        lane.State.ShouldBe(LaneVerificationState.Unproven);
        lane.Reason.ShouldContain("not found", Case.Insensitive);
    }

    /// <summary>
    /// Verifies conflict-guard posture, guarded-init/restore posture, and bound runtime/SDK versions
    /// match the authoritative Dapr infrastructure inventory and module manifest.
    /// </summary>
    [Fact]
    public void ConflictGuardAndBoundVersions_MatchInventoryAndManifestRecoveryPosture()
    {
        TopologyProjection candidate = CandidateContractTopologyProjector.ProjectRepositoryContracts();

        candidate.Posture.DaprRuntimeVersion.ShouldBe("1.19.3");
        candidate.Posture.DaprSdkVersion.ShouldBe("1.19.1");
        candidate.Posture.AspireAppHostSdkVersion.ShouldBe("17.0.2");
        candidate.Posture.AspireHostingDaprVersion.ShouldBe("17.0.0-preview.1.261120-0454");
        candidate.Posture.ConflictGuardMode.ShouldBe("hexalith.eventstore.postgresql-state-stores.v1:path-c1-unqualified");
        candidate.Posture.GuardedInitRestorePosture.ShouldBe("state:authoritative-restore;events:rebuild-only;reopenBeforeReplay:false");
        candidate.Posture.QualifiedComponentVersions["state.postgresql"].ShouldBe("v1");
        candidate.Posture.QualifiedComponentVersions["pubsub.kafka"].ShouldBe("v1");
    }

    /// <summary>
    /// Verifies that every entry in <see cref="ApprovedTopologyExceptionCatalog"/> passes strict
    /// non-widening, non-wildcard, non-empty metadata validation.
    /// </summary>
    [Fact]
    public void ApprovedExceptionCatalog_PassesStrictNonWideningValidation()
    {
        List<BoundedTopologyException> all =
        [
            .. ApprovedTopologyExceptionCatalog.GetAppHostRunVsCandidateExceptions(),
            .. ApprovedTopologyExceptionCatalog.GetAppHostPublishVsCandidateExceptions(),
            .. ApprovedTopologyExceptionCatalog.GetPlatformDescriptorVsManifestExceptions(),
            .. ApprovedTopologyExceptionCatalog.GetLegacyDeployTemplatesVsCandidateExceptions(),
        ];

        IReadOnlyList<TopologyDriftFinding> violations = TopologyDriftComparer.ValidateExceptions(all);
        violations.ShouldBeEmpty(string.Join(Environment.NewLine, violations.Select(static v => v.ToDiagnosticString())));
    }

    /// <summary>
    /// Proves that <see cref="PlatformDescriptorTopologyProjector"/> rejects conflicting
    /// <c>recoveryClass</c> values across multiple <c>state</c> or <c>pubsub</c> entries rather than
    /// silently taking the last entry.
    /// </summary>
    [Fact]
    public void PlatformDescriptor_WithConflictingRecoveryClasses_ThrowsInvalidDataException()
    {
        DirectoryInfo scratch = Directory.CreateTempSubdirectory("hexalith-platform-conflict-");
        try
        {
            string descriptorPath = Path.Combine(scratch.FullName, "eventstore.json");
            File.WriteAllText(
                descriptorPath,
                """
                {
                  "modules": [
                    {
                      "identity": {
                        "moduleId": "eventstore",
                        "servers": [
                          { "id": "gateway", "appId": "eventstore", "resourceId": "eventstore" }
                        ]
                      },
                      "lifecycle": { "replay": { "reopenBeforeReplay": false } },
                      "runtime": {
                        "dapr": [
                          { "capability": "state", "configurationKey": "KeyA", "recoveryClass": "authoritative-restore" },
                          { "capability": "state", "configurationKey": "KeyB", "recoveryClass": "rebuild-only" },
                          { "capability": "pubsub", "configurationKey": "KeyC", "recoveryClass": "rebuild-only" }
                        ],
                        "extensions": [],
                        "subscriptions": []
                      },
                      "integration": { "secrets": [], "identityNeeds": [] }
                    }
                  ]
                }
                """);

            InvalidDataException ex = Should.Throw<InvalidDataException>(
                () => PlatformDescriptorTopologyProjector.ProjectPlatformDescriptor(descriptorPath));
            ex.Message.ShouldContain("runtime.dapr.state.recoveryClass");
        }
        finally
        {
            scratch.Delete(recursive: true);
        }
    }
}
