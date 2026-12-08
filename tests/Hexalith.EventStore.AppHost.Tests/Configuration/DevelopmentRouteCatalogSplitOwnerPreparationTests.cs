using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

using global::Aspire.Hosting;
using global::Aspire.Hosting.ApplicationModel;

using Hexalith.EventStore.Aspire;
using Hexalith.EventStore.Contracts.Routing;
using Hexalith.EventStore.ServiceDefaults.Routing;

namespace Hexalith.EventStore.AppHost.Tests.Configuration;

/// <summary>Builds genuine split owner libraries beside their selected executable; no topology or source stand-in is used.</summary>
public sealed class DevelopmentRouteCatalogSplitOwnerPreparationTests(DevelopmentRouteCatalogSplitOwnerPreparationFixture fixture)
    : IClassFixture<DevelopmentRouteCatalogSplitOwnerPreparationFixture>
{
    /// <summary>The split API refuses path-bearing names before any selected build can run.</summary>
    [Theory]
    [InlineData("")]
    [InlineData("../Split.Contracts.dll")]
    [InlineData("..\\Split.Contracts.dll")]
    [InlineData("/tmp/Split.Contracts.dll")]
    [InlineData("C:\\Split.Contracts.dll")]
    [InlineData("Split.Contracts.dll/child")]
    [InlineData("Split.Contracts.exe")]
    [InlineData("Split.Contracts.dll\n")]
    public async Task ExplicitArtifactNamesCannotEscapeTheSelectedOutputAsync(string invalid)
    {
        var builder = DistributedApplication.CreateBuilder(new DistributedApplicationOptions { DisableDashboard = true });
        builder.Environment.EnvironmentName = "Development";
        var selected = builder.AddProject<EventStoreProjectMetadata>("invalid-split");
        (await Should.ThrowAsync<ArgumentException>(() => selected.PrepareEventStoreDevelopmentOwnerAsync(
            invalid, "Split.Adapters.dll", TimeSpan.FromSeconds(1), TestContext.Current.CancellationToken))).ParamName.ShouldBe("declarationAssemblyFileName");
        (await Should.ThrowAsync<ArgumentException>(() => selected.PrepareEventStoreDevelopmentOwnerAsync(
            "Split.Contracts.dll", invalid, TimeSpan.FromSeconds(1), TestContext.Current.CancellationToken))).ParamName.ShouldBe("adapterAssemblyFileName");
    }

    /// <summary>Exact split artifacts retain their distinct PE identities; missing, foreign and mismatched output refuses without a receipt.</summary>
    [Theory(Timeout = 120000)]
    [InlineData("valid")]
    [InlineData("configuration")]
    [InlineData("root-source-drift")]
    [InlineData("root-snapshot-drift")]
    [InlineData("declaration-source-drift")]
    [InlineData("declaration-snapshot-drift")]
    [InlineData("adapter-source-drift")]
    [InlineData("adapter-snapshot-drift")]
    [InlineData("missing-declaration")]
    [InlineData("missing-adapter-root-has-inventory")]
    [InlineData("reversed-roles")]
    [InlineData("missing-adapter-marker")]
    [InlineData("mismatched-adapters")]
    [InlineData("foreign-declaration")]
    [InlineData("mismatched-file-name")]
    [InlineData("linked-declaration")]
    public async Task RealSelectedSplitOutputSuppliesExactOwnersOrRefusesAsync(string scenario)
    {
        ArgumentNullException.ThrowIfNull(scenario);
        CancellationToken token = TestContext.Current.CancellationToken;
        string declarations = scenario switch
        {
            "missing-declaration" => "Missing.Contracts.dll",
            "reversed-roles" => "Split.Adapters.dll",
            "foreign-declaration" => "Foreign.Contracts.dll",
            "mismatched-file-name" => "Substitute.dll",
            _ => "Split.Contracts.dll",
        };
        string adapters = scenario switch
        {
            "missing-adapter-root-has-inventory" => "Missing.Adapters.dll",
            "reversed-roles" => "Split.Contracts.dll",
            _ => "Split.Adapters.dll",
        };

        if (scenario == "valid" || scenario.EndsWith("-drift", StringComparison.Ordinal))
        {
            using var receipt = await AssertPreparedOwnerAsync(
                fixture.Prepared,
                fixture.Selected,
                fixture.StandardRoot,
                fixture.StandardOutput,
                expectedConfiguration: null,
                token);
            if (scenario == "valid")
            {
                await fixture.Builder.Eventing.PublishAsync(
                    new BeforeResourceStartedEvent(fixture.Selected.Resource, fixture.Application.Services),
                    token);
                return;
            }

            JsonElement identity = receipt.RootElement;
            string name = scenario.StartsWith("declaration-", StringComparison.Ordinal) ? declarations
                : scenario.StartsWith("adapter-", StringComparison.Ordinal) ? adapters
                : Path.GetFileName(identity.GetProperty("targetPath").GetString()!);
            string directory = scenario.Contains("snapshot", StringComparison.Ordinal)
                ? Path.Combine(fixture.Prepared.Directory, "metadata")
                : Path.GetDirectoryName(identity.GetProperty("targetPath").GetString()!)!;
            string changed = Path.Combine(directory, name);
            await DevelopmentRouteCatalogRuntimeSnapshotFixture.WithMutatedFileAsync(
                changed,
                Encoding.UTF8.GetBytes("changed split owner"),
                async () =>
                {
                    (await Should.ThrowAsync<InvalidOperationException>(() => fixture.Builder.Eventing.PublishAsync(
                        new BeforeResourceStartedEvent(fixture.Selected.Resource, fixture.Application.Services),
                        token)))
                        .ToString().ShouldContain("managed runtime inputs changed");
                },
                token);
            return;
        }

        if (scenario == "configuration")
        {
            string? retained = null;
            try
            {
                var builder = DistributedApplication.CreateBuilder(new DistributedApplicationOptions { DisableDashboard = true });
                builder.Environment.EnvironmentName = "Development";
#pragma warning disable ASPIREPROJECTS001
                var selected = builder.AddResource(new ProjectResource("actual-split-child"))
                    .WithAnnotation(new SelectedOwnerProjectMetadata(Path.Combine(fixture.StandardRoot, "Root.csproj"), fixture.StandardRoot, fixture.StandardOutput))
                    .WithProjectDefaults(new ProjectResourceOptions { ExcludeLaunchProfile = true });
#pragma warning restore ASPIREPROJECTS001
#pragma warning disable ASPIREEXTENSION001
                var launch = (ProjectLaunchConfiguration)await selected.Resource.CreateLaunchConfigurationAsync(ExecutableLaunchMode.NoDebug, token);
                launch.BuildConfiguration = "DebugSplit";
                selected.WithDebugSupport(_ => Task.FromResult(launch), "project");
#pragma warning restore ASPIREEXTENSION001
                var prepared = await selected.PrepareEventStoreDevelopmentOwnerAsync(declarations, adapters, TimeSpan.FromSeconds(90), token);
                retained = prepared.Directory;
                try
                {
                    using var receipt = await AssertPreparedOwnerAsync(
                        prepared,
                        selected,
                        fixture.StandardRoot,
                        fixture.StandardOutput,
                        expectedConfiguration: "DebugSplit",
                        token);
                    using var application = builder.Build();
                    await builder.Eventing.PublishAsync(new BeforeResourceStartedEvent(selected.Resource, application.Services), token);
                }
                finally
                {
                    await prepared.DisposeAsync();
                }

                Directory.Exists(retained).ShouldBeFalse();
            }
            finally
            {
                if (retained is not null && Directory.Exists(retained))
                {
                    Directory.Delete(retained, recursive: true);
                }
            }

            return;
        }

        // Refusal scenarios: reuse the already-compiled standard workspace when project sources match;
        // otherwise reuse the pre-restored refusal workspace and rewrite only the changed source/target.
        bool usesStandardGraph = scenario is "missing-declaration" or "reversed-roles" or "foreign-declaration";
        string root = usesStandardGraph ? fixture.StandardRoot : fixture.RefusalRoot;
        string output = usesStandardGraph ? fixture.StandardOutput : fixture.RefusalOutput;
        string? refusalRetained = null;
        try
        {
            if (!usesStandardGraph)
            {
                if (Directory.Exists(output))
                {
                    Directory.Delete(output, recursive: true);
                }

                await DevelopmentRouteCatalogSplitOwnerPreparationFixture.CreateProjectsAsync(root, scenario, token);
            }

            var builder = DistributedApplication.CreateBuilder(new DistributedApplicationOptions { DisableDashboard = true });
            builder.Environment.EnvironmentName = "Development";
#pragma warning disable ASPIREPROJECTS001
            var selected = builder.AddResource(new ProjectResource("actual-split-child"))
                .WithAnnotation(new SelectedOwnerProjectMetadata(Path.Combine(root, "Root.csproj"), root, output))
                .WithProjectDefaults(new ProjectResourceOptions { ExcludeLaunchProfile = true });
#pragma warning restore ASPIREPROJECTS001
            var refusal = await Should.ThrowAsync<InvalidOperationException>(() => selected.PrepareEventStoreDevelopmentOwnerAsync(
                declarations, adapters, TimeSpan.FromSeconds(90), token));
            refusalRetained = refusal.Message.Split("private diagnostics: ", StringSplitOptions.None)[1];
            File.Exists(Path.Combine(refusalRetained, "preparation.json")).ShouldBeFalse();
            refusal.ToString().ShouldContain(scenario switch
            {
                "missing-declaration" or "missing-adapter-root-has-inventory" or "linked-declaration" => "not an actual regular selected output file",
                "reversed-roles" => "No compiled owner declaration source",
                "missing-adapter-marker" => "compiled command adapter factory",
                "mismatched-adapters" => "adapter inventory differs",
                "foreign-declaration" => "outside the selected runtime dependency closure",
                _ => "does not match its actual assembly name",
            });
        }
        finally
        {
            if (refusalRetained is not null && Directory.Exists(refusalRetained))
            {
                Directory.Delete(refusalRetained, recursive: true);
            }
        }
    }

    private static async Task<JsonDocument> AssertPreparedOwnerAsync(
        DevelopmentRouteCatalogPreparedOwner prepared,
        IResourceBuilder<ProjectResource> selected,
        string root,
        string output,
        string? expectedConfiguration,
        CancellationToken token)
    {
        prepared.Owner.Project.ShouldBeSameAs(selected);
        prepared.Owner.Contracts.ShouldNotBeSameAs(prepared.Owner.Adapters);
        prepared.Owner.Contracts.GetName().Name.ShouldBe("Split.Contracts");
        prepared.Owner.Adapters.GetName().Name.ShouldBe("Split.Adapters");
        prepared.Owner.Contracts.GetCustomAttribute<RouteCatalogDeclarationSourceAttribute>()!.SourceType.Assembly.ShouldBeSameAs(prepared.Owner.Contracts);
        CompiledRouteCatalogDeclarations.ReadOperations([prepared.Owner.Contracts]).ShouldHaveSingleItem().Digest.ShouldBe(DevelopmentCatalogProbeDeclarations.Operations[0].Digest);
        var receipt = JsonDocument.Parse(await File.ReadAllBytesAsync(Path.Combine(prepared.Directory, "preparation.json"), token));
        var identity = receipt.RootElement;
        identity.GetProperty("assembly").GetString().ShouldStartWith("Split.Rootowned,");
        identity.GetProperty("targetPath").GetString().ShouldStartWith(output);
        identity.GetProperty("workingDirectory").GetString().ShouldBe(root);
        if (expectedConfiguration is not null)
        {
            identity.GetProperty("configuration").GetString().ShouldBe(expectedConfiguration);
        }

        foreach (var (role, assembly) in new[] { ("declarations", prepared.Owner.Contracts), ("adapters", prepared.Owner.Adapters) })
        {
            var artifact = identity.GetProperty("ownerArtifacts").GetProperty(role);
            artifact.GetProperty("fileName").GetString().ShouldBe(assembly.GetName().Name + ".dll");
            artifact.GetProperty("assembly").GetString().ShouldBe(assembly.FullName);
            artifact.GetProperty("moduleVersionId").GetGuid().ShouldBe(assembly.ManifestModule.ModuleVersionId);
            artifact.GetProperty("metadataPath").GetString().ShouldBe(assembly.Location);
            string digest = Convert.ToHexStringLower(SHA256.HashData(await File.ReadAllBytesAsync(assembly.Location, token)));
            artifact.GetProperty("sha256").GetString().ShouldBe(digest);
            string source = artifact.GetProperty("sourcePath").GetString()!;
            Path.GetDirectoryName(source).ShouldBe(Path.GetDirectoryName(identity.GetProperty("targetPath").GetString()));
            Convert.ToHexStringLower(SHA256.HashData(await File.ReadAllBytesAsync(source, token))).ShouldBe(digest);
            identity.GetProperty("dependencies").EnumerateArray().Single(file => file.GetProperty("name").GetString() == Path.GetFileName(source))
                .GetProperty("sha256").GetString().ShouldBe(digest);
        }

        return receipt;
    }
}
