namespace Hexalith.EventStore.AppHost.Tests.TopologyDrift;

/// <summary>
/// Models an explicit, auditable, non-widening bounded exception for a known environment-specific or pre-5.7 topology delta.
/// </summary>
/// <param name="ExceptionId">The unique identifier for this bounded exception.</param>
/// <param name="Owner">The owning role or maintainer responsible for reviewing and retiring this exception.</param>
/// <param name="Rationale">The concise technical justification for why this exact delta exists.</param>
/// <param name="Source">The exact observed source name to which this exception applies.</param>
/// <param name="Resource">The exact resource identifier to which this exception applies.</param>
/// <param name="Field">The exact field path to which this exception applies.</param>
/// <param name="Expected">The exact expected value from the canonical reference projection.</param>
/// <param name="Observed">The exact observed value permitted by this bounded exception.</param>
/// <param name="ClosureStory">The story or environment scope that bounds this exception (for example <c>5.7</c> or <c>local-dev-only</c>).</param>
/// <param name="IsProductionGrantWidening">Whether this exception widens a production security grant; must always be <see langword="false"/>.</param>
public sealed record BoundedTopologyException(
    string ExceptionId,
    string Owner,
    string Rationale,
    string Source,
    string Resource,
    string Field,
    string Expected,
    string Observed,
    string ClosureStory,
    bool IsProductionGrantWidening = false);
