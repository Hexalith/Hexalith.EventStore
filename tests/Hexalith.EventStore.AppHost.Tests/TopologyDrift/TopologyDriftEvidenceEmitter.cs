using System.Diagnostics;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

using Hexalith.EventStore.Aspire;

namespace Hexalith.EventStore.AppHost.Tests.TopologyDrift;

/// <summary>
/// Builds, sanitizes, validates, SHA-256-seals, and optionally writes runtime topology drift
/// evidence documents. Disk emission is strictly opt-in via <c>HEXALITH_TOPOLOGY_DRIFT_EVIDENCE_DIR</c>
/// and refuses any path inside the tracked repository tree.
/// </summary>
internal static class TopologyDriftEvidenceEmitter
{
    /// <summary>
    /// Environment variable enabling opt-in disk emission outside the tracked repository tree.
    /// </summary>
    public const string OptInEvidenceDirectoryEnvironmentVariable = "HEXALITH_TOPOLOGY_DRIFT_EVIDENCE_DIR";

    /// <summary>
    /// Canonical schema version for emitted evidence documents.
    /// </summary>
    public const string SchemaVersion = "hexalith.eventstore.topology-drift-evidence.v1";

    private static readonly JsonSerializerOptions CanonicalJsonOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        Converters = { new JsonStringEnumConverter() },
    };

    /// <summary>
    /// Builds a sanitized, SHA-256-sealed <see cref="TopologyDriftEvidenceDocument"/> and verifies
    /// that zero secrets, paths, payloads, or tenant IDs survive in the emitted JSON.
    /// </summary>
    /// <param name="modelId">Canonical model identifier.</param>
    /// <param name="daprRuntimeVersion">Bound or observed Dapr runtime version.</param>
    /// <param name="projections">Evaluated topology projections contributing file digests and lane statuses.</param>
    /// <param name="comparisonResults">Drift comparison outcomes.</param>
    /// <param name="liveObservations">Live sidecar observations, if any.</param>
    /// <param name="unprovenLimits">Explicit list of unproven qualification boundaries.</param>
    /// <param name="capturedAtUtc">Optional explicit UTC capture timestamp.</param>
    /// <param name="gitCommitSha">Optional explicit Git commit SHA (resolved from repository HEAD when omitted).</param>
    /// <param name="knownTenantIds">Optional known tenant IDs to scrub and verify absent.</param>
    /// <param name="knownRawPayloads">Optional known raw payloads to scrub and verify absent.</param>
    /// <param name="knownSecrets">Optional known secrets/tokens to scrub and verify absent.</param>
    /// <param name="probeOutcomes">Measured status and end-state observations for this probe.</param>
    /// <returns>The sealed <see cref="TopologyDriftEvidenceDocument"/> and its canonical JSON string.</returns>
    public static (TopologyDriftEvidenceDocument Document, string CanonicalJson) BuildAndSanitize(
        string modelId,
        string daprRuntimeVersion,
        IReadOnlyList<TopologyProjection> projections,
        IReadOnlyList<TopologyDriftComparisonResult> comparisonResults,
        IReadOnlyList<LiveSidecarObservation>? liveObservations = null,
        IReadOnlyList<string>? unprovenLimits = null,
        DateTimeOffset? capturedAtUtc = null,
        string? gitCommitSha = null,
        IReadOnlyList<string>? knownTenantIds = null,
        IReadOnlyList<string>? knownRawPayloads = null,
        IReadOnlyList<string>? knownSecrets = null,
        IReadOnlyDictionary<string, string>? probeOutcomes = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(modelId);
        ArgumentNullException.ThrowIfNull(projections);
        ArgumentNullException.ThrowIfNull(comparisonResults);

        SortedDictionary<string, string> digests = new(StringComparer.Ordinal);
        Dictionary<string, ProviderLaneStatus> laneStatusById = new(StringComparer.Ordinal);
        List<string> sources = [];
        foreach (TopologyProjection p in projections)
        {
            sources.Add(p.SourceName);
            foreach ((string relPath, string sha) in p.SourceFileDigests)
            {
                if (digests.TryGetValue(relPath, out string? previous) && previous != sha)
                {
                    throw new InvalidDataException($"Conflicting input digests for {relPath}.");
                }

                digests[relPath] = sha;
            }

            foreach (ProviderLaneStatus lane in p.LaneStatuses)
            {
                if (!laneStatusById.TryGetValue(lane.LaneId, out ProviderLaneStatus? existing)
                    || GetLaneSeverityRank(lane.State) > GetLaneSeverityRank(existing.State))
                {
                    laneStatusById[lane.LaneId] = lane;
                }
            }
        }

        List<ProviderLaneStatus> laneStatuses = [.. laneStatusById.Values.OrderBy(static l => l.LaneId, StringComparer.Ordinal)];

        List<TopologyDriftFinding> unapproved = comparisonResults.SelectMany(static r => r.UnapprovedFindings).ToList();
        List<TopologyDriftFinding> matched = comparisonResults.SelectMany(static r => r.MatchedExceptionFindings).ToList();
        List<string> limits = unprovenLimits is not null
            ? [.. unprovenLimits]
            : laneStatuses
                .Where(static l => l.State == LaneVerificationState.Unproven)
                .Select(static l => $"{l.LaneId} ({l.OwnerStory}): {l.Reason}")
                .ToList();

        TopologyDriftEvidenceDocument unsanitized = new(
            SchemaVersion: SchemaVersion,
            GitCommitSha: string.IsNullOrWhiteSpace(gitCommitSha) ? ResolveGitCommitSha() : gitCommitSha,
            ModelId: modelId,
            DaprRuntimeVersion: daprRuntimeVersion,
            CapturedAtUtc: capturedAtUtc ?? DateTimeOffset.UtcNow,
            InputFileSha256Digests: digests,
            EvaluatedSources: sources.Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal).ToList(),
            UnapprovedFindings: unapproved,
            MatchedExceptionFindings: matched,
            LaneStatuses: laneStatuses,
            LiveObservations: liveObservations ?? [],
            UnprovenLimits: limits,
            ContentSha256: string.Empty)
        {
            ProbeOutcomes = probeOutcomes ?? new Dictionary<string, string>(StringComparer.Ordinal),
            NormalizedMappings = [.. projections.OrderBy(static p => p.SourceName, StringComparer.Ordinal)
                .Select(static p => JsonSerializer.SerializeToElement(new
                {
                    p.SourceName,
                    p.ProfileId,
                    p.Posture,
                    Workloads = p.Workloads.Select(w => w with
                    {
                        PrincipalReferences = [.. w.PrincipalReferences.Select(reference =>
                            p.Components.Any(c => c.ProviderOwnedMetadata.Count != 0 && c.PrincipalRef == reference)
                                ? "<redacted-value>" : reference)],
                        ReceivingSidecarConfigFile = Path.GetFileName(w.ReceivingSidecarConfigFile?.Replace('\\', '/')),
                    }),
                    Components = p.Components.Select(static c => c with
                    {
                        PhysicalTarget = c.ProviderOwnedMetadata.Count > 0 ? "<redacted-value>" : c.PhysicalTarget,
                        PrincipalRef = c.ProviderOwnedMetadata.Count > 0 ? "<redacted-value>" : c.PrincipalRef,
                        ProviderOwnedMetadata = c.ProviderOwnedMetadata.ToDictionary(
                            static pair => pair.Key, static _ => "<redacted-value>", StringComparer.Ordinal),
                    }),
                    p.AclRules,
                    p.Subscriptions,
                    p.ResiliencyTargets,
                }, CanonicalJsonOptions))],
        };

        return SealSanitizedDocument(unsanitized, knownTenantIds, knownRawPayloads, knownSecrets);
    }

    /// <summary>
    /// Sanitizes an existing <see cref="TopologyDriftEvidenceDocument"/>, checks for zero sensitive
    /// leaks, computes <c>ContentSha256</c>, and returns the sealed document and canonical JSON.
    /// </summary>
    /// <param name="unsanitized">The raw evidence document.</param>
    /// <param name="knownTenantIds">Optional tenant identifiers to scrub and assert absent.</param>
    /// <param name="knownRawPayloads">Optional raw payloads to scrub and assert absent.</param>
    /// <param name="knownSecrets">Optional secrets to scrub and assert absent.</param>
    /// <param name="probeOutcomes">Measured status and end-state observations for this probe.</param>
    /// <returns>The sealed document and canonical JSON text.</returns>
    public static (TopologyDriftEvidenceDocument Document, string CanonicalJson) SealSanitizedDocument(
        TopologyDriftEvidenceDocument unsanitized,
        IReadOnlyList<string>? knownTenantIds = null,
        IReadOnlyList<string>? knownRawPayloads = null,
        IReadOnlyList<string>? knownSecrets = null)
    {
        if (unsanitized.GitCommitSha.Length != 40 || !unsanitized.GitCommitSha.All(Uri.IsHexDigit)
            || unsanitized.GitCommitSha.All(static c => c == '0'))
        {
            throw new InvalidDataException("Unproven: a valid Git commit SHA is required for topology evidence.");
        }

        TopologyDriftEvidenceDocument sanitized = TopologyEvidenceSanitizer.Sanitize(
            unsanitized,
            knownTenantIds,
            knownRawPayloads,
            knownSecrets);

        string preHashJson = SerializeCanonical(sanitized with { ContentSha256 = string.Empty });
        List<string> knownSensitive = BuildSensitiveAssertionList(knownTenantIds, knownRawPayloads, knownSecrets);
        TopologyEvidenceSanitizer.AssertZeroSensitiveLeaks(preHashJson, knownSensitive);

        string hash = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(preHashJson)));
        TopologyDriftEvidenceDocument sealedDoc = sanitized with { ContentSha256 = hash };
        string finalJson = SerializeCanonical(sealedDoc);
        TopologyEvidenceSanitizer.AssertZeroSensitiveLeaks(finalJson, knownSensitive);

        return (sealedDoc, finalJson);
    }

    /// <summary>
    /// Computes the expected <c>ContentSha256</c> for a sanitized <see cref="TopologyDriftEvidenceDocument"/>.
    /// </summary>
    /// <param name="document">The document to hash (with <c>ContentSha256</c> cleared before hashing).</param>
    /// <returns>The lowercase hexadecimal SHA-256 digest.</returns>
    public static string ComputeContentSha256(TopologyDriftEvidenceDocument document)
    {
        ArgumentNullException.ThrowIfNull(document);
        string preHashJson = SerializeCanonical(document with { ContentSha256 = string.Empty });
        return Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(preHashJson)));
    }

    /// <summary>
    /// Optionally writes sanitized evidence JSON to disk when <c>HEXALITH_TOPOLOGY_DRIFT_EVIDENCE_DIR</c>
    /// (or <paramref name="overrideDirectory"/>) is set, refusing any path inside the tracked repository tree.
    /// </summary>
    /// <param name="document">The sanitized, sealed evidence document.</param>
    /// <param name="canonicalJson">The canonical JSON representation of <paramref name="document"/>.</param>
    /// <param name="overrideDirectory">Optional explicit directory override for tests.</param>
    /// <returns>The written file path if opt-in output was requested; otherwise <see langword="null"/>.</returns>
    public static string? TryWriteOptInEvidence(
        TopologyDriftEvidenceDocument document,
        string canonicalJson,
        string? overrideDirectory = null)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentException.ThrowIfNullOrWhiteSpace(canonicalJson);

        string? targetDir = overrideDirectory ?? Environment.GetEnvironmentVariable(OptInEvidenceDirectoryEnvironmentVariable);
        if (string.IsNullOrWhiteSpace(targetDir))
        {
            return null;
        }

        string fullTarget = Path.GetFullPath(targetDir.Trim());
        string repoRoot = Path.GetFullPath(RepositoryProjectPaths.GetRepositoryRoot());
        string relativeToRepo = Path.GetRelativePath(repoRoot, fullTarget);
        bool isInsideRepo = !Path.IsPathRooted(relativeToRepo)
            && !string.Equals(relativeToRepo, "..", StringComparison.Ordinal)
            && !relativeToRepo.StartsWith(".." + Path.DirectorySeparatorChar, StringComparison.Ordinal)
            && !relativeToRepo.StartsWith(".." + Path.AltDirectorySeparatorChar, StringComparison.Ordinal);

        if (isInsideRepo
            || fullTarget.Contains("_bmad-output", StringComparison.OrdinalIgnoreCase)
            || fullTarget.Contains("docs" + Path.DirectorySeparatorChar + "evidence", StringComparison.OrdinalIgnoreCase)
            || fullTarget.Contains("docs/evidence", StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException(
                "Refusing to write topology drift evidence inside a tracked repository or forbidden evidence directory.");
        }

        if (document.ContentSha256 != ComputeContentSha256(document) || canonicalJson != SerializeCanonical(document))
        {
            throw new InvalidDataException("Evidence hash or canonical JSON mismatch.");
        }

        TopologyEvidenceSanitizer.AssertZeroSensitiveLeaks(canonicalJson);
        _ = Directory.CreateDirectory(fullTarget);
        string shortHash = document.ContentSha256.Length >= 12 ? document.ContentSha256[..12] : document.ContentSha256;
        string outputFile = Path.Combine(fullTarget, $"topology-drift-evidence-{shortHash}.json");
        File.WriteAllText(outputFile, canonicalJson, Encoding.UTF8);
        return outputFile;
    }

    private static int GetLaneSeverityRank(LaneVerificationState state)
        => state switch
        {
            LaneVerificationState.Failed => 3,
            LaneVerificationState.Unproven => 2,
            LaneVerificationState.Verified => 1,
            _ => 0,
        };

    private static string SerializeCanonical(TopologyDriftEvidenceDocument document)
        => JsonSerializer.Serialize(document, CanonicalJsonOptions);

    private static List<string> BuildSensitiveAssertionList(
        IReadOnlyList<string>? knownTenantIds,
        IReadOnlyList<string>? knownRawPayloads,
        IReadOnlyList<string>? knownSecrets)
    {
        List<string> list = [];
        if (knownTenantIds is not null)
        {
            list.AddRange(knownTenantIds);
        }

        if (knownRawPayloads is not null)
        {
            list.AddRange(knownRawPayloads);
        }

        if (knownSecrets is not null)
        {
            list.AddRange(knownSecrets);
        }

        return list;
    }

    private static string ResolveGitCommitSha()
    {
        ProcessStartInfo psi = new("git", "rev-parse --verify HEAD")
        {
            WorkingDirectory = RepositoryProjectPaths.GetRepositoryRoot(),
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true,
        };
        using Process process = Process.Start(psi) ?? throw new InvalidOperationException("Unproven: Git did not start.");
        if (!process.WaitForExit(3000))
        {
            process.Kill(entireProcessTree: true);
            process.WaitForExit();
            throw new TimeoutException("Unproven: Git HEAD lookup timed out.");
        }

        return process.ExitCode == 0 ? process.StandardOutput.ReadToEnd().Trim()
            : throw new InvalidOperationException("Unproven: unable to resolve Git HEAD.");
    }
}
