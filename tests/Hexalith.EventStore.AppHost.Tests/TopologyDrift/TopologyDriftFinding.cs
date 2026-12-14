namespace Hexalith.EventStore.AppHost.Tests.TopologyDrift;

/// <summary>
/// Represents an exact, structured topology drift mismatch reporting source, resource, field, expected, and observed values.
/// </summary>
/// <param name="Source">The observed source identifier where drift was detected.</param>
/// <param name="Resource">The exact workload, component, ACL rule, subscription, resiliency target, or posture resource name.</param>
/// <param name="Field">The exact typed field path that diverged.</param>
/// <param name="Expected">The exact expected value.</param>
/// <param name="Observed">The exact observed value.</param>
/// <param name="MatchedExceptionId">The matching <see cref="BoundedTopologyException.ExceptionId"/> if bounded, or <see langword="null"/> when unapproved.</param>
public sealed record TopologyDriftFinding(
    string Source,
    string Resource,
    string Field,
    string Expected,
    string Observed,
    string? MatchedExceptionId = null)
{
    /// <summary>
    /// Formats the finding in deterministic diagnostic form.
    /// </summary>
    /// <returns>A single-line diagnostic string naming source, resource, field, expected, and observed values.</returns>
    public string ToDiagnosticString()
        => $"source={Source}, resource={Resource}, field={Field}, expected={Expected}, observed={Observed}";
}
