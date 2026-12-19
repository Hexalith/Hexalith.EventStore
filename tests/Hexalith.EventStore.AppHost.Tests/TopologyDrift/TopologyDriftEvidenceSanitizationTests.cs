using System.Text;

using Hexalith.EventStore.Aspire;

namespace Hexalith.EventStore.AppHost.Tests.TopologyDrift;

/// <summary>
/// Story 5.8 (R15): verifies deterministic sanitized SHA-256 runtime evidence emission, pre-hash
/// scrubbing of workspace paths, bearer/JWT/API tokens, credentials, connection strings, raw payloads,
/// and tenant inventories, leak-detector fail-closed throwing, and opt-in disk output confinement.
/// </summary>
public sealed class TopologyDriftEvidenceSanitizationTests
{
    /// <summary>
    /// Verifies that workspace paths, bearer/JWT tokens, connection strings, API secrets, raw payloads,
    /// and tenant identifiers are scrubbed BEFORE <c>ContentSha256</c> is computed while preserving
    /// git SHA, model ID, YAML SHA-256 digests, <c>daprd</c> version, findings, observations,
    /// <c>Unproven</c> limits, and UTC timestamp.
    /// </summary>
    [Fact]
    public void BuildSanitizeAndHash_ScrubsAllSensitiveClassesBeforeComputingContentSha256()
    {
        string repoRoot = RepositoryProjectPaths.GetRepositoryRoot();
        string fakeJwt = BuildSyntheticJwt();
        string pgPass = $"pg-{Guid.NewGuid():N}";
        string sbKey = $"sb-{Guid.NewGuid():N}=";
        string rabbitPass = $"rmq-{Guid.NewGuid():N}";
        string quotedPass = $"qpg-{Guid.NewGuid():N}";
        string singleTok = $"sqt-{Guid.NewGuid():N}";
        string jsonClientSec = $"jcs-{Guid.NewGuid():N}";
        string libpqPass = $"lpq-{Guid.NewGuid():N}";
        string fakePgConn = string.Join(';', ["Host=prod-pg.internal", "Port=5432", "Username=es_role", $"Password={pgPass}", "Database=events"]);
        string fakeSbConn = string.Join(';', ["Endpoint=sb://prod-ns.servicebus.windows.net/", "SharedAccessKeyName=Root", $"SharedAccessKey={sbKey}"]);
        string fakeRabbitUri = string.Concat("amqp://", "rabbituser", ":", rabbitPass, "@broker.internal:5672/");
        string fakeApiSecret = $"tok-{Guid.NewGuid():N}";
        string fakeLibpqConn = string.Join(' ', ["host=pg.internal", "port=5432", "user=es", $"password={libpqPass}", "dbname=events", "sslmode=require"]);
        string fakeRawPayload = """{"aggregateId":"order-42","amount":9999,"ssn":"123-45-6789"}""";
        string fakeTenant = "tenant-enterprise-77";

        TopologyProjection candidate = CandidateContractTopologyProjector.ProjectRepositoryContracts();
        LiveSidecarObservation taintedObs = new(
            AppId: "eventstore",
            RuntimeVersion: "1.19.3",
            EffectiveArgs:
            [
                "--app-id", "eventstore",
                "--resources-path", Path.Combine(repoRoot, "src", "Hexalith.EventStore.AppHost", "DaprComponents"),
                "--config", "/tmp/secret-run/accesscontrol.yaml",
            ],
            LoadedComponents: new Dictionary<string, string>(StringComparer.Ordinal)
            {
                ["statestore"] = "state.redis/v1",
            },
            LoadedSubscriptions:
            [
                new SubscriptionTopologyEntry(
                    "sub-1",
                    "pubsub",
                    $"{fakeTenant}.orders.events",
                    "/domain-events",
                    $"deadletter.{fakeTenant}.orders.events",
                    false,
                    ["eventstore"]),
            ],
            AppHealthEndpointVerified: true,
            ResiliencyLoaded: true,
            SanitizedLogs:
                $"Authorization: Bearer {fakeJwt} | {string.Concat("APP_API_TOKEN", "=", fakeApiSecret)} | {string.Concat("password", "=\"", quotedPass, "\"")} | {string.Concat("APP_API_TOKEN", "='", singleTok, "'")} | {string.Concat("\"client_secret\"", ":\"", jsonClientSec, "\"")} | {fakeLibpqConn} | {fakePgConn} | {fakeSbConn} | {fakeRabbitUri} | rawPayload={fakeRawPayload} | \\\"payload\\\":{{\\\"nested\\\":{{\\\"ssn\\\":\\\"999-88-7777\\\"}}}} | \"payload\":[{{\"ssn\":\"888-77-6666\"}}] | tenant={fakeTenant} | acme | globex");

        DateTimeOffset fixedUtc = new(2026, 12, 14, 10, 0, 0, TimeSpan.Zero);
        (TopologyDriftEvidenceDocument doc, string json) = TopologyDriftEvidenceEmitter.BuildAndSanitize(
            modelId: "hexalith-eventstore-story-5.8",
            daprRuntimeVersion: "1.19.3",
            projections: [candidate],
            comparisonResults: [],
            liveObservations: [taintedObs],
            capturedAtUtc: fixedUtc,
            gitCommitSha: "131e078c656b88a717fdda39d31f2eb1360b1993",
            knownTenantIds: [fakeTenant, "acme", "globex"],
            knownRawPayloads: [fakeRawPayload],
            knownSecrets: [fakeApiSecret, pgPass, rabbitPass]);

        // Metadata bindings preserved.
        doc.SchemaVersion.ShouldBe(TopologyDriftEvidenceEmitter.SchemaVersion);
        doc.GitCommitSha.ShouldBe("131e078c656b88a717fdda39d31f2eb1360b1993");
        doc.ModelId.ShouldBe("hexalith-eventstore-story-5.8");
        doc.DaprRuntimeVersion.ShouldBe("1.19.3");
        doc.CapturedAtUtc.ShouldBe(fixedUtc);
        doc.InputFileSha256Digests.ShouldContainKey("docs/architecture/candidates/eventstore-postgresql-state-stores.yaml");
        doc.InputFileSha256Digests["docs/architecture/candidates/eventstore-postgresql-state-stores.yaml"].Length.ShouldBe(64);
        doc.UnprovenLimits.ShouldNotBeEmpty();
        doc.LaneStatuses.ShouldContain(static l => l.LaneId == "production-postgresql-kafka-v1" && l.State == LaneVerificationState.Unproven);

        // ContentSha256 is deterministic and matches post-sanitization canonical JSON.
        doc.ContentSha256.Length.ShouldBe(64);
        doc.ContentSha256.ShouldBe(TopologyDriftEvidenceEmitter.ComputeContentSha256(doc));

        // Zero sensitive data survived anywhere in the serialized JSON (including host path suffixes).
        json.ShouldNotContain(repoRoot);
        json.ShouldNotContain("/tmp/secret-run");
        json.ShouldNotContain("secret-run");
        doc.LiveObservations.Single().EffectiveArgs.Last().ShouldBe("accesscontrol.yaml");
        doc.NormalizedMappings.Single().GetProperty("workloads")[0].GetProperty("receivingSidecarConfigFile").GetString().ShouldBe("accesscontrol.yaml");
        json.ShouldNotContain(fakeJwt);
        json.ShouldNotContain(pgPass);
        json.ShouldNotContain(quotedPass);
        json.ShouldNotContain(singleTok);
        json.ShouldNotContain(jsonClientSec);
        json.ShouldNotContain(libpqPass);
        json.ShouldNotContain(sbKey);
        json.ShouldNotContain(rabbitPass);
        json.ShouldNotContain(fakeApiSecret);
        json.ShouldNotContain("123-45-6789");
        json.ShouldNotContain("999-88-7777");
        json.ShouldNotContain("888-77-6666");
        json.ShouldNotContain(fakeTenant);
        json.ShouldNotContain("acme");
        json.ShouldNotContain("globex");
    }

    /// <summary>
    /// Proves that <see cref="TopologyEvidenceSanitizer.AssertZeroSensitiveLeaks"/> throws
    /// <see cref="InvalidOperationException"/> independently for every sensitive leak class.
    /// </summary>
    [Theory]
    [InlineData("jwt-auth-header", "JWT")]
    [InlineData("pg-conn", "connection string")]
    [InlineData("libpq-conn", "connection string")]
    [InlineData("amqp-uri", "connection string")]
    [InlineData("api-token", "secret")]
    [InlineData("quoted-password", "secret")]
    [InlineData("single-quoted-token", "secret")]
    [InlineData("json-client-secret", "secret")]
    [InlineData("posix-home", "path")]
    [InlineData("posix-mnt", "path")]
    [InlineData("posix-workspaces", "path")]
    [InlineData("posix-private", "path")]
    [InlineData("posix-srv", "path")]
    [InlineData("windows-path", "path")]
    [InlineData("raw-payload-object", "payload")]
    [InlineData("payload-array", "payload")]
    [InlineData("escaped-nested-payload", "payload")]
    [InlineData("tenant-id", "tenant")]
    public void LeakDetector_ThrowsWhenAnySensitiveClassSurvives(string leakKind, string expectedReasonFragment)
    {
        string synthetic = $"v-{Guid.NewGuid():N}";
        string leakyJson = leakKind switch
        {
            "jwt-auth-header" => $$"""{"log":"{{string.Concat("Bearer", " ", BuildSyntheticJwt())}}"}""",
            "pg-conn" => $$"""{"log":"{{string.Join(';', ["Host=db.prod", $"Password={synthetic}", "Database=es"])}}"}""",
            "libpq-conn" => $$"""{"log":"{{string.Join(' ', ["host=pg.prod.internal", "port=5432", "user=es", $"password={synthetic}", "dbname=events", "sslmode=require"])}}"}""",
            "amqp-uri" => $$"""{"log":"{{string.Concat("amqp://", "u", ":", synthetic, "@broker:5672/")}}"}""",
            "api-token" => $$"""{"log":"{{string.Concat("APP_API_TOKEN", "=", synthetic)}}"}""",
            "quoted-password" => $$"""{"log":"{{string.Concat("password", "=\\\"", synthetic, "\\\"")}}"}""",
            "single-quoted-token" => $$"""{"log":"{{string.Concat("APP_API_TOKEN", "='", synthetic, "'")}}"}""",
            "json-client-secret" => $$"""{{{string.Concat("\"client_secret\"", ":\"", synthetic, "\"")}}}""",
            "posix-home" => """{"log":"/home/administrator/projects/hexalith/eventstore/file.yaml"}""",
            "posix-mnt" => """{"log":"/mnt/c/repo/file.yaml"}""",
            "posix-workspaces" => """{"log":"/workspaces/eventstore/file.yaml"}""",
            "posix-private" => """{"log":"/private/var/tmp/file.yaml"}""",
            "posix-srv" => """{"log":"/srv/eventstore/file.yaml"}""",
            "windows-path" => """{"log":"C:\\Users\\admin\\repo\\file.yaml"}""",
            "raw-payload-object" => """{"rawPayload":{"orderId":"123"}}""",
            "payload-array" => """{"payload":[{"orderId":"123"}]}""",
            "escaped-nested-payload" => """{"log":"{\"payload\":{\"nested\":{\"ssn\":\"123\"}}}"}""",
            "tenant-id" => """{"topic":"tenant-alpha.orders.events"}""",
            _ => throw new ArgumentOutOfRangeException(nameof(leakKind)),
        };

        InvalidOperationException ex = Should.Throw<InvalidOperationException>(
            () => TopologyEvidenceSanitizer.AssertZeroSensitiveLeaks(leakyJson));
        ex.Message.ShouldContain(expectedReasonFragment, Case.Insensitive);
    }

    /// <summary>
    /// Proves that JSON-escaped sensitive values (including quotes, plus signs, angle brackets, ampersands,
    /// apostrophes, and backslashes) cannot bypass <see cref="TopologyEvidenceSanitizer.AssertZeroSensitiveLeaks"/>.
    /// </summary>
    [Fact]
    public void LeakDetector_CatchesJsonEscapedSensitiveValues()
    {
        string sensitiveWithSpecialChars = """token+val<1>&'secret'\"path\end""";
        string serialized = System.Text.Json.JsonSerializer.Serialize(new { note = sensitiveWithSpecialChars });

        InvalidOperationException ex = Should.Throw<InvalidOperationException>(
            () => TopologyEvidenceSanitizer.AssertZeroSensitiveLeaks(serialized, [sensitiveWithSpecialChars]));
        ex.Message.ShouldContain("sensitive value", Case.Insensitive);
    }

    /// <summary>
    /// Proves that deeply nested JSON payload objects and expanded POSIX host paths
    /// (<c>/mnt/</c>, <c>/workspaces/</c>, <c>/private/</c>, <c>/srv/</c>) are fully scrubbed before hashing.
    /// </summary>
    [Fact]
    public void Sanitizer_ScrubsNestedJsonPayloadObjectsAndExpandedPosixHostPaths()
    {
        TopologyProjection candidate = CandidateContractTopologyProjector.ProjectRepositoryContracts();
        LiveSidecarObservation nestedObs = new(
            AppId: "eventstore",
            RuntimeVersion: "1.19.3",
            EffectiveArgs:
            [
                "--resources-path", "/workspaces/eventstore/components",
                "--config", "/mnt/d/work/acl.yaml",
                "--log-path", "/private/tmp/run.log",
                "--data-dir", "/srv/dapr/state",
            ],
            LoadedComponents: new Dictionary<string, string>(StringComparer.Ordinal),
            LoadedSubscriptions: [],
            AppHealthEndpointVerified: true,
            ResiliencyLoaded: true,
            SanitizedLogs: """rawPayload={"outer":{"inner":{"secretField":"do-not-leak-nested","amount":42}}}""");

        (TopologyDriftEvidenceDocument doc, string json) = TopologyDriftEvidenceEmitter.BuildAndSanitize(
            modelId: "hexalith-eventstore-nested-test",
            daprRuntimeVersion: "1.19.3",
            projections: [candidate],
            comparisonResults: [],
            liveObservations: [nestedObs]);

        doc.ContentSha256.Length.ShouldBe(64);
        json.ShouldNotContain("do-not-leak-nested");
        json.ShouldNotContain("/workspaces/");
        json.ShouldNotContain("/mnt/");
        json.ShouldNotContain("/private/");
        json.ShouldNotContain("/srv/");
    }

    /// <summary>
    /// Proves that merging <see cref="ProviderLaneStatus"/> entries by <c>LaneId</c> uses worst-status-wins
    /// (<see cref="LaneVerificationState.Failed"/> overrides <see cref="LaneVerificationState.Unproven"/>,
    /// which overrides <see cref="LaneVerificationState.Verified"/>).
    /// </summary>
    [Fact]
    public void Emitter_MergesDuplicateLaneIdsUsingWorstStatusWins()
    {
        TopologyProjection baseProj = CandidateContractTopologyProjector.ProjectRepositoryContracts();
        TopologyProjection verifiedFirst = baseProj with
        {
            SourceName = "source-a",
            LaneStatuses =
            [
                new ProviderLaneStatus("shared-lane", "state.postgresql", "hosted", LaneVerificationState.Verified, "Claimed verified first.", "5.8"),
                new ProviderLaneStatus("failed-lane", "pubsub.kafka", "hosted", LaneVerificationState.Unproven, "Unproven first.", "5.8"),
            ],
        };
        TopologyProjection unprovenSecond = baseProj with
        {
            SourceName = "source-b",
            LaneStatuses =
            [
                new ProviderLaneStatus("shared-lane", "state.postgresql", "hosted", LaneVerificationState.Unproven, "Actually unproven.", "5.7"),
                new ProviderLaneStatus("failed-lane", "pubsub.kafka", "hosted", LaneVerificationState.Failed, "Failed check.", "5.8"),
            ],
        };

        (TopologyDriftEvidenceDocument doc, _) = TopologyDriftEvidenceEmitter.BuildAndSanitize(
            modelId: "hexalith-eventstore-lane-merge",
            daprRuntimeVersion: "1.19.3",
            projections: [verifiedFirst, unprovenSecond],
            comparisonResults: []);

        doc.LaneStatuses.Single(static l => l.LaneId == "shared-lane").State.ShouldBe(LaneVerificationState.Unproven);
        doc.LaneStatuses.Single(static l => l.LaneId == "failed-lane").State.ShouldBe(LaneVerificationState.Failed);
    }

    /// <summary>
    /// Verifies that opt-in disk emission refuses any path inside the tracked repository or forbidden
    /// evidence directories (<c>_bmad-output/**/evidence/</c>, <c>docs/evidence/</c>), while cleanly
    /// writing verified JSON when pointed outside the repository.
    /// </summary>
    [Fact]
    public void OptInDiskOutput_RefusesTrackedRepositoryPathsAndWritesOutsideRepo()
    {
        TopologyProjection candidate = CandidateContractTopologyProjector.ProjectRepositoryContracts();
        (TopologyDriftEvidenceDocument doc, string json) = TopologyDriftEvidenceEmitter.BuildAndSanitize(
            modelId: "hexalith-eventstore-story-5.8",
            daprRuntimeVersion: "1.19.3",
            projections: [candidate],
            comparisonResults: []);

        string repoRoot = RepositoryProjectPaths.GetRepositoryRoot();

        // Refuses repository root, _bmad-output/**/evidence, and docs/evidence.
        _ = Should.Throw<InvalidOperationException>(() =>
            TopologyDriftEvidenceEmitter.TryWriteOptInEvidence(doc, json, Path.Combine(repoRoot, "_bmad-output", "evidence")));
        _ = Should.Throw<InvalidOperationException>(() =>
            TopologyDriftEvidenceEmitter.TryWriteOptInEvidence(doc, json, Path.Combine(repoRoot, "docs", "evidence")));
        _ = Should.Throw<InvalidOperationException>(() =>
            TopologyDriftEvidenceEmitter.TryWriteOptInEvidence(doc, json, Path.Combine(repoRoot, "tests")));

        // Default (unset env var) writes nothing.
        string? savedEnv = Environment.GetEnvironmentVariable(TopologyDriftEvidenceEmitter.OptInEvidenceDirectoryEnvironmentVariable);
        try
        {
            Environment.SetEnvironmentVariable(TopologyDriftEvidenceEmitter.OptInEvidenceDirectoryEnvironmentVariable, null);
            TopologyDriftEvidenceEmitter.TryWriteOptInEvidence(doc, json).ShouldBeNull();
        }
        finally
        {
            Environment.SetEnvironmentVariable(TopologyDriftEvidenceEmitter.OptInEvidenceDirectoryEnvironmentVariable, savedEnv);
        }

        // External temp directory outside repo writes cleanly with exact ContentSha256.
        DirectoryInfo externalDir = Directory.CreateTempSubdirectory("hexalith-drift-evidence-out-");
        try
        {
            string? writtenPath = TopologyDriftEvidenceEmitter.TryWriteOptInEvidence(doc, json, externalDir.FullName);
            writtenPath.ShouldNotBeNull();
            File.Exists(writtenPath).ShouldBeTrue();
            string readBack = File.ReadAllText(writtenPath);
            readBack.ShouldBe(json);
            TopologyEvidenceSanitizer.AssertZeroSensitiveLeaks(readBack);
        }
        finally
        {
            if (externalDir.Exists)
            {
                externalDir.Delete(recursive: true);
            }
        }
    }

    /// <summary>Opaque values and tenant-prefixed topics must be absent across mappings and both finding lists.</summary>
    [Fact]
    public void OpaqueFindingsAndUnlistedTopicsAreScrubbedBeforeHashing()
    {
        const string Opaque = "unlisted-opaque-913";
        const string Other = "another-opaque-827";
        const string Tenant = "northwind";
        TopologyProjection deploy = DeployTemplateVariantProjector.ProjectVariantPair();
        deploy = deploy with
        {
            Components = [.. deploy.Components.Select(c => c.Name == "pubsub" ? c with
            {
                PrincipalRef = Opaque,
                ProviderOwnedMetadata = new Dictionary<string, string>(c.ProviderOwnedMetadata) { ["authType"] = Opaque },
            } : c)],
            Workloads = [.. deploy.Workloads.Select(w => w.AppId == "eventstore"
                ? w with { PrincipalReferences = [Opaque] } : w)],
        };
        TopologyProjection platform = PlatformDescriptorTopologyProjector.ProjectRepositoryModuleManifest();
        TopologyDriftFinding finding = new("provider", "store", "providerOwnedMetadata.setting", Opaque, Other);
        TopologyDriftComparisonResult comparison = new("baseline", "provider",
            [finding, new("provider", "pubsub:northwind.orders.events", "topic", "deadletter.northwind.orders.events", "sample.counter.events")],
            [finding with { MatchedExceptionId = "fixture" }], []);
        (TopologyDriftEvidenceDocument doc, string json) = TopologyDriftEvidenceEmitter.BuildAndSanitize(
            "fixture", "1.19.3", [deploy, platform], [comparison]);
        TopologyEvidenceSanitizer.AssertZeroSensitiveLeaks(json, [Opaque, Other, Tenant, "sample.counter.events"]);
        doc.ContentSha256.ShouldBe(TopologyDriftEvidenceEmitter.ComputeContentSha256(doc));
        doc.LaneStatuses.ShouldNotContain(static lane =>
            lane.State == LaneVerificationState.Verified && lane.Scope.Contains("parity", StringComparison.Ordinal));
        doc.MatchedExceptionFindings.Single().Observed.ShouldBe("<redacted-value>");
        doc.UnapprovedFindings[0].Expected.ShouldBe("<redacted-value>");
    }

    /// <summary>Proves the retained document redacts actual probe topic tenants before sealing.</summary>
    [Fact]
    public void EmittedMappingsBindReviewAndRejectUnknownCommit()
    {
        TopologyProjection review = AdminActivityReviewProjector.Project(CandidateContractTopologyProjector.ProjectRepositoryContracts());
        SubscriptionTopologyEntry subscription = new("pubsub:alpha.counter.events", "pubsub",
            "alpha.counter.events", "/domain-events", "deadletter.alpha.counter.events", false, ["eventstore"]);
        LiveSidecarObservation observation = new("eventstore", "1.19.3", [], new Dictionary<string, string>(StringComparer.Ordinal),
            [subscription], true, true, "alpha.counter.events");
        TopologyProjection probe = review with { SourceName = "probe", Subscriptions = [subscription] };
        (TopologyDriftEvidenceDocument doc, string json) = TopologyDriftEvidenceEmitter.BuildAndSanitize(
            "review", "1.19.3", [review, probe], [], [observation]);
        doc.NormalizedMappings.Count.ShouldBe(2);
        doc.NormalizedMappings.Single(static m => m.GetProperty("sourceName").GetString() == "candidate-5.18-review")
            .GetProperty("profileId").GetString().ShouldBe("InvocationOnly");
        doc.ContentSha256.ShouldBe(TopologyDriftEvidenceEmitter.ComputeContentSha256(doc));
        Should.Throw<InvalidDataException>(() => TopologyDriftEvidenceEmitter.BuildAndSanitize(
            "review", "1.19.3", [probe], [], gitCommitSha: new string('0', 40)));
        DirectoryInfo directory = Directory.CreateTempSubdirectory("review-evidence-");
        try
        {
            string path = TopologyDriftEvidenceEmitter.TryWriteOptInEvidence(doc, json, directory.FullName)!;
            string retained = File.ReadAllText(path);
            retained.ShouldBe(json);
            retained.ShouldNotContain("alpha");
            TopologyEvidenceSanitizer.AssertZeroSensitiveLeaks(retained, ["alpha"]);
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }

    private static string BuildSyntheticJwt()
    {
        static string ToBase64Url(string text)
            => Convert.ToBase64String(Encoding.UTF8.GetBytes(text))
                .TrimEnd('=')
                .Replace('+', '-')
                .Replace('/', '_');

        string header = ToBase64Url("""{"alg":"RS256"}""");
        string payload = ToBase64Url($$"""{"sub":"probe-{{Guid.NewGuid():N}}"}""");
        string sig = ToBase64Url($"sig-{Guid.NewGuid():N}");
        return $"{header}.{payload}.{sig}";
    }
}
