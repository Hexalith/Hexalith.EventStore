using System.Security;
using System.Text.Json;

using global::Aspire.Hosting;
using global::Aspire.Hosting.ApplicationModel;

using Hexalith.EventStore.Aspire;
using Hexalith.EventStore.Contracts.Routing;
using Hexalith.EventStore.DomainService;

namespace Hexalith.EventStore.AppHost.Tests.Configuration;

/// <summary>Builds and prepares the 4-project split-owner graph once for reuse across drift and refusal tests.</summary>
public sealed class DevelopmentRouteCatalogSplitOwnerPreparationFixture : IAsyncLifetime
{
    internal string StandardRoot { get; private set; } = null!;

    internal string StandardOutput { get; private set; } = null!;

    internal IDistributedApplicationBuilder Builder { get; private set; } = null!;

    internal IResourceBuilder<ProjectResource> Selected { get; private set; } = null!;

    internal DistributedApplication Application { get; private set; } = null!;

    internal DevelopmentRouteCatalogPreparedOwner Prepared { get; private set; } = null!;

    internal string RefusalRoot { get; private set; } = null!;

    internal string RefusalOutput { get; private set; } = null!;

    /// <inheritdoc/>
    public async ValueTask InitializeAsync()
    {
        StandardRoot = Directory.CreateTempSubdirectory("catalog-split-owner-shared-").FullName;
        StandardOutput = Path.Combine(StandardRoot, "selected-output") + Path.DirectorySeparatorChar;
        await CreateProjectsAsync(StandardRoot, "valid", CancellationToken.None).ConfigureAwait(false);
        Builder = DistributedApplication.CreateBuilder(new DistributedApplicationOptions { DisableDashboard = true });
        Builder.Environment.EnvironmentName = "Development";
#pragma warning disable ASPIREPROJECTS001
        Selected = Builder.AddResource(new ProjectResource("actual-split-child"))
            .WithAnnotation(new SelectedOwnerProjectMetadata(Path.Combine(StandardRoot, "Root.csproj"), StandardRoot, StandardOutput))
            .WithProjectDefaults(new ProjectResourceOptions { ExcludeLaunchProfile = true });
#pragma warning restore ASPIREPROJECTS001
        Prepared = await Selected.PrepareEventStoreDevelopmentOwnerAsync(
            "Split.Contracts.dll",
            "Split.Adapters.dll",
            TimeSpan.FromSeconds(90),
            CancellationToken.None).ConfigureAwait(false);
        Application = Builder.Build();
        await Builder.Eventing.PublishAsync(
            new BeforeResourceStartedEvent(Selected.Resource, Application.Services),
            CancellationToken.None).ConfigureAwait(false);

        RefusalRoot = Directory.CreateTempSubdirectory("catalog-split-owner-refusal-").FullName;
        RefusalOutput = Path.Combine(RefusalRoot, "selected-output") + Path.DirectorySeparatorChar;
        await CreateProjectsAsync(RefusalRoot, "valid", CancellationToken.None).ConfigureAwait(false);
    }

    /// <inheritdoc/>
    public async ValueTask DisposeAsync()
    {
        Application?.Dispose();
        if (Prepared is not null)
        {
            await Prepared.DisposeAsync().ConfigureAwait(false);
        }

        if (StandardRoot is not null && Directory.Exists(StandardRoot))
        {
            Directory.Delete(StandardRoot, recursive: true);
        }

        if (RefusalRoot is not null && Directory.Exists(RefusalRoot))
        {
            Directory.Delete(RefusalRoot, recursive: true);
        }
    }

