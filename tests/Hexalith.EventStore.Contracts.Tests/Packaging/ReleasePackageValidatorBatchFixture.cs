using System.Diagnostics;
using System.Text.Json;

namespace Hexalith.EventStore.Contracts.Tests.Packaging;

/// <summary>
/// Evaluates the full synthetic manifest-loader and archive-validator mutation matrices
/// inside a single Python process to avoid 77 sequential interpreter startups.
/// </summary>
public sealed class ReleasePackageValidatorBatchFixture : IDisposable
{
    private const string BatchRunnerScript = """
        import json, pathlib, sys
        sys.path.insert(0, 'tools')
        from release_package_contract import load_release_manifest, validate_package_directory

        spec_path = pathlib.Path(sys.argv[1])
        spec = json.loads(spec_path.read_text(encoding='utf-8'))
        results = {"manifests": {}, "archives": {}}

        for item in spec["manifests"]:
            try:
                load_release_manifest(pathlib.Path(item["manifest"]), pathlib.Path(item["root"]))
                results["manifests"][item["key"]] = {"exitCode": 0, "error": ""}
            except Exception as exc:
                results["manifests"][item["key"]] = {"exitCode": 1, "error": str(exc)}

        for item in spec["archives"]:
            package_dir = pathlib.Path(item["directory"])
            expected_version = item.get("version")
            try:
                if expected_version is not None:
                    validate_package_directory(package_dir, expected_version)
                else:
                    validate_package_directory(package_dir)
                results["archives"][item["key"]] = {"exitCode": 0, "error": ""}
            except Exception as exc:
                results["archives"][item["key"]] = {"exitCode": 1, "error": str(exc)}

        print(json.dumps(results))
        """;

    private static readonly string[] _manifestMutations =
    [
        "valid",
        "empty-packages",
        "non-object-entry",
        "missing-fields",
        "foreign-scope",
        "unnormalized-project",
        "traversal-project",
        "outside-src",
        "missing-project",
        "duplicate-id",
        "duplicate-project",
    ];

    private static readonly string[] _archiveMutations =
    [
        "valid",
        "distinct-complete-dependency-groups",
        "missing",
        "extra",
        "foreign",
        "renamed",
        "duplicate",
        "mixed",
        "case",
        "archive-extension-case",
        "metadata-leak",
        "element-metadata-leak",
        "archive-project-entry",
        "archive-traversal-entry",
        "archive-drive-relative-entry",
        "output-path-metadata-leak",
        "sibling-metadata-leak",
        "tool-type-forgery",
        "tool-type-missing",
        "gateway-dependency-loss",
        "client-dependency-loss",
        "aspire-client-dependency-loss",
        "aspire-service-defaults-dependency-loss",
        "aspire-client-version-drift",
        "aspire-service-defaults-version-drift",
        "external-dependency-loss",
        "gateway-dependency-version-drift",
        "duplicate-dependency",
        "ungrouped-duplicate-dependency",
        "repeated-partial-dependency-groups",
        "case-variant-repeated-partial-dependency-groups",
        "mixed-direct-blank-group",
        "blank-group-before-direct",
    ];

    private readonly string _scratchRoot;
    private readonly Dictionary<string, (int ExitCode, string Error)> _manifestResults = new(StringComparer.Ordinal);
    private readonly Dictionary<string, (int ExitCode, string Error)> _archiveResults = new(StringComparer.Ordinal);

