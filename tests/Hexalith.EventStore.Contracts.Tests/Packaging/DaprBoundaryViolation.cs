namespace Hexalith.EventStore.Contracts.Tests.Packaging;

/// <summary>
/// Represents a single deterministic AD-34 Dapr infrastructure boundary violation.
/// </summary>
/// <param name="ReasonCode">The machine-readable, secret-free reason code identifying the violation class.</param>
/// <param name="Path">The repository-relative or fixture-relative file path where the violation occurred.</param>
/// <param name="Detail">A safe, actionable diagnostic message without secret values.</param>
internal sealed record DaprBoundaryViolation(
    string ReasonCode,
    string Path,
    string Detail);