    internal static async Task CreateProjectsAsync(string root, string scenario, CancellationToken token)
    {
        static string Reference(string path)
            => $"<Reference Include=\"{SecurityElement.Escape(Path.GetFileNameWithoutExtension(path))}\"><HintPath>{SecurityElement.Escape(path)}</HintPath></Reference>";
        string references = Reference(typeof(RouteCatalogEnvelope).Assembly.Location)
            + Reference(typeof(RouteCatalogAdapterSourceAttribute).Assembly.Location)
            + Reference(typeof(DevelopmentCatalogProbeDeclarations).Assembly.Location)
            + Reference(typeof(JsonSerializerOptions).Assembly.Location)
            + Reference(typeof(System.Text.Encodings.Web.JavaScriptEncoder).Assembly.Location)
            + Reference(typeof(System.IO.Pipelines.PipeReader).Assembly.Location)
            + Reference(typeof(System.Diagnostics.Activity).Assembly.Location);
        static string Properties(string name)
            => $"<TargetFramework>net11.0</TargetFramework><GenerateRuntimeConfigurationFiles>true</GenerateRuntimeConfigurationFiles><TreatWarningsAsErrors>true</TreatWarningsAsErrors><MSBuildTreatWarningsAsErrors>true</MSBuildTreatWarningsAsErrors><ImplicitUsings>enable</ImplicitUsings><EnableDefaultCompileItems>false</EnableDefaultCompileItems><AssemblyName>{name}</AssemblyName><BaseOutputPath>$(SelectedOwnerOutput)</BaseOutputPath>";
        foreach (string name in new[] { "Split.Contracts", "Split.Adapters", "Foreign.Contracts" })
        {
            string directory = Path.Combine(root, name);
            Directory.CreateDirectory(directory);
            string projectFile = Path.Combine(directory, name + ".csproj");
            string projectContent = $"<Project Sdk=\"Microsoft.NET.Sdk\"><PropertyGroup>{Properties(name)}</PropertyGroup><ItemGroup><Compile Include=\"Owner.cs\" />{references}</ItemGroup></Project>";
            if (!File.Exists(projectFile) || await File.ReadAllTextAsync(projectFile, token).ConfigureAwait(false) != projectContent)
            {
                await File.WriteAllTextAsync(projectFile, projectContent, token).ConfigureAwait(false);
            }

            string source = name.EndsWith("Contracts", StringComparison.Ordinal) ? """
                using Hexalith.EventStore.Contracts.Routing;
                using Hexalith.EventStore.AppHost.Tests.Configuration;
                [assembly: RouteCatalogDeclarationSource(typeof(SplitOwners.Declarations))]
                namespace SplitOwners;
                public static class Declarations
                {
                    public static IReadOnlyList<RouteContractDeclaration> Routes => DevelopmentCatalogProbeDeclarations.Routes;
                    public static IReadOnlyList<RouteOperationContract> Operations => DevelopmentCatalogProbeDeclarations.Operations;
                    public static IReadOnlyList<CommandIntentDeclaration> Commands => DevelopmentCatalogProbeDeclarations.Commands;
                    public static IReadOnlyDictionary<string,string> ReceiverMethods => DevelopmentCatalogProbeDeclarations.ReceiverMethods;
                }
                """ : $$"""
                using Hexalith.EventStore.DomainService;
                using Hexalith.EventStore.AppHost.Tests.Configuration;
                {{(scenario == "missing-adapter-marker" ? "" : "[assembly: RouteCatalogAdapterSource(typeof(SplitOwners.Adapters))]")}}
                namespace SplitOwners;
                public static class Adapters
                {
                    public static IReadOnlyList<IDeclaredIdempotencyIntentAdapter> Create() => {{(scenario == "mismatched-adapters" ? "[]" : "DevelopmentCatalogProbeDeclarations.Create()")}};
                }
                """;
            string sourceFile = Path.Combine(directory, "Owner.cs");
            if (!File.Exists(sourceFile) || await File.ReadAllTextAsync(sourceFile, token).ConfigureAwait(false) != source)
            {
                await File.WriteAllTextAsync(sourceFile, source, token).ConfigureAwait(false);
                File.SetLastWriteTimeUtc(sourceFile, DateTime.UtcNow.AddSeconds(2));
            }
        }

        string after = scenario == "mismatched-file-name"
            ? "<Target Name=\"MismatchedArtifact\" AfterTargets=\"Build\"><Copy SourceFiles=\"$(TargetDir)Split.Contracts.dll\" DestinationFiles=\"$(TargetDir)Substitute.dll\" /></Target>"
            : string.Empty;
        if (scenario == "linked-declaration")
        {
            after = """
                <UsingTask TaskName="LinkSplitArtifact" TaskFactory="RoslynCodeTaskFactory" AssemblyFile="$(MSBuildToolsPath)/Microsoft.Build.Tasks.Core.dll">
                  <ParameterGroup><Artifact ParameterType="System.String" Required="true" /></ParameterGroup>
                  <Task><Code Type="Fragment" Language="cs"><![CDATA[
                    string outside = Artifact + ".outside"; System.IO.File.Move(Artifact, outside);
                    typeof(System.IO.File).GetMethod("CreateSymbolicLink").Invoke(null, new object[] { Artifact, outside });
                  ]]></Code></Task>
                </UsingTask>
                <Target Name="LinkedArtifact" AfterTargets="Build"><LinkSplitArtifact Artifact="$(TargetDir)Split.Contracts.dll" /></Target>
                """;
        }

        string rootProjectFile = Path.Combine(root, "Root.csproj");
        string rootProjectContent = $"""
            <Project Sdk="Microsoft.NET.Sdk">
              <PropertyGroup>{Properties("Split.Root$(SelectedOwnerArtifact)")}<OutputType>Exe</OutputType></PropertyGroup>
              <ItemGroup><Compile Include="Root.cs" />{references}
                <ProjectReference Include="Split.Contracts/Split.Contracts.csproj" />
                <ProjectReference Include="Split.Adapters/Split.Adapters.csproj" />
                <ProjectReference Include="Foreign.Contracts/Foreign.Contracts.csproj" ReferenceOutputAssembly="false" />
              </ItemGroup>
              <Target Name="RequireSelectedEnvironment" BeforeTargets="PrepareForBuild"><Error Condition="'$(SelectedOwnerArtifact)' != 'owned'" Text="Selected split output mapping was lost." /></Target>
              {after}
            </Project>
            """;
        if (!File.Exists(rootProjectFile) || await File.ReadAllTextAsync(rootProjectFile, token).ConfigureAwait(false) != rootProjectContent)
        {
            await File.WriteAllTextAsync(rootProjectFile, rootProjectContent, token).ConfigureAwait(false);
            File.SetLastWriteTimeUtc(rootProjectFile, DateTime.UtcNow.AddSeconds(2));
        }

        string rootAttributes = scenario == "missing-adapter-root-has-inventory" ? """
            [assembly: Hexalith.EventStore.Contracts.Routing.RouteCatalogDeclarationSource(typeof(Hexalith.EventStore.AppHost.Tests.Configuration.DevelopmentCatalogProbeDeclarations))]
            [assembly: Hexalith.EventStore.DomainService.RouteCatalogAdapterSource(typeof(Hexalith.EventStore.AppHost.Tests.Configuration.DevelopmentCatalogProbeDeclarations))]
            """ : string.Empty;
        string rootSource = rootAttributes + "public static class Entry { public static void Main() { } }";
        string rootSourceFile = Path.Combine(root, "Root.cs");
        if (!File.Exists(rootSourceFile) || await File.ReadAllTextAsync(rootSourceFile, token).ConfigureAwait(false) != rootSource)
        {
            await File.WriteAllTextAsync(rootSourceFile, rootSource, token).ConfigureAwait(false);
            File.SetLastWriteTimeUtc(rootSourceFile, DateTime.UtcNow.AddSeconds(2));
        }
    }
}