    public ReleasePackageValidatorBatchFixture()
    {
        _scratchRoot = Directory.CreateTempSubdirectory("eventstore-validator-batch-").FullName;
        string root = ReleasePackageManifestTests.FindRepositoryRoot();
        List<object> manifestSpecs = [];
        foreach (string mutation in _manifestMutations)
        {
            string sandbox = Path.Combine(_scratchRoot, "manifest-" + mutation);
            Directory.CreateDirectory(Path.Combine(sandbox, "src", "First"));
            Directory.CreateDirectory(Path.Combine(sandbox, "src", "Second"));
            Directory.CreateDirectory(Path.Combine(sandbox, "outside"));
            File.WriteAllText(Path.Combine(sandbox, "src", "First", "First.csproj"), "<Project />");
            File.WriteAllText(Path.Combine(sandbox, "src", "Second", "Second.csproj"), "<Project />");
            File.WriteAllText(Path.Combine(sandbox, "outside", "Other.csproj"), "<Project />");
            string manifestPath = Path.Combine(sandbox, "release-packages.json");
            File.WriteAllText(manifestPath, ReleasePackageManifestTests.MutatedManifestJson(mutation));
            manifestSpecs.Add(new { key = mutation, manifest = manifestPath, root = sandbox });
        }

        List<object> archiveSpecs = [];
        foreach (string mutation in _archiveMutations)
        {
            string packageDirectory = Path.Combine(_scratchRoot, "archive-" + mutation);
            Directory.CreateDirectory(packageDirectory);
            ReleasePackageManifestTests.CreateSyntheticReleaseOutput(packageDirectory, mutation);
            archiveSpecs.Add(new
            {
                key = "tools/validate-release-packages.py|" + mutation,
                directory = packageDirectory,
                version = ReleasePackageManifestTests.PackageFixtureVersion,
            });
            archiveSpecs.Add(new
            {
                key = "scripts/validate-nuget-packages.py|" + mutation,
                directory = packageDirectory,
                version = (string?)null,
            });
        }

        string specFile = Path.Combine(_scratchRoot, "spec.json");
        File.WriteAllText(specFile, JsonSerializer.Serialize(new
        {
            manifests = manifestSpecs,
            archives = archiveSpecs,
        }));

        using Process process = new()
        {
            StartInfo = new ProcessStartInfo
            {
                FileName = "python3",
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
                WorkingDirectory = root,
            },
        };
        process.StartInfo.ArgumentList.Add("-B");
        process.StartInfo.ArgumentList.Add("-c");
        process.StartInfo.ArgumentList.Add(BatchRunnerScript);
        process.StartInfo.ArgumentList.Add(specFile);

        process.Start().ShouldBeTrue("Could not start batched Python release-package validator.");
        Task<string> outputTask = process.StandardOutput.ReadToEndAsync();
        Task<string> errorTask = process.StandardError.ReadToEndAsync();
        if (!process.WaitForExit(60_000))
        {
            process.Kill(entireProcessTree: true);
            throw new TimeoutException("Batched Python release-package validator timed out.");
        }

        string output = outputTask.GetAwaiter().GetResult();
        string error = errorTask.GetAwaiter().GetResult();
        process.ExitCode.ShouldBe(0, $"Batched Python release-package validator failed: {error}");

        using JsonDocument doc = JsonDocument.Parse(output);
        foreach (JsonProperty entry in doc.RootElement.GetProperty("manifests").EnumerateObject())
        {
            _manifestResults[entry.Name] = (
                entry.Value.GetProperty("exitCode").GetInt32(),
                entry.Value.GetProperty("error").GetString() ?? string.Empty);
        }

        foreach (JsonProperty entry in doc.RootElement.GetProperty("archives").EnumerateObject())
        {
            _archiveResults[entry.Name] = (
                entry.Value.GetProperty("exitCode").GetInt32(),
                entry.Value.GetProperty("error").GetString() ?? string.Empty);
        }
    }

    internal (int ExitCode, string Error) GetManifestResult(string mutation)
        => _manifestResults[mutation];

    internal (int ExitCode, string Error) GetArchiveResult(string validator, string mutation)
        => _archiveResults[validator + "|" + mutation];

    /// <inheritdoc/>
    public void Dispose()
    {
        if (Directory.Exists(_scratchRoot))
        {
            Directory.Delete(_scratchRoot, recursive: true);
        }
    }
}
