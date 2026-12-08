using System.Diagnostics;
using System.Reflection;
using System.Security;
using System.Text.Json;

using global::Aspire.Hosting;
using global::Aspire.Hosting.ApplicationModel;

using Hexalith.EventStore.Aspire;
using Hexalith.EventStore.Contracts.Routing;
using Hexalith.EventStore.DomainService;

namespace Hexalith.EventStore.AppHost.Tests.Configuration;

/// <summary>Builds and prepares the standard runtime-snapshot owner once for all non-env-mutating drift scenarios.</summary>
public sealed class DevelopmentRouteCatalogRuntimeSnapshotFixture : IAsyncLifetime
{
    internal static readonly TimeSpan PreparationTimeout = TimeSpan.FromSeconds(180);

    internal DevelopmentRouteCatalogPreparedRuntimeOwner StandardOwner { get; private set; } = null!;

    /// <inheritdoc/>
    public async ValueTask InitializeAsync()
        => StandardOwner = await CreatePreparedOwnerAsync(
            shadowProbeBcl: false,
            disableRuntimeConfigDev: false,
            isolatedRuntime: null,
            CancellationToken.None).ConfigureAwait(false);

    /// <inheritdoc/>
    public async ValueTask DisposeAsync()
    {
        if (StandardOwner is not null)
        {
            await StandardOwner.DisposeAsync().ConfigureAwait(false);
        }
    }

    internal static async Task<(string Root, string Output, string ProjectPath, IDistributedApplicationBuilder Builder, IResourceBuilder<ProjectResource> Selected)>
        CreateProjectAsync(bool shadowProbeBcl, bool disableRuntimeConfigDev, CancellationToken cancellationToken)
    {
        string root = Directory.CreateTempSubdirectory("catalog-runtime-owner-").FullName;
        string output = Path.Combine(root, "selected-output") + Path.DirectorySeparatorChar;
        string path = Path.Combine(root, "Selected.csproj");
        static string Reference(Assembly assembly)
            => $"<Reference Include=\"{SecurityElement.Escape(assembly.GetName().Name)}\"><HintPath>{SecurityElement.Escape(assembly.Location)}</HintPath></Reference>";
        string references = Reference(typeof(RouteCatalogEnvelope).Assembly)
            + Reference(typeof(RouteCatalogAdapterSourceAttribute).Assembly)
            + Reference(typeof(DevelopmentCatalogProbeDeclarations).Assembly);
        string shadow = shadowProbeBcl
            ? "<Target Name=\"ShadowRuntimeProbeBcl\" AfterTargets=\"Build\"><Copy SourceFiles=\"$(TargetPath)\" DestinationFiles=\"$(TargetDir)/System.Console.dll\" /></Target>"
            : string.Empty;
        string runtimeConfigDev = disableRuntimeConfigDev
            ? "<GenerateRuntimeConfigDevFile>false</GenerateRuntimeConfigDevFile>"
            : string.Empty;
        await File.WriteAllTextAsync(path, $"""
            <Project Sdk="Microsoft.NET.Sdk.Web"><PropertyGroup><TargetFramework>net11.0</TargetFramework>
              <ImplicitUsings>enable</ImplicitUsings><AssemblyName>RuntimeOwner$(SelectedOwnerArtifact)</AssemblyName>
              <BaseOutputPath>$(SelectedOwnerOutput)</BaseOutputPath><TreatWarningsAsErrors>true</TreatWarningsAsErrors>
              {runtimeConfigDev}
            </PropertyGroup><ItemGroup>{references}</ItemGroup>{shadow}</Project>
            """, cancellationToken).ConfigureAwait(false);
        await File.WriteAllTextAsync(Path.Combine(root, "Program.cs"), """
            [assembly: Hexalith.EventStore.Contracts.Routing.RouteCatalogDeclarationSource(typeof(Hexalith.EventStore.AppHost.Tests.Configuration.DevelopmentCatalogProbeDeclarations))]
            [assembly: Hexalith.EventStore.DomainService.RouteCatalogAdapterSource(typeof(Hexalith.EventStore.AppHost.Tests.Configuration.DevelopmentCatalogProbeDeclarations))]
            System.IO.File.WriteAllText("application-entry-executed", "unexpected");
            throw new System.InvalidOperationException("Application startup must never run during metadata preparation.");
            """, cancellationToken).ConfigureAwait(false);
        var builder = DistributedApplication.CreateBuilder(new DistributedApplicationOptions { DisableDashboard = true });
        builder.Environment.EnvironmentName = "Development";
#pragma warning disable ASPIREPROJECTS001
        var selected = builder.AddResource(new ProjectResource("runtime-owner"))
            .WithAnnotation(new SelectedOwnerProjectMetadata(path, root, output))
            .WithProjectDefaults(new ProjectResourceOptions { ExcludeLaunchProfile = true });
#pragma warning restore ASPIREPROJECTS001
        return (root, output, path, builder, selected);
    }

