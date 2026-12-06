namespace Hexalith.EventStore.Contracts.Tests.Packaging;

/// <summary>
/// Captures MSBuild-evaluated metadata, references, and compiled inputs for a single project.
/// </summary>
/// <param name="RelativeProjectPath">The repository-relative path of the evaluated project file.</param>
/// <param name="IsPackable">Whether MSBuild evaluates the project as packable.</param>
/// <param name="TargetFramework">The evaluated target framework moniker.</param>
/// <param name="PackageReferences">All evaluated <c>PackageReference</c> identities.</param>
/// <param name="ProjectReferences">All evaluated normalized <c>ProjectReference</c> relative paths.</param>
/// <param name="CompileItems">All evaluated compiled C# source file paths.</param>
/// <param name="LinkedCompileItems">All evaluated linked compiled C# source file paths.</param>
internal sealed record DaprBoundaryProjectEvaluation(
    string RelativeProjectPath,
    bool IsPackable,
    string TargetFramework,
    IReadOnlyList<string> PackageReferences,
    IReadOnlyList<string> ProjectReferences,
    IReadOnlyList<string> CompileItems,
    IReadOnlyList<string> LinkedCompileItems);
