using System.Collections.Concurrent;
using System.Diagnostics;
using System.Text;
using System.Text.Json;
using System.Xml.Linq;

namespace Hexalith.EventStore.Contracts.Tests.Packaging;

/// <summary>
/// Pre-evaluates the isolated PowerShell package-authority mutation matrices in parallel
/// (and batches all 13 wrapper-only mutations into one <c>pwsh</c> session) for
/// <see cref="ContractsPackageDependencyTests"/>.
/// </summary>
public sealed class ContractsPackageDependencyFixture : IAsyncLifetime
{
    private static readonly (string Metadata, bool Tracked)[] _executableOverrideCases =
    [
        ("Version", false),
        ("VersionOverride", false),
        ("Version", true),
        ("VersionOverride", true),
    ];

    private static readonly string[] _adapterCheckMutations =
    [
        "none",
        "raw",
        "raw-version",
        "effective",
        "crlf-authority",
    ];

    private static readonly string[] _changedAuthorityFiles =
    [
        "validate-consumer-package-authority.ps1",
        "validate-central-package-versions.ps1",
    ];

    private static readonly string[] _wrapperMutations =
    [
        "restored",
        "missing",
        "duplicate",
        "extra",
        "action",
        "version",
        "identity-case",
        "item-condition",
        "group-condition",
        "project-condition",
        "unexpected-attribute",
        "nested-version",
        "namespace",
    ];

    private readonly ConcurrentDictionary<(string Metadata, bool Tracked), (int ExitCode, string Output, string Error)> _executableOverrideResults = new();
    private readonly ConcurrentDictionary<string, (int ExitCode, string Output, string Error, string OptionsVersion, string DifferentOptionsVersion)> _adapterCheckResults = new(StringComparer.Ordinal);
    private readonly ConcurrentDictionary<string, (int ExitCode, string Output, string Error)> _changedAuthorityResults = new(StringComparer.Ordinal);
    private readonly ConcurrentDictionary<string, int> _wrapperMutationResults = new(StringComparer.Ordinal);

    /// <inheritdoc/>
    public async ValueTask InitializeAsync()
    {
        using SemaphoreSlim gate = new(PackagingMsBuildEvaluationCache.MaxParallelism);
        List<Task> tasks = [];

        foreach ((string metadata, bool tracked) in _executableOverrideCases)
        {
            tasks.Add(Task.Run(async () =>
            {
                await gate.WaitAsync().ConfigureAwait(false);
                try
                {
                    _executableOverrideResults[(metadata, tracked)] = await ContractsPackageDependencyTests
                        .EvaluateExecutableOverrideAsync(metadata, tracked)
                        .ConfigureAwait(false);
                }
                finally
                {
                    _ = gate.Release();
                }
            }));
        }

        foreach (string mutation in _adapterCheckMutations)
        {
            tasks.Add(Task.Run(async () =>
            {
                await gate.WaitAsync().ConfigureAwait(false);
                try
                {
                    _adapterCheckResults[mutation] = await ContractsPackageDependencyTests
                        .EvaluateAdapterCheckMutationAsync(mutation)
                        .ConfigureAwait(false);
                }
                finally
                {
                    _ = gate.Release();
                }
            }));
        }

        foreach (string fileName in _changedAuthorityFiles)
        {
            tasks.Add(Task.Run(async () =>
            {
                await gate.WaitAsync().ConfigureAwait(false);
                try
                {
                    _changedAuthorityResults[fileName] = await ContractsPackageDependencyTests
                        .EvaluateChangedSharedAuthorityAsync(fileName)
                        .ConfigureAwait(false);
                }
                finally
                {
                    _ = gate.Release();
                }
            }));
        }

        tasks.Add(Task.Run(async () =>
        {
            await gate.WaitAsync().ConfigureAwait(false);
            try
            {
                Dictionary<string, int> batched = await EvaluateWrapperMutationsBatchAsync().ConfigureAwait(false);
                foreach (KeyValuePair<string, int> item in batched)
                {
                    _wrapperMutationResults[item.Key] = item.Value;
                }
            }
            finally
            {
                _ = gate.Release();
            }
        }));

        await Task.WhenAll(tasks).ConfigureAwait(false);
    }

