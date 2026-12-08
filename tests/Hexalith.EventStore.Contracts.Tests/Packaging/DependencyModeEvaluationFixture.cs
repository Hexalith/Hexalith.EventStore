using System.Collections.Concurrent;

namespace Hexalith.EventStore.Contracts.Tests.Packaging;

/// <summary>Pre-evaluates all dependency-mode MSBuild combinations in parallel for <see cref="DependencyModeEvaluationTests"/>.</summary>
public sealed class DependencyModeEvaluationFixture : IDisposable
{
    private static readonly (string Configuration, string? ExplicitProjectReferences, string? LegacyNuGetDependencies, bool SourceExists)[] _matrix =
    [
        ("Debug", null, null, true),
        ("Debug", "false", null, true),
        ("Release", null, null, true),
        ("Release", "true", null, true),
        (string.Empty, null, null, true),
        ("Staging", null, null, true),
        ("Debug", "true", null, false),
        ("Debug", "true", "true", true),
        ("Debug", "false", "false", true),
        ("Debug", null, "false", true),
        ("Debug", null, "true", true),
    ];

    private readonly string _sourceRoot;
    private readonly string _absentRoot;
    private readonly ConcurrentDictionary<(string ProjectPath, string Configuration, string? ExplicitProjectReferences, string? LegacyNuGetDependencies, bool SourceExists), string> _results = new();

    public DependencyModeEvaluationFixture()
    {
        _sourceRoot = Directory.CreateTempSubdirectory("hexalith-eventstore-dependency-mode-").FullName;
        _absentRoot = Path.Combine(_sourceRoot, "absent");
        string commonsProject = Path.Combine(_sourceRoot, "src", "libraries", "Hexalith.Commons.UniqueIds", "Hexalith.Commons.UniqueIds.csproj");
        Directory.CreateDirectory(Path.GetDirectoryName(commonsProject)!);
        File.WriteAllText(commonsProject, "<Project Sdk=\"Microsoft.NET.Sdk\" />");

        string tenantsProject = Path.Combine(_sourceRoot, "Hexalith.Tenants.Contracts", "Hexalith.Tenants.Contracts.csproj");
        Directory.CreateDirectory(Path.GetDirectoryName(tenantsProject)!);
        File.WriteAllText(tenantsProject, "<Project Sdk=\"Microsoft.NET.Sdk\" />");

        (string ProjectPath, string SourceRootProperty, string SourceSelectionProperty)[] targets =
        [
            ("src/Hexalith.EventStore.Contracts/Hexalith.EventStore.Contracts.csproj", "HexalithCommonsRoot", "HexalithCommonsFromSource"),
            ("src/Hexalith.EventStore.Admin.Server/Hexalith.EventStore.Admin.Server.csproj", "HexalithTenantsBasePath", "HexalithTenantsFromSource"),
        ];

        var work = targets.SelectMany(target => _matrix.Select(entry => (target, entry))).ToArray();
        _ = Parallel.ForEach(
            work,
            new ParallelOptions { MaxDegreeOfParallelism = PackagingMsBuildEvaluationCache.MaxParallelism },
            item =>
            {
                string json = DependencyModeEvaluationTests.EvaluateProjectJson(
                    item.target.ProjectPath,
                    item.target.SourceRootProperty,
                    item.entry.SourceExists ? _sourceRoot : _absentRoot,
                    item.target.SourceSelectionProperty,
                    item.entry.Configuration,
                    item.entry.ExplicitProjectReferences,
                    item.entry.LegacyNuGetDependencies);
                _results[(item.target.ProjectPath, item.entry.Configuration, item.entry.ExplicitProjectReferences, item.entry.LegacyNuGetDependencies, item.entry.SourceExists)] = json;
            });
    }

    internal string GetEvaluationJson(
        string projectPath,
        string configuration,
        string? explicitProjectReferences,
        string? legacyNuGetDependencies,
        bool sourceExists)
        => _results[(projectPath, configuration, explicitProjectReferences, legacyNuGetDependencies, sourceExists)];

    /// <inheritdoc/>
    public void Dispose()
    {
        if (Directory.Exists(_sourceRoot))
        {
            Directory.Delete(_sourceRoot, recursive: true);
        }
    }
}
