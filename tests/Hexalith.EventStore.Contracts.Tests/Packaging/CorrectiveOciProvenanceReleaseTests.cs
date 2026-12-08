using System.Diagnostics;
using System.Formats.Tar;
using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using System.Xml.Linq;

namespace Hexalith.EventStore.Contracts.Tests.Packaging;

/// <summary>
/// Exercises the Story 3.14 corrective OCI provenance build contract.
/// </summary>
public sealed class CorrectiveOciProvenanceReleaseTests(CorrectiveOciProvenanceFixture fixture)
    : IClassFixture<CorrectiveOciProvenanceFixture>
{
    internal const string SourceSha = "dddddddddddddddddddddddddddddddddddddddd";
    internal const string Version = "0.0.0-ci-test";
    internal const string Created = "2000-02-29T09:15:00Z";
    private static readonly TimeSpan HelperTimeout = TimeSpan.FromMinutes(2);
    internal static readonly TimeSpan PublishTimeout = TimeSpan.FromMinutes(8);

    /// <summary>
    /// Verifies a real publish cannot bypass either mandatory provenance identity input.
    /// </summary>
    /// <param name="missingProperty">The provenance property deliberately omitted.</param>
    [Theory]
    [Trait("Category", "HeavyweightContainerPublish")]
    [InlineData("source")]
    [InlineData("version")]
    [InlineData("created")]
    public void ContainerPublicationRejectsMissingProvenanceInputs(string missingProperty)
    {
        (int exitCode, string output, string error) = fixture.GetMissingResult(missingProperty);
        exitCode.ShouldNotBe(0);
        (output + error).ShouldContain(
            missingProperty switch
            {
                "source" => "ContainerProvenanceSourceSha must be an exact lowercase 40-character commit SHA.",
                "version" => "ContainerProvenanceReleaseVersion must be SemVer",
                _ => "ContainerProvenanceCreated must be an exact UTC RFC 3339 second.",
            });
    }

    internal static async Task<(int ExitCode, string Output, string Error)> EvaluateMissingProvenanceAsync(string missingProperty)
    {
        string root = FindRepositoryRoot();
        string temporary = Path.Combine(Path.GetTempPath(), $"eventstore-oci-negative-{Guid.NewGuid():N}");
        Directory.CreateDirectory(temporary);
        try
        {
            string fixtureProject = WriteContainerFixtureProject(root, temporary);
            List<string> arguments =
            [
                "publish",
                "--disable-build-servers",
                fixtureProject,
                "--configuration", "Release",
                "--os", "linux",
                "--arch", "x64",
                "-t:PublishContainer",
                "-m:1",
                "-p:UseHexalithProjectReferences=false",
                "-p:NuGetAudit=false",
                "-p:MinVerVersionOverride=1.0.0",
                "-p:ContainerImageFormat=OCI",
                $"-p:ContainerArchiveOutputPath={Path.Combine(temporary, "eventstore.tar")}",
                "-p:ContainerRegistry=registry.example.test",
                "-p:ContainerRepository=eventstore",
                $"-p:ContainerImageTag={Version}",
                $"-p:Version={Version}",
            ];
            if (missingProperty != "source")
            {
                arguments.Add($"-p:ContainerProvenanceSourceSha={SourceSha}");
            }

            if (missingProperty != "version")
            {
                arguments.Add($"-p:ContainerProvenanceReleaseVersion={Version}");
            }

            if (missingProperty != "created")
            {
                arguments.Add($"-p:ContainerProvenanceCreated={Created}");
            }

            return await RunProcessAsync(
                root,
                "dotnet",
                PublishTimeout,
                arguments).ConfigureAwait(false);
        }
        finally
        {
            Directory.Delete(temporary, recursive: true);
        }
    }

    /// <summary>Builds only a tiny SDK fixture while importing the actual module provenance targets.</summary>
    /// <param name="root">The real module source root.</param>
    /// <param name="directory">The fixture-owned disposable directory.</param>
    /// <returns>The isolated project that exercises the real SDK container publication path.</returns>
    internal static string WriteContainerFixtureProject(string root, string directory)
    {
        string project = Path.Combine(directory, "ProvenanceFixture.csproj");
        new XDocument(new XElement("Project", new XAttribute("Sdk", "Microsoft.NET.Sdk.Web"),
            new XElement("PropertyGroup",
                new XElement("TargetFramework", "net11.0"),
                new XElement("OutputType", "Exe"),
                new XElement("ImplicitUsings", "enable"),
                new XElement("Nullable", "enable"),
                new XElement("EnableContainer", "true"),
                new XElement("IsPackable", "false"),
                new XElement("ImportDirectoryBuildProps", "false"),
                new XElement("ImportDirectoryBuildTargets", "false"),
                new XElement("ImportDirectoryPackagesProps", "false")),
            new XElement("Import", new XAttribute("Project", Path.Combine(root, "Directory.Build.targets")))))
            .Save(project);
        File.WriteAllText(Path.Combine(directory, "Program.cs"), "Console.WriteLine(\"Isolated OCI provenance fixture\");\n");
        File.Copy(Path.Combine(root, "global.json"), Path.Combine(directory, "global.json"));
        return project;
    }

    /// <summary>
    /// Verifies malformed provenance identity fields are rejected by the build target itself.
    /// </summary>
    /// <param name="property">The property to mutate.</param>
    /// <param name="value">The malformed value.</param>
    /// <param name="expectedError">The expected fail-closed diagnostic.</param>
    [Theory]
    [InlineData("ContainerProvenanceSourceSha", "DDDDDDDDDDDDDDDDDDDDDDDDDDDDDDDDDDDDDDDD", "ContainerProvenanceSourceSha must be an exact lowercase 40-character commit SHA.", false)]
    [InlineData("ContainerProvenanceReleaseVersion", "01.2.3", "ContainerProvenanceReleaseVersion must be SemVer without build metadata or leading-zero numeric identifiers.", false)]
    [InlineData("ContainerImageTag", "0.0.0-other", "ContainerImageTag must equal ContainerProvenanceReleaseVersion.", false)]
    [InlineData("ContainerImageTag", "0.0.0-CI-TEST", "ContainerImageTag must equal ContainerProvenanceReleaseVersion.", false)]
    [InlineData("ContainerImageTags", "latest", "ContainerImageTags must be exactly ContainerProvenanceReleaseVersion and nothing else.", false)]
    [InlineData("ContainerImageTags", "0.0.0-CI-TEST", "ContainerImageTags must be exactly ContainerProvenanceReleaseVersion and nothing else.", false)]
    [InlineData("ContainerProvenanceSourceSha", SourceSha + "\n", "ContainerProvenanceSourceSha must be an exact lowercase 40-character commit SHA.", true)]
    [InlineData("ContainerProvenanceReleaseVersion", Version + "\n", "ContainerProvenanceReleaseVersion must be SemVer without build metadata or leading-zero numeric identifiers.", true)]
    [InlineData("ContainerProvenanceCreated", "2026-08-21T09:15Z", "ContainerProvenanceCreated must be an exact UTC RFC 3339 second.", false)]
    [InlineData("ContainerProvenanceCreated", "2026-02-31T09:15:00Z", "ContainerProvenanceCreated must be an exact UTC RFC 3339 second.", false)]
    [InlineData("ContainerProvenanceCreated", "1900-02-29T09:15:00Z", "ContainerProvenanceCreated must be an exact UTC RFC 3339 second.", false)]
    [InlineData("ContainerProvenanceCreated", "2026-04-31T09:15:00Z", "ContainerProvenanceCreated must be an exact UTC RFC 3339 second.", false)]
    [InlineData("ContainerProvenanceCreated", "0000-01-01T09:15:00Z", "ContainerProvenanceCreated must be an exact UTC RFC 3339 second.", false)]
    [InlineData("ContainerProvenanceRepositoryUrl", "https", "ContainerProvenanceRepositoryUrl must be the canonical EventStore repository URL.", false)]
    [InlineData("ContainerProvenanceReleaseUrl", "https", "ContainerProvenanceReleaseUrl must identify the declared release tag or source commit in the EventStore repository.", false)]
    [InlineData("ContainerProvenanceDocumentationUrl", "https", "ContainerProvenanceDocumentationUrl must identify README.md at the declared EventStore source commit.", false)]
    [InlineData("ContainerProvenanceRepositoryUrl", "http://github.com/Hexalith/Hexalith.EventStore", "ContainerProvenanceRepositoryUrl must be the canonical EventStore repository URL.", false)]
    [InlineData("ContainerProvenanceRepositoryUrl", "https://.", "ContainerProvenanceRepositoryUrl must be the canonical EventStore repository URL.", false)]
    [InlineData("ContainerProvenanceRepositoryUrl", "https://github.com/Hexalith/Hexalith.EventStore\n", "ContainerProvenanceRepositoryUrl must be the canonical EventStore repository URL.", false)]
    [InlineData("ContainerProvenanceRepositoryUrl", "https", "ContainerProvenanceRepositoryUrl must be the canonical EventStore repository URL.", true)]
    [InlineData("ContainerProvenanceReleaseUrl", "https", "ContainerProvenanceReleaseUrl must identify the declared release tag or source commit in the EventStore repository.", true)]
    [InlineData("ContainerProvenanceDocumentationUrl", "https", "ContainerProvenanceDocumentationUrl must identify README.md at the declared EventStore source commit.", true)]
    [InlineData("ContainerProvenanceRepositoryUrl", "https://other.example/Hexalith/Hexalith.EventStore", "ContainerProvenanceRepositoryUrl must be the canonical EventStore repository URL.", false)]
    [InlineData("ContainerProvenanceReleaseUrl", "https://other.example/Hexalith/Hexalith.EventStore/releases/tag/v0.0.0-ci-test", "ContainerProvenanceReleaseUrl must identify the declared release tag or source commit in the EventStore repository.", true)]
    [InlineData("ContainerProvenanceReleaseUrl", "https://github.com/Hexalith/Hexalith.EventStore/releases/tag/v0.0.0-CI-TEST", "ContainerProvenanceReleaseUrl must identify the declared release tag or source commit in the EventStore repository.", false)]
    [InlineData("ContainerProvenanceDocumentationUrl", "https://github.com/Hexalith/Hexalith.EventStore/blob/dddddddddddddddddddddddddddddddddddddddd/%ZZ.md", "ContainerProvenanceDocumentationUrl must identify README.md at the declared EventStore source commit.", true)]
    [InlineData("ContainerProvenanceDocumentationUrl", "https://github.com/Hexalith/Hexalith.EventStore/blob/eeeeeeeeeeeeeeeeeeeeeeeeeeeeeeeeeeeeeeee/README.md", "ContainerProvenanceDocumentationUrl must identify README.md at the declared EventStore source commit.", false)]
    public void ContainerPublicationRejectsMalformedProvenanceInputs(
        string property,
        string value,
        string expectedError,
        bool useEnvironment)
    {
        (int exitCode, string output, string error) = fixture.GetMalformedResult(property, value, useEnvironment);
        exitCode.ShouldNotBe(0);
        (output + error).ShouldContain(expectedError);
    }

    internal static (int ExitCode, string Output, string Error) EvaluateMalformedProvenance(
        string property,
        string value,
        bool useEnvironment)
    {
        Dictionary<string, string> properties = new(StringComparer.Ordinal)
        {
            ["ContainerProvenanceSourceSha"] = SourceSha,
            ["ContainerProvenanceReleaseVersion"] = Version,
            ["ContainerImageTag"] = Version,
            ["ContainerProvenanceCreated"] = Created,
        };
        if (!useEnvironment)
        {
            properties[property] = value;
        }
        else
        {
            _ = properties.Remove(property);
        }

        List<string> arguments =
        [
            "msbuild",
            "src/Hexalith.EventStore/Hexalith.EventStore.csproj",
            "-t:ValidateContainerProvenanceInputs",
            "-p:EnableContainer=true",
            "-p:UseHexalithProjectReferences=false",
            "-p:NuGetAudit=false",
            "-p:MinVerVersionOverride=1.0.0",
        ];
        arguments.AddRange(properties.Select(item => $"-p:{item.Key}={item.Value}"));

        return useEnvironment
            ? RunProcess(
                FindRepositoryRoot(),
                "dotnet",
                new Dictionary<string, string> { [property] = value },
                arguments.ToArray())
            : RunProcess(FindRepositoryRoot(), "dotnet", arguments.ToArray());
    }

    /// <summary>
    /// Verifies an omitted image tag defaults to the exact provenance version rather than a
    /// non-SemVer staging alias.
    /// </summary>
    [Fact]
    public void ContainerPublicationDefaultsTagToProvenanceVersion()
    {
        (int exitCode, string output, string error) = RunProcess(
            FindRepositoryRoot(),
            "dotnet",
            "msbuild",
            "src/Hexalith.EventStore/Hexalith.EventStore.csproj",
            "-t:ValidateContainerProvenanceInputs",
            "-p:EnableContainer=true",
            "-p:UseHexalithProjectReferences=false",
            "-p:NuGetAudit=false",
            "-p:MinVerVersionOverride=1.0.0",
            $"-p:ContainerProvenanceSourceSha={SourceSha}",
            $"-p:ContainerProvenanceReleaseVersion={Version}",
            $"-p:ContainerProvenanceCreated={Created}",
            "-getProperty:ContainerImageTag");

        exitCode.ShouldBe(0, output + error);
        output.Trim().ShouldBe(Version);
    }

    /// <summary>
    /// Verifies the documented source-commit URL for a local unpublished image.
    /// </summary>
    [Fact]
    public void ContainerPublicationAllowsTheExactSourceCommitUrl()
    {
        (int exitCode, string output, string error) = RunProcess(
            FindRepositoryRoot(),
            "dotnet",
            "msbuild",
            "src/Hexalith.EventStore/Hexalith.EventStore.csproj",
            "-t:ValidateContainerProvenanceInputs",
            "-p:EnableContainer=true",
            "-p:UseHexalithProjectReferences=false",
            "-p:NuGetAudit=false",
            "-p:MinVerVersionOverride=1.0.0",
            $"-p:ContainerProvenanceSourceSha={SourceSha}",
            $"-p:ContainerProvenanceReleaseVersion={Version}",
            $"-p:ContainerProvenanceCreated={Created}",
            $"-p:ContainerProvenanceReleaseUrl=https://github.com/Hexalith/Hexalith.EventStore/commit/{SourceSha}");

        exitCode.ShouldBe(0, output + error);
    }

    /// <summary>
    /// Verifies evaluated product container defaults without building or publishing the module.
    /// </summary>
    [Fact]
    public void ContainerDefaultsRetainTheProductReleaseContract()
    {
        PackagingMsBuildProjectEvaluation evaluated = PackagingMsBuildEvaluationCache.Evaluate(
            FindRepositoryRoot(),
            "src/Hexalith.EventStore/Hexalith.EventStore.csproj",
            "Release",
            useHexalithProjectReferences: false);

        evaluated.GetProperty("ContainerBaseImage").ShouldBe("mcr.microsoft.com/dotnet/aspnet:11.0-alpine");
        evaluated.GetProperty("ContainerUser").ShouldBe("app");
        evaluated.GetProperty("ContainerRepository").ShouldBe("eventstore");
        evaluated.ContainerPorts.ShouldContain("8080");
    }

    /// <summary>
    /// Verifies URL truncation and a missing revision are independently rejected.
    /// </summary>
    [Fact]
    public void ProvenanceLabelMutationsFailClosed()
    {
        Dictionary<string, string> expected = ExpectedLabels();
        foreach ((string field, string? value) in new[]
        {
            ("org.opencontainers.image.source", "https"),
            ("org.opencontainers.image.url", "https"),
            ("org.opencontainers.image.documentation", "https"),
            ("org.opencontainers.image.revision", (string?)null),
            ("org.opencontainers.image.version", "9.9.9"),
            ("org.opencontainers.image.created", "2026-08-21T10:15:00Z"),
            ("org.opencontainers.artifact.created", "2026-08-21T10:15:00Z"),
        })
        {
            JsonObject labels = new(expected.Select(pair => KeyValuePair.Create<string, JsonNode?>(pair.Key, pair.Value)));
            if (value is null)
            {
                labels.Remove(field);
            }
            else
            {
                labels[field] = value;
            }

            using JsonDocument document = JsonDocument.Parse(labels.ToJsonString());
            Should.Throw<InvalidDataException>(() => ValidateLabels(document.RootElement, expected));
        }

        JsonObject withSdkLabels = new(
            expected.Select(pair => KeyValuePair.Create<string, JsonNode?>(pair.Key, pair.Value)))
        {
            ["net.dot.sdk.version"] = "10.0.303",
            ["org.opencontainers.image.base.digest"] = $"sha256:{new string('a', 64)}",
        };
        using JsonDocument extraLabels = JsonDocument.Parse(withSdkLabels.ToJsonString());
        Should.NotThrow(() => ValidateLabels(extraLabels.RootElement, expected));
    }

    internal static Dictionary<string, string> ExpectedLabels() => new(StringComparer.Ordinal)
    {
        ["org.opencontainers.image.source"] = "https://github.com/Hexalith/Hexalith.EventStore",
        ["org.opencontainers.image.url"] =
            $"https://github.com/Hexalith/Hexalith.EventStore/releases/tag/v{Version}",
        ["org.opencontainers.image.documentation"] =
            $"https://github.com/Hexalith/Hexalith.EventStore/blob/{SourceSha}/README.md",
        ["org.opencontainers.image.revision"] = SourceSha,
        ["org.opencontainers.image.version"] = Version,
        ["org.opencontainers.image.created"] = Created,
        ["org.opencontainers.artifact.created"] = Created,
    };

    /// <summary>
    /// Asserts the SDK multi-RID key:value round-trip did not truncate any label, not merely the
    /// pinned provenance labels. The v3.96.2 release shipped with
    /// <c>org.opencontainers.image.created</c> cut to <c>2026-08-20T11</c> because the earlier
    /// assertion only ever read a five-key allowlist.
    /// </summary>
    internal static void AssertNoLabelWasTruncatedAtItsFirstColon(
        IReadOnlyList<Dictionary<string, string>> childLabels)
    {
        childLabels.Count.ShouldBe(2);
        foreach (Dictionary<string, string> labels in childLabels)
        {
            // A truncated URL collapses to exactly its scheme.
            labels.Values.ShouldNotContain("https", "A label value collapsed to its URI scheme.");

            foreach (string name in new[]
            {
                "org.opencontainers.image.created",
                "org.opencontainers.artifact.created",
            })
            {
                labels.TryGetValue(name, out string? value).ShouldBeTrue($"{name} is missing.");
                DateTimeOffset.TryParseExact(
                    value,
                    "yyyy-MM-ddTHH:mm:ssZ",
                    CultureInfo.InvariantCulture,
                    DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal,
                    out _)
                    .ShouldBeTrue($"{name} is not an RFC 3339 instant: '{value}'.");
            }
        }

        // Both children describe one build, so every label except the per-platform base image
        // digest must be byte-identical. A per-child truncation shows up here too.
        const string BaseDigest = "org.opencontainers.image.base.digest";
        Dictionary<string, string> first = new(childLabels[0], StringComparer.Ordinal);
        Dictionary<string, string> second = new(childLabels[1], StringComparer.Ordinal);
        first.Remove(BaseDigest);
        second.Remove(BaseDigest);
        second.ShouldBe(first, ignoreOrder: true);
        childLabels[0].ShouldContainKey(BaseDigest);
        childLabels[1].ShouldContainKey(BaseDigest);
    }

    internal static void ValidateLabels(JsonElement labels, IReadOnlyDictionary<string, string> expected)
    {
        foreach ((string name, string value) in expected)
        {
            if (!labels.TryGetProperty(name, out JsonElement actual) ||
                !string.Equals(actual.GetString(), value, StringComparison.Ordinal))
            {
                throw new InvalidDataException($"Provenance label mismatch: {name}");
            }
        }
    }

    internal static Dictionary<string, byte[]> ReadTarEntries(string archive)
    {
        Dictionary<string, byte[]> result = new(StringComparer.Ordinal);
        using FileStream stream = File.OpenRead(archive);
        using TarReader reader = new(stream);
        TarEntry? entry;
        while ((entry = reader.GetNextEntry()) is not null)
        {
            if (entry.DataStream is null)
            {
                continue;
            }

            using MemoryStream bytes = new();
            entry.DataStream.CopyTo(bytes);
            result[entry.Name] = bytes.ToArray();
        }

        return result;
    }

    internal static string BlobPath(string digest) => "blobs/sha256/" + digest["sha256:".Length..];

    private static (int ExitCode, string Output, string Error) RunProcess(string workingDirectory, string fileName, params string[] arguments)
        => RunProcess(workingDirectory, fileName, null, arguments);

    private static (int ExitCode, string Output, string Error) RunProcess(
        string workingDirectory,
        string fileName,
        IReadOnlyDictionary<string, string>? environment,
        params string[] arguments)
    {
        ProcessStartInfo start = CreateProcessStartInfo(workingDirectory, fileName, arguments);
        if (environment is not null)
        {
            foreach ((string name, string value) in environment)
            {
                start.Environment[name] = value;
            }
        }

        if (fileName == "git")
        {
            PackagingRepositoryPaths.RemoveRepositorySelectors(start);
        }

        using Process process = Process.Start(start).ShouldNotBeNull();
        Task<string> output = process.StandardOutput.ReadToEndAsync();
        Task<string> error = process.StandardError.ReadToEndAsync();
        if (!process.WaitForExit((int)HelperTimeout.TotalMilliseconds))
        {
            process.Kill(entireProcessTree: true);
            process.WaitForExit();
            string capturedOutput = output.GetAwaiter().GetResult();
            string capturedError = error.GetAwaiter().GetResult();
            throw new TimeoutException(
                $"Process '{fileName}' exceeded the {HelperTimeout.TotalSeconds}-second test timeout. " +
                $"Output: {capturedOutput} Error: {capturedError}");
        }

        return (process.ExitCode, output.GetAwaiter().GetResult(), error.GetAwaiter().GetResult());
    }

    internal static async Task<(int ExitCode, string Output, string Error)> RunProcessAsync(
        string workingDirectory,
        string fileName,
        TimeSpan timeout,
        IEnumerable<string> arguments)
    {
        ProcessStartInfo start = CreateProcessStartInfo(workingDirectory, fileName, arguments);
        using Process process = Process.Start(start).ShouldNotBeNull();
        Task<string> output = process.StandardOutput.ReadToEndAsync();
        Task<string> error = process.StandardError.ReadToEndAsync();
        using CancellationTokenSource timeoutSource = new(timeout);
        try
        {
            await process.WaitForExitAsync(timeoutSource.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (timeoutSource.IsCancellationRequested)
        {
            process.Kill(entireProcessTree: true);
            await process.WaitForExitAsync().ConfigureAwait(false);
            string[] timeoutDiagnostics = await Task.WhenAll(output, error).ConfigureAwait(false);
            throw new TimeoutException(
                $"Process '{fileName}' exceeded the {timeout.TotalSeconds}-second test timeout. " +
                $"Output: {timeoutDiagnostics[0]} Error: {timeoutDiagnostics[1]}");
        }

        string[] diagnostics = await Task.WhenAll(output, error).ConfigureAwait(false);
        return (process.ExitCode, diagnostics[0], diagnostics[1]);
    }

    private static ProcessStartInfo CreateProcessStartInfo(
        string workingDirectory,
        string fileName,
        IEnumerable<string> arguments)
    {
        ProcessStartInfo start = new(fileName)
        {
            WorkingDirectory = workingDirectory,
            RedirectStandardError = true,
            RedirectStandardOutput = true,
            UseShellExecute = false,
        };
        if (fileName == "git")
        {
            PackagingRepositoryPaths.RemoveRepositorySelectors(start);
            start.ArgumentList.Add("--no-replace-objects");
        }

        foreach (string argument in arguments)
        {
            start.ArgumentList.Add(argument);
        }

        return start;
    }

    internal static string FindRepositoryRoot()
    {
        DirectoryInfo? directory = new(AppContext.BaseDirectory);
        while (directory is not null)
        {
            if (File.Exists(Path.Combine(directory.FullName, "Hexalith.EventStore.slnx")))
            {
                return PackagingRepositoryPaths.VerifyRepositoryRoot(directory.FullName, "Hexalith.EventStore");
            }

            directory = directory.Parent;
        }

        throw new DirectoryNotFoundException("Could not locate the EventStore repository root.");
    }
}
