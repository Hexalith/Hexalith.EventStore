using System.Collections.Concurrent;
using System.Diagnostics;
using System.Text.Json;

namespace Hexalith.EventStore.Contracts.Tests.Packaging;

/// <summary>
/// Shares one cached parallel MSBuild evaluation per (project, configuration, dependency mode)
/// across all Packaging contract test suites.
/// </summary>
internal static class PackagingMsBuildEvaluationCache
{
    private const string EvaluatedProperties =
        "IsPackable,PackageId,IsAotCompatible,IsTrimmable,TargetFramework,UseHexalithProjectReferences,ContainerBaseImage,ContainerUser,ContainerRepository,HexalithPublishContainer,ContainerRuntimeIdentifiers";

    private const string EvaluatedItems =
        "Compile,PackageReference,ProjectReference,ContainerPort";

    private static readonly TimeSpan _timeout = TimeSpan.FromSeconds(90);

    private static readonly ConcurrentDictionary<(string Root, string RelativeProject, string Configuration, bool UseSource), Lazy<PackagingMsBuildProjectEvaluation>> _cache = new();

    private static readonly ConcurrentDictionary<string, string[]> _manifestProjectsCache = new(StringComparer.Ordinal);

    internal static int MaxParallelism => Math.Min(Math.Max(Environment.ProcessorCount, 2), 8);

    internal static string[] GetReleasePackageProjects(string root)
        => _manifestProjectsCache.GetOrAdd(root, static repositoryRoot =>
        {
            using JsonDocument manifest = JsonDocument.Parse(
                File.ReadAllText(Path.Combine(repositoryRoot, "tools", "release-packages.json")));
            string[] projects = manifest.RootElement
                .GetProperty("packages")
                .EnumerateArray()
                .Select(package => package.GetProperty("project").GetString()!)
                .ToArray();
            projects.ShouldNotBeEmpty();
            return projects;
        });

    internal static void Prewarm(
        string root,
        IEnumerable<(string RelativeProject, string Configuration, bool UseSource)> requests)
    {
        (string RelativeProject, string Configuration, bool UseSource)[] pending = requests
            .Select(req => (Normalize(root, req.RelativeProject), req.Configuration, req.UseSource))
            .Distinct()
            .Where(req => !_cache.ContainsKey((root, req.Item1, req.Configuration, req.UseSource)))
            .ToArray();
        if (pending.Length == 0)
        {
            return;
        }

        _ = Parallel.ForEach(
            pending,
            new ParallelOptions { MaxDegreeOfParallelism = MaxParallelism },
            req => _ = Evaluate(root, req.RelativeProject, req.Configuration, req.UseSource));
    }

    internal static PackagingMsBuildProjectEvaluation Evaluate(
        string root,
        string projectPath,
        string configuration,
        bool useHexalithProjectReferences)
    {
        string normalized = Normalize(root, projectPath);
        Lazy<PackagingMsBuildProjectEvaluation> entry = _cache.GetOrAdd(
            (root, normalized, configuration, useHexalithProjectReferences),
            static key => new Lazy<PackagingMsBuildProjectEvaluation>(
                () => EvaluateCore(key.Root, key.RelativeProject, key.Configuration, key.UseSource),
                LazyThreadSafetyMode.ExecutionAndPublication));
        return entry.Value;
    }

    internal static string Normalize(string root, string projectPath)
    {
        string full = Path.IsPathFullyQualified(projectPath)
            ? Path.GetFullPath(projectPath)
            : Path.GetFullPath(Path.Combine(root, projectPath));
        return Path.GetRelativePath(root, full).Replace('\\', '/');
    }

