using System.Diagnostics;
using System.Runtime.Loader;
using System.Security;
using System.Security.Cryptography;
using System.Text.Json;

using global::Aspire.Hosting;
using global::Aspire.Hosting.ApplicationModel;

using Hexalith.EventStore.Aspire;
using Hexalith.EventStore.Contracts.Routing;
using Hexalith.EventStore.DomainService;
using Hexalith.EventStore.ServiceDefaults.Routing;

namespace Hexalith.EventStore.AppHost.Tests.Configuration;

/// <summary>Uses real SDK builds of selected optional children; no topology or foreign package feed is used.</summary>
public sealed class DevelopmentRouteCatalogOwnerPreparationTests(DevelopmentRouteCatalogOwnerPreparationFixture fixture)
    : IClassFixture<DevelopmentRouteCatalogOwnerPreparationFixture>
{
    /// <summary>Standalone fixture overrides retain their selected inputs without mutating the caller's mapping or package cache.</summary>
    [Fact]
    public void StandaloneFixtureBuildEnvironmentDoesNotMutateItsCaller()
    {
        string[] inherited = ["AfterMicrosoftNETSdkTargets", "CustomAfterDirectoryBuildTargets", "CustomAfterMicrosoftCommonProps",
            "CustomBeforeDirectoryBuildProps", "CustomBeforeDirectoryBuildTargets", "HEXALITH_SOURCE_MAPPING_HASH", "HEXALITH_SOURCE_MAPPING_PATH"];
        var before = inherited.Append("NUGET_PACKAGES").ToDictionary(name => name, Environment.GetEnvironmentVariable, StringComparer.Ordinal);
        var metadata = new SelectedOwnerProjectMetadata("selected.csproj", "selected-directory", "selected-output");

        var environment = metadata.BuildEnvironment;

        foreach (string name in inherited) environment[name].ShouldBeEmpty();
        environment["SelectedOwnerArtifact"].ShouldBe("owned");
        environment["SelectedOwnerOutput"].ShouldBe("selected-output");
        environment.ShouldNotContainKey("NUGET_PACKAGES");
        metadata.ProjectPath.ShouldBe("selected.csproj");
        metadata.BuildWorkingDirectory.ShouldBe("selected-directory");
        foreach (var variable in before) Environment.GetEnvironmentVariable(variable.Key).ShouldBe(variable.Value);
    }

    /// <summary>A file at a loaded assembly's path cannot substitute a different module while retaining the loaded SDK claim.</summary>
    [Fact]
    public void LoadedSdkIdentityRequiresTheActualLoadedModuleBytes()
    {
        string root = Directory.CreateTempSubdirectory("catalog-loaded-sdk-").FullName;
        var context = new AssemblyLoadContext("selected-owner-sdk-identity", isCollectible: true);
        try
        {
            string path = Path.Combine(root, "Hexalith.EventStore.Contracts.dll");
            File.Copy(typeof(RouteCatalogEnvelope).Assembly.Location, path);
            var loaded = context.LoadFromAssemblyPath(path);
            _ = loaded.ManifestModule.ModuleVersionId;
            DevelopmentRouteCatalogOwnerLoadContext.LoadedSdkDigest(loaded)
                .ShouldBe(Convert.ToHexStringLower(SHA256.HashData(File.ReadAllBytes(path))));
            string replacement = Path.Combine(root, "replacement.dll");
            File.Copy(typeof(DevelopmentCatalogProbeDeclarations).Assembly.Location, replacement);
            File.Move(replacement, path, overwrite: true);
            Should.Throw<InvalidOperationException>(() => DevelopmentRouteCatalogOwnerLoadContext.LoadedSdkDigest(loaded))
                .Message.ShouldContain("differs from its actual loaded module");
        }
        finally
        {
            context.Unload();
            Directory.Delete(root, recursive: true);
        }
    }

    /// <summary>Reads the exact selected output and inherited build mapping, refusing absent inventories and changed SDK bytes.</summary>
    [Theory(Timeout = 120000)]
    [InlineData("valid")]
    [InlineData("configuration")]
    [InlineData("missing-inventory")]
    [InlineData("sdk-drift")]
    [InlineData("json-drift")]
    [InlineData("json-missing")]
    [InlineData("encoder-drift")]
    [InlineData("encoder-missing")]
    [InlineData("pipeline-drift")]
    [InlineData("pipeline-missing")]
    [InlineData("diagnostic-overflow")]
    public async Task ActualSelectedBuildOwnsItsOutputMetadataAndSdkIdentityAsync(string scenario)
    {
        ArgumentNullException.ThrowIfNull(scenario);
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        string root = fixture.Root;
        string path = Path.Combine(root, "Selected.csproj");
        string output = fixture.Output;
        string? retained = null;
        string? driftedCopy = null;
        try
        {
            if (Directory.Exists(output))
            {
                Directory.Delete(output, recursive: true);
            }

            string contracts = typeof(RouteCatalogEnvelope).Assembly.Location;
            var jsonDependencies = new Dictionary<string, string>
            {
                ["System.Text.Json"] = typeof(JsonSerializerOptions).Assembly.Location,
                ["System.Text.Encodings.Web"] = typeof(System.Text.Encodings.Web.JavaScriptEncoder).Assembly.Location,
                ["System.IO.Pipelines"] = typeof(System.IO.Pipelines.PipeReader).Assembly.Location,
            };
            var originalJsonDependencies = new Dictionary<string, string>(jsonDependencies);
            string? changedJsonDependency = scenario.Split('-')[0] switch
            {
                "json" => "System.Text.Json",
                "encoder" => "System.Text.Encodings.Web",
                "pipeline" => "System.IO.Pipelines",
                _ => null,
            };
            if (scenario == "sdk-drift")
            {
                string copy = Path.Combine(root, "Hexalith.EventStore.Contracts.dll");
                File.Copy(contracts, copy, overwrite: true);
                using (var bytes = new FileStream(copy, FileMode.Append)) bytes.WriteByte(0);
                contracts = copy;
                driftedCopy = copy;
            }

            if (changedJsonDependency is not null && scenario.EndsWith("-drift", StringComparison.Ordinal))
            {
                string copy = Path.Combine(root, changedJsonDependency + ".dll");
                File.Copy(jsonDependencies[changedJsonDependency], copy, overwrite: true);
                using (var bytes = new FileStream(copy, FileMode.Append)) bytes.WriteByte(0);
                jsonDependencies[changedJsonDependency] = copy;
                driftedCopy = copy;
            }

            // These cases deliberately require app-local JSON contracts; separate NET11 controls cover framework pruning.
            string Reference(string assemblyPath) => $"<Reference Include=\"{SecurityElement.Escape(Path.GetFileNameWithoutExtension(assemblyPath))}\"><HintPath>{SecurityElement.Escape(assemblyPath)}</HintPath>{(jsonDependencies.ContainsKey(Path.GetFileNameWithoutExtension(assemblyPath)) ? "<Private>true</Private>" : string.Empty)}</Reference>";
            // NET11 normally selects its framework references despite Private=true. This fixture deliberately
            // owns an app-local dependency: let the SDK generate its deps entry and copy the exact real body.
            string explicitLocalJson = "<Target Name=\"DeclareExactLocalJsonContracts\" BeforeTargets=\"_ComputeReferenceAssemblies;_ComputeUserRuntimeAssemblies\" DependsOnTargets=\"ResolveAssemblyReferences\"><ItemGroup>"
                + string.Concat(originalJsonDependencies.Select(dependency => $"<ReferencePath Remove=\"@(ReferencePath)\" Condition=\"'%(Filename)' == '{dependency.Key}'\" /><ReferencePath Include=\"{SecurityElement.Escape(dependency.Value)}\" CopyLocal=\"true\" IncludeRuntimeDependency=\"true\" FrameworkFile=\"false\" /><ReferenceCopyLocalPaths Include=\"{SecurityElement.Escape(dependency.Value)}\" />"))
                + "</ItemGroup></Target><Target Name=\"CopyExactLocalJsonContracts\" AfterTargets=\"Build\">"
                + string.Concat(originalJsonDependencies.Select(dependency => $"<Copy SourceFiles=\"{SecurityElement.Escape(dependency.Value)}\" DestinationFiles=\"$(TargetDir)/{dependency.Key}.dll\" />"))
                + "</Target>";
            string overflow = scenario == "diagnostic-overflow" ? $"<Target Name=\"Overflow\" BeforeTargets=\"PrepareForBuild\"><Message Importance=\"high\" Text=\"{new string('x', 9 * 1024 * 1024)}\" /></Target>" : string.Empty;
            string drift = scenario switch
            {
                "sdk-drift" => $"<Target Name=\"SelectedRuntimeDrift\" AfterTargets=\"Build\" DependsOnTargets=\"CopyExactLocalJsonContracts\"><Copy SourceFiles=\"{SecurityElement.Escape(contracts)}\" DestinationFiles=\"$(TargetDir)/Hexalith.EventStore.Contracts.dll\" /></Target>",
                _ when changedJsonDependency is not null && scenario.EndsWith("-drift", StringComparison.Ordinal)
                    => $"<Target Name=\"SelectedJsonDrift\" AfterTargets=\"Build\" DependsOnTargets=\"CopyExactLocalJsonContracts\"><Copy SourceFiles=\"{SecurityElement.Escape(jsonDependencies[changedJsonDependency])}\" DestinationFiles=\"$(TargetDir)/{changedJsonDependency}.dll\" /></Target>",
                _ when changedJsonDependency is not null
                    => $"<Target Name=\"SelectedJsonMissing\" AfterTargets=\"Build\" DependsOnTargets=\"CopyExactLocalJsonContracts\"><Error Condition=\"!Exists('$(TargetDir)/{changedJsonDependency}.dll')\" Text=\"The missing-runtime fixture requires its actual app-local contract before deletion.\" /><MakeDir Directories=\"$(TargetDir)/required-local-runtime\" /><Copy SourceFiles=\"$(TargetDir)/{changedJsonDependency}.dll;$(TargetDir)/$(AssemblyName).deps.json\" DestinationFolder=\"$(TargetDir)/required-local-runtime\" /><Delete Files=\"$(TargetDir)/{changedJsonDependency}.dll\" /></Target>",
                _ => string.Empty,
            };
            await File.WriteAllTextAsync(path, $"""
                <Project Sdk="Microsoft.NET.Sdk">
                  <PropertyGroup><TargetFramework>net11.0</TargetFramework><GenerateRuntimeConfigurationFiles>true</GenerateRuntimeConfigurationFiles><TreatWarningsAsErrors>true</TreatWarningsAsErrors><MSBuildTreatWarningsAsErrors>true</MSBuildTreatWarningsAsErrors><AssemblyName>Selected$(SelectedOwnerArtifact)</AssemblyName><BaseOutputPath>$(SelectedOwnerOutput)</BaseOutputPath></PropertyGroup>
                  <ItemGroup>{Reference(contracts)}{string.Concat(jsonDependencies.Values.Select(Reference))}{Reference(typeof(Activity).Assembly.Location)}{Reference(typeof(RouteCatalogAdapterSourceAttribute).Assembly.Location)}{Reference(typeof(DevelopmentCatalogProbeDeclarations).Assembly.Location)}</ItemGroup>
                  <Target Name="RequireActualMapping" BeforeTargets="PrepareForBuild"><Error Condition="'$(SelectedOwnerArtifact)' != 'owned'" Text="The actual selected build environment was lost." /></Target>
                  {explicitLocalJson}
                  {overflow}
                  {drift}
                </Project>
                """, cancellationToken);
            string selectedSourcePath = Path.Combine(root, "Selected.cs");
            await File.WriteAllTextAsync(selectedSourcePath, scenario == "missing-inventory" ? "public sealed class EmptyOwner;" : changedJsonDependency is not null ? """
                [assembly: Hexalith.EventStore.Contracts.Routing.RouteCatalogDeclarationSource(typeof(Hexalith.EventStore.AppHost.Tests.Configuration.DevelopmentCatalogProbeDeclarations))]
                [assembly: Hexalith.EventStore.DomainService.RouteCatalogAdapterSource(typeof(Hexalith.EventStore.AppHost.Tests.Configuration.DevelopmentCatalogProbeDeclarations))]
                public sealed class SelectedOwner;
                """ : """
                [assembly: Hexalith.EventStore.Contracts.Routing.RouteCatalogDeclarationSource(typeof(SelectedOwner))]
                [assembly: Hexalith.EventStore.DomainService.RouteCatalogAdapterSource(typeof(Hexalith.EventStore.AppHost.Tests.Configuration.DevelopmentCatalogProbeDeclarations))]
                public static class SelectedOwner
                {
                    public static System.Collections.Generic.IReadOnlyList<Hexalith.EventStore.Contracts.Routing.RouteContractDeclaration> Routes
                        => Hexalith.EventStore.AppHost.Tests.Configuration.DevelopmentCatalogProbeDeclarations.Routes;
                    public static System.Collections.Generic.IReadOnlyList<Hexalith.EventStore.Contracts.Routing.RouteOperationContract> Operations
                    {
                        get
                        {
                            var options = new System.Text.Json.JsonSerializerOptions
                            {
                                Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
                            };
                            using var stream = new System.IO.MemoryStream(System.Text.Encoding.UTF8.GetBytes("\"owner\""));
                            var reader = System.IO.Pipelines.PipeReader.Create(stream);
                            string value = System.Text.Json.JsonSerializer.DeserializeAsync<string>(reader, options).AsTask().GetAwaiter().GetResult();
                            reader.Complete();
                            if (value != "owner") throw new System.InvalidOperationException("The selected owner's actual PipeReader JSON API failed.");
                            return Hexalith.EventStore.AppHost.Tests.Configuration.DevelopmentCatalogProbeDeclarations.Operations;
                        }
                    }
                }
                """, cancellationToken);
            File.SetLastWriteTimeUtc(path, DateTime.UtcNow.AddSeconds(2));
            File.SetLastWriteTimeUtc(selectedSourcePath, DateTime.UtcNow.AddSeconds(2));
            var builder = DistributedApplication.CreateBuilder(new DistributedApplicationOptions { DisableDashboard = true });
            builder.Environment.EnvironmentName = "Development";
#pragma warning disable ASPIREPROJECTS001
            var selected = builder.AddResource(new ProjectResource("actual-selected-child"))
                .WithAnnotation(new SelectedOwnerProjectMetadata(path, root, output))
                .WithProjectDefaults(new ProjectResourceOptions { ExcludeLaunchProfile = true });
#pragma warning restore ASPIREPROJECTS001
            if (scenario == "configuration")
            {
#pragma warning disable ASPIREEXTENSION001
                var launch = (ProjectLaunchConfiguration)await selected.Resource.CreateLaunchConfigurationAsync(ExecutableLaunchMode.NoDebug, cancellationToken);
                launch.BuildConfiguration = "DebugSelected";
                selected.WithDebugSupport(_ => Task.FromResult(launch), "project");
#pragma warning restore ASPIREEXTENSION001
            }

            if (scenario is "missing-inventory" or "sdk-drift" or "diagnostic-overflow" || changedJsonDependency is not null)
            {
                var refusal = await Should.ThrowAsync<InvalidOperationException>(() => selected.PrepareEventStoreDevelopmentOwnerAsync(TimeSpan.FromSeconds(90), cancellationToken));
                retained = refusal.Message.Split("private diagnostics: ", StringSplitOptions.None)[1];
                File.Exists(Path.Combine(retained, "build.stdout.log")).ShouldBeTrue();
                File.Exists(Path.Combine(retained, "preparation.json")).ShouldBeFalse();
                refusal.ToString().ShouldContain(scenario switch
                {
                    "sdk-drift" => "differs from the actual AppHost SDK",
                    _ when changedJsonDependency is not null && scenario.EndsWith("-drift", StringComparison.Ordinal)
                        => $"Selected child SDK dependency '{changedJsonDependency}' differs from the actual AppHost SDK",
                    _ when changedJsonDependency is not null
                        => $"Selected child JSON contract dependency '{changedJsonDependency}' is absent from its immutable output snapshot",
                    "diagnostic-overflow" => "bounded stream limit",
                    _ => "No compiled owner declaration source",
                });
                if (changedJsonDependency is not null && scenario.EndsWith("-missing", StringComparison.Ordinal))
                {
                    File.Exists(Path.Combine(retained, "metadata", changedJsonDependency + ".dll")).ShouldBeFalse();
                    string evidence = Directory.EnumerateDirectories(output, "required-local-runtime", SearchOption.AllDirectories).Single();
                    SHA256.HashData(await File.ReadAllBytesAsync(Path.Combine(evidence, changedJsonDependency + ".dll"), cancellationToken))
                        .ShouldBe(SHA256.HashData(await File.ReadAllBytesAsync(originalJsonDependencies[changedJsonDependency], cancellationToken)));
                    using var beforeDeletion = JsonDocument.Parse(await File.ReadAllBytesAsync(Directory.GetFiles(evidence, "*.deps.json").Single(), cancellationToken));
                    beforeDeletion.RootElement.GetProperty("targets").EnumerateObject().SelectMany(framework => framework.Value.EnumerateObject())
                        .SelectMany(library => library.Value.EnumerateObject()).Where(group => group.Name is "runtime" or "runtimeTargets")
                        .SelectMany(group => group.Value.EnumerateObject()).Any(asset => Path.GetFileName(asset.Name) == changedJsonDependency + ".dll").ShouldBeTrue();
                }

                if (changedJsonDependency is not null && scenario.EndsWith("-drift", StringComparison.Ordinal))
                {
                    SHA256.HashData(await File.ReadAllBytesAsync(Path.Combine(retained, "metadata", changedJsonDependency + ".dll"), cancellationToken))
                        .ShouldNotBe(SHA256.HashData(await File.ReadAllBytesAsync(originalJsonDependencies[changedJsonDependency], cancellationToken)));
                }

                if (scenario == "diagnostic-overflow")
                {
                    new FileInfo(Path.Combine(retained, "build.stdout.log")).Length.ShouldBeLessThanOrEqualTo(8 * 1024 * 1024);
                }

                return;
            }

            var preparation = await selected.PrepareEventStoreDevelopmentOwnerAsync(TimeSpan.FromSeconds(90), cancellationToken);
            retained = preparation.Directory;
            try
            {
                preparation.Owner.Project.ShouldBeSameAs(selected);
                preparation.Owner.Contracts.Location.ShouldStartWith(Path.Combine(retained, "metadata"));
                preparation.Owner.Contracts.GetName().Name.ShouldBe("Selectedowned");
                CompiledRouteCatalogDeclarations.ReadOperations([preparation.Owner.Contracts]).ShouldHaveSingleItem().Digest
                    .ShouldBe(DevelopmentCatalogProbeDeclarations.Operations[0].Digest);
                using var receipt = JsonDocument.Parse(await File.ReadAllBytesAsync(Path.Combine(retained, "preparation.json"), cancellationToken));
                var identity = receipt.RootElement;
                identity.GetProperty("projectPath").GetString().ShouldBe(path);
                identity.GetProperty("workingDirectory").GetString().ShouldBe(root);
                identity.GetProperty("targetPath").GetString().ShouldStartWith(output);
                identity.GetProperty("metadataPath").GetString().ShouldBe(preparation.Owner.Contracts.Location);
                identity.GetProperty("targetSha256").GetString().ShouldBe(Convert.ToHexStringLower(SHA256.HashData(await File.ReadAllBytesAsync(preparation.Owner.Contracts.Location, cancellationToken))));
                identity.GetProperty("moduleVersionId").GetGuid().ShouldBe(preparation.Owner.Contracts.ManifestModule.ModuleVersionId);
                identity.GetProperty("configuration").GetString().ShouldNotBeNullOrWhiteSpace();
                if (scenario == "configuration")
                {
                    identity.GetProperty("configuration").GetString().ShouldBe("DebugSelected");
                }

                identity.GetProperty("sdk").GetString().ShouldNotBeNullOrWhiteSpace();
                identity.GetProperty("dependencies").GetArrayLength().ShouldBeGreaterThan(0);
            }
            finally
            {
                await preparation.DisposeAsync();
            }

            Directory.Exists(retained).ShouldBeFalse();
        }
        finally
        {
            if (retained is not null && Directory.Exists(retained))
            {
                Directory.Delete(retained, recursive: true);
            }

            if (driftedCopy is not null && File.Exists(driftedCopy))
            {
                File.Delete(driftedCopy);
            }
        }
    }

    /// <summary>Refuses non-Development selection and cancellation before starting a child build.</summary>
    [Theory(Timeout = 10000)]
    [InlineData("production")]
    [InlineData("cancelled")]
    [InlineData("unbounded")]
    [InlineData("suppressed")]
    public async Task InvalidPreparationCannotStartASelectedChildAsync(string scenario)
    {
        var builder = DistributedApplication.CreateBuilder(new DistributedApplicationOptions { DisableDashboard = true });
        builder.Environment.EnvironmentName = scenario == "production" ? "Production" : "Development";
        var selected = builder.AddProject<EventStoreProjectMetadata>("selected");
        if (scenario == "unbounded")
        {
            await Should.ThrowAsync<ArgumentOutOfRangeException>(() => selected.PrepareEventStoreDevelopmentOwnerAsync(Timeout.InfiniteTimeSpan, TestContext.Current.CancellationToken));
        }
        else if (scenario == "production")
        {
            await Should.ThrowAsync<InvalidOperationException>(() => selected.PrepareEventStoreDevelopmentOwnerAsync(TimeSpan.FromMinutes(1), TestContext.Current.CancellationToken));
        }
        else if (scenario == "suppressed")
        {
            (await Should.ThrowAsync<InvalidOperationException>(() => selected.PrepareEventStoreDevelopmentOwnerAsync(TimeSpan.FromMinutes(1), TestContext.Current.CancellationToken)))
                .Message.ShouldContain("suppressed builds");
        }
        else
        {
            using var cancelled = new CancellationTokenSource();
            cancelled.Cancel();
            await Should.ThrowAsync<OperationCanceledException>(() => selected.PrepareEventStoreDevelopmentOwnerAsync(TimeSpan.FromMinutes(1), cancelled.Token));
        }
    }
}
