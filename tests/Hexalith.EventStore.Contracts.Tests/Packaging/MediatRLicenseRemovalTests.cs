using System.Diagnostics;
using System.Text.Json;
using System.Xml.Linq;

namespace Hexalith.EventStore.Contracts.Tests.Packaging;

/// <summary>
/// Regression guards verifying Story 3.24 (OR30): no EventStore source project, host configuration,
/// or release package assets reference MediatR or its commercial license logger category.
/// </summary>
public sealed class MediatRLicenseRemovalTests
{
    [Fact]
    public void SourceAndSampleProjectsDeclareNoMediatRPackageReferences()
    {
        string root = FindRepositoryRoot();
        string[] projectFiles =
        [
            .. Directory.EnumerateFiles(Path.Combine(root, "src"), "*.csproj", SearchOption.AllDirectories),
            .. Directory.EnumerateFiles(Path.Combine(root, "samples"), "*.csproj", SearchOption.AllDirectories),
        ];

        List<string> violations = [];
        foreach (string projectFile in projectFiles)
        {
            XDocument document = XDocument.Load(projectFile);
            IEnumerable<string> mediatrRefs = document
                .Descendants("PackageReference")
                .Select(element => element.Attribute("Include")?.Value)
                .Where(static include => !string.IsNullOrWhiteSpace(include)
                    && (include.Equals("MediatR", StringComparison.OrdinalIgnoreCase)
                        || include.StartsWith("MediatR.", StringComparison.OrdinalIgnoreCase)))
                .Select(static include => include!);

            foreach (string packageId in mediatrRefs)
            {
                violations.Add($"{Path.GetRelativePath(root, projectFile)} -> {packageId}");
            }
        }

        violations.ShouldBeEmpty("EventStore source and sample projects must not reference MediatR packages.");
    }

    [Fact]
    public void SourceAndSampleAppSettingsContainNoMediatRLicenseCategory()
    {
        string root = FindRepositoryRoot();
        string[] settingsFiles =
        [
            .. Directory.EnumerateFiles(Path.Combine(root, "src"), "appsettings*.json", SearchOption.AllDirectories),
            .. Directory.EnumerateFiles(Path.Combine(root, "samples"), "appsettings*.json", SearchOption.AllDirectories),
        ];

        List<string> violations = [];
        foreach (string settingsFile in settingsFiles)
        {
            string relative = Path.GetRelativePath(root, settingsFile);
            if (relative.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}", StringComparison.OrdinalIgnoreCase)
                || relative.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            string content = File.ReadAllText(settingsFile);
            if (content.Contains("LuckyPennySoftware.MediatR.License", StringComparison.OrdinalIgnoreCase))
            {
                violations.Add(relative);
            }
        }

        violations.ShouldBeEmpty("EventStore host and sample appsettings must not retain LuckyPennySoftware.MediatR.License entries.");
    }

    [Fact]
    public void ReleasePackagesAndHostAssetsContainNoResolvedMediatRReferences()
    {
        string root = FindRepositoryRoot();
        string manifestPath = Path.Combine(root, "tools", "release-packages.json");
        using JsonDocument manifestDoc = JsonDocument.Parse(File.ReadAllText(manifestPath));

        List<(string Id, string ProjectPath)> projects = [];
        foreach (JsonElement pkg in manifestDoc.RootElement.GetProperty("packages").EnumerateArray())
        {
            string id = pkg.GetProperty("id").GetString()!;
            string project = pkg.GetProperty("project").GetString()!;
            projects.Add((id, Path.Combine(root, project.Replace('/', Path.DirectorySeparatorChar))));
        }

        projects.Add(("Hexalith.EventStore", Path.Combine(root, "src", "Hexalith.EventStore", "Hexalith.EventStore.csproj")));

        List<string> violations = [];
        foreach ((string id, string csprojPath) in projects)
        {
            string assetsJson = ReadFreshProjectAssetsJson(root, id, csprojPath);
            using JsonDocument assetsDoc = JsonDocument.Parse(assetsJson);
            JsonElement rootElement = assetsDoc.RootElement;

            if (rootElement.TryGetProperty("libraries", out JsonElement libraries))
            {
                foreach (JsonProperty library in libraries.EnumerateObject())
                {
                    if (IsMediatRPackageName(library.Name))
                    {
                        violations.Add($"{id}: libraries -> {library.Name}");
                    }
                }
            }

            if (rootElement.TryGetProperty("targets", out JsonElement targets))
            {
                foreach (JsonProperty target in targets.EnumerateObject())
                {
                    foreach (JsonProperty package in target.Value.EnumerateObject())
                    {
                        if (IsMediatRPackageName(package.Name))
                        {
                            violations.Add($"{id}: targets[{target.Name}] -> {package.Name}");
                        }
                    }
                }
            }

            if (rootElement.TryGetProperty("projectFileDependencyGroups", out JsonElement groups))
            {
                foreach (JsonProperty group in groups.EnumerateObject())
                {
                    foreach (JsonElement dependency in group.Value.EnumerateArray())
                    {
                        string value = dependency.GetString() ?? string.Empty;
                        if (IsMediatRPackageName(value))
                        {
                            violations.Add($"{id}: projectFileDependencyGroups[{group.Name}] -> {value}");
                        }
                    }
                }
            }

            if (rootElement.TryGetProperty("project", out JsonElement project)
                && project.TryGetProperty("frameworks", out JsonElement frameworks))
            {
                foreach (JsonProperty framework in frameworks.EnumerateObject())
                {
                    if (framework.Value.TryGetProperty("dependencies", out JsonElement dependencies))
                    {
                        foreach (JsonProperty dependency in dependencies.EnumerateObject())
                        {
                            if (IsMediatRPackageName(dependency.Name))
                            {
                                violations.Add($"{id}: project.frameworks[{framework.Name}].dependencies -> {dependency.Name}");
                            }
                        }
                    }
                }
            }
        }

        violations.ShouldBeEmpty("Restored project.assets.json for all 14 release packages and EventStore host must contain zero MediatR or MediatR.Contracts references.");
    }