    internal static async Task<DevelopmentRouteCatalogPreparedRuntimeOwner> CreatePreparedOwnerAsync(
        bool shadowProbeBcl,
        bool disableRuntimeConfigDev,
        string? isolatedRuntime,
        CancellationToken cancellationToken)
    {
        (string root, string output, string path, IDistributedApplicationBuilder builder, IResourceBuilder<ProjectResource> selected)
            = await CreateProjectAsync(shadowProbeBcl, disableRuntimeConfigDev, cancellationToken).ConfigureAwait(false);
        DevelopmentRouteCatalogPreparedOwner? prepared = null;
        DistributedApplication? application = null;
        try
        {
            prepared = await selected.PrepareEventStoreDevelopmentOwnerAsync(PreparationTimeout, cancellationToken).ConfigureAwait(false);
            string target = await AssertPreparationReceiptAsync(prepared, root, cancellationToken).ConfigureAwait(false);
            application = builder.Build();
            await builder.Eventing.PublishAsync(
                new BeforeResourceStartedEvent(selected.Resource, application.Services),
                cancellationToken).ConfigureAwait(false);
            return new DevelopmentRouteCatalogPreparedRuntimeOwner(
                root,
                output,
                path,
                builder,
                selected,
                application,
                prepared,
                target,
                isolatedRuntime);
        }
        catch
        {
            application?.Dispose();
            if (prepared is not null)
            {
                await prepared.DisposeAsync().ConfigureAwait(false);
            }

            if (Directory.Exists(root))
            {
                Directory.Delete(root, recursive: true);
            }

            throw;
        }
    }

    internal static async Task<string> AssertPreparationReceiptAsync(
        DevelopmentRouteCatalogPreparedOwner prepared,
        string root,
        CancellationToken cancellationToken)
    {
        using var receipt = JsonDocument.Parse(
            await File.ReadAllBytesAsync(Path.Combine(prepared.Directory, "preparation.json"), cancellationToken).ConfigureAwait(false));
        var runtime = receipt.RootElement.GetProperty("managedRuntime");
        runtime.GetProperty("protocol").GetString().ShouldBe("EventStoreSelectedOwnerManagedRuntimeV1");
        runtime.GetProperty("modules").GetArrayLength().ShouldBe(4);
        runtime.GetProperty("runtimeInstallationInputsSha256").GetString()!.Length.ShouldBe(64);
        var originals = runtime.GetProperty("originalContractInputs").EnumerateArray().ToArray();
        originals.Length.ShouldBe(3);
        originals.ShouldAllBe(input => !input.GetProperty("present").GetBoolean() && input.GetProperty("sha256").ValueKind == JsonValueKind.Null);
        string target = receipt.RootElement.GetProperty("targetPath").GetString()!;
        foreach (string name in new[] { "System.Text.Json", "System.Text.Encodings.Web", "System.IO.Pipelines" })
        {
            File.Exists(Path.Combine(Path.GetDirectoryName(target)!, name + ".dll")).ShouldBeFalse();
            File.Exists(Path.Combine(prepared.Directory, "metadata", name + ".dll")).ShouldBeTrue();
            runtime.GetProperty("modules").EnumerateArray().Single(module => module.GetProperty("name").GetString() == name)
                .GetProperty("path").GetString()!.ShouldNotStartWith(Path.Combine(prepared.Directory, "metadata"));
        }

        File.Exists(Path.Combine(root, "application-entry-executed")).ShouldBeFalse();
        File.Exists(Path.Combine(prepared.Directory, "metadata", "application-entry-executed")).ShouldBeFalse();
        return target;
    }

