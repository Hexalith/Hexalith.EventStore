namespace Hexalith.EventStore.Contracts.Secrets;

/// <summary>
/// Result of validating an OpenBao secret contract and its aligned DAPR component, scope, and policy artifacts.
/// </summary>
/// <param name="IsValid"><see langword="true"/> when zero issues were detected.</param>
/// <param name="Issues">Ordered, deterministic, value-free validation issues.</param>
public sealed record SecretContractValidationResult(
    bool IsValid,
    IReadOnlyList<SecretContractValidationIssue> Issues);
