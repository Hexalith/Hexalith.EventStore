namespace Hexalith.EventStore.Contracts.Tests.Packaging;

/// <summary>
/// Represents the pinned <c>references/Hexalith.Builds</c> gitlink and central package catalog versions.
/// </summary>
/// <param name="BuildsGitlink">The exact 40-character commit SHA bound at <c>references/Hexalith.Builds</c>.</param>
/// <param name="Properties">Selected MSBuild version properties from the Builds catalog.</param>
/// <param name="PackageVersions">Central package version pins keyed case-insensitively by package ID.</param>
internal sealed record DaprBoundaryCatalogSnapshot(
    string BuildsGitlink,
    IReadOnlyDictionary<string, string> Properties,
    IReadOnlyDictionary<string, string> PackageVersions);
