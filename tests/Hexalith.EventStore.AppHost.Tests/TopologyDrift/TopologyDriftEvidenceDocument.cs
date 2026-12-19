using System.Text.Json;

namespace Hexalith.EventStore.AppHost.Tests.TopologyDrift;

/// <summary>
/// Represents a deterministic, sanitized, SHA-256-sealed runtime topology drift evidence document.
/// </summary>
/// <param name="SchemaVersion">The evidence schema identifier.</param>
/// <param name="GitCommitSha">The Git commit SHA under verification.</param>
/// <param name="ModelId">The canonical topology model identifier.</param>
/// <param name="DaprRuntimeVersion">The bound or observed Dapr runtime version.</param>
/// <param name="CapturedAtUtc">The UTC timestamp when the evidence was captured.</param>
/// <param name="InputFileSha256Digests">Repository-relative input file paths mapped to lowercase hex SHA-256 digests.</param>
/// <param name="EvaluatedSources">The sorted source identifiers included in this evidence run.</param>
/// <param name="UnapprovedFindings">Any unapproved drift findings detected.</param>
/// <param name="MatchedExceptionFindings">Any drift findings matched to validated bounded exceptions.</param>
/// <param name="LaneStatuses">Explicit verification states across all local, production, and provider lanes.</param>
/// <param name="LiveObservations">Sanitized live sidecar runtime observations.</param>
/// <param name="UnprovenLimits">Explicit list of unexecuted or unproven qualification boundaries.</param>
/// <param name="ContentSha256">Lowercase hex SHA-256 digest computed after sanitization over canonical JSON with this field cleared.</param>
public sealed record TopologyDriftEvidenceDocument(
    string SchemaVersion,
    string GitCommitSha,
    string ModelId,
    string DaprRuntimeVersion,
    DateTimeOffset CapturedAtUtc,
    IReadOnlyDictionary<string, string> InputFileSha256Digests,
    IReadOnlyList<string> EvaluatedSources,
    IReadOnlyList<TopologyDriftFinding> UnapprovedFindings,
    IReadOnlyList<TopologyDriftFinding> MatchedExceptionFindings,
    IReadOnlyList<ProviderLaneStatus> LaneStatuses,
    IReadOnlyList<LiveSidecarObservation> LiveObservations,
    IReadOnlyList<string> UnprovenLimits,
    string ContentSha256)
{
    /// <summary>Gets measured sidecar and persisted outcomes, without keys, credentials or message bodies.</summary>
    public IReadOnlyDictionary<string, string> ProbeOutcomes { get; init; } = new Dictionary<string, string>(StringComparer.Ordinal);

    /// <summary>Gets the normalized, value-free mappings by evaluated source.</summary>
    public IReadOnlyList<JsonElement> NormalizedMappings { get; init; } = [];
}
