namespace Hexalith.EventStore.AppHost.Tests.TopologyDrift;

/// <summary>
/// Captures the deterministic outcome of comparing two <see cref="TopologyProjection"/> instances
/// against an explicit set of bounded exceptions.
/// </summary>
/// <param name="ExpectedSource">The canonical reference source name.</param>
/// <param name="ObservedSource">The observed source name.</param>
/// <param name="UnapprovedFindings">Findings that did not match any valid non-widening bounded exception.</param>
/// <param name="MatchedExceptionFindings">Findings matched explicitly to a validated bounded exception.</param>
/// <param name="UnusedExceptions">Supplied exceptions that did not match any observed delta.</param>
public sealed record TopologyDriftComparisonResult(
    string ExpectedSource,
    string ObservedSource,
    IReadOnlyList<TopologyDriftFinding> UnapprovedFindings,
    IReadOnlyList<TopologyDriftFinding> MatchedExceptionFindings,
    IReadOnlyList<BoundedTopologyException> UnusedExceptions)
{
    /// <summary>
    /// Gets a value indicating whether zero unapproved drift findings were detected.
    /// </summary>
    public bool IsMatch => UnapprovedFindings.Count == 0;

    /// <summary>
    /// Formats all unapproved findings as a deterministic multi-line diagnostic report.
    /// </summary>
    /// <returns>The formatted report text.</returns>
    public string FormatUnapprovedReport()
        => UnapprovedFindings.Count == 0
            ? "No unapproved topology drift findings."
            : string.Join(Environment.NewLine, UnapprovedFindings.Select(static f => f.ToDiagnosticString()));
}
