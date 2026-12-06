namespace Hexalith.EventStore.Contracts.Tests.Packaging;

/// <summary>
/// Represents a parsed accepted-exception entry from <c>dapr-infrastructure-exceptions.yaml</c> or a fixture register.
/// </summary>
/// <param name="Id">The unique exception identifier.</param>
/// <param name="Disposition">The exception disposition value.</param>
/// <param name="AllowedPaths">The exact allowed repository-relative file or directory paths.</param>
/// <param name="AllowedPackages">The exact package-ID-to-version pins authorized by this exception.</param>
/// <param name="AllowedConfigurationKeys">The exact allowed configuration keys authorized by this exception.</param>
internal sealed record DaprBoundaryExceptionEntry(
    string Id,
    string Disposition,
    IReadOnlyList<string> AllowedPaths,
    IReadOnlyDictionary<string, string> AllowedPackages,
    IReadOnlyList<string> AllowedConfigurationKeys);
