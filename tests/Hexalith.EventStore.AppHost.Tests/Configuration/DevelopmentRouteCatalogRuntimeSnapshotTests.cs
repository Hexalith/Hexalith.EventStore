using System.Text;

using global::Aspire.Hosting;
using global::Aspire.Hosting.ApplicationModel;

using Hexalith.EventStore.Aspire;
using Hexalith.EventStore.Contracts.Routing;

namespace Hexalith.EventStore.AppHost.Tests.Configuration;

/// <summary>Exercises actual NET11 host resolution without executing a selected application's entry point.</summary>
public sealed class DevelopmentRouteCatalogRuntimeSnapshotTests(DevelopmentRouteCatalogRuntimeSnapshotFixture fixture)
    : IClassFixture<DevelopmentRouteCatalogRuntimeSnapshotFixture>
{
    /// <summary>Framework-pruned contracts are snapshotted from the selected runtime, with all start-time identities retained.</summary>
    [Theory(Timeout = 300000)]
    [InlineData("valid")]
    [InlineData("owner-source-drift")]
    [InlineData("owner-snapshot-drift")]
    [InlineData("dependency-source-drift")]
    [InlineData("dependency-snapshot-drift")]
    [InlineData("native-environment-drift")]
    [InlineData("environment-drift")]
    [InlineData("local-body-drift")]
    [InlineData("runtimeconfig-drift")]
    [InlineData("deps-drift")]
    [InlineData("probe-drift")]
    [InlineData("probe-bcl-shadow")]
    [InlineData("insert-original-json")]
    [InlineData("insert-original-encodings")]
    [InlineData("insert-original-pipelines")]
    [InlineData("launch-path-drift")]
    [InlineData("launch-host-drift")]
    [InlineData("launch-executable-drift")]
    [InlineData("runtimeconfig-dev-insertion")]
    public async Task ActualPrunedFrameworkSelectionAndEveryBoundStartInputRemainClosedAsync(string scenario)
    {
        ArgumentNullException.ThrowIfNull(scenario);
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        if (scenario == "probe-bcl-shadow")
        {
            (string root, _, _, _, IResourceBuilder<ProjectResource> selected)
                = await DevelopmentRouteCatalogRuntimeSnapshotFixture.CreateProjectAsync(
                    shadowProbeBcl: true,
                    disableRuntimeConfigDev: false,
                    cancellationToken);
            try
            {
                var refusal = await Should.ThrowAsync<InvalidOperationException>(() => selected.PrepareEventStoreDevelopmentOwnerAsync(
                    DevelopmentRouteCatalogRuntimeSnapshotFixture.PreparationTimeout, cancellationToken));
                refusal.ToString().ShouldContain("runtime probe framework dependency 'System.Console'");
                string diagnostics = refusal.Message.Split("private diagnostics: ", StringSplitOptions.None)[1];
                try
                {
                    File.Exists(Path.Combine(diagnostics, "runtime.stdout.log")).ShouldBeFalse();
                }
                finally
                {
                    Directory.Delete(diagnostics, recursive: true);
                }
            }
            finally
            {
                Directory.Delete(root, recursive: true);
            }

            return;
        }

        if (scenario == "runtimeconfig-dev-insertion")
        {
            await using var isolated = await DevelopmentRouteCatalogRuntimeSnapshotFixture.CreatePreparedOwnerAsync(
                shadowProbeBcl: false,
                disableRuntimeConfigDev: true,
                isolatedRuntime: null,
                cancellationToken);
            string dev = Path.ChangeExtension(isolated.TargetPath, ".runtimeconfig.dev.json");
            File.Exists(dev).ShouldBeFalse();
            await File.WriteAllTextAsync(dev, """{"runtimeOptions":{"additionalProbingPaths":["unmodeled"]}}""", cancellationToken);
            (await Should.ThrowAsync<InvalidOperationException>(() => isolated.Builder.Eventing.PublishAsync(
                new BeforeResourceStartedEvent(isolated.Selected.Resource, isolated.Application.Services), cancellationToken)))
                .ToString().ShouldContain("managed runtime inputs changed");
            return;
        }

        DevelopmentRouteCatalogPreparedRuntimeOwner owner = fixture.StandardOwner;
        _ = await DevelopmentRouteCatalogRuntimeSnapshotFixture.AssertPreparationReceiptAsync(
            owner.Prepared,
            owner.Root,
            cancellationToken);
        if (scenario == "valid")
        {
            await owner.Builder.Eventing.PublishAsync(
                new BeforeResourceStartedEvent(owner.Selected.Resource, owner.Application.Services),
                cancellationToken);
            return;
        }

        string expectedMessage = scenario.StartsWith("launch-", StringComparison.Ordinal) || scenario == "native-environment-drift"
            ? "unsupported"
            : "managed runtime inputs changed";

        async Task AssertStartRefusedAsync()
            => (await Should.ThrowAsync<InvalidOperationException>(() => owner.Builder.Eventing.PublishAsync(
                new BeforeResourceStartedEvent(owner.Selected.Resource, owner.Application.Services), cancellationToken)))
                .ToString().ShouldContain(expectedMessage);

        if (scenario is "native-environment-drift" or "environment-drift" or "launch-path-drift" or "launch-host-drift" or "launch-executable-drift")
        {
            int annotationCount = owner.Selected.Resource.Annotations.Count;
            string? alternateHost = null;
            try
            {
                if (scenario == "native-environment-drift")
                {
                    owner.Selected.WithEnvironment("LD_PRELOAD", "unsupported");
                }
                else if (scenario == "environment-drift")
                {
                    owner.Selected.WithEnvironment("DOTNET_ROLL_FORWARD", "LatestMajor");
                }
                else
                {
                    alternateHost = Path.Combine(owner.Root, OperatingSystem.IsWindows() ? "dotnet.exe" : "dotnet");
                    File.Copy(Environment.ProcessPath!, alternateHost, overwrite: true);
                    if (scenario == "launch-path-drift")
                    {
                        string? previousPath = Environment.GetEnvironmentVariable("PATH");
                        owner.Selected.WithEnvironment("PATH", owner.Root + Path.PathSeparator + previousPath);
                    }
                    else if (scenario == "launch-host-drift")
                    {
                        owner.Selected.WithEnvironment("DOTNET_HOST_PATH", alternateHost);
                    }
                    else
                    {
                        owner.Selected.WithAnnotation(new ExecutableAnnotation { Command = alternateHost, WorkingDirectory = owner.Root });
                    }
                }

                await AssertStartRefusedAsync();
            }
            finally
            {
                while (owner.Selected.Resource.Annotations.Count > annotationCount)
                {
                    owner.Selected.Resource.Annotations.RemoveAt(owner.Selected.Resource.Annotations.Count - 1);
                }

                if (alternateHost is not null && File.Exists(alternateHost))
                {
                    File.Delete(alternateHost);
                }
            }

            return;
        }

        if (scenario.StartsWith("insert-original-", StringComparison.Ordinal))
        {
            string name = scenario switch
            {
                "insert-original-json" => "System.Text.Json",
                "insert-original-encodings" => "System.Text.Encodings.Web",
                _ => "System.IO.Pipelines",
            };
            string inserted = Path.Combine(Path.GetDirectoryName(owner.TargetPath)!, name + ".dll");
            try
            {
                File.Copy(owner.TargetPath, inserted);
                File.Exists(inserted).ShouldBeTrue();
                await AssertStartRefusedAsync();
            }
            finally
            {
                if (File.Exists(inserted))
                {
                    File.Delete(inserted);
                }
            }

            return;
        }

        string changed;
        byte[] suffix;
        if (scenario is "owner-source-drift" or "owner-snapshot-drift" or "dependency-source-drift" or "dependency-snapshot-drift")
        {
            string name = scenario.StartsWith("owner-", StringComparison.Ordinal)
                ? Path.GetFileName(owner.TargetPath)
                : Path.GetFileName(typeof(RouteCatalogEnvelope).Assembly.Location);
            changed = Path.Combine(
                scenario.Contains("snapshot", StringComparison.Ordinal)
                    ? Path.Combine(owner.Prepared.Directory, "metadata")
                    : Path.GetDirectoryName(owner.TargetPath)!,
                name);
            suffix = Encoding.UTF8.GetBytes("changed owner dependency");
        }
        else
        {
            changed = scenario switch
            {
                "local-body-drift" => Path.Combine(owner.Prepared.Directory, "metadata", "System.Text.Json.dll"),
                "runtimeconfig-drift" => Path.ChangeExtension(owner.TargetPath, ".runtimeconfig.json"),
                "deps-drift" => Path.ChangeExtension(owner.TargetPath, ".deps.json"),
                _ => Path.Combine(owner.Prepared.Directory, "metadata", "Hexalith.EventStore.RuntimeIdentityProbe.dll"),
            };
            suffix = Encoding.UTF8.GetBytes(" ");
        }

        await DevelopmentRouteCatalogRuntimeSnapshotFixture.WithMutatedFileAsync(
            changed,
            suffix,
            AssertStartRefusedAsync,
            cancellationToken);
    }

    /// <summary>Resource-scoped unmodeled startup mechanisms refuse before invoking the selected build or application.</summary>
    [Theory]
    [InlineData("LD_AUDIT")]
    [InlineData("LD_PRELOAD")]
    [InlineData("LD_LIBRARY_PATH")]
    [InlineData("DYLD_INSERT_LIBRARIES")]
    [InlineData("DYLD_LIBRARY_PATH")]
    [InlineData("DYLD_FRAMEWORK_PATH")]
    [InlineData("DOTNET_STARTUP_HOOKS")]
    [InlineData("DOTNET_ADDITIONAL_DEPS")]
    [InlineData("DOTNET_SHARED_STORE")]
    [InlineData("CORECLR_ENABLE_PROFILING")]
    [InlineData("PATH")]
    [InlineData("DOTNET_HOST_PATH")]
    [InlineData("custom-executable")]
    public async Task UnsupportedRuntimeInjectionRefusesBeforeBuildingAsync(string variable)
    {
        ArgumentNullException.ThrowIfNull(variable);
        string root = Directory.CreateTempSubdirectory("catalog-runtime-refusal-").FullName;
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
            if (variable == "custom-executable")
            {
                selected.WithAnnotation(new ExecutableAnnotation { Command = Environment.ProcessPath!, WorkingDirectory = root });
            }
            else
            {
                selected.WithEnvironment(variable, "unsupported");
            }

            (await Should.ThrowAsync<InvalidOperationException>(() => selected.PrepareEventStoreDevelopmentOwnerAsync(
                TimeSpan.FromSeconds(30), TestContext.Current.CancellationToken))).ToString().ShouldContain("unsupported");
            File.Exists(Path.Combine(root, "built")).ShouldBeFalse();
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }
}
