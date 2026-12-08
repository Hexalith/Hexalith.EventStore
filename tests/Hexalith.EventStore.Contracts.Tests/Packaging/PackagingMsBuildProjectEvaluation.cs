namespace Hexalith.EventStore.Contracts.Tests.Packaging;

/// <summary>Cached MSBuild property and item evaluation snapshot for a repository project.</summary>
/// <param name="RelativeProjectPath">Normalized repository-relative path to the project file.</param>
/// <param name="Properties">Evaluated MSBuild properties keyed case-insensitively.</param>
/// <param name="PackageReferences">Evaluated PackageReference identities.</param>
/// <param name="ProjectReferenceIdentities">Evaluated ProjectReference Identity values.</param>
/// <param name="ProjectReferenceFullPaths">Evaluated ProjectReference FullPath values.</param>
/// <param name="CompileItems">Evaluated Compile items (normalized repo-relative paths).</param>
/// <param name="LinkedCompileItems">Evaluated linked/external Compile items (normalized repo-relative paths).</param>
/// <param name="ContainerPorts">Evaluated ContainerPort identities.</param>
internal sealed record PackagingMsBuildProjectEvaluation(
    string RelativeProjectPath,
    IReadOnlyDictionary<string, string> Properties,
    IReadOnlyList<string> PackageReferences,
    IReadOnlyList<string> ProjectReferenceIdentities,
    IReadOnlyList<string> ProjectReferenceFullPaths,
    IReadOnlyList<string> CompileItems,
    IReadOnlyList<string> LinkedCompileItems,
    IReadOnlyList<string> ContainerPorts)
{
    public string GetProperty(string name)
        => Properties.TryGetValue(name, out string? value) ? value : string.Empty;
}
