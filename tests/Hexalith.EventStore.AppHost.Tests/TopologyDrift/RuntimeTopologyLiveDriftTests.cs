using System.Net;
using System.Text;
using System.Text.Json;

using Hexalith.EventStore.AppHost.Tests.Configuration;

namespace Hexalith.EventStore.AppHost.Tests.TopologyDrift;

/// <summary>
/// Story 5.8 (R9 / R14 / R15): live local <c>daprd</c> runtime topology drift and allowed-vs-denied
/// workload enforcement tests verifying effective CLI args, runtime version <c>1.19.3</c>,
/// <c>/v1.0/metadata</c> components/subscriptions, <c>/alive</c> health probing across all three
/// receivers, resiliency load, AppHost-derived negative mutated-topology drift detection, persisted
/// Redis DB 0–3 end-states, ACL/channel-token/caller/tenant denial enforcement, pub/sub callback
/// and dead-letter delivery, absent-credential rejection, and sanitized live evidence sealing.
/// </summary>
[Collection(AspireEnvironmentMutationCollection.Name)]
public sealed class RuntimeTopologyLiveDriftTests
{
    /// <summary>
    /// Verifies that missing local <c>daprd</c> or unreachable Redis <c>127.0.0.1:6379</c> fails
    /// explicitly with <see cref="LaneVerificationState.Unproven"/> naming the missing prerequisite
    /// (never skipping or passing into false closure).
    /// </summary>
    [Fact]
    public void MissingLocalRuntimePrerequisites_FailExplicitlyAsUnproven()
    {
        string missingBinary = Path.Combine(Path.GetTempPath(), $"missing-daprd-{Guid.NewGuid():N}");
        (_, ProviderLaneStatus missingBinStatus) = LiveDaprTopologyHarness.CheckPrerequisites(overrideDaprdPath: missingBinary);
        missingBinStatus.State.ShouldBe(LaneVerificationState.Unproven);
        missingBinStatus.Reason.ShouldContain("daprd", Case.Insensitive);

        InvalidOperationException binEx = Should.Throw<InvalidOperationException>(
            () => LiveDaprTopologyHarness.RequirePrerequisites(overrideDaprdPath: missingBinary));
        binEx.Message.ShouldContain("Unproven");
        binEx.Message.ShouldContain("daprd", Case.Insensitive);

        int closedPort = LiveDaprTopologyHarness.AllocateDistinctPorts(1)[0];
        string? existingDaprd = LiveDaprTopologyHarness.ResolveDaprdExecutable();
        if (existingDaprd is not null)
        {
            (_, ProviderLaneStatus missingRedisStatus) = LiveDaprTopologyHarness.CheckPrerequisites(
                overrideDaprdPath: existingDaprd,
                redisPort: closedPort);
            missingRedisStatus.State.ShouldBe(LaneVerificationState.Unproven);
            missingRedisStatus.Reason.ShouldContain("Redis", Case.Insensitive);

            InvalidOperationException redisEx = Should.Throw<InvalidOperationException>(
                () => LiveDaprTopologyHarness.RequirePrerequisites(overrideDaprdPath: existingDaprd, redisPort: closedPort));
            redisEx.Message.ShouldContain("Unproven");
            redisEx.Message.ShouldContain("Redis", Case.Insensitive);
        }
    }

    /// <summary>
    /// Launches real <c>daprd</c> sidecars on valid staged AppHost directories, compares live observations
    /// against expected baselines derived from <see cref="AppHostTopologyProjector"/>, proves active
    /// <c>/alive</c> health probing on <c>eventstore</c>, <c>eventstore-admin</c>, and <c>tenants</c>,
    /// and feeds real <see cref="LiveSidecarObservation"/> records into
    /// <see cref="TopologyDriftEvidenceEmitter.BuildAndSanitize"/> asserting sealed SHA-256 JSON with zero leaks.
    /// </summary>
    [Fact]
    public async Task LiveDaprd_ValidStagedAppHostDirectories_MatchCanonicalProjectionHealthAndResiliency()
    {
        string daprdPath = LiveDaprTopologyHarness.RequirePrerequisites();
        LiveDaprTopologyHarness.ReadDaprdCliVersion(daprdPath).ShouldBe(LiveDaprTopologyHarness.ExpectedDaprRuntimeVersion);

        TopologyProjection appHostRun = await AppHostTopologyProjector
            .ProjectRunModeAsync(includeTestSubscriber: false, TestContext.Current.CancellationToken)
            .ConfigureAwait(true);

        string daprComponentsRoot = LiveDaprTopologyHarness.GetAppHostDaprComponentsRoot();
        string runNs = $"drift-valid-{Guid.NewGuid():N}"[..24];
        using DaprResourceDirectory staged = DaprResourceDirectory.Create(
            DaprComponentPathResolver.ResolveCanonicalPath(daprComponentsRoot, "statestore.yaml", "eventstore", "EventStore:StateStoreComponentPath"),
            DaprComponentPathResolver.ResolveCanonicalPath(daprComponentsRoot, "operational-statestore.yaml", "eventstore", "EventStore:OperationalStateStoreComponentPath"),
            DaprComponentPathResolver.ResolveCanonicalPath(daprComponentsRoot, "pubsub.yaml", "eventstore", "EventStore:PubSubComponentPath"),
            DaprComponentPathResolver.ResolveCanonicalPath(daprComponentsRoot, "resiliency.yaml", "eventstore", "EventStore:ResiliencyConfigPath"),
            tenantsStateStoreSource: DaprComponentPathResolver.ResolveCanonicalPath(daprComponentsRoot, "statestore-tenants.yaml", "tenants", "Tenants:StateStoreComponentPath"));

        int[] probePorts = LiveDaprTopologyHarness.AllocateDistinctPorts(3);
        using ProbeStreamSet streams = new();
        string topic = streams.Reserve("alpha.counter.events");
        SubscriptionTopologyEntry expectedSub = new(
            Name: $"pubsub:{topic}",
            PubSubName: "pubsub",
            Topic: topic,
            Route: "/domain-events",
            DeadLetterTopic: streams.Reserve("deadletter.alpha.counter.events"),
            RawPayload: false,
            Scopes: ["eventstore"]);

        await using TopologyProbeHttpEndpoint eventStoreProbeApp = new(probePorts[0], subscriptions: [expectedSub]);
        await using TopologyProbeHttpEndpoint adminProbeApp = new(probePorts[1]);
        await using TopologyProbeHttpEndpoint tenantsProbeApp = new(probePorts[2]);

        // 1. eventstore sidecar with staged components + resiliency + /alive health + subscription discovery.
        await using LiveDaprSidecarHandle eventStoreSidecar = await LiveDaprTopologyHarness.StartSidecarAsync(
            daprdPath,
            appId: "eventstore",
            resourcesPaths:
            [
                Path.GetDirectoryName(staged.StateStorePath)!,
                Path.GetDirectoryName(staged.OperationalStateStorePath!)!,
                Path.GetDirectoryName(staged.PubSubPath!)!,
                staged.ResiliencyResourcesPath!,
            ],
            namespaceName: runNs,
            configPath: Path.Combine(daprComponentsRoot, "accesscontrol.yaml"),
            appPort: probePorts[0],
            enableAppHealthCheck: true,
            appHealthCheckPath: "/alive",
            cancellationToken: TestContext.Current.CancellationToken).ConfigureAwait(true);

        LiveSidecarObservation esObs = await eventStoreSidecar
            .ObserveAsync(eventStoreProbeApp, TestContext.Current.CancellationToken, expectedSubscriptions: 1)
            .ConfigureAwait(true);

        esObs.AppHealthEndpointVerified.ShouldBeTrue("Live eventstore daprd must probe /alive and report healthy.");
        eventStoreProbeApp.AliveProbeCount.ShouldBeGreaterThan(0);

        TopologyProjection expectedEsLive = DeriveExpectedLiveProjection(appHostRun, "eventstore", eventStoreSidecar.HttpPort, [expectedSub]);
        TopologyDriftComparisonResult esDiff = TopologyDriftComparer.Compare(
            expectedEsLive,
            LiveDaprTopologyHarness.ProjectLiveObservation("live-valid-eventstore", esObs));
        esDiff.IsMatch.ShouldBeTrue(esDiff.FormatUnapprovedReport());

        // 2. eventstore-admin sidecar: operational-statestore + resiliency + /alive health ONLY.
        await using LiveDaprSidecarHandle adminSidecar = await LiveDaprTopologyHarness.StartSidecarAsync(
            daprdPath,
            appId: "eventstore-admin",
            resourcesPaths:
            [
                Path.GetDirectoryName(staged.OperationalStateStorePath!)!,
                staged.ResiliencyResourcesPath!,
            ],
            namespaceName: runNs,
            configPath: Path.Combine(daprComponentsRoot, "accesscontrol.eventstore-admin.yaml"),
            appPort: probePorts[1],
            enableAppHealthCheck: true,
            appHealthCheckPath: "/alive",
            cancellationToken: TestContext.Current.CancellationToken).ConfigureAwait(true);

        LiveSidecarObservation adminObs = await adminSidecar
            .ObserveAsync(adminProbeApp, TestContext.Current.CancellationToken)
            .ConfigureAwait(true);
        adminObs.AppHealthEndpointVerified.ShouldBeTrue("Live eventstore-admin daprd must probe /alive and report healthy.");
        adminProbeApp.AliveProbeCount.ShouldBeGreaterThan(0);

        TopologyProjection expectedAdminLive = DeriveExpectedLiveProjection(appHostRun, "eventstore-admin", adminSidecar.HttpPort);
        TopologyDriftComparisonResult adminDiff = TopologyDriftComparer.Compare(
            expectedAdminLive,
            LiveDaprTopologyHarness.ProjectLiveObservation("live-valid-admin", adminObs));
        adminDiff.IsMatch.ShouldBeTrue(adminDiff.FormatUnapprovedReport());

        // 3. tenants sidecar: tenants-statestore + resiliency + /alive health ONLY.
        await using LiveDaprSidecarHandle tenantsSidecar = await LiveDaprTopologyHarness.StartSidecarAsync(
            daprdPath,
            appId: "tenants",
            resourcesPaths:
            [
                Path.GetDirectoryName(staged.TenantsStateStorePath!)!,
                staged.ResiliencyResourcesPath!,
            ],
            namespaceName: runNs,
            configPath: Path.Combine(daprComponentsRoot, "accesscontrol.tenants.yaml"),
            appPort: probePorts[2],
            enableAppHealthCheck: true,
            appHealthCheckPath: "/alive",
            cancellationToken: TestContext.Current.CancellationToken).ConfigureAwait(true);

        LiveSidecarObservation tenantsObs = await tenantsSidecar
            .ObserveAsync(tenantsProbeApp, TestContext.Current.CancellationToken)
            .ConfigureAwait(true);
        tenantsObs.AppHealthEndpointVerified.ShouldBeTrue("Live tenants daprd must probe /alive and report healthy.");
        tenantsProbeApp.AliveProbeCount.ShouldBeGreaterThan(0);

        TopologyProjection expectedTenantsLive = DeriveExpectedLiveProjection(appHostRun, "tenants", tenantsSidecar.HttpPort);
        TopologyDriftComparisonResult tenantsDiff = TopologyDriftComparer.Compare(
            expectedTenantsLive,
            LiveDaprTopologyHarness.ProjectLiveObservation("live-valid-tenants", tenantsObs));
        tenantsDiff.IsMatch.ShouldBeTrue(tenantsDiff.FormatUnapprovedReport());

        // 4. Isolated invocation-only sidecar (sample): EmptyResourcesPath -> ZERO components, ZERO resiliency.
        await using LiveDaprSidecarHandle sampleSidecar = await LiveDaprTopologyHarness.StartSidecarAsync(
            daprdPath,
            appId: "sample",
            resourcesPaths: [staged.EmptyResourcesPath],
            namespaceName: runNs,
            configPath: Path.Combine(daprComponentsRoot, "accesscontrol.sample.yaml"),
            enableAppHealthCheck: true,
            appHealthCheckPath: "/alive",
            cancellationToken: TestContext.Current.CancellationToken).ConfigureAwait(true);

        LiveSidecarObservation sampleObs = await sampleSidecar
            .ObserveAsync(cancellationToken: TestContext.Current.CancellationToken)
            .ConfigureAwait(true);

        TopologyProjection expectedSampleLive = DeriveExpectedLiveProjection(appHostRun, "sample", sampleSidecar.HttpPort);
        TopologyDriftComparisonResult sampleDiff = TopologyDriftComparer.Compare(
            expectedSampleLive,
            LiveDaprTopologyHarness.ProjectLiveObservation("live-valid-sample", sampleObs));
        sampleDiff.IsMatch.ShouldBeTrue(sampleDiff.FormatUnapprovedReport());

        // 5. Feed real LiveSidecarObservations through sanitized SHA-256 evidence emitter.
        TopologyProjection liveEvidenceProjection = appHostRun with
        {
            LaneStatuses =
            [
                .. appHostRun.LaneStatuses,
                new ProviderLaneStatus("direct-projection-runtime", "Direct", "actor-and-signalr",
                    LaneVerificationState.Unproven, "The AppHost gateway model has no override away from Direct. Gateway startup and actor and SignalR delivery were not observed.", "5.7"),
                new ProviderLaneStatus(
                    LaneId: "local-live-daprd-runtime",
                    Provider: "state.redis+pubsub.redis",
                    Scope: "local-live-runtime",
                    State: LaneVerificationState.Verified,
                    Reason: "Live daprd 1.19.3 metadata, components, subscriptions, /alive probes, and resiliency verified.",
                    OwnerStory: "5.8"),
                new ProviderLaneStatus(
                    LaneId: "mtls-sentry-spiffe-acl",
                    Provider: "dapr-sentry-mtls",
                    Scope: "mtls-spiffe-caller-allow",
                    State: LaneVerificationState.Unproven,
                    Reason: "Self-hosted local daprd runs without Sentry mTLS; SPIFFE caller-allow verification remains owned by Story 5.7.",
                    OwnerStory: "5.7"),
            ],
        };

        TopologyProjection baseline = CandidateContractTopologyProjector.ProjectRepositoryContracts();
        TopologyProjection review = AdminActivityReviewProjector.Project(baseline);
        TopologyProjection publish = await AppHostTopologyProjector.ProjectPublishModeAsync(TestContext.Current.CancellationToken).ConfigureAwait(true);
        TopologyProjection platform = PlatformDescriptorTopologyProjector.ProjectPlatformDescriptor();
        TopologyProjection[] variants = [
            DeployTemplateVariantProjector.ProjectVariantPair(),
            DeployTemplateVariantProjector.ProjectVariantPair("statestore-cosmosdb.yaml", "pubsub-rabbitmq.yaml", "deploy-cosmosdb-rabbitmq"),
            DeployTemplateVariantProjector.ProjectVariantPair("statestore-postgresql.yaml", "pubsub-servicebus.yaml", "deploy-postgresql-servicebus"),
        ];
        TopologyProjection[] comparisons = [appHostRun, publish, platform, .. variants];
        // Report discrepancies as-is. The review delta cannot inherit legacy waivers.
        TopologyDriftComparisonResult[] gaps = [.. comparisons.Select(source => TopologyDriftComparer.Compare(review, source))];

        (TopologyDriftEvidenceDocument evidenceDoc, string evidenceJson) = TopologyDriftEvidenceEmitter.BuildAndSanitize(
            modelId: "hexalith-eventstore-story-5.8-live",
            daprRuntimeVersion: esObs.RuntimeVersion,
            projections: [liveEvidenceProjection, baseline, review, publish, platform, .. variants],
            comparisonResults: [esDiff, adminDiff, tenantsDiff, sampleDiff, .. gaps],
            liveObservations: [esObs, adminObs, tenantsObs, sampleObs],
            knownTenantIds: ["alpha", "tenant-a", "acme"]);

        evidenceDoc.ContentSha256.Length.ShouldBe(64);
        evidenceDoc.ContentSha256.ShouldBe(TopologyDriftEvidenceEmitter.ComputeContentSha256(evidenceDoc));
        evidenceDoc.LiveObservations.Count.ShouldBe(4);
        evidenceDoc.LaneStatuses.ShouldContain(static l => l.LaneId == "mtls-sentry-spiffe-acl" && l.State == LaneVerificationState.Unproven);
        TopologyEvidenceSanitizer.AssertZeroSensitiveLeaks(evidenceJson, ["alpha", "tenant-a", "acme"]);
        evidenceDoc.NormalizedMappings.Count.ShouldBe(8);
        evidenceDoc.LaneStatuses.ShouldContain(static l => l.LaneId == "admin-activity-hosted" && l.State == LaneVerificationState.Unproven);
        _ = TopologyDriftEvidenceEmitter.TryWriteOptInEvidence(evidenceDoc, evidenceJson);
    }

