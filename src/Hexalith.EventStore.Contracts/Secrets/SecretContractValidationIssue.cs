namespace Hexalith.EventStore.Contracts.Secrets;

/// <summary>
/// Describes a single value-free structural or policy violation discovered while validating OpenBao secret artifacts.
/// </summary>
/// <param name="Path">The deterministic schema or artifact path where the issue occurred.</param>
/// <param name="Code">A stable, machine-readable issue code.</param>
/// <param name="Message">A value-free human-readable description of the violation.</param>
public sealed record SecretContractValidationIssue(
    string Path,
    string Code,
    string Message);