    private static PackagingMsBuildProjectEvaluation EvaluateCore(
        string root,
        string relativeProjectPath,
        string configuration,
        bool useHexalithProjectReferences)
    {
        string fullProjectPath = Path.GetFullPath(Path.Combine(root, relativeProjectPath));
        using Process process = new()
        {
            StartInfo = new ProcessStartInfo
            {
                FileName = "dotnet",
                RedirectStandardError = true,
                RedirectStandardOutput = true,
                UseShellExecute = false,
                WorkingDirectory = root,
            },
        };
        process.StartInfo.ArgumentList.Add("msbuild");
        process.StartInfo.ArgumentList.Add(fullProjectPath);
        process.StartInfo.ArgumentList.Add("-nologo");
        process.StartInfo.ArgumentList.Add("-getProperty:" + EvaluatedProperties);
        process.StartInfo.ArgumentList.Add("-getItem:" + EvaluatedItems);
        process.StartInfo.ArgumentList.Add("-p:Configuration=" + configuration);
        process.StartInfo.ArgumentList.Add("-p:UseHexalithProjectReferences=" + (useHexalithProjectReferences ? "true" : "false"));
        process.StartInfo.ArgumentList.Add("-p:NuGetAudit=false");
        process.StartInfo.ArgumentList.Add("-p:MinVerVersionOverride=1.0.0");

        process.Start().ShouldBeTrue($"Could not start dotnet msbuild for {relativeProjectPath}.");
        Task<string> outputTask = process.StandardOutput.ReadToEndAsync();
        Task<string> errorTask = process.StandardError.ReadToEndAsync();
        if (!process.WaitForExit((int)_timeout.TotalMilliseconds))
        {
            process.Kill(entireProcessTree: true);
            throw new TimeoutException($"dotnet msbuild evaluation timed out after {_timeout} for {relativeProjectPath}.");
        }

        string output = outputTask.GetAwaiter().GetResult();
        string error = errorTask.GetAwaiter().GetResult();
        process.ExitCode.ShouldBe(0, $"dotnet msbuild evaluation failed for {relativeProjectPath}: {output}{Environment.NewLine}{error}");

        using JsonDocument document = JsonDocument.Parse(output);
        Dictionary<string, string> properties = new(StringComparer.OrdinalIgnoreCase);
        foreach (JsonProperty property in document.RootElement.GetProperty("Properties").EnumerateObject())
        {
            properties[property.Name] = (property.Value.GetString() ?? string.Empty).Trim();
        }

        JsonElement items = document.RootElement.GetProperty("Items");
        string projectDirectory = Path.GetDirectoryName(fullProjectPath) ?? root;
        List<string> packageReferences = ExtractIdentities(items, "PackageReference");
        List<string> projectReferenceIdentities = ExtractIdentities(items, "ProjectReference");
        List<string> projectReferenceFullPaths = [];
        if (items.TryGetProperty("ProjectReference", out JsonElement projectRefCollection))
        {
            foreach (JsonElement item in projectRefCollection.EnumerateArray())
            {
                if (item.TryGetProperty("FullPath", out JsonElement fullPathElement)
                    && fullPathElement.GetString() is { Length: > 0 } fullPath)
                {
                    projectReferenceFullPaths.Add(Path.GetFullPath(fullPath));
                }
            }
        }

        List<string> compileItems = [];
        List<string> linkedCompileItems = [];
        if (items.TryGetProperty("Compile", out JsonElement compileCollection))
        {
            foreach (JsonElement item in compileCollection.EnumerateArray())
            {
                string? identity = item.GetProperty("Identity").GetString();
                if (string.IsNullOrWhiteSpace(identity))
                {
                    continue;
                }

                string normalizedCompile = Path.GetRelativePath(root, Path.GetFullPath(Path.Combine(projectDirectory, identity)))
                    .Replace('\\', '/');
                compileItems.Add(normalizedCompile);

                bool hasLink = item.TryGetProperty("Link", out JsonElement linkElement)
                    && !string.IsNullOrWhiteSpace(linkElement.GetString());
                if (hasLink || identity.Contains("..", StringComparison.Ordinal))
                {
                    linkedCompileItems.Add(normalizedCompile);
                }
            }
        }

        List<string> containerPorts = ExtractIdentities(items, "ContainerPort");
        return new PackagingMsBuildProjectEvaluation(
            relativeProjectPath,
            properties,
            packageReferences,
            projectReferenceIdentities,
            projectReferenceFullPaths,
            compileItems,
            linkedCompileItems,
            containerPorts);
    }

    private static List<string> ExtractIdentities(JsonElement items, string itemName)
    {
        if (!items.TryGetProperty(itemName, out JsonElement collection))
        {
            return [];
        }

        return collection
            .EnumerateArray()
            .Select(item => item.GetProperty("Identity").GetString())
            .OfType<string>()
            .ToList();
    }
}