    internal static void CopyRuntimeInstallationFast(string destination)
    {
        string shared = Path.GetDirectoryName(Path.GetDirectoryName(Path.GetDirectoryName(typeof(object).Assembly.Location)))!;
        string installation = Path.GetDirectoryName(shared)!;
        Directory.CreateDirectory(destination);
        string hostName = OperatingSystem.IsWindows() ? "dotnet.exe" : "dotnet";
        string host = Path.Combine(destination, hostName);
        File.Copy(Path.Combine(installation, hostName), host);
        if (!OperatingSystem.IsWindows())
        {
            File.SetUnixFileMode(host, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        }

        ParallelCopyDirectory(Path.Combine(installation, "host"), Path.Combine(destination, "host"));
        string version = Path.GetFileName(Path.GetDirectoryName(typeof(object).Assembly.Location)!);
        foreach (string framework in new[] { "Microsoft.NETCore.App", "Microsoft.AspNetCore.App" })
        {
            ParallelCopyDirectory(
                Path.Combine(shared, framework, version),
                Path.Combine(destination, "shared", framework, version));
        }

        // SDK and targeting packs are ordinary build prerequisites. Only the runtime/host bodies
        // are copied and later changed; links do not modify any machine installation.
        foreach (string name in new[] { "sdk", "packs", "sdk-manifests", "metadata" })
        {
            string source = Path.Combine(installation, name);
            if (!Directory.Exists(source))
            {
                continue;
            }

            if (OperatingSystem.IsWindows())
            {
                ParallelCopyDirectory(source, Path.Combine(destination, name));
            }
            else
            {
                Directory.CreateSymbolicLink(Path.Combine(destination, name), source);
            }
        }
    }

    internal static void CloneUserOwnedDirectory(string source, string destination)
    {
        if (OperatingSystem.IsLinux())
        {
            Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
            using var process = Process.Start(new ProcessStartInfo("cp")
            {
                ArgumentList = { "-al", source, destination },
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
            });
            if (process is not null)
            {
                process.WaitForExit();
                if (process.ExitCode == 0)
                {
                    return;
                }
            }
        }

        ParallelCopyDirectory(source, destination);
    }

    internal static void ParallelCopyDirectory(string source, string destination)
    {
        Directory.CreateDirectory(destination);
        foreach (string dir in Directory.EnumerateDirectories(source, "*", SearchOption.AllDirectories))
        {
            Directory.CreateDirectory(Path.Combine(destination, Path.GetRelativePath(source, dir)));
        }

        string[] files = Directory.GetFiles(source, "*", SearchOption.AllDirectories);
        Parallel.ForEach(files, file =>
        {
            string target = Path.Combine(destination, Path.GetRelativePath(source, file));
            File.Copy(file, target);
        });
    }

    internal static async Task WithMutatedFileAsync(
        string filePath,
        byte[] suffix,
        Func<Task> action,
        CancellationToken cancellationToken)
    {
        byte[] original = await File.ReadAllBytesAsync(filePath, cancellationToken).ConfigureAwait(false);
        UnixFileMode? originalMode = OperatingSystem.IsWindows() ? null : File.GetUnixFileMode(filePath);
        try
        {
            if (!OperatingSystem.IsWindows())
            {
                File.SetUnixFileMode(filePath, UnixFileMode.UserRead | UnixFileMode.UserWrite);
            }

            byte[] mutated = new byte[original.Length + suffix.Length];
            Buffer.BlockCopy(original, 0, mutated, 0, original.Length);
            Buffer.BlockCopy(suffix, 0, mutated, original.Length, suffix.Length);
            File.Delete(filePath);
            await File.WriteAllBytesAsync(filePath, mutated, cancellationToken).ConfigureAwait(false);
            if (!OperatingSystem.IsWindows() && originalMode is UnixFileMode mode && (mode & UnixFileMode.UserExecute) != 0)
            {
                File.SetUnixFileMode(filePath, mode | UnixFileMode.UserWrite);
            }

            await action().ConfigureAwait(false);
        }
        finally
        {
            if (File.Exists(filePath))
            {
                if (!OperatingSystem.IsWindows())
                {
                    File.SetUnixFileMode(filePath, UnixFileMode.UserRead | UnixFileMode.UserWrite);
                }

                File.Delete(filePath);
            }

            await File.WriteAllBytesAsync(filePath, original, cancellationToken).ConfigureAwait(false);
            if (!OperatingSystem.IsWindows() && originalMode is UnixFileMode mode)
            {
                File.SetUnixFileMode(filePath, mode);
            }
        }
    }
}
