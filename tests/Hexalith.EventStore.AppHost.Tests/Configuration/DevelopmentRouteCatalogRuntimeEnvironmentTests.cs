using System.Text;
using System.Text.Json;

using global::Aspire.Hosting;
using global::Aspire.Hosting.ApplicationModel;

using Hexalith.EventStore.Aspire;

namespace Hexalith.EventStore.AppHost.Tests.Configuration;

/// <summary>Exercises runtime-snapshot scenarios that mutate inherited process environment variables.</summary>
[Collection(AspireEnvironmentMutationCollection.Name)]
public sealed class DevelopmentRouteCatalogRuntimeEnvironmentTests(DevelopmentRouteCatalogIsolatedRuntimeFixture fixture)
    : IClassFixture<DevelopmentRouteCatalogIsolatedRuntimeFixture>
{
    /// <summary>Inherited runtime installation and PATH changes are authenticated or refused at start time.</summary>
    [Theory(Timeout = 300000)]
    [InlineData("framework-installation-drift")]
    [InlineData("unselected-framework-installation")]
    [InlineData("native-runtime-body-drift")]
    [InlineData("nonexecutable-inherited-candidate")]
    [InlineData("launch-relative-inherited-path")]
    [InlineData("launch-empty-inherited-path")]
    public async Task InheritedEnvironmentAndRuntimeInstallationChangesRemainClosedAsync(string scenario)
    {
        ArgumentNullException.ThrowIfNull(scenario);
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        using var mapping = IsolatedSourceMappingEnvironment.Enter();
        string? previousPath = Environment.GetEnvironmentVariable("PATH");
        string? previousHost = Environment.GetEnvironmentVariable("DOTNET_HOST_PATH");
        try
        {
            if (scenario == "nonexecutable-inherited-candidate")
            {
                string inertRoot = Directory.CreateTempSubdirectory("catalog-runtime-inert-").FullName;
                try
                {
                    string inert = Path.Combine(inertRoot, "dotnet");
                    await File.WriteAllTextAsync(inert, "This file is not an executable host.", cancellationToken);
                    if (!OperatingSystem.IsWindows())
                    {
                        File.SetUnixFileMode(inert, UnixFileMode.UserRead | UnixFileMode.UserWrite);
                    }

                    Environment.SetEnvironmentVariable("PATH", inertRoot + Path.PathSeparator + previousPath);
                    await using var prepared = await DevelopmentRouteCatalogRuntimeSnapshotFixture.CreatePreparedOwnerAsync(
                        shadowProbeBcl: false,
                        disableRuntimeConfigDev: false,
                        isolatedRuntime: null,
                        cancellationToken);
                    _ = await DevelopmentRouteCatalogRuntimeSnapshotFixture.AssertPreparationReceiptAsync(
                        prepared.Prepared,
                        prepared.Root,
                        cancellationToken);
                }
                finally
                {
                    Directory.Delete(inertRoot, recursive: true);
                }

                return;
            }

            if (scenario is "launch-relative-inherited-path" or "launch-empty-inherited-path")
            {
                DevelopmentRouteCatalogPreparedRuntimeOwner standard = fixture.StandardEnvOwner;
                _ = await DevelopmentRouteCatalogRuntimeSnapshotFixture.AssertPreparationReceiptAsync(
                    standard.Prepared,
                    standard.Root,
                    cancellationToken);
                Environment.SetEnvironmentVariable(
                    "PATH",
                    (scenario == "launch-relative-inherited-path" ? "." : string.Empty) + Path.PathSeparator + previousPath);
                (await Should.ThrowAsync<InvalidOperationException>(() => standard.Builder.Eventing.PublishAsync(
                    new BeforeResourceStartedEvent(standard.Selected.Resource, standard.Application.Services),
                    cancellationToken)))
                    .ToString().ShouldContain("unsupported");
                return;
            }

            DevelopmentRouteCatalogPreparedRuntimeOwner isolated = fixture.IsolatedRuntimeOwner;
            string isolatedRuntime = fixture.IsolatedRuntimePath;
            Environment.SetEnvironmentVariable("PATH", isolatedRuntime + Path.PathSeparator + previousPath);
            Environment.SetEnvironmentVariable(
                "DOTNET_HOST_PATH",
                Path.Combine(isolatedRuntime, OperatingSystem.IsWindows() ? "dotnet.exe" : "dotnet"));
            _ = await DevelopmentRouteCatalogRuntimeSnapshotFixture.AssertPreparationReceiptAsync(
                isolated.Prepared,
                isolated.Root,
                cancellationToken);
            HashSet<string> baselineLogs = Directory.GetFiles(isolated.Prepared.Directory, "runtime-start-*.stdout.log")
                .ToHashSet(StringComparer.Ordinal);
            string? addedDirectory = null;
            try
            {
                if (scenario == "unselected-framework-installation")
                {
                    string shared = Path.GetDirectoryName(Path.GetDirectoryName(Path.GetDirectoryName(typeof(object).Assembly.Location)))!;
                    string historical = Directory.EnumerateDirectories(Path.Combine(shared, "Microsoft.NETCore.App"))
                        .First(path => Path.GetFileName(path).StartsWith("10.", StringComparison.Ordinal));
                    addedDirectory = Path.Combine(isolatedRuntime, "shared", "Microsoft.NETCore.App", Path.GetFileName(historical));
                    DevelopmentRouteCatalogRuntimeSnapshotFixture.ParallelCopyDirectory(historical, addedDirectory);
                    await isolated.Builder.Eventing.PublishAsync(
                        new BeforeResourceStartedEvent(isolated.Selected.Resource, isolated.Application.Services),
                        cancellationToken);
                    return;
                }

                if (scenario == "framework-installation-drift")
                {
                    string core = Path.GetDirectoryName(typeof(object).Assembly.Location)!;
                    string current = Path.GetFileName(core);
                    Version version = Version.Parse(current);
                    string next = new Version(version.Major, version.Minor, version.Build + 1).ToString();
                    string currentInIsolated = Path.Combine(isolatedRuntime, "shared", "Microsoft.NETCore.App", current);
                    addedDirectory = Path.Combine(isolatedRuntime, "shared", "Microsoft.NETCore.App", next);
                    DevelopmentRouteCatalogRuntimeSnapshotFixture.CloneUserOwnedDirectory(currentInIsolated, addedDirectory);
                    (await Should.ThrowAsync<InvalidOperationException>(() => isolated.Builder.Eventing.PublishAsync(
                        new BeforeResourceStartedEvent(isolated.Selected.Resource, isolated.Application.Services),
                        cancellationToken)))
                        .ToString().ShouldContain("managed runtime selection changed");
                    string[] starts = Directory.GetFiles(isolated.Prepared.Directory, "runtime-start-*.stdout.log");
                    starts.Length.ShouldBe(2);
                    string[] resolved = starts.Select(file =>
                    {
                        using var report = JsonDocument.Parse(File.ReadAllBytes(file));
                        return report.RootElement.GetProperty("modules").EnumerateArray()
                            .Single(module => module.GetProperty("name").GetString() == "System.Private.CoreLib")
                            .GetProperty("path").GetString()!;
                    }).ToArray();
                    resolved.Count(path => path.StartsWith(addedDirectory + Path.DirectorySeparatorChar, StringComparison.Ordinal)).ShouldBe(1);
                    TestContext.Current.TestOutputHelper!.WriteLine(JsonSerializer.Serialize(new { actualRuntimeSelections = resolved }));
                    return;
                }

                string runtimeCore = Path.Combine(
                    isolatedRuntime,
                    "shared",
                    "Microsoft.NETCore.App",
                    Path.GetFileName(Path.GetDirectoryName(typeof(object).Assembly.Location)!));
                string native = Path.Combine(
                    runtimeCore,
                    OperatingSystem.IsWindows() ? "coreclr.dll" : OperatingSystem.IsMacOS() ? "libcoreclr.dylib" : "libcoreclr.so");
                await DevelopmentRouteCatalogRuntimeSnapshotFixture.WithMutatedFileAsync(
                    native,
                    Encoding.UTF8.GetBytes("changed native runtime"),
                    async () =>
                    {
                        (await Should.ThrowAsync<InvalidOperationException>(() => isolated.Builder.Eventing.PublishAsync(
                            new BeforeResourceStartedEvent(isolated.Selected.Resource, isolated.Application.Services),
                            cancellationToken)))
                            .ToString().ShouldContain("managed runtime inputs changed");
                        Directory.GetFiles(isolated.Prepared.Directory, "runtime-start-*.stdout.log").Length.ShouldBe(1);
                    },
                    cancellationToken);
            }
            finally
            {
                if (addedDirectory is not null && Directory.Exists(addedDirectory))
                {
                    Directory.Delete(addedDirectory, recursive: true);
                }

                foreach (string log in Directory.GetFiles(isolated.Prepared.Directory, "runtime-start-*"))
                {
                    if (!baselineLogs.Contains(log) && !baselineLogs.Contains(log.Replace(".stderr.log", ".stdout.log", StringComparison.Ordinal)))
                    {
                        File.Delete(log);
                    }
                }
            }
        }
        finally
        {
            Environment.SetEnvironmentVariable("PATH", previousPath);
            Environment.SetEnvironmentVariable("DOTNET_HOST_PATH", previousHost);
        }
    }

    /// <summary>Inherited unmodeled startup environment variables refuse before invoking the selected build.</summary>
    [Theory]
    [InlineData("inherited:LD_AUDIT")]
    [InlineData("inherited:LD_PRELOAD")]
    [InlineData("inherited:LD_LIBRARY_PATH")]
    [InlineData("inherited:DYLD_INSERT_LIBRARIES")]
    [InlineData("inherited:DYLD_LIBRARY_PATH")]
    [InlineData("inherited:DYLD_FRAMEWORK_PATH")]
    [InlineData("relative-inherited-path")]
    [InlineData("empty-inherited-path")]
    public async Task UnsupportedInheritedRuntimeInjectionRefusesBeforeBuildingAsync(string variable)
    {
        ArgumentNullException.ThrowIfNull(variable);
        string root = Directory.CreateTempSubdirectory("catalog-runtime-refusal-").FullName;
        string? previousPath = Environment.GetEnvironmentVariable("PATH");
        bool inherited = variable.StartsWith("inherited:", StringComparison.Ordinal);
        string name = inherited ? variable["inherited:".Length..] : variable;
        string? previousValue = Environment.GetEnvironmentVariable(name);
        try
        {
            string path = Path.Combine(root, "Selected.csproj");
            await File.WriteAllTextAsync(path, """
                <Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><TargetFramework>net11.0</TargetFramework></PropertyGroup>
                  <Target Name="BuildMarker" BeforeTargets="PrepareForBuild"><WriteLinesToFile File="built" Lines="unexpected" /></Target>
                </Project>
                """, TestContext.Current.CancellationToken);
            var builder = DistributedApplication.CreateBuilder(new DistributedApplicationOptions { DisableDashboard = true });
            builder.Environment.EnvironmentName = "Development";
            var selected = builder.AddProject("runtime-refusal", path);
            if (variable == "relative-inherited-path")
            {
                Environment.SetEnvironmentVariable("PATH", "." + Path.PathSeparator + previousPath);
            }
            else if (variable == "empty-inherited-path")
            {
                Environment.SetEnvironmentVariable("PATH", Path.PathSeparator + previousPath);
            }
            else
            {
                Environment.SetEnvironmentVariable(name, "unsupported");
            }

            (await Should.ThrowAsync<InvalidOperationException>(() => selected.PrepareEventStoreDevelopmentOwnerAsync(
                TimeSpan.FromSeconds(30), TestContext.Current.CancellationToken))).ToString().ShouldContain("unsupported");
            File.Exists(Path.Combine(root, "built")).ShouldBeFalse();
        }
        finally
        {
            Environment.SetEnvironmentVariable("PATH", previousPath);
            if (inherited)
            {
                Environment.SetEnvironmentVariable(name, previousValue);
            }

            Directory.Delete(root, recursive: true);
        }
    }
}