    private static string ReadFreshProjectAssetsJson(string repositoryRoot, string id, string csprojPath)
    {
        string objAssetsPath = Path.Combine(Path.GetDirectoryName(csprojPath)!, "obj", "project.assets.json");
        if (File.Exists(objAssetsPath)
            && File.GetLastWriteTimeUtc(objAssetsPath) >= File.GetLastWriteTimeUtc(csprojPath))
        {
            return File.ReadAllText(objAssetsPath);
        }

        // Standalone single-project test runs may not have restored unrelated manifest projects,
        // or the project file may have been edited since the last restore. Restore into an isolated
        // temporary extensions directory without mutating src/*/obj.
        string tempDir = Path.Combine(Path.GetTempPath(), $"eventstore-assets-check-{Guid.NewGuid():N}");
        Directory.CreateDirectory(tempDir);
        try
        {
            var startInfo = new ProcessStartInfo("dotnet")
            {
                WorkingDirectory = repositoryRoot,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
            };
            startInfo.ArgumentList.Add("restore");
            startInfo.ArgumentList.Add(csprojPath);
            startInfo.ArgumentList.Add("-p:UseHexalithProjectReferences=false");
            startInfo.ArgumentList.Add($"-p:MSBuildProjectExtensionsPath={tempDir}{Path.DirectorySeparatorChar}");
            startInfo.ArgumentList.Add("--nologo");

            using Process process = Process.Start(startInfo)
                ?? throw new InvalidOperationException($"Failed to start dotnet restore for '{id}'.");
            string stdout = process.StandardOutput.ReadToEnd();
            string stderr = process.StandardError.ReadToEnd();
            process.WaitForExit(TimeSpan.FromMinutes(2)).ShouldBeTrue($"Timed out restoring '{id}' to inspect project.assets.json.");
            process.ExitCode.ShouldBe(0, $"dotnet restore failed for '{id}':\n{stdout}\n{stderr}");

            string isolatedAssetsPath = Path.Combine(tempDir, "project.assets.json");
            File.Exists(isolatedAssetsPath).ShouldBeTrue($"Expected isolated assets file at '{isolatedAssetsPath}' for '{id}'.");
            return File.ReadAllText(isolatedAssetsPath);
        }
        finally
        {
            if (Directory.Exists(tempDir))
            {
                Directory.Delete(tempDir, recursive: true);
            }
        }
    }

    private static bool IsMediatRPackageName(string value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return false;
        }

        string packageId = value.Split(['/', ' '], StringSplitOptions.RemoveEmptyEntries)[0];
        return packageId.Equals("MediatR", StringComparison.OrdinalIgnoreCase)
            || packageId.Equals("MediatR.Contracts", StringComparison.OrdinalIgnoreCase)
            || packageId.StartsWith("MediatR.", StringComparison.OrdinalIgnoreCase);
    }

    private static string FindRepositoryRoot()
    {
        for (DirectoryInfo? current = new(AppContext.BaseDirectory); current is not null; current = current.Parent)
        {
            if (File.Exists(Path.Combine(current.FullName, "Hexalith.EventStore.slnx")))
            {
                return current.FullName;
            }
        }

        throw new InvalidOperationException("Could not locate repository root containing Hexalith.EventStore.slnx.");
    }
}
