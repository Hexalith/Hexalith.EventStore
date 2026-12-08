using System.Diagnostics;
using System.Xml.Linq;

namespace Hexalith.EventStore.Contracts.Tests.Packaging;

/// <summary>Rejects consumer-local versions after migration to the shared servicing pins.</summary>
public sealed partial class ContractsPackageDependencyTests
{
    /// <summary>Runs the original raw and effective checks against the version-free consumer wrapper.</summary>
    /// <param name="mutation">The nonexception authority violation.</param>
    [Theory]
    [InlineData("none")]
    [InlineData("raw")]
    [InlineData("raw-version")]
    [InlineData("effective")]
    [InlineData("crlf-authority")]
    public void AuthorizedRootPackageAdapterPreservesAllOtherAuthorityChecksAsync(string mutation)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(mutation);
        (int exitCode, string output, string error, string optionsVersion, string differentOptionsVersion) =
            fixture.GetAdapterCheckResult(mutation);
        string metadata = mutation == "raw-version" ? "Version" : "VersionOverride";
        bool expectedSuccess = mutation is "none" or "crlf-authority";
        exitCode.ShouldBe(expectedSuccess ? 0 : 1, $"{output}{Environment.NewLine}{error}");
        if (expectedSuccess)
        {
            output.ShouldContain("Consumer package authority validation passed for 1 projects");
        }
        else if (mutation.StartsWith("raw", StringComparison.Ordinal))
        {
            error.ShouldContain($"contains PackageReference {metadata} metadata '9.9.9'");
        }
        else
        {
            error.ShouldContain($"resolves 'Microsoft.Extensions.Options' to '{differentOptionsVersion}' instead of '{optionsVersion}'");
        }
    }

    internal static async Task<(int ExitCode, string Output, string Error, string OptionsVersion, string DifferentOptionsVersion)>
        EvaluateAdapterCheckMutationAsync(string mutation)
    {
        string root = FindRepositoryRoot();
        string catalog = ResolveSharedPackageVersionsPath(root,
            XDocument.Load(Path.Combine(root, "Directory.Packages.props")));
        string optionsVersion = XDocument.Load(catalog).Descendants("PackageVersion")
            .Single(element => element.Attribute("Include")?.Value == "Microsoft.Extensions.Options")
            .Attribute("Version").ShouldNotBeNull().Value;
        string differentOptionsVersion = optionsVersion == "0.0.0" ? "0.0.1" : "0.0.0";
        string directory = Path.Combine(Path.GetTempPath(), "eventstore-authority-checks-" + Guid.NewGuid().ToString("N"));
        string fixtureDirectory = Path.Combine(directory, "consumer");
        Directory.CreateDirectory(fixtureDirectory);
        try
        {
            if (mutation == "crlf-authority")
            {
                string originalCatalog = catalog;
                catalog = Path.Combine(directory, "shared", "Props", "Directory.Packages.props");
                Directory.CreateDirectory(Path.GetDirectoryName(catalog)!);
                File.Copy(originalCatalog, catalog);
                string originalTools = Path.GetFullPath(Path.Combine(Path.GetDirectoryName(originalCatalog)!, "..", "Tools"));
                string tools = Path.Combine(directory, "shared", "Tools");
                Directory.CreateDirectory(tools);
                foreach (string name in new[]
                {
                    "validate-consumer-package-authority.ps1", "validate-central-package-versions.ps1",
                })
                {
                    string content = await File.ReadAllTextAsync(Path.Combine(originalTools, name)).ConfigureAwait(false);
                    await File.WriteAllTextAsync(Path.Combine(tools, name),
                        content.Replace("\r\n", "\n", StringComparison.Ordinal).Replace("\n", "\r\n", StringComparison.Ordinal))
                        .ConfigureAwait(false);
                }
            }

            new XDocument(new XElement("Project",
                new XElement("PropertyGroup", new XElement("ManagePackageVersionsCentrally", "true")),
                new XElement("Import", new XAttribute("Project", catalog)))).Save(Path.Combine(fixtureDirectory, "Directory.Packages.props"));
            XElement project = new("Project", new XAttribute("Sdk", "Microsoft.NET.Sdk"),
                new XElement("PropertyGroup", new XElement("TargetFramework", "net10.0")),
                new XElement("ItemGroup",
                    new XElement("PackageReference", new XAttribute("Include", "Hexalith.EventStore.Server"))));
            string metadata = mutation == "raw-version" ? "Version" : "VersionOverride";
            if (mutation.StartsWith("raw", StringComparison.Ordinal))
            {
                project.Descendants("PackageReference").Single().SetAttributeValue(metadata, "9.9.9");
            }
            else if (mutation == "effective")
            {
                string imported = Path.Combine(directory, "unapproved.props");
                new XDocument(new XElement("Project", new XElement("ItemGroup",
                    new XElement("PackageVersion", new XAttribute("Update", "Microsoft.Extensions.Options"),
                        new XAttribute("Version", differentOptionsVersion))))).Save(imported);
                project.Add(new XElement("Import", new XAttribute("Project", imported)));
            }

            new XDocument(project).Save(Path.Combine(fixtureDirectory, "Consumer.csproj"));

            (int exitCode, string output, string error) = await RunEventStorePackageAuthorityAsync(
                fixtureDirectory, catalog, validateWrapperOnly: false).ConfigureAwait(false);
            return (exitCode, output, error, optionsVersion, differentOptionsVersion);
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    /// <summary>Requires both temporary validator sources to match the original shared authority.</summary>
    /// <param name="fileName">The shared source copy to corrupt.</param>
    [Theory]
    [InlineData("validate-consumer-package-authority.ps1")]
    [InlineData("validate-central-package-versions.ps1")]
    public void AuthorizedRootPackageAdapterRejectsChangedSharedAuthorityAsync(string fileName)
    {
        (int exitCode, _, string error) = fixture.GetChangedAuthorityResult(fileName);
        exitCode.ShouldBe(1);
        error.ShouldContain("EventStore exact package authority validation failed.");
    }

    internal static async Task<(int ExitCode, string Output, string Error)> EvaluateChangedSharedAuthorityAsync(string fileName)
    {
        string root = FindRepositoryRoot();
        string catalog = ResolveSharedPackageVersionsPath(root,
            XDocument.Load(Path.Combine(root, "Directory.Packages.props")));
        string directory = Path.Combine(Path.GetTempPath(), "eventstore-authority-hash-" + Guid.NewGuid().ToString("N"));
        string fixtureDirectory = Path.Combine(directory, "consumer");
        string copiedCatalog = Path.Combine(directory, "shared", "Props", "Directory.Packages.props");
        string tools = Path.Combine(directory, "shared", "Tools");
        Directory.CreateDirectory(fixtureDirectory);
        Directory.CreateDirectory(Path.GetDirectoryName(copiedCatalog)!);
        Directory.CreateDirectory(tools);
        try
        {
            File.Copy(catalog, copiedCatalog);
            File.Copy(Path.Combine(root, "Directory.Packages.props"), Path.Combine(fixtureDirectory, "Directory.Packages.props"));
            string originalTools = Path.GetFullPath(Path.Combine(Path.GetDirectoryName(catalog)!, "..", "Tools"));
            foreach (string name in new[]
            {
                "validate-consumer-package-authority.ps1", "validate-central-package-versions.ps1",
            })
            {
                File.Copy(Path.Combine(originalTools, name), Path.Combine(tools, name));
            }

            await File.AppendAllTextAsync(Path.Combine(tools, fileName), "\n# changed authority\n").ConfigureAwait(false);
            return await RunEventStorePackageAuthorityAsync(
                fixtureDirectory, copiedCatalog, validateWrapperOnly: false).ConfigureAwait(false);
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    /// <summary>Refuses reintroduction of former local pins, including changed and conditional forms.</summary>
    /// <param name="mutation">The unapproved root declaration change.</param>
    [Theory]
    [InlineData("restored")]
    [InlineData("missing")]
    [InlineData("duplicate")]
    [InlineData("extra")]
    [InlineData("action")]
    [InlineData("version")]
    [InlineData("identity-case")]
    [InlineData("item-condition")]
    [InlineData("group-condition")]
    [InlineData("project-condition")]
    [InlineData("unexpected-attribute")]
    [InlineData("nested-version")]
    [InlineData("namespace")]
    public void AuthorizedRootPackageExceptionRejectsChangedDeclarationAsync(string mutation)
        => fixture.GetWrapperMutationExitCode(mutation).ShouldBe(1);

    internal static XDocument CreateMutatedRootWrapper(string root, string mutation)
    {
        XDocument wrapper = XDocument.Load(Path.Combine(root, "Directory.Packages.props"));
        wrapper.Root!.Add(new XElement("ItemGroup",
            new XElement("PackageVersion", new XAttribute("Update", "Microsoft.AspNetCore.SignalR.Common"), new XAttribute("Version", "10.0.13")),
            new XElement("PackageVersion", new XAttribute("Include", "System.Security.Cryptography.Pkcs"), new XAttribute("Version", "10.0.13")),
            new XElement("PackageVersion", new XAttribute("Include", "System.Security.Cryptography.Xml"), new XAttribute("Version", "10.0.13")),
            new XElement("PackageVersion", new XAttribute("Update", "Microsoft.Extensions.DependencyInjection.Abstractions"), new XAttribute("Version", "10.0.13")),
            new XElement("PackageVersion", new XAttribute("Update", "Microsoft.Extensions.Options"), new XAttribute("Version", "10.0.13"))));
        XElement first = wrapper.Descendants("PackageVersion").First();
        switch (mutation)
        {
            case "restored":
                break;
            case "missing":
                first.Remove();
                break;
            case "duplicate":
                wrapper.Descendants("PackageVersion").Last().ReplaceWith(new XElement(first));
                break;
            case "extra":
                first.Parent!.Add(new XElement("PackageVersion",
                    new XAttribute("Include", "Unapproved.Package"), new XAttribute("Version", "10.0.13")));
                break;
            case "action":
                first.Attribute("Update")!.Remove();
                first.SetAttributeValue("Include", "Microsoft.AspNetCore.SignalR.Common");
                break;
            case "version":
                first.SetAttributeValue("Version", "10.0.14");
                break;
            case "identity-case":
                first.SetAttributeValue("Update", "microsoft.AspNetCore.SignalR.Common");
                break;
            case "item-condition":
                first.SetAttributeValue("Condition", "'$(Configuration)' == 'Release'");
                break;
            case "group-condition":
                first.Parent!.SetAttributeValue("Condition", "'$(Configuration)' == 'Release'");
                break;
            case "project-condition":
                wrapper.Root!.SetAttributeValue("Condition", "'$(Configuration)' == 'Release'");
                break;
            case "unexpected-attribute":
                first.SetAttributeValue("Label", "unapproved");
                break;
            case "nested-version":
                first.Attribute("Version")!.Remove();
                first.Add(new XElement("Version", "10.0.13"));
                break;
            case "namespace":
                first.Name = XName.Get("PackageVersion", "urn:unapproved");
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(mutation));
        }

        return wrapper;
    }

    private static async Task<(int ExitCode, string Output, string Error)> RunEventStorePackageAuthorityAsync(
        string root, string catalogPath, bool validateWrapperOnly)
    {
        using Process process = new()
        {
            StartInfo = new ProcessStartInfo("pwsh")
            {
                WorkingDirectory = FindRepositoryRoot(),
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
            },
        };
        PackagingRepositoryPaths.RemoveRepositorySelectors(process.StartInfo);
        foreach (string argument in new[]
        {
            "-NoProfile", "-File",
            Path.Combine(FindRepositoryRoot(), "scripts", "validate-eventstore-package-authority.ps1"),
            "-RepositoryRoot", root, "-CatalogPath", catalogPath,
        })
        {
            process.StartInfo.ArgumentList.Add(argument);
        }
        if (validateWrapperOnly)
        {
            process.StartInfo.ArgumentList.Add("-ValidateWrapperOnly");
        }
        process.Start().ShouldBeTrue();
        Task<string> output = process.StandardOutput.ReadToEndAsync();
        Task<string> error = process.StandardError.ReadToEndAsync();
        using var timeout = new CancellationTokenSource(_consumerAuthorityValidationTimeout);
        try
        {
            await process.WaitForExitAsync(timeout.Token).ConfigureAwait(true);
        }
        catch (OperationCanceledException)
        {
            process.Kill(entireProcessTree: true);
            throw;
        }
        return (process.ExitCode, await output.ConfigureAwait(true), await error.ConfigureAwait(true));
    }
}