    /// <inheritdoc/>
    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    internal (int ExitCode, string Output, string Error) GetExecutableOverrideResult(string metadata, bool tracked)
        => _executableOverrideResults[(metadata, tracked)];

    internal (int ExitCode, string Output, string Error, string OptionsVersion, string DifferentOptionsVersion) GetAdapterCheckResult(string mutation)
        => _adapterCheckResults[mutation];

    internal (int ExitCode, string Output, string Error) GetChangedAuthorityResult(string fileName)
        => _changedAuthorityResults[fileName];

    internal int GetWrapperMutationExitCode(string mutation)
        => _wrapperMutationResults[mutation];

    private static async Task<Dictionary<string, int>> EvaluateWrapperMutationsBatchAsync()
    {
        string root = ContractsPackageDependencyTests.FindRepositoryRoot();
        string catalog = ContractsPackageDependencyTests.ResolveSharedPackageVersionsPath(
            root,
            XDocument.Load(Path.Combine(root, "Directory.Packages.props")));
        string scriptPath = Path.Combine(root, "scripts", "validate-eventstore-package-authority.ps1");
        string batchDir = Directory.CreateTempSubdirectory("eventstore-root-pins-batch-").FullName;
        try
        {
            List<object> cases = [];
            foreach (string mutation in _wrapperMutations)
            {
                string caseDir = Path.Combine(batchDir, mutation);
                Directory.CreateDirectory(caseDir);
                XDocument mutatedWrapper = ContractsPackageDependencyTests.CreateMutatedRootWrapper(root, mutation);
                mutatedWrapper.Save(Path.Combine(caseDir, "Directory.Packages.props"));
                cases.Add(new { key = mutation, root = caseDir });
            }

            string specFile = Path.Combine(batchDir, "cases.json");
            await File.WriteAllTextAsync(specFile, JsonSerializer.Serialize(new
            {
                script = scriptPath,
                catalog,
                cases,
            })).ConfigureAwait(false);

            string psScript = "$spec = Get-Content -LiteralPath '"
                + specFile.Replace("'", "''", StringComparison.Ordinal)
                + "' -Raw | ConvertFrom-Json\n"
                + "$results = @{}\n"
                + "foreach ($item in $spec.cases) {\n"
                + "    $null = & $spec.script -RepositoryRoot $item.root -CatalogPath $spec.catalog -ValidateWrapperOnly 2>&1\n"
                + "    $results[$item.key] = $LASTEXITCODE\n"
                + "}\n"
                + "[Console]::Out.WriteLine(($results | ConvertTo-Json -Compress))\n"
                + "exit 0";

            using Process process = new()
            {
                StartInfo = new ProcessStartInfo("pwsh")
                {
                    WorkingDirectory = root,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    UseShellExecute = false,
                },
            };
            PackagingRepositoryPaths.RemoveRepositorySelectors(process.StartInfo);
            process.StartInfo.ArgumentList.Add("-NoProfile");
            process.StartInfo.ArgumentList.Add("-EncodedCommand");
            process.StartInfo.ArgumentList.Add(Convert.ToBase64String(Encoding.Unicode.GetBytes(psScript)));
            process.Start().ShouldBeTrue();
            Task<string> outputTask = process.StandardOutput.ReadToEndAsync();
            Task<string> errorTask = process.StandardError.ReadToEndAsync();
            using var timeout = new CancellationTokenSource(TimeSpan.FromMinutes(2));
            await process.WaitForExitAsync(timeout.Token).ConfigureAwait(false);
            string output = await outputTask.ConfigureAwait(false);
            string error = await errorTask.ConfigureAwait(false);
            process.ExitCode.ShouldBe(0, $"{output}{Environment.NewLine}{error}");

            using JsonDocument doc = JsonDocument.Parse(output.Trim());
            Dictionary<string, int> exitCodes = new(StringComparer.Ordinal);
            foreach (JsonProperty property in doc.RootElement.EnumerateObject())
            {
                exitCodes[property.Name] = property.Value.GetInt32();
            }

            return exitCodes;
        }
        finally
        {
            if (Directory.Exists(batchDir))
            {
                Directory.Delete(batchDir, recursive: true);
            }
        }
    }
}