    /// <summary>
    /// Launches real <c>daprd</c> sidecars on mutated staged directories (missing YAML, unexpected extra
    /// component, wrong health/config flags) and proves our drift comparator catches every mutation
    /// against expected baselines derived from <see cref="AppHostTopologyProjector"/> even when
    /// <c>daprd</c> starts cleanly.
    /// </summary>
    [Fact]
    public async Task LiveDaprd_NegativeMutatedTopologies_FailDriftEvenWhenSidecarStarts()
    {
        string daprdPath = LiveDaprTopologyHarness.RequirePrerequisites();
        TopologyProjection appHostRun = await AppHostTopologyProjector
            .ProjectRunModeAsync(includeTestSubscriber: false, TestContext.Current.CancellationToken)
            .ConfigureAwait(true);

        string daprComponentsRoot = LiveDaprTopologyHarness.GetAppHostDaprComponentsRoot();
        string runNs = $"drift-neg-{Guid.NewGuid():N}"[..24];
        DirectoryInfo scratch = Directory.CreateTempSubdirectory("hexalith-drift-mutated-");

        try
        {
            using DaprResourceDirectory staged = DaprResourceDirectory.Create(
                DaprComponentPathResolver.ResolveCanonicalPath(daprComponentsRoot, "statestore.yaml", "eventstore", "EventStore:StateStoreComponentPath"),
                DaprComponentPathResolver.ResolveCanonicalPath(daprComponentsRoot, "operational-statestore.yaml", "eventstore", "EventStore:OperationalStateStoreComponentPath"),
                DaprComponentPathResolver.ResolveCanonicalPath(daprComponentsRoot, "pubsub.yaml", "eventstore", "EventStore:PubSubComponentPath"),
                DaprComponentPathResolver.ResolveCanonicalPath(daprComponentsRoot, "resiliency.yaml", "eventstore", "EventStore:ResiliencyConfigPath"),
                tenantsStateStoreSource: DaprComponentPathResolver.ResolveCanonicalPath(daprComponentsRoot, "statestore-tenants.yaml", "tenants", "Tenants:StateStoreComponentPath"));

            // Mutation A: missing operational-statestore YAML (daprd still starts cleanly!).
            await using (LiveDaprSidecarHandle missingStoreSidecar = await LiveDaprTopologyHarness.StartSidecarAsync(
                daprdPath,
                appId: "eventstore",
                resourcesPaths:
                [
                    Path.GetDirectoryName(staged.StateStorePath)!,
                    Path.GetDirectoryName(staged.PubSubPath!)!,
                    staged.ResiliencyResourcesPath!,
                ],
                namespaceName: runNs,
                configPath: Path.Combine(daprComponentsRoot, "accesscontrol.yaml"),
                enableAppHealthCheck: true,
                appHealthCheckPath: "/alive",
                cancellationToken: TestContext.Current.CancellationToken).ConfigureAwait(true))
            {
                LiveSidecarObservation obs = await missingStoreSidecar
                    .ObserveAsync(cancellationToken: TestContext.Current.CancellationToken)
                    .ConfigureAwait(true);
                TopologyProjection observedProj = LiveDaprTopologyHarness.ProjectLiveObservation("live-mutated-missing-yaml", obs);
                TopologyProjection expectedEventStore = DeriveExpectedLiveProjection(appHostRun, "eventstore", missingStoreSidecar.HttpPort);
                TopologyDriftComparisonResult diff = TopologyDriftComparer.Compare(expectedEventStore, observedProj);
                diff.UnapprovedFindings.ShouldNotContain(static f => f.Field == "daprHttpPort");

                diff.IsMatch.ShouldBeFalse();
                diff.UnapprovedFindings.ShouldContain(static f =>
                    f.Source == "live-mutated-missing-yaml"
                    && f.Resource == "operational-statestore"
                    && f.Field == "component"
                    && f.Expected == "operational-statestore"
                    && f.Observed == "<missing>");
            }

            // Mutation B: unexpected extra component mounted on eventstore-admin (daprd still starts cleanly!).
            DirectoryInfo rogueDir = scratch.CreateSubdirectory("rogue-component");
            File.WriteAllText(
                Path.Combine(rogueDir.FullName, "rogue-statestore.yaml"),
                """
                apiVersion: dapr.io/v1alpha1
                kind: Component
                metadata:
                  name: rogue-statestore
                spec:
                  type: state.redis
                  version: v1
                  metadata:
                    - name: redisHost
                      value: "localhost:6379"
                    - name: redisPassword
                      value: ""
                    - name: redisDB
                      value: "4"
                scopes:
                  - eventstore-admin
                """);

            await using (LiveDaprSidecarHandle rogueAdminSidecar = await LiveDaprTopologyHarness.StartSidecarAsync(
                daprdPath,
                appId: "eventstore-admin",
                resourcesPaths:
                [
                    Path.GetDirectoryName(staged.OperationalStateStorePath!)!,
                    staged.ResiliencyResourcesPath!,
                    rogueDir.FullName,
                ],
                namespaceName: runNs,
                configPath: Path.Combine(daprComponentsRoot, "accesscontrol.eventstore-admin.yaml"),
                enableAppHealthCheck: true,
                appHealthCheckPath: "/alive",
                cancellationToken: TestContext.Current.CancellationToken).ConfigureAwait(true))
            {
                LiveSidecarObservation obs = await rogueAdminSidecar
                    .ObserveAsync(cancellationToken: TestContext.Current.CancellationToken)
                    .ConfigureAwait(true);
                TopologyProjection observedProj = LiveDaprTopologyHarness.ProjectLiveObservation("live-mutated-extra-component", obs);
                TopologyProjection expectedAdmin = DeriveExpectedLiveProjection(appHostRun, "eventstore-admin", rogueAdminSidecar.HttpPort);
                TopologyDriftComparisonResult diff = TopologyDriftComparer.Compare(expectedAdmin, observedProj);
                diff.UnapprovedFindings.ShouldNotContain(static f => f.Field == "daprHttpPort");

                diff.IsMatch.ShouldBeFalse();
                diff.UnapprovedFindings.ShouldContain(static f =>
                    f.Source == "live-mutated-extra-component"
                    && f.Resource == "rogue-statestore"
                    && f.Field == "component"
                    && f.Expected == "<absent>"
                    && f.Observed == "rogue-statestore");
            }

            // Same filename and all the same CLI options, different receiving policy.
            string redirected = Path.Combine(scratch.FullName, "accesscontrol.tenants.yaml");
            File.Copy(Path.Combine(daprComponentsRoot, "accesscontrol.sample.yaml"), redirected);
            await using (LiveDaprSidecarHandle redirectedSidecar = await LiveDaprTopologyHarness.StartSidecarAsync(
                daprdPath, "tenants", [Path.GetDirectoryName(staged.TenantsStateStorePath!)!, staged.ResiliencyResourcesPath!],
                runNs, redirected, enableAppHealthCheck: true, appHealthCheckPath: "/alive",
                cancellationToken: TestContext.Current.CancellationToken).ConfigureAwait(true))
            {
                LiveSidecarObservation obs = await redirectedSidecar.ObserveAsync(cancellationToken: TestContext.Current.CancellationToken).ConfigureAwait(true);
                TopologyProjection actual = LiveDaprTopologyHarness.ProjectLiveObservation("live-redirected-policy", obs);
                TopologyProjection expected = DeriveExpectedLiveProjection(appHostRun, "tenants", redirectedSidecar.HttpPort);
                TopologyDriftComparer.Compare(expected, actual).UnapprovedFindings.Single().ShouldBe(new TopologyDriftFinding(
                    "live-redirected-policy", "tenants", "receivingPolicySha256",
                    appHostRun.SourceFileDigests["src/Hexalith.EventStore.AppHost/DaprComponents/accesscontrol.tenants.yaml"],
                    appHostRun.SourceFileDigests["src/Hexalith.EventStore.AppHost/DaprComponents/accesscontrol.sample.yaml"]));
            }

            // Same filename and all the same CLI options, replacement resiliency.yaml with altered retries.
            DirectoryInfo alteredResiliencyDir = scratch.CreateSubdirectory("altered-resiliency");
            string alteredResiliencyPath = Path.Combine(alteredResiliencyDir.FullName, "resiliency.yaml");
            string originalResiliencyText = File.ReadAllText(Path.Combine(daprComponentsRoot, "resiliency.yaml"));
            string alteredResiliencyText = originalResiliencyText.Replace("maxRetries: 3", "maxRetries: 9", StringComparison.Ordinal);
            alteredResiliencyText.ShouldNotBe(originalResiliencyText);
            File.WriteAllText(alteredResiliencyPath, alteredResiliencyText, Encoding.UTF8);
            await using (LiveDaprSidecarHandle alteredResiliencySidecar = await LiveDaprTopologyHarness.StartSidecarAsync(
                daprdPath, "tenants", [Path.GetDirectoryName(staged.TenantsStateStorePath!)!, alteredResiliencyDir.FullName],
                runNs, Path.Combine(daprComponentsRoot, "accesscontrol.tenants.yaml"),
                enableAppHealthCheck: true, appHealthCheckPath: "/alive",
                cancellationToken: TestContext.Current.CancellationToken).ConfigureAwait(true))
            {
                LiveSidecarObservation obs = await alteredResiliencySidecar.ObserveAsync(cancellationToken: TestContext.Current.CancellationToken).ConfigureAwait(true);
                obs.ResiliencyLoaded.ShouldBeTrue();
                TopologyProjection actual = LiveDaprTopologyHarness.ProjectLiveObservation("live-mutated-resiliency", obs);
                TopologyProjection expected = DeriveExpectedLiveProjection(appHostRun, "tenants", alteredResiliencySidecar.HttpPort);
                TopologyDriftComparer.Compare(expected, actual).UnapprovedFindings.Single().ShouldBe(new TopologyDriftFinding(
                    "live-mutated-resiliency", "tenants", "resiliencyPolicySha256",
                    appHostRun.SourceFileDigests["src/Hexalith.EventStore.AppHost/DaprComponents/resiliency.yaml"],
                    StrictTopologyYamlLoader.ComputeFileSha256Hex(alteredResiliencyPath)));
            }

            // Mutation C: wrong health path & wrong config file & missing resiliency on tenants (daprd still starts cleanly!).
            await using (LiveDaprSidecarHandle wrongConfigSidecar = await LiveDaprTopologyHarness.StartSidecarAsync(
                daprdPath,
                appId: "tenants",
                resourcesPaths: [Path.GetDirectoryName(staged.TenantsStateStorePath!)!],
                namespaceName: runNs,
                configPath: Path.Combine(daprComponentsRoot, "accesscontrol.sample.yaml"),
                enableAppHealthCheck: true,
                appHealthCheckPath: "/wrong-health",
                cancellationToken: TestContext.Current.CancellationToken).ConfigureAwait(true))
            {
                LiveSidecarObservation obs = await wrongConfigSidecar
                    .ObserveAsync(cancellationToken: TestContext.Current.CancellationToken)
                    .ConfigureAwait(true);
                TopologyProjection observedProj = LiveDaprTopologyHarness.ProjectLiveObservation("live-mutated-wrong-config", obs);
                TopologyProjection expectedTenants = DeriveExpectedLiveProjection(appHostRun, "tenants", wrongConfigSidecar.HttpPort);
                TopologyDriftComparisonResult diff = TopologyDriftComparer.Compare(expectedTenants, observedProj);
                diff.UnapprovedFindings.ShouldNotContain(static f => f.Field == "daprHttpPort");

                diff.IsMatch.ShouldBeFalse();
                diff.UnapprovedFindings.ShouldContain(static f =>
                    f.Source == "live-mutated-wrong-config"
                    && f.Resource == "tenants"
                    && f.Field == "appHealthPath"
                    && f.Expected == "/alive"
                    && f.Observed == "/wrong-health");
                diff.UnapprovedFindings.ShouldContain(static f =>
                    f.Source == "live-mutated-wrong-config"
                    && f.Resource == "tenants"
                    && f.Field == "receivingSidecarConfigFile"
                    && f.Expected == "accesscontrol.tenants.yaml"
                    && f.Observed == "accesscontrol.sample.yaml");
                diff.UnapprovedFindings.ShouldContain(static f =>
                    f.Source == "live-mutated-wrong-config"
                    && f.Resource == "sidecar:tenants:loaded"
                    && f.Field == "resiliencyTarget"
                    && f.Expected == "sidecar:tenants:loaded"
                    && f.Observed == "<missing>");
            }
        }
        finally
        {
            if (scratch.Exists)
            {
                scratch.Delete(recursive: true);
            }
        }
    }

