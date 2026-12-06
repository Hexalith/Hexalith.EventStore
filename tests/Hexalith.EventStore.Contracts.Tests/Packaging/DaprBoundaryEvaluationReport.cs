namespace Hexalith.EventStore.Contracts.Tests.Packaging;

/// <summary>
/// Summarizes the outcome of an AD-34 Dapr infrastructure boundary evaluation.
/// </summary>
/// <param name="Violations">All deterministic boundary violations detected during evaluation.</param>
/// <param name="EvaluatedProjects">The number of projects evaluated.</param>
/// <param name="EvaluatedOperations">The number of inventory operation rows validated.</param>
/// <param name="EvaluatedActorMatrixEntries">The number of actor-state matrix entries validated.</param>
/// <param name="EvaluatedExceptions">The number of exception register entries validated.</param>
internal sealed record DaprBoundaryEvaluationReport(
    IReadOnlyList<DaprBoundaryViolation> Violations,
    int EvaluatedProjects,
    int EvaluatedOperations,
    int EvaluatedActorMatrixEntries,
    int EvaluatedExceptions)
{
    /// <summary>
    /// Gets a value indicating whether the evaluated subject passed with zero violations.
    /// </summary>
    internal bool IsValid => Violations.Count == 0;
}