    /// <summary>
    /// Proves live allowed vs denied state-store operations across Redis DB 0–3 (actor <c>statestore</c>,
    /// shared <c>operational-statestore</c>, isolated <c>tenants-statestore</c>, isolated
    /// <c>subscriber-proof-state</c>, empty-dir <c>sample</c>) plus <c>DAPR_API_TOKEN</c> absent-credential
    /// denial, asserting persisted Redis end-states directly.
    /// </summary>
    [Fact]
    public async Task LiveDaprd_AllowedVsDeniedStateStoresAndAbsentCredential_VerifyPersistedRedisEndState()
    {
        string daprdPath = LiveDaprTopologyHarness.RequirePrerequisites();
        string daprComponentsRoot = LiveDaprTopologyHarness.GetAppHostDaprComponentsRoot();
        string runId = Guid.NewGuid().ToString("N")[..12];
        string runNs = $"drift-state-{runId}";
        string keyPrefix = $"drift58:{runId}:";

        using DaprResourceDirectory staged = DaprResourceDirectory.Create(
            DaprComponentPathResolver.ResolveCanonicalPath(daprComponentsRoot, "statestore.yaml", "eventstore", "EventStore:StateStoreComponentPath"),
            DaprComponentPathResolver.ResolveCanonicalPath(daprComponentsRoot, "operational-statestore.yaml", "eventstore", "EventStore:OperationalStateStoreComponentPath"),
            DaprComponentPathResolver.ResolveCanonicalPath(daprComponentsRoot, "pubsub.yaml", "eventstore", "EventStore:PubSubComponentPath"),
            DaprComponentPathResolver.ResolveCanonicalPath(daprComponentsRoot, "resiliency.yaml", "eventstore", "EventStore:ResiliencyConfigPath"),
            tenantsStateStoreSource: DaprComponentPathResolver.ResolveCanonicalPath(daprComponentsRoot, "statestore-tenants.yaml", "tenants", "Tenants:StateStoreComponentPath"),
            subscriberProofStateSource: DaprComponentPathResolver.ResolveCanonicalPath(daprComponentsRoot, "statestore-subscriber-proof.yaml", "eventstore-test-subscriber", "TestSubscriber:StateStoreComponentPath"));

        using RedisDirectProbeClient redis = new();
        using HttpClient http = new() { Timeout = TimeSpan.FromSeconds(5) };

        try
        {
            string requiredSidecarToken = $"sidecar-token-{runId}";
            await using LiveDaprSidecarHandle eventStoreSidecar = await LiveDaprTopologyHarness.StartSidecarAsync(
                daprdPath,
                appId: "eventstore",
                resourcesPaths:
                [
                    Path.GetDirectoryName(staged.StateStorePath)!,
                    Path.GetDirectoryName(staged.OperationalStateStorePath!)!,
                    staged.ResiliencyResourcesPath!,
                ],
                namespaceName: runNs,
                daprApiToken: requiredSidecarToken,
                cancellationToken: TestContext.Current.CancellationToken).ConfigureAwait(true);

            // Mount the denied files as well. Only component scopes can hide them from this sidecar.
            await using LiveDaprSidecarHandle adminSidecar = await LiveDaprTopologyHarness.StartSidecarAsync(
                daprdPath,
                appId: "eventstore-admin",
                resourcesPaths:
                [
                    Path.GetDirectoryName(staged.StateStorePath)!,
                    Path.GetDirectoryName(staged.TenantsStateStorePath!)!,
                    Path.GetDirectoryName(staged.OperationalStateStorePath!)!,
                    staged.ResiliencyResourcesPath!,
                ],
                namespaceName: runNs,
                cancellationToken: TestContext.Current.CancellationToken).ConfigureAwait(true);

            await using LiveDaprSidecarHandle tenantsSidecar = await LiveDaprTopologyHarness.StartSidecarAsync(
                daprdPath,
                appId: "tenants",
                resourcesPaths:
                [
                    Path.GetDirectoryName(staged.TenantsStateStorePath!)!,
                    Path.GetDirectoryName(staged.OperationalStateStorePath!)!,
                    staged.ResiliencyResourcesPath!,
                ],
                namespaceName: runNs,
                cancellationToken: TestContext.Current.CancellationToken).ConfigureAwait(true);

            await using LiveDaprSidecarHandle subscriberSidecar = await LiveDaprTopologyHarness.StartSidecarAsync(
                daprdPath,
                appId: "eventstore-test-subscriber",
                resourcesPaths:
                [
                    Path.GetDirectoryName(staged.SubscriberProofStatePath!)!,
                    staged.ResiliencyResourcesPath!,
                ],
                namespaceName: runNs,
                cancellationToken: TestContext.Current.CancellationToken).ConfigureAwait(true);

            await using LiveDaprSidecarHandle sampleSidecar = await LiveDaprTopologyHarness.StartSidecarAsync(
                daprdPath,
                appId: "sample",
                resourcesPaths: [staged.EmptyResourcesPath],
                namespaceName: runNs,
                cancellationToken: TestContext.Current.CancellationToken).ConfigureAwait(true);

            SortedDictionary<string, string> outcomes = new(StringComparer.Ordinal);
            LiveSidecarObservation[] stateObservations = await Task.WhenAll(new[]
            {
                eventStoreSidecar, adminSidecar, tenantsSidecar, subscriberSidecar, sampleSidecar,
            }.Select(static sidecar => sidecar.ObserveAsync(cancellationToken: TestContext.Current.CancellationToken))).ConfigureAwait(true);
            stateObservations[0].LoadedComponents.Keys.Order(StringComparer.Ordinal).ShouldBe(["operational-statestore", "statestore"]);
            stateObservations[1].LoadedComponents.Keys.ShouldBe(["operational-statestore"]);
            stateObservations[2].LoadedComponents.Keys.ShouldBe(["tenants-statestore"]);
            stateObservations[3].LoadedComponents.Keys.ShouldBe(["subscriber-proof-state"]);
            stateObservations[4].LoadedComponents.ShouldBeEmpty();
            stateObservations[1].InputDigests["statestore.yaml"].ShouldBe(stateObservations[0].InputDigests["statestore.yaml"]);
            stateObservations[1].InputDigests["statestore-tenants.yaml"].ShouldBe(stateObservations[2].InputDigests["statestore-tenants.yaml"]);
            stateObservations[1].InputDigests["operational-statestore.yaml"].ShouldBe(stateObservations[0].InputDigests["operational-statestore.yaml"]);
            stateObservations[2].InputDigests["operational-statestore.yaml"].ShouldBe(stateObservations[0].InputDigests["operational-statestore.yaml"]);

            // 1. Absent DAPR_API_TOKEN credential on eventstore sidecar -> HTTP 401 and ZERO Redis DB 0 write!
            string unauthKey = keyPrefix + "unauth-db0";
            using (HttpResponseMessage unauthResp = await PostStateAsync(http, eventStoreSidecar.HttpEndpoint, "statestore", unauthKey, "blocked", daprApiToken: null)
                .ConfigureAwait(true))
            {
                unauthResp.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
                outcomes["eventstore.statestore.write.missingCredential"] = unauthResp.StatusCode.ToString();
            }

            redis.KeyExists(0, unauthKey).ShouldBeFalse("Absent DAPR_API_TOKEN must persist zero state to Redis DB 0.");

            // 2. Allowed writes: DB 0 (statestore), DB 1 (operational-statestore), DB 2 (tenants-statestore), DB 3 (subscriber-proof-state).
            string actorKey = keyPrefix + "actor-db0";
            using (HttpResponseMessage actorResp = await PostStateAsync(http, eventStoreSidecar.HttpEndpoint, "statestore", actorKey, "actor-ok", requiredSidecarToken)
                .ConfigureAwait(true))
            {
                actorResp.IsSuccessStatusCode.ShouldBeTrue();
            }

            redis.ReadDaprStateValue(0, actorKey).ShouldBe("\"actor-ok\"");
            redis.KeyExists(1, actorKey).ShouldBeFalse();
            redis.KeyExists(2, actorKey).ShouldBeFalse();
            redis.KeyExists(3, actorKey).ShouldBeFalse();

            string opsKey = keyPrefix + "ops-db1";
            using (HttpResponseMessage opsResp = await PostStateAsync(http, eventStoreSidecar.HttpEndpoint, "operational-statestore", opsKey, "ops-shared", requiredSidecarToken)
                .ConfigureAwait(true))
            {
                opsResp.IsSuccessStatusCode.ShouldBeTrue();
            }

            redis.ReadDaprStateValue(1, opsKey).ShouldBe("\"ops-shared\"");
            redis.KeyExists(0, opsKey).ShouldBeFalse();

            string adminReadOps = await http.GetStringAsync($"{adminSidecar.HttpEndpoint}/v1.0/state/operational-statestore/{opsKey}", TestContext.Current.CancellationToken)
                .ConfigureAwait(true);
            adminReadOps.ShouldBe("\"ops-shared\"");

            string tenantsKey = keyPrefix + "tenants-db2";
            using (HttpResponseMessage tenantsResp = await PostStateAsync(http, tenantsSidecar.HttpEndpoint, "tenants-statestore", tenantsKey, "tenants-ok")
                .ConfigureAwait(true))
            {
                tenantsResp.IsSuccessStatusCode.ShouldBeTrue();
            }

            redis.ReadDaprStateValue(2, tenantsKey).ShouldBe("\"tenants-ok\"");
            redis.KeyExists(0, tenantsKey).ShouldBeFalse();
            redis.KeyExists(1, tenantsKey).ShouldBeFalse();

            string proofKey = keyPrefix + "proof-db3";
            using (HttpResponseMessage proofResp = await PostStateAsync(http, subscriberSidecar.HttpEndpoint, "subscriber-proof-state", proofKey, "proof-ok")
                .ConfigureAwait(true))
            {
                proofResp.IsSuccessStatusCode.ShouldBeTrue();
            }

            redis.ReadDaprStateValue(3, $"eventstore-test-subscriber||{proofKey}").ShouldBe("\"proof-ok\"");
            redis.KeyExists(0, proofKey).ShouldBeFalse();
            redis.KeyExists(1, proofKey).ShouldBeFalse();

            foreach ((LiveDaprSidecarHandle sidecar, string store, string key, string expected) in new[]
            {
                (eventStoreSidecar, "statestore", actorKey, "actor-ok"),
                (eventStoreSidecar, "operational-statestore", opsKey, "ops-shared"),
                (tenantsSidecar, "tenants-statestore", tenantsKey, "tenants-ok"),
                (subscriberSidecar, "subscriber-proof-state", proofKey, "proof-ok"),
            })
            {
                using HttpRequestMessage read = new(HttpMethod.Get, $"{sidecar.HttpEndpoint}/v1.0/state/{store}/{key}");
                if (sidecar.DaprApiToken is not null)
                {
                    read.Headers.Add("dapr-api-token", sidecar.DaprApiToken);
                }

                using HttpResponseMessage response = await http.SendAsync(read, TestContext.Current.CancellationToken).ConfigureAwait(true);
                response.StatusCode.ShouldBe(HttpStatusCode.OK);
                outcomes[$"{sidecar.AppId}.{store}.read"] = response.StatusCode.ToString();
                JsonSerializer.Deserialize<string>(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken).ConfigureAwait(true)).ShouldBe(expected);
            }

            foreach ((LiveDaprSidecarHandle sidecar, string store, string key) in new[]
            {
                (adminSidecar, "statestore", actorKey),
                (adminSidecar, "tenants-statestore", tenantsKey),
                (tenantsSidecar, "operational-statestore", opsKey),
                (sampleSidecar, "statestore", actorKey),
                (eventStoreSidecar, "operational-statestore", opsKey), // missing token
            })
            {
                using HttpResponseMessage denied = await http.GetAsync($"{sidecar.HttpEndpoint}/v1.0/state/{store}/{key}", TestContext.Current.CancellationToken).ConfigureAwait(true);
                outcomes[$"{sidecar.AppId}.{store}.read.denied"] = await AssertStateDenialAsync(denied, sidecar).ConfigureAwait(true);
            }

            redis.ReadDaprStateValue(1, opsKey).ShouldBe("\"ops-shared\"");

            // 3. Denied cross-store & isolated-sidecar writes -> sidecar error + ZERO Redis persistence!
            string adminDeniedActorKey = keyPrefix + "admin-denied-db0";
            using (HttpResponseMessage adminToActor = await PostStateAsync(http, adminSidecar.HttpEndpoint, "statestore", adminDeniedActorKey, "hack").ConfigureAwait(true))
            {
                outcomes[$"{adminSidecar.AppId}.statestore.write.denied"] = await AssertStateDenialAsync(adminToActor, adminSidecar).ConfigureAwait(true);
            }

            redis.KeyExists(0, adminDeniedActorKey).ShouldBeFalse();

            string adminDeniedTenantsKey = keyPrefix + "admin-denied-db2";
            using (HttpResponseMessage adminToTenants = await PostStateAsync(http, adminSidecar.HttpEndpoint, "tenants-statestore", adminDeniedTenantsKey, "hack").ConfigureAwait(true))
            {
                outcomes[$"{adminSidecar.AppId}.tenants-statestore.write.denied"] = await AssertStateDenialAsync(adminToTenants, adminSidecar).ConfigureAwait(true);
            }

            redis.KeyExists(2, adminDeniedTenantsKey).ShouldBeFalse();

            string tenantsDeniedOpsKey = keyPrefix + "tenants-denied-db1";
            using (HttpResponseMessage tenantsToOps = await PostStateAsync(http, tenantsSidecar.HttpEndpoint, "operational-statestore", tenantsDeniedOpsKey, "hack").ConfigureAwait(true))
            {
                outcomes[$"{tenantsSidecar.AppId}.operational-statestore.write.denied"] = await AssertStateDenialAsync(tenantsToOps, tenantsSidecar).ConfigureAwait(true);
            }

            redis.KeyExists(1, tenantsDeniedOpsKey).ShouldBeFalse();

            string sampleDeniedKey = keyPrefix + "sample-denied";
            using (HttpResponseMessage sampleToState = await PostStateAsync(http, sampleSidecar.HttpEndpoint, "statestore", sampleDeniedKey, "hack").ConfigureAwait(true))
            {
                outcomes[$"{sampleSidecar.AppId}.statestore.write.denied"] = await AssertStateDenialAsync(sampleToState, sampleSidecar).ConfigureAwait(true);
            }

            redis.KeyExists(0, sampleDeniedKey).ShouldBeFalse();
            redis.KeyExists(1, sampleDeniedKey).ShouldBeFalse();
            redis.KeyExists(2, sampleDeniedKey).ShouldBeFalse();
            string[] ownerKeys = [actorKey, opsKey, tenantsKey, $"eventstore-test-subscriber||{proofKey}"];
            for (int db = 0; db < ownerKeys.Length; db++)
            {
                string[] persisted = [.. redis.FindKeys(db, keyPrefix + "*"), .. redis.FindKeys(db, $"eventstore-test-subscriber||{keyPrefix}*")];
                persisted.ShouldBe([ownerKeys[db]]);
                outcomes[$"redis.db{db}.ownerWrites"] = persisted.Length.ToString(System.Globalization.CultureInfo.InvariantCulture);
            }

            outcomes["eventstore-admin.operational-statestore.sharedRead"] = (adminReadOps == "\"ops-shared\"").ToString();
            EmitProbe("state", stateObservations, outcomes, [requiredSidecarToken]);
        }
        finally
        {
            for (int db = 0; db <= 3; db++)
            {
                foreach (string key in redis.FindKeys(db, keyPrefix + "*").Concat(redis.FindKeys(db, $"eventstore-test-subscriber||{keyPrefix}*")))
                {
                    redis.DeleteKey(db, key);
                }
            }
        }
    }

    /// <summary>
    /// Proves live allowed vs denied service invocation under a strict <c>defaultAction: deny</c>
    /// Dapr ACL matching Story 5.17 exact tuples (Phase A) plus self-hosted <c>APP_API_TOKEN</c>,
    /// operation, caller-app-ID, and tenant guards (local application checks), asserting exact denial responses,
    /// zero protected downstream receiver deliveries or Redis writes on every denied call, and
    /// explicit <see cref="LaneVerificationState.Unproven"/> recording for <c>mtls-sentry-spiffe-acl</c>.
    /// </summary>
    [Fact]
    public async Task LiveDaprd_AllowedVsDeniedInvocationAclAndChannelTenantGuards_VerifyZeroProtectedWrites()
    {
        string daprdPath = LiveDaprTopologyHarness.RequirePrerequisites();
        string daprComponentsRoot = LiveDaprTopologyHarness.GetAppHostDaprComponentsRoot();
        string runId = Guid.NewGuid().ToString("N")[..10];
        string runNs = $"acl{runId}";
        string eventStoreAppId = $"eventstore-{runId}";
        string adminAppId = $"eventstore-admin-{runId}";
        string tenantsApiAppId = $"tenants-api-{runId}";
        string tenantsAppId = $"tenants-{runId}";
        string keyPrefix = $"drift58-acl:{runId}:";
        string channelToken = $"chan-{runId}";
        const string AllowedTenant = "tenant-allowed";

        DirectoryInfo scratch = Directory.CreateTempSubdirectory("hexalith-drift-acl-");
        using DaprResourceDirectory staged = DaprResourceDirectory.Create(
            DaprComponentPathResolver.ResolveCanonicalPath(daprComponentsRoot, "statestore.yaml", "eventstore", "EventStore:StateStoreComponentPath"),
            DaprComponentPathResolver.ResolveCanonicalPath(daprComponentsRoot, "operational-statestore.yaml", "eventstore", "EventStore:OperationalStateStoreComponentPath"),
            DaprComponentPathResolver.ResolveCanonicalPath(daprComponentsRoot, "pubsub.yaml", "eventstore", "EventStore:PubSubComponentPath"),
            DaprComponentPathResolver.ResolveCanonicalPath(daprComponentsRoot, "resiliency.yaml", "eventstore", "EventStore:ResiliencyConfigPath"));

        using RedisDirectProbeClient redis = new();
        using HttpClient http = new() { Timeout = TimeSpan.FromSeconds(10) };

        try
        {
            string eventStoreAclPath = LiveDaprTopologyHarness.WriteStrictDenyAclConfiguration(
                scratch.FullName,
                "accesscontrol.yaml",
                "accesscontrol",
                runNs,
                $$$"""

                      - appId: {{{tenantsApiAppId}}}
                        defaultAction: deny
                        trustDomain: "public"
                        namespace: "{NS}"
                        operations:
                          - name: /api/v1/commands
                            httpVerb: ['POST']
                            action: allow
                          - name: /api/v1/queries
                            httpVerb: ['POST']
                            action: allow
                          - name: /ready
                            httpVerb: ['GET']
                            action: allow
                      - appId: {{{tenantsAppId}}}
                        defaultAction: deny
                        trustDomain: "public"
                        namespace: "{NS}"
                        operations:
                          - name: /api/v1/commands
                            httpVerb: ['POST']
                            action: allow
                          - name: /api/v1/commands/bound/workload
                            httpVerb: ['POST']
                            action: allow
                """);

            string adminAclPath = LiveDaprTopologyHarness.WriteStrictDenyAclConfiguration(
                scratch.FullName,
                "accesscontrol.eventstore-admin.yaml",
                "accesscontrol-eventstore-admin",
                runNs,
                "[]");

            // The strict receiver files must encode the exact local translations of the 5.17 grants.
            TopologyProjection contract = CandidateContractTopologyProjector.ProjectRepositoryContracts();
            VerifyPolicy(eventStoreAclPath, "eventstore", "accesscontrol");
            VerifyPolicy(adminAclPath, "eventstore-admin", "accesscontrol-eventstore-admin");

            void VerifyPolicy(string path, string receiver, string config)
            {
                var policy = DaprYamlTopologyParser.ParseAccessControl(
                    StrictTopologyYamlLoader.LoadFile(path, "strict", receiver), "strict", receiver, Path.GetFileName(path));
                policy.ConfigurationName.ShouldBe(config);
                policy.TrustDomain.ShouldBe("public");
                policy.DefaultAction.ShouldBe("deny");
                policy.Rules.ShouldBe(contract.AclRules.Where(rule => rule.ReceiverAppId == receiver)
                    .Select(rule => rule with
                    {
                        CallerAppId = $"{rule.CallerAppId}-{runId}",
                        CallerNamespace = runNs,
                        CallerTrustDomain = "public",
                        ReceiverTrustDomain = "public",
                    }), ignoreOrder: true);
            }

            DirectoryInfo scopedOpsDir = scratch.CreateSubdirectory("ops-store");
            File.WriteAllText(
                Path.Combine(scopedOpsDir.FullName, "operational-statestore.yaml"),
                $$$"""
                apiVersion: dapr.io/v1alpha1
                kind: Component
                metadata:
                  name: operational-statestore
                spec:
                  type: state.redis
                  version: v1
                  metadata:
                    - name: redisHost
                      value: "localhost:6379"
                    - name: redisPassword
                      value: ""
                    - name: redisDB
                      value: "1"
                    - name: actorStateStore
                      value: "false"
                    - name: keyPrefix
                      value: "none"
                scopes:
                  - {{{eventStoreAppId}}}
                """);

            int[] appPorts = LiveDaprTopologyHarness.AllocateDistinctPorts(3);
            int denyEventStoreAppPort = appPorts[0];
            int adminAppPort = appPorts[1];
            int allowedEventStoreAppPort = appPorts[2];

            await using TopologyProbeHttpEndpoint denyEventStoreReceiver = new(
                denyEventStoreAppPort,
                expectedChannelToken: channelToken,
                allowedTenantId: AllowedTenant);

            await using TopologyProbeHttpEndpoint adminReceiver = new(
                adminAppPort,
                expectedChannelToken: channelToken,
                allowedTenantId: AllowedTenant);

            LiveSidecarObservation strictOwner;
            LiveSidecarObservation strictAdmin;
            List<string> denials = [];

            async Task RecordDenialAsync(HttpResponseMessage response)
            {
                response.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
                string body = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken).ConfigureAwait(true);
                IsPolicyDenial(body).ShouldBeTrue("Expected Dapr access-control policy denial.");
                HttpRequestMessage request = response.RequestMessage!;
                string caller = request.Headers.GetValues("x-caller-app-id").Single();
                denials.Add($"{caller} {request.Method} {request.RequestUri!.AbsolutePath} HTTP {(int)response.StatusCode}");
            }

            // Phase A: Strict defaultAction: deny sidecars without mTLS.
            string denyEventStoreAppId = $"eventstore-deny-{runId}";
            await using (LiveDaprSidecarHandle denyEventStoreSidecar = await LiveDaprTopologyHarness.StartSidecarAsync(
                daprdPath,
                appId: denyEventStoreAppId,
                resourcesPaths: [staged.EmptyResourcesPath],
                namespaceName: runNs,
                configPath: eventStoreAclPath,
                appPort: denyEventStoreAppPort,
                enableAppHealthCheck: true,
                appHealthCheckPath: "/alive",
                appApiToken: channelToken,
                cancellationToken: TestContext.Current.CancellationToken).ConfigureAwait(true))
            await using (LiveDaprSidecarHandle adminSidecar = await LiveDaprTopologyHarness.StartSidecarAsync(
                daprdPath,
                appId: adminAppId,
                resourcesPaths: [staged.EmptyResourcesPath],
                namespaceName: runNs,
                configPath: adminAclPath,
                appPort: adminAppPort,
                enableAppHealthCheck: true,
                appHealthCheckPath: "/alive",
                appApiToken: channelToken,
                cancellationToken: TestContext.Current.CancellationToken).ConfigureAwait(true))
            await using (LiveDaprSidecarHandle tenantsApiCaller = await LiveDaprTopologyHarness.StartSidecarAsync(
                daprdPath,
                appId: tenantsApiAppId,
                resourcesPaths: [staged.EmptyResourcesPath],
                namespaceName: runNs,
                cancellationToken: TestContext.Current.CancellationToken).ConfigureAwait(true))
            {
                await WaitForSidecarDenyAclAsync(http, tenantsApiCaller.HttpEndpoint, denyEventStoreAppId, "api/v1/commands", TestContext.Current.CancellationToken)
                    .ConfigureAwait(true);

                using (HttpResponseMessage wrongVerb = await InvokeAsync(http, tenantsApiCaller, denyEventStoreAppId, HttpMethod.Get, "api/v1/commands", AllowedTenant)
                    .ConfigureAwait(true))
                {
                    await RecordDenialAsync(wrongVerb).ConfigureAwait(true);
                }

                using (HttpResponseMessage wrongPath = await InvokeAsync(http, tenantsApiCaller, denyEventStoreAppId, HttpMethod.Post, "api/v1/commands/bound/workload", AllowedTenant)
                    .ConfigureAwait(true))
                {
                    await RecordDenialAsync(wrongPath).ConfigureAwait(true);
                }

                using (HttpResponseMessage channelRoute = await InvokeAsync(http, tenantsApiCaller, denyEventStoreAppId, HttpMethod.Post, "actors/AggregateActor/id/method/m", AllowedTenant)
                    .ConfigureAwait(true))
                {
                    await RecordDenialAsync(channelRoute).ConfigureAwait(true);
                }

                using (HttpResponseMessage wrongCaller = await InvokeAsync(http, adminSidecar, denyEventStoreAppId, HttpMethod.Post, "api/v1/commands", AllowedTenant)
                    .ConfigureAwait(true))
                {
                    await RecordDenialAsync(wrongCaller).ConfigureAwait(true);
                }

                using (HttpResponseMessage emptyPolicyReceiver = await InvokeAsync(http, tenantsApiCaller, adminAppId, HttpMethod.Get, "ready", AllowedTenant)
                    .ConfigureAwait(true))
                {
                    await RecordDenialAsync(emptyPolicyReceiver).ConfigureAwait(true);
                }

                denyEventStoreReceiver.TotalProtectedAttempts.ShouldBe(0, "Sidecar ACL denials must never reach the receiving application.");
                adminReceiver.TotalProtectedAttempts.ShouldBe(0, "Empty-policy admin ACL denials must never reach Admin.Server.");
                strictOwner = await denyEventStoreSidecar.ObserveAsync(denyEventStoreReceiver, TestContext.Current.CancellationToken).ConfigureAwait(true);
                strictAdmin = await adminSidecar.ObserveAsync(adminReceiver, TestContext.Current.CancellationToken).ConfigureAwait(true);
                strictOwner.AppId.ShouldBe(denyEventStoreAppId);
                strictAdmin.AppId.ShouldBe(adminAppId);
                redis.FindKeys(1, $"{keyPrefix}*").ShouldBeEmpty();
            }

            // Local application checks: self-hosted local AppHost accesscontrol.yaml + APP_API_TOKEN + caller-app-ID + operation + tenant guards.
            LiveDaprSidecarHandle? eventStoreSidecarRef = null;
            int writeSequence = 0;
            string apiCallerId = $"tenants-api-allow-{runId}";
            string tenantCallerId = $"tenants-allow-{runId}";
            HashSet<(string Caller, string Method, string Path)> allowedInvocations =
            [
                (apiCallerId, "POST", "/api/v1/commands"),
                (apiCallerId, "POST", "/api/v1/queries"),
                (apiCallerId, "GET", "/ready"),
                (tenantCallerId, "POST", "/api/v1/commands"),
                (tenantCallerId, "POST", "/api/v1/commands/bound/workload"),
            ];

            await using TopologyProbeHttpEndpoint eventStoreReceiver = new(
                allowedEventStoreAppPort,
                expectedChannelToken: channelToken,
                allowedTenantId: AllowedTenant,
                onAcceptedRequestAsync: async (method, path, _, ct) =>
                {
                    if (eventStoreSidecarRef is not null && !string.Equals(path, "/ready", StringComparison.Ordinal))
                    {
                        int seq = Interlocked.Increment(ref writeSequence);
                        string markerKey = $"{keyPrefix}invoked-{seq}";
                        using HttpResponseMessage writeResp = await PostStateAsync(http, eventStoreSidecarRef.HttpEndpoint, "operational-statestore", markerKey, $"{method}:{path}", cancellationToken: ct)
                            .ConfigureAwait(false);
                    }
                },
                allowedInvocations: allowedInvocations);

            await using LiveDaprSidecarHandle eventStoreSidecar = await LiveDaprTopologyHarness.StartSidecarAsync(
                daprdPath,
                appId: eventStoreAppId,
                resourcesPaths:
                [
                    scopedOpsDir.FullName,
                    staged.ResiliencyResourcesPath!,
                ],
                namespaceName: runNs,
                configPath: Path.Combine(daprComponentsRoot, "accesscontrol.yaml"),
                appPort: allowedEventStoreAppPort,
                enableAppHealthCheck: true,
                appHealthCheckPath: "/alive",
                appApiToken: channelToken,
                cancellationToken: TestContext.Current.CancellationToken).ConfigureAwait(true);
            eventStoreSidecarRef = eventStoreSidecar;

            await using LiveDaprSidecarHandle allowedTenantsApi = await LiveDaprTopologyHarness.StartSidecarAsync(
                daprdPath,
                appId: apiCallerId,
                resourcesPaths: [staged.EmptyResourcesPath],
                namespaceName: runNs,
                cancellationToken: TestContext.Current.CancellationToken).ConfigureAwait(true);

            await using LiveDaprSidecarHandle allowedTenants = await LiveDaprTopologyHarness.StartSidecarAsync(
                daprdPath,
                appId: tenantCallerId,
                resourcesPaths: [staged.EmptyResourcesPath],
                namespaceName: runNs,
                cancellationToken: TestContext.Current.CancellationToken).ConfigureAwait(true);

            await using LiveDaprSidecarHandle unrelatedCaller = await LiveDaprTopologyHarness.StartSidecarAsync(
                daprdPath, $"rogue-{runId}", [staged.EmptyResourcesPath], runNs,
                cancellationToken: TestContext.Current.CancellationToken).ConfigureAwait(true);

            await WaitForServiceInvocationReadyAsync(http, allowedTenantsApi, eventStoreAppId, "/ready", TestContext.Current.CancellationToken)
                .ConfigureAwait(true);

            // 1. ALLOWED: tenants-api -> eventstore POST /api/v1/commands with valid caller & tenant -> 200 OK + Redis DB 1 persisted!
            eventStoreReceiver.ResetObservations();
            using (HttpResponseMessage allowedCmd = await InvokeAsync(http, allowedTenantsApi, eventStoreAppId, HttpMethod.Post, "api/v1/commands", AllowedTenant)
                .ConfigureAwait(true))
            {
                allowedCmd.StatusCode.ShouldBe(HttpStatusCode.OK);
            }

            eventStoreReceiver.AcceptedEntries.ShouldContain("POST /api/v1/commands");
            redis.FindKeys(1, $"{keyPrefix}*").Count.ShouldBe(1);

            // 2. ALLOWED: tenants -> eventstore POST /api/v1/commands/bound/workload with valid caller & tenant -> 200 OK + Redis DB 1 persisted!
            using (HttpResponseMessage allowedBound = await InvokeAsync(http, allowedTenants, eventStoreAppId, HttpMethod.Post, "api/v1/commands/bound/workload", AllowedTenant)
                .ConfigureAwait(true))
            {
                allowedBound.StatusCode.ShouldBe(HttpStatusCode.OK);
            }

            eventStoreReceiver.AcceptedEntries.ShouldContain("POST /api/v1/commands/bound/workload");
            redis.FindKeys(1, $"{keyPrefix}*").Count.ShouldBe(2);

            eventStoreReceiver.ResetObservations();
            int persistedBeforeDenials = redis.FindKeys(1, $"{keyPrefix}*").Count;

            // 3. DENIED by receiver guards: wrong verb, wrong path, wrong caller app-ID, wrong tenant -> 403 + distinct counters + ZERO protected writes!
            using (HttpResponseMessage rWrongVerb = await InvokeAsync(http, allowedTenantsApi, eventStoreAppId, HttpMethod.Get, "api/v1/commands", AllowedTenant).ConfigureAwait(true))
            {
                rWrongVerb.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
            }

            using (HttpResponseMessage rWrongPath = await InvokeAsync(http, allowedTenantsApi, eventStoreAppId, HttpMethod.Post, "api/v1/unapproved", AllowedTenant).ConfigureAwait(true))
            {
                rWrongPath.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
            }

            using (HttpResponseMessage rWrongCaller = await InvokeAsync(http, unrelatedCaller, eventStoreAppId, HttpMethod.Post, "api/v1/commands", AllowedTenant).ConfigureAwait(true))
            {
                rWrongCaller.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
            }

            using (HttpResponseMessage rWrongTenant = await InvokeAsync(http, allowedTenantsApi, eventStoreAppId, HttpMethod.Post, "api/v1/commands", "tenant-other").ConfigureAwait(true))
            {
                rWrongTenant.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
            }

            using (HttpResponseMessage wrongPair = await InvokeAsync(http, allowedTenantsApi, eventStoreAppId,
                HttpMethod.Post, "api/v1/commands/bound/workload", AllowedTenant).ConfigureAwait(true))
            {
                wrongPair.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
            }

            eventStoreReceiver.RejectedForbiddenOperationCount.ShouldBe(3);
            eventStoreReceiver.RejectedForbiddenCallerCount.ShouldBe(1);
            eventStoreReceiver.RejectedForbiddenTenantCount.ShouldBe(1);
            eventStoreReceiver.AcceptedEntries.ShouldBeEmpty();

            // 4. DENIED by absent APP_API_TOKEN channel token: direct call to app port without token -> 401 + ZERO protected writes!
            using HttpRequestMessage directNoToken = new(HttpMethod.Post, $"http://127.0.0.1:{allowedEventStoreAppPort}/api/v1/commands")
            {
                Content = new StringContent("""{"cmd":"bypass"}""", Encoding.UTF8, "application/json"),
            };
            directNoToken.Headers.Add("x-hexalith-tenant", AllowedTenant);
            directNoToken.Headers.Add("x-caller-app-id", allowedTenantsApi.AppId);
            using (HttpResponseMessage noTokenResp = await http.SendAsync(directNoToken, TestContext.Current.CancellationToken).ConfigureAwait(true))
            {
                noTokenResp.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
            }

            eventStoreReceiver.RejectedUnauthorizedCount.ShouldBe(1);
            eventStoreReceiver.AcceptedEntries.ShouldBeEmpty();

            redis.FindKeys(1, $"{keyPrefix}*").Count.ShouldBe(persistedBeforeDenials);
            redis.ReadDaprStateValue(1, $"{keyPrefix}invoked-1").ShouldBe(JsonSerializer.Serialize("POST:/api/v1/commands"));
            redis.ReadDaprStateValue(1, $"{keyPrefix}invoked-2").ShouldBe(JsonSerializer.Serialize("POST:/api/v1/commands/bound/workload"));

            // 5. Emit sanitized live evidence explicitly marking mTLS SPIFFE caller-allow ACL as Unproven.
            LiveSidecarObservation liveEsObs = await eventStoreSidecar
                .ObserveAsync(eventStoreReceiver, TestContext.Current.CancellationToken)
                .ConfigureAwait(true);
            strictOwner.InputDigests["accesscontrol.yaml"].ShouldBe(StrictTopologyYamlLoader.ComputeFileSha256Hex(eventStoreAclPath));
            strictAdmin.InputDigests["accesscontrol.eventstore-admin.yaml"].ShouldBe(StrictTopologyYamlLoader.ComputeFileSha256Hex(adminAclPath));
            TopologyProjection mtlsUnprovenProj = LiveDaprTopologyHarness.ProjectLiveObservation("live-acl-invocation", liveEsObs) with
            {
                SourceFileDigests = new Dictionary<string, string>(StringComparer.Ordinal)
                {
                    [$"generated/{strictOwner.AppId}/accesscontrol.yaml"] = StrictTopologyYamlLoader.ComputeFileSha256Hex(eventStoreAclPath),
                    [$"generated/{strictAdmin.AppId}/accesscontrol.eventstore-admin.yaml"] = StrictTopologyYamlLoader.ComputeFileSha256Hex(adminAclPath),
                    [$"mounted/acl/{liveEsObs.AppId}/accesscontrol.yaml"] = liveEsObs.InputDigests["accesscontrol.yaml"],
                    [$"mounted/acl/{liveEsObs.AppId}/operational-statestore.yaml"] = liveEsObs.InputDigests["operational-statestore.yaml"],
                    [$"mounted/acl/{liveEsObs.AppId}/resiliency.yaml"] = liveEsObs.InputDigests["resiliency.yaml"],
                },
                LaneStatuses =
                [
                    new ProviderLaneStatus("local-live-acl-denial", "dapr-acl-self-hosted", "local-live-runtime", LaneVerificationState.Verified,
                        $"{string.Join(", ", denials)}. Downstream attempts {denyEventStoreReceiver.TotalProtectedAttempts + adminReceiver.TotalProtectedAttempts}.", "5.8"),
                    new ProviderLaneStatus("mtls-sentry-spiffe-acl", "dapr-sentry-mtls", "mtls-spiffe-caller-allow", LaneVerificationState.Unproven, "Self-hosted local daprd lacks Sentry mTLS; SPIFFE caller-allow proof awaits Story 5.7.", "5.7"),
                ],
            };
            (TopologyDriftEvidenceDocument aclEvidence, string aclEvidenceJson) = TopologyDriftEvidenceEmitter.BuildAndSanitize(
                modelId: "hexalith-eventstore-story-5.8-live-acl",
                daprRuntimeVersion: liveEsObs.RuntimeVersion,
                projections: [mtlsUnprovenProj, contract,
                    LiveDaprTopologyHarness.ProjectLiveObservation("strict-owner", strictOwner),
                    LiveDaprTopologyHarness.ProjectLiveObservation("strict-admin", strictAdmin),
                    DeployTemplateVariantProjector.ProjectVariantPair(), PlatformDescriptorTopologyProjector.ProjectPlatformDescriptor()],
                comparisonResults: [],
                liveObservations: [strictOwner, strictAdmin, liveEsObs],
                knownSecrets: [channelToken],
                knownTenantIds: [AllowedTenant, "tenant-other"],
                probeOutcomes: new Dictionary<string, string>(StringComparer.Ordinal)
                {
                    ["acl.sidecarDenials"] = $"{denials.Count}",
                    ["acl.persistedInvocations"] = $"{redis.FindKeys(1, $"{keyPrefix}*").Count}",
                    ["acl.deniedWrites"] = $"{redis.FindKeys(1, $"{keyPrefix}*").Count - persistedBeforeDenials}",
                    ["acl.missingChannelToken"] = $"{eventStoreReceiver.RejectedUnauthorizedCount}",
                    ["acl.operationRejections"] = $"{eventStoreReceiver.RejectedForbiddenOperationCount}",
                    ["acl.callerRejections"] = $"{eventStoreReceiver.RejectedForbiddenCallerCount}",
                    ["acl.tenantRejections"] = $"{eventStoreReceiver.RejectedForbiddenTenantCount}",
                });

            aclEvidence.LiveObservations.Select(static o => o.AppId).ShouldBe([denyEventStoreAppId, adminAppId, eventStoreAppId]);
            aclEvidence.InputFileSha256Digests.Keys.Count(static k => k.StartsWith("generated/", StringComparison.Ordinal)).ShouldBe(2);
            aclEvidence.LaneStatuses.Single(static l => l.LaneId == "local-live-acl-denial").Reason.ShouldContain($"GET /v1.0/invoke/{adminAppId}/method/ready HTTP 403");
            aclEvidence.LaneStatuses.ShouldContain(static l => l.LaneId == "mtls-sentry-spiffe-acl" && l.State == LaneVerificationState.Unproven);
            aclEvidence.ContentSha256.ShouldBe(TopologyDriftEvidenceEmitter.ComputeContentSha256(aclEvidence));
            TopologyEvidenceSanitizer.AssertZeroSensitiveLeaks(aclEvidenceJson, [channelToken, AllowedTenant]);
            _ = TopologyDriftEvidenceEmitter.TryWriteOptInEvidence(aclEvidence, aclEvidenceJson);
        }
        finally
        {
            foreach (string key in redis.FindKeys(1, $"{keyPrefix}invoked-*"))
            {
                redis.DeleteKey(1, key);
            }

            if (scratch.Exists)
            {
                scratch.Delete(recursive: true);
            }
        }
    }

    /// <summary>
    /// Proves live allowed vs denied pub/sub publish, subscribe, callback, poison drop, producer
    /// dead-letter delivery to <c>ops-monitor</c>, and isolated-sidecar denial via Redis Streams
    /// broker readback and persisted Redis DB 3 subscriber proof state, cleaning up all test stream
    /// entries in <c>finally</c>.
    /// </summary>
    [Fact]
    public async Task LiveDaprd_AllowedVsDeniedPubSubCallbackAndDeadLetter_VerifyBrokerAndStateEndState()
    {
        string daprdPath = LiveDaprTopologyHarness.RequirePrerequisites();
        string daprComponentsRoot = LiveDaprTopologyHarness.GetAppHostDaprComponentsRoot();
        string runId = Guid.NewGuid().ToString("N")[..10];
        string runNs = $"pubsub{runId}";
        string channelToken = $"sub-chan-{runId}";
        using ProbeStreamSet streams = new();
        string allowedTopic = streams.Reserve("tenant-a.counter.events");
        string deadLetterTopic = streams.Reserve("deadletter.tenant-a.counter.events");
        string opsMonitorDlqTopic = streams.Reserve("deadletter.acme.orders.events");
        string unauthorizedTopic = streams.Reserve("tenant-b.secret.events");
        string markerKey = $"drift58-sub:{runId}:delivered";

        using DaprResourceDirectory staged = DaprResourceDirectory.Create(
            DaprComponentPathResolver.ResolveCanonicalPath(daprComponentsRoot, "statestore.yaml", "eventstore", "EventStore:StateStoreComponentPath"),
            DaprComponentPathResolver.ResolveCanonicalPath(daprComponentsRoot, "operational-statestore.yaml", "eventstore", "EventStore:OperationalStateStoreComponentPath"),
            DaprComponentPathResolver.ResolveCanonicalPath(daprComponentsRoot, "pubsub.yaml", "eventstore", "EventStore:PubSubComponentPath"),
            DaprComponentPathResolver.ResolveCanonicalPath(daprComponentsRoot, "resiliency.yaml", "eventstore", "EventStore:ResiliencyConfigPath"),
            subscriberProofStateSource: DaprComponentPathResolver.ResolveCanonicalPath(daprComponentsRoot, "statestore-subscriber-proof.yaml", "eventstore-test-subscriber", "TestSubscriber:StateStoreComponentPath"));

        using RedisDirectProbeClient redis = new();
        using HttpClient http = new() { Timeout = TimeSpan.FromSeconds(5) };

        // Rebind only the two original subscriber grants to this run's private topics.
        streams.BindSubscriptionTopics(staged.PubSubPath!);

        try
        {
            int subscriberAppPort = LiveDaprTopologyHarness.AllocateDistinctPorts(1)[0];
            LiveDaprSidecarHandle? subscriberSidecarRef = null;

            SubscriptionTopologyEntry liveSub = new(
                Name: "pubsub-live",
                PubSubName: "pubsub",
                Topic: allowedTopic,
                Route: "/domain-events",
                DeadLetterTopic: deadLetterTopic,
                RawPayload: false,
                Scopes: ["eventstore-test-subscriber"]);

            await using TopologyProbeHttpEndpoint subscriberApp = new(
                subscriberAppPort,
                expectedChannelToken: channelToken,
                allowedTenantId: "tenant-a",
                subscriptions: [liveSub, liveSub with { Name = "denied", Topic = unauthorizedTopic, DeadLetterTopic = null }],
                onAcceptedRequestAsync: async (_, _, body, ct) =>
                {
                    if (subscriberSidecarRef is not null)
                    {
                        string delivery = ReadDeliveryId(body) ?? "missing";
                        string effect = delivery == runId ? markerKey : markerKey + ":unexpected";
                        using HttpResponseMessage writeResp = await PostStateAsync(http, subscriberSidecarRef.HttpEndpoint, "subscriber-proof-state", effect, $"received:{delivery}", cancellationToken: ct)
                            .ConfigureAwait(false);
                        writeResp.EnsureSuccessStatusCode();
                    }
                });

            await using LiveDaprSidecarHandle publisherSidecar = await LiveDaprTopologyHarness.StartSidecarAsync(
                daprdPath,
                appId: "eventstore",
                resourcesPaths:
                [
                    Path.GetDirectoryName(staged.PubSubPath!)!,
                    staged.ResiliencyResourcesPath!,
                ],
                namespaceName: runNs,
                cancellationToken: TestContext.Current.CancellationToken).ConfigureAwait(true);

            await using LiveDaprSidecarHandle subscriberSidecar = await LiveDaprTopologyHarness.StartSidecarAsync(
                daprdPath,
                appId: "eventstore-test-subscriber",
                resourcesPaths:
                [
                    Path.GetDirectoryName(staged.PubSubPath!)!,
                    Path.GetDirectoryName(staged.SubscriberProofStatePath!)!,
                    staged.ResiliencyResourcesPath!,
                ],
                namespaceName: runNs,
                appPort: subscriberAppPort,
                enableAppHealthCheck: true,
                appHealthCheckPath: "/alive",
                appApiToken: channelToken,
                cancellationToken: TestContext.Current.CancellationToken).ConfigureAwait(true);
            subscriberSidecarRef = subscriberSidecar;

            await using LiveDaprSidecarHandle isolatedSampleSidecar = await LiveDaprTopologyHarness.StartSidecarAsync(
                daprdPath,
                appId: "sample",
                resourcesPaths: [staged.EmptyResourcesPath],
                namespaceName: runNs,
                cancellationToken: TestContext.Current.CancellationToken).ConfigureAwait(true);

            LiveSidecarObservation subObs = await subscriberSidecar
                .ObserveAsync(subscriberApp, TestContext.Current.CancellationToken, expectedSubscriptions: 2)
                .ConfigureAwait(true);
            // Metadata reports both requests, including the one subsequently denied by topic scopes.
            subObs.AppHealthEndpointVerified.ShouldBeTrue();
            subObs.LoadedSubscriptions.Count.ShouldBe(2);
            AssertSubscription(subObs, liveSub);
            AssertSubscription(subObs, liveSub with { Topic = unauthorizedTopic, DeadLetterTopic = null });

            await WaitUntilAsync(() => HasTopicDenial(subscriberSidecar.GetLogsSnapshot(), 0, unauthorizedTopic),
                TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken).ConfigureAwait(true);

            long dlqLengthBefore = redis.GetStreamLength(0, deadLetterTopic);

            // 1. ALLOWED publish -> callback -> persisted marker in Redis DB 3 (subscriber-proof-state).
            using (HttpResponseMessage publishAllowed = await PublishAsync(
                http,
                publisherSidecar.HttpEndpoint,
                "pubsub",
                allowedTopic,
                $$$"""{"runId":"{{{runId}}}","tenant":"tenant-a","kind":"valid"}""")
                .ConfigureAwait(true))
            {
                publishAllowed.IsSuccessStatusCode.ShouldBeTrue();
            }

            await WaitUntilAsync(
                () => redis.KeyExists(3, $"eventstore-test-subscriber||{markerKey}"),
                TimeSpan.FromSeconds(10),
                TestContext.Current.CancellationToken).ConfigureAwait(true);
            redis.ReadDaprStateValue(3, $"eventstore-test-subscriber||{markerKey}").ShouldBe($"\"received:{runId}\"");
            subscriberApp.AcceptedEntries.ShouldContain("POST /domain-events");

            // 2. POISON callback -> dropped by subscriber (zero extra live-handler write) AND subscriber's
            //    empty publishingScopes (`eventstore-test-subscriber=`) prevents unauthorized subscriber DLQ publish.
            int acceptedBeforePoison = subscriberApp.AcceptedEntries.Count;
            int poisonLogStart = subscriberSidecar.GetLogsSnapshot().Length;
            using (HttpResponseMessage publishPoison = await PublishAsync(
                http,
                publisherSidecar.HttpEndpoint,
                "pubsub",
                allowedTopic,
                $$$"""{"runId":"poison-{{{runId}}}","tenant":"tenant-a","poison":true}""")
                .ConfigureAwait(true))
            {
                publishPoison.IsSuccessStatusCode.ShouldBeTrue();
            }

            await WaitUntilAsync(
                () => subscriberApp.PoisonDroppedCount > 0,
                TimeSpan.FromSeconds(10),
                TestContext.Current.CancellationToken).ConfigureAwait(true);

            // Wait for daprd to process the DROP response and emit sidecar publishingScopes denial evidence
            // when attempting to forward the dropped message to deadLetterTopic.
            await WaitUntilAsync(() => HasTopicDenial(subscriberSidecar.GetLogsSnapshot(), poisonLogStart, deadLetterTopic),
                TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken).ConfigureAwait(true);
            subscriberApp.PoisonDroppedCount.ShouldBeGreaterThan(0);
            subscriberApp.AcceptedEntries.Count.ShouldBe(acceptedBeforePoison, "Poison delivery must not execute live handler side effects.");
            redis.KeyExists(3, $"eventstore-test-subscriber||{markerKey}:unexpected").ShouldBeFalse();
            redis.GetStreamLength(0, deadLetterTopic).ShouldBe(dlqLengthBefore, "Subscriber with empty publishingScopes must not publish to dead-letter stream.");

            int rejectedBefore = subscriberApp.RejectedForbiddenTenantCount;
            using (HttpResponseMessage wrongTenant = await PublishAsync(
                http, publisherSidecar.HttpEndpoint, "pubsub", allowedTopic,
                JsonSerializer.Serialize(new { runId = "wrong-" + runId, tenant = "tenant-b", note = "tenant-a" })).ConfigureAwait(true))
            {
                wrongTenant.IsSuccessStatusCode.ShouldBeTrue();
            }

            await WaitUntilAsync(() => subscriberApp.RejectedForbiddenTenantCount > rejectedBefore,
                TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken).ConfigureAwait(true);
            subscriberApp.AcceptedEntries.Count.ShouldBe(acceptedBeforePoison);
            redis.ReadDaprStateValue(3, $"eventstore-test-subscriber||{markerKey}").ShouldBe($"\"received:{runId}\"");
            redis.KeyExists(3, $"eventstore-test-subscriber||{markerKey}:unexpected").ShouldBeFalse();
            redis.GetStreamLength(0, deadLetterTopic).ShouldBe(dlqLengthBefore);

            // 2b. PRODUCER dead-letter publication by eventstore -> ops-monitor /deadletter-events callback + Redis stream!
            long opsDlqBefore = redis.GetStreamLength(0, opsMonitorDlqTopic);
            int opsMonitorAppPort = LiveDaprTopologyHarness.AllocateDistinctPorts(1)[0];
            SubscriptionTopologyEntry opsDlqSub = new(
                Name: "ops-monitor-dlq",
                PubSubName: "pubsub",
                Topic: opsMonitorDlqTopic,
                Route: "/deadletter-events",
                DeadLetterTopic: null,
                RawPayload: false,
                Scopes: ["ops-monitor"]);
            await using TopologyProbeHttpEndpoint opsMonitorApp = new(
                opsMonitorAppPort,
                expectedChannelToken: channelToken,
                subscriptions: [opsDlqSub]);
            await using LiveDaprSidecarHandle opsMonitorSidecar = await LiveDaprTopologyHarness.StartSidecarAsync(
                daprdPath,
                appId: "ops-monitor",
                resourcesPaths:
                [
                    Path.GetDirectoryName(staged.PubSubPath!)!,
                    staged.ResiliencyResourcesPath!,
                ],
                namespaceName: runNs,
                appPort: opsMonitorAppPort,
                enableAppHealthCheck: true,
                appHealthCheckPath: "/alive",
                appApiToken: channelToken,
                cancellationToken: TestContext.Current.CancellationToken).ConfigureAwait(true);

            // Await ops-monitor subscription registration before publishing to avoid Redis Streams '$' consumer-group race.
            LiveSidecarObservation opsObs = await opsMonitorSidecar
                .ObserveAsync(opsMonitorApp, TestContext.Current.CancellationToken, expectedSubscriptions: 1)
                .ConfigureAwait(true);
            opsObs.AppHealthEndpointVerified.ShouldBeTrue();
            opsObs.LoadedSubscriptions.Count.ShouldBe(1);
            AssertSubscription(opsObs, opsDlqSub);

            using (HttpResponseMessage publishProducerDlq = await PublishAsync(
                http,
                publisherSidecar.HttpEndpoint,
                "pubsub",
                opsMonitorDlqTopic,
                $$$"""{"runId":"{{{runId}}}","deadLetter":true}""")
                .ConfigureAwait(true))
            {
                publishProducerDlq.IsSuccessStatusCode.ShouldBeTrue();
            }

            await WaitUntilAsync(
                () => opsMonitorApp.DeadLetterEntries.Any(e => ReadDeliveryId(e) == runId)
                    && redis.GetStreamLength(0, opsMonitorDlqTopic) > opsDlqBefore,
                TimeSpan.FromSeconds(10),
                TestContext.Current.CancellationToken).ConfigureAwait(true);
            opsMonitorApp.DeadLetterEntries.ShouldContain(e => ReadDeliveryId(e) == runId);
            redis.GetStreamLength(0, opsMonitorDlqTopic).ShouldBeGreaterThan(opsDlqBefore);
            subscriberApp.AcceptedEntries.Count.ShouldBe(acceptedBeforePoison);
            subscriberApp.DeadLetterEntries.ShouldBeEmpty();
            opsMonitorApp.AcceptedEntries.ShouldBeEmpty();
            opsMonitorApp.DeadLetterEntries.Count.ShouldBe(1);

            Dictionary<string, string> outcomes = new(StringComparer.Ordinal);
            // 3. DENIED publish by subscriber (publishingScopes: eventstore-test-subscriber=) -> 403 Forbidden + zero stream write!
            long liveStreamBeforeDeniedPub = redis.GetStreamLength(0, allowedTopic);
            using (HttpResponseMessage subscriberPublishDenied = await PublishAsync(
                http,
                subscriberSidecar.HttpEndpoint,
                "pubsub",
                allowedTopic,
                $$$"""{"runId":"{{{runId}}}","from":"unauthorized-subscriber"}""")
                .ConfigureAwait(true))
            {
                outcomes["subscriberPublishDenied"] = await AssertBrokerDenialAsync(subscriberPublishDenied, "ERR_PUBSUB_FORBIDDEN", HttpStatusCode.Forbidden).ConfigureAwait(true);
            }

            redis.GetStreamLength(0, allowedTopic).ShouldBe(liveStreamBeforeDeniedPub);

            // 4. DENIED publish by isolated sample sidecar (EmptyResourcesPath) -> error + zero stream write!
            using (HttpResponseMessage samplePublishDenied = await PublishAsync(
                http,
                isolatedSampleSidecar.HttpEndpoint,
                "pubsub",
                allowedTopic,
                $$$"""{"runId":"{{{runId}}}","from":"isolated-sample"}""")
                .ConfigureAwait(true))
            {
                outcomes["samplePublishDenied"] = await AssertBrokerDenialAsync(samplePublishDenied, "ERR_PUBSUB_NOT_FOUND", HttpStatusCode.NotFound).ConfigureAwait(true);
            }

            redis.GetStreamLength(0, allowedTopic).ShouldBe(liveStreamBeforeDeniedPub);

            // 5. Unauthorized topic isolation: publish to tenant-b.secret.events -> subscriber receives ZERO deliveries of this event!
            long unauthorizedBefore = redis.GetStreamLength(0, unauthorizedTopic);
            // Poison retries on the allowed stream are independent of this denied subscription.
            subscriberApp.ReceivedBodies.ShouldNotContain(body => ReadTopic(body) == unauthorizedTopic);
            string unauthEventMarker = $"unauth-topic-{runId}";
            using (HttpResponseMessage publishOtherTenant = await PublishAsync(
                http,
                publisherSidecar.HttpEndpoint,
                "pubsub",
                unauthorizedTopic,
                $$$"""{"runId":"{{{unauthEventMarker}}}","tenant":"tenant-b"}""")
                .ConfigureAwait(true))
            {
                publishOtherTenant.IsSuccessStatusCode.ShouldBeTrue();
            }

            redis.GetStreamLength(0, unauthorizedTopic).ShouldBe(unauthorizedBefore + 1);
            await Task.Delay(600, TestContext.Current.CancellationToken).ConfigureAwait(true);
            subscriberApp.ReceivedBodies.ShouldNotContain(body => ReadTopic(body) == unauthorizedTopic);
            subscriberApp.ReceivedBodies.ShouldNotContain(
                b => ReadDeliveryId(b) == unauthEventMarker,
                "Subscriber must never receive events from unscoped topics.");
            subscriberApp.AcceptedEntries.Count.ShouldBe(acceptedBeforePoison);
            opsMonitorApp.DeadLetterEntries.Count.ShouldBe(1);
            redis.ReadDaprStateValue(3, $"eventstore-test-subscriber||{markerKey}").ShouldBe(JsonSerializer.Serialize($"received:{runId}"));
            redis.KeyExists(3, $"eventstore-test-subscriber||{markerKey}:unexpected").ShouldBeFalse();
            long finalLiveStreamEntries = redis.GetStreamLength(0, allowedTopic);
            bool finalLivePersisted = redis.KeyExists(3, $"eventstore-test-subscriber||{markerKey}");
            bool finalDeniedPersisted = redis.KeyExists(3, $"eventstore-test-subscriber||{markerKey}:unexpected");
            int finalWrongTenantRejections = subscriberApp.RejectedForbiddenTenantCount - rejectedBefore;
            bool finalPoisonForwardDenied = HasTopicDenial(subscriberSidecar.GetLogsSnapshot(), poisonLogStart, deadLetterTopic);
            long finalPoisonForwarded = redis.GetStreamLength(0, deadLetterTopic) - dlqLengthBefore;
            long finalProducerDeadLetters = redis.GetStreamLength(0, opsMonitorDlqTopic) - opsDlqBefore;
            bool finalUnauthorizedSubDenied = HasTopicDenial(subscriberSidecar.GetLogsSnapshot(), 0, unauthorizedTopic);
            int finalUnauthorizedCallbacks = subscriberApp.ReceivedBodies.Count(body => ReadTopic(body) == unauthorizedTopic);
            long finalDeniedStreamWrites = finalLiveStreamEntries - liveStreamBeforeDeniedPub;

            finalLiveStreamEntries.ShouldBe(liveStreamBeforeDeniedPub);
            finalLiveStreamEntries.ShouldBeGreaterThan(0);
            finalLivePersisted.ShouldBeTrue();
            finalDeniedPersisted.ShouldBeFalse();
            finalWrongTenantRejections.ShouldBeGreaterThan(0);
            subscriberApp.PoisonDroppedCount.ShouldBeGreaterThan(0);
            finalPoisonForwardDenied.ShouldBeTrue();
            finalPoisonForwarded.ShouldBe(0);
            finalProducerDeadLetters.ShouldBe(1);
            opsMonitorApp.DeadLetterEntries.Count.ShouldBe(1);
            finalUnauthorizedSubDenied.ShouldBeTrue();
            finalUnauthorizedCallbacks.ShouldBe(0);
            finalDeniedStreamWrites.ShouldBe(0);

            outcomes["live.acceptedCallbacks"] = $"{subscriberApp.AcceptedEntries.Count}";
            outcomes["live.streamEntries"] = $"{finalLiveStreamEntries}";
            outcomes["live.persisted"] = finalLivePersisted.ToString();
            outcomes["denied.persisted"] = finalDeniedPersisted.ToString();
            outcomes["wrongTenant.rejections"] = $"{finalWrongTenantRejections}";
            outcomes["poison.drops"] = $"{subscriberApp.PoisonDroppedCount}";
            outcomes["poison.forwardDenied"] = finalPoisonForwardDenied.ToString();
            outcomes["poison.forwarded"] = $"{finalPoisonForwarded}";
            outcomes["producer.deadLetters"] = $"{finalProducerDeadLetters}";
            outcomes["producer.deadLetterCallbacks"] = $"{opsMonitorApp.DeadLetterEntries.Count}";
            outcomes["unauthorized.subscriptionDenied"] = finalUnauthorizedSubDenied.ToString();
            outcomes["unauthorized.callbacks"] = $"{finalUnauthorizedCallbacks}";
            outcomes["denied.streamWrites"] = $"{finalDeniedStreamWrites}";
            string brokerJson = EmitProbe("broker",
                [subObs, opsObs,
                    await publisherSidecar.ObserveAsync(cancellationToken: TestContext.Current.CancellationToken).ConfigureAwait(true),
                    await isolatedSampleSidecar.ObserveAsync(cancellationToken: TestContext.Current.CancellationToken).ConfigureAwait(true)],
                outcomes, [channelToken]);
            using JsonDocument brokerEvidenceDoc = JsonDocument.Parse(brokerJson);
            JsonElement brokerOutcomes = brokerEvidenceDoc.RootElement.GetProperty("probeOutcomes");
            brokerOutcomes.GetProperty("live.acceptedCallbacks").GetString().ShouldBe($"{acceptedBeforePoison}");
            brokerOutcomes.GetProperty("live.persisted").GetString().ShouldBe("True");
            brokerOutcomes.GetProperty("denied.persisted").GetString().ShouldBe("False");
            brokerOutcomes.GetProperty("poison.forwardDenied").GetString().ShouldBe("True");
            brokerOutcomes.GetProperty("poison.forwarded").GetString().ShouldBe("0");
            brokerOutcomes.GetProperty("producer.deadLetters").GetString().ShouldBe("1");
            brokerOutcomes.GetProperty("producer.deadLetterCallbacks").GetString().ShouldBe("1");
            brokerOutcomes.GetProperty("unauthorized.subscriptionDenied").GetString().ShouldBe("True");
            brokerOutcomes.GetProperty("unauthorized.callbacks").GetString().ShouldBe("0");
            brokerOutcomes.GetProperty("denied.streamWrites").GetString().ShouldBe("0");
            brokerOutcomes.GetProperty("subscriberPublishDenied").GetString().ShouldBe("HTTP 403 ERR_PUBSUB_FORBIDDEN");
            brokerOutcomes.GetProperty("samplePublishDenied").GetString().ShouldBe("HTTP 404 ERR_PUBSUB_NOT_FOUND");
        }
        finally
        {
            redis.DeleteKey(3, $"eventstore-test-subscriber||{markerKey}");
            redis.DeleteKey(3, $"eventstore-test-subscriber||{markerKey}:unexpected");
        }
    }

    private static void AssertSubscription(LiveSidecarObservation observation, SubscriptionTopologyEntry expected)
    {
        SubscriptionTopologyEntry actual = observation.LoadedSubscriptions.Single(s => s.Topic == expected.Topic);
        actual.Scopes.ShouldBe(expected.Scopes);
        actual.ShouldBe(expected with { Name = $"{expected.PubSubName}:{expected.Topic}", Scopes = actual.Scopes });
    }

    private static string EmitProbe(string probe, LiveSidecarObservation[] observations, IReadOnlyDictionary<string, string> outcomes, string[] secrets)
    {
        List<TopologyProjection> projections = [CandidateContractTopologyProjector.ProjectRepositoryContracts()];
        foreach (LiveSidecarObservation observation in observations)
        {
            observation.RuntimeVersion.ShouldBe("1.19.3");
            TopologyProjection mapping = LiveDaprTopologyHarness.ProjectLiveObservation($"live-{probe}-{observation.AppId}", observation);
            Dictionary<string, string> digests = observation.InputDigests.ToDictionary(
                pair => $"mounted/{probe}/{observation.AppId}/{pair.Key}", static pair => pair.Value, StringComparer.Ordinal);
            projections.Add(mapping with { SourceFileDigests = digests });
        }

        (TopologyDriftEvidenceDocument evidence, string json) = TopologyDriftEvidenceEmitter.BuildAndSanitize(
            $"hexalith-eventstore-story-5.8-live-{probe}", observations[0].RuntimeVersion, projections, [], observations,
            knownSecrets: secrets, probeOutcomes: outcomes);
        evidence.ProbeOutcomes.Count.ShouldBe(outcomes.Count);
        evidence.LiveObservations.Count.ShouldBe(observations.Length);
        evidence.ContentSha256.ShouldBe(TopologyDriftEvidenceEmitter.ComputeContentSha256(evidence));
        using (JsonDocument sealedDoc = JsonDocument.Parse(json))
        {
            JsonElement sealedOutcomes = sealedDoc.RootElement.GetProperty("probeOutcomes");
            sealedOutcomes.EnumerateObject().Count().ShouldBe(outcomes.Count);
            foreach ((string key, string expectedValue) in outcomes)
            {
                sealedOutcomes.GetProperty(key).GetString().ShouldBe(expectedValue);
            }
        }

        if (probe == "broker")
        {
            evidence.InputFileSha256Digests.ShouldContainKey("mounted/broker/eventstore-test-subscriber/pubsub.yaml");
        }

        _ = TopologyDriftEvidenceEmitter.TryWriteOptInEvidence(evidence, json);
        return json;
    }

    /// <summary>Requires the same post-action line to identify both the exact topic and the denial.</summary>
    internal static bool HasTopicDenial(string logs, int start, string topic)
        => logs[start..].Split('\n').Any(line => line.Contains("not allowed", StringComparison.OrdinalIgnoreCase)
            && line.Split([' ', '\t', '"', '\'', '\\', ':', ',', '[', ']', '(', ')', '='], StringSplitOptions.RemoveEmptyEntries)
                .Contains(topic, StringComparer.Ordinal));

    private static async Task<string> AssertBrokerDenialAsync(HttpResponseMessage response, string code, HttpStatusCode status)
    {
        string body = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken).ConfigureAwait(true);
        response.StatusCode.ShouldBe(status, body);
        using JsonDocument error = JsonDocument.Parse(body);
        error.RootElement.GetProperty("errorCode").GetString().ShouldBe(code, body);
        return $"HTTP {(int)response.StatusCode} {code}";
    }

    private static async Task<string> AssertStateDenialAsync(HttpResponseMessage response, LiveDaprSidecarHandle sidecar)
    {
        if (sidecar.DaprApiToken is not null)
        {
            response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
            return response.StatusCode.ToString();
        }

        string body = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken).ConfigureAwait(true);
        bool isolated = sidecar.AppId == "sample";
        response.StatusCode.ShouldBe(isolated ? HttpStatusCode.InternalServerError : HttpStatusCode.BadRequest, body);
        using JsonDocument error = JsonDocument.Parse(body);
        string code = error.RootElement.GetProperty("errorCode").GetString()!;
        code.ShouldBe(isolated ? "ERR_STATE_STORE_NOT_CONFIGURED" : "ERR_STATE_STORE_NOT_FOUND");
        return $"HTTP {(int)response.StatusCode} {code}";
    }

    private static string? ReadTopic(string body)
    {
        using JsonDocument document = JsonDocument.Parse(body);
        return document.RootElement.GetProperty("topic").GetString();
    }

    private static string? ReadDeliveryId(string body)
    {
        using JsonDocument document = JsonDocument.Parse(body);
        return document.RootElement.GetProperty("data").GetProperty("runId").GetString();
    }

    /// <summary>Derives an independent live sidecar expectation from the AppHost run-mode projection.</summary>
    internal static TopologyProjection DeriveExpectedLiveProjection(
        TopologyProjection appHostRun,
        string appId,
        int? allocatedPort = null,
        IReadOnlyList<SubscriptionTopologyEntry>? subscriptions = null)
    {
        WorkloadTopologyEntry workload = appHostRun.Workloads.Single(w => string.Equals(w.AppId, appId, StringComparison.Ordinal));
        Dictionary<string, string> loadedComponents = new(StringComparer.Ordinal);
        foreach (string compName in workload.ReferencedComponents)
        {
            ComponentTopologyEntry comp = appHostRun.Components.Single(c => string.Equals(c.Name, compName, StringComparison.Ordinal));
            loadedComponents[comp.Name] = $"{comp.Type}/{comp.Version}";
        }

        List<string> expectedArgs = ["--app-id", workload.AppId];
        if (workload.AppHealthEnabled)
        {
            expectedArgs.Add("--enable-app-health-check");
            if (!string.IsNullOrWhiteSpace(workload.AppHealthPath))
            {
                expectedArgs.Add("--app-health-check-path");
                expectedArgs.Add(workload.AppHealthPath);
            }
        }

        string? configRelativePath = workload.ReceivingSidecarConfigRelativePath
            ?? (workload.ReceivingSidecarConfigFile is { } fallbackConfig
                ? $"src/Hexalith.EventStore.AppHost/DaprComponents/{fallbackConfig}"
                : null);
        Dictionary<string, string> expectedInputDigests = new(StringComparer.Ordinal);
        if (!string.IsNullOrWhiteSpace(configRelativePath))
        {
            string configFileName = Path.GetFileName(configRelativePath.Replace('\\', '/'));
            expectedArgs.Add("--config");
            expectedArgs.Add(Path.Combine(Hexalith.EventStore.Aspire.RepositoryProjectPaths.GetRepositoryRoot(), configRelativePath));
            expectedInputDigests[configFileName] = appHostRun.SourceFileDigests[configRelativePath];
        }

        bool expectsResiliency = workload.MountedResourceFiles.Contains("resiliency.yaml", StringComparer.Ordinal);
        string? resiliencyRelativePath = expectsResiliency
            ? workload.ResiliencyConfigRelativePath ?? "src/Hexalith.EventStore.AppHost/DaprComponents/resiliency.yaml"
            : null;
        if (resiliencyRelativePath is not null)
        {
            expectedInputDigests["resiliency.yaml"] = appHostRun.SourceFileDigests[resiliencyRelativePath];
        }

        TopologyProjection expected = LiveDaprTopologyHarness.ProjectLiveObservation(
            $"expected-live-{appId}",
            new LiveSidecarObservation(
                AppId: workload.AppId,
                RuntimeVersion: appHostRun.Posture.DaprRuntimeVersion,
                EffectiveArgs: expectedArgs,
                LoadedComponents: loadedComponents,
                LoadedSubscriptions: subscriptions ?? [],
                AppHealthEndpointVerified: workload.AppHealthEnabled,
                ResiliencyLoaded: expectsResiliency,
                SanitizedLogs: string.Empty)
            {
                InputDigests = expectedInputDigests,
            });
        return expected with
        {
            Workloads = [expected.Workloads.Single() with
            {
                DaprHttpPort = allocatedPort,
                ReceivingPolicySha256 = configRelativePath is not null ? appHostRun.SourceFileDigests[configRelativePath] : null,
                ResiliencyPolicySha256 = resiliencyRelativePath is not null ? appHostRun.SourceFileDigests[resiliencyRelativePath] : null,
                PlacementHostAddress = string.Empty,
                SchedulerHostAddress = string.Empty,
                MountedResourceFiles = workload.MountedResourceFiles,
            }],
        };
    }

    private static async Task<HttpResponseMessage> PostStateAsync(
        HttpClient client,
        string daprHttpEndpoint,
        string storeName,
        string key,
        string value,
        string? daprApiToken = null,
        CancellationToken cancellationToken = default)
    {
        string body = JsonSerializer.Serialize(new[] { new { key, value } });
        using HttpRequestMessage request = new(HttpMethod.Post, $"{daprHttpEndpoint}/v1.0/state/{storeName}")
        {
            Content = new StringContent(body, Encoding.UTF8, "application/json"),
        };
        if (!string.IsNullOrEmpty(daprApiToken))
        {
            request.Headers.Add("dapr-api-token", daprApiToken);
        }

        return await client.SendAsync(request, cancellationToken).ConfigureAwait(false);
    }

    private static async Task<HttpResponseMessage> InvokeAsync(
        HttpClient client,
        LiveDaprSidecarHandle caller,
        string targetAppId,
        HttpMethod method,
        string methodPath,
        string tenantHeader)
    {
        using HttpRequestMessage request = new(method, $"{caller.HttpEndpoint}/v1.0/invoke/{targetAppId}/method/{methodPath}");
        request.Headers.Add("x-hexalith-tenant", tenantHeader);
        request.Headers.Add("x-caller-app-id", caller.AppId);
        if (method == HttpMethod.Post)
        {
            request.Content = new StringContent("""{"probe":true}""", Encoding.UTF8, "application/json");
        }

        return await client.SendAsync(request, TestContext.Current.CancellationToken).ConfigureAwait(false);
    }

    private static async Task<HttpResponseMessage> PublishAsync(
        HttpClient client,
        string daprHttpEndpoint,
        string pubsubName,
        string topic,
        string jsonPayload)
    {
        using HttpRequestMessage request = new(HttpMethod.Post, $"{daprHttpEndpoint}/v1.0/publish/{pubsubName}/{topic}")
        {
            Content = new StringContent(jsonPayload, Encoding.UTF8, "application/json"),
        };
        return await client.SendAsync(request, TestContext.Current.CancellationToken).ConfigureAwait(false);
    }

    /// <summary>Identifies the Dapr policy denial without storing the response body.</summary>
    internal static bool IsPolicyDenial(string body)
        => body.Contains("access control policy has denied access", StringComparison.OrdinalIgnoreCase);

    private static async Task WaitForSidecarDenyAclAsync(
        HttpClient client,
        string callerEndpoint,
        string targetAppId,
        string path,
        CancellationToken cancellationToken)
    {
        DateTimeOffset deadline = DateTimeOffset.UtcNow.AddSeconds(12);
        string trimmedPath = path.TrimStart('/');
        string lastObservation = "<no-response>";
        while (DateTimeOffset.UtcNow < deadline)
        {
            try
            {
                using HttpResponseMessage response = await client
                    .GetAsync($"{callerEndpoint}/v1.0/invoke/{targetAppId}/method/{trimmedPath}", cancellationToken)
                    .ConfigureAwait(false);
                string body = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
                lastObservation = $"HTTP {(int)response.StatusCode}";
                if (response.StatusCode == HttpStatusCode.Forbidden && IsPolicyDenial(body))
                {
                    return;
                }
            }
            catch (HttpRequestException ex)
            {
                lastObservation = ex.Message;
            }
            catch (TaskCanceledException ex) when (!cancellationToken.IsCancellationRequested)
            {
                lastObservation = ex.Message;
            }

            await Task.Delay(200, cancellationToken).ConfigureAwait(false);
        }

        throw new TimeoutException($"Timed out waiting for sidecar ACL denial from '{callerEndpoint}' to '{targetAppId}/{trimmedPath}'. Last response: {lastObservation}");
    }

    private static async Task WaitForServiceInvocationReadyAsync(
        HttpClient client,
        LiveDaprSidecarHandle caller,
        string targetAppId,
        string path,
        CancellationToken cancellationToken)
    {
        DateTimeOffset deadline = DateTimeOffset.UtcNow.AddSeconds(12);
        string trimmedPath = path.TrimStart('/');
        string lastObservation = "<no-response>";
        while (DateTimeOffset.UtcNow < deadline)
        {
            try
            {
                using HttpResponseMessage response = await InvokeAsync(client, caller, targetAppId, HttpMethod.Get, trimmedPath, "probe")
                    .ConfigureAwait(false);
                string body = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
                lastObservation = $"HTTP {(int)response.StatusCode}: {body}";
                if (response.StatusCode == HttpStatusCode.OK)
                {
                    return;
                }
            }
            catch (HttpRequestException ex)
            {
                lastObservation = ex.Message;
            }
            catch (TaskCanceledException ex) when (!cancellationToken.IsCancellationRequested)
            {
                lastObservation = ex.Message;
            }

            await Task.Delay(200, cancellationToken).ConfigureAwait(false);
        }

        throw new TimeoutException($"Timed out waiting for service invocation discovery from '{caller.AppId}' to '{targetAppId}/{trimmedPath}'. Last response: {lastObservation}");
    }

    private static async Task WaitUntilAsync(Func<bool> predicate, TimeSpan timeout, CancellationToken cancellationToken)
    {
        DateTimeOffset deadline = DateTimeOffset.UtcNow.Add(timeout);
        while (DateTimeOffset.UtcNow < deadline)
        {
            if (predicate())
            {
                return;
            }

            await Task.Delay(150, cancellationToken).ConfigureAwait(false);
        }

        predicate().ShouldBeTrue($"Condition did not become true within {timeout.TotalSeconds}s.");
    }
}
