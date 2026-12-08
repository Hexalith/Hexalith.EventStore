using System.Text.Json;

namespace Hexalith.EventStore.Contracts.Tests.Packaging;

/// <summary>
/// Runs the heavyweight multi-RID OCI container archive verification in parallel with the
/// provenance property-validation matrix.
/// </summary>
public sealed class CorrectiveOciMultiRidArchiveTests
{
    /// <summary>
    /// Verifies a real SDK multi-RID archive preserves identical exact provenance labels in both configs.
    /// </summary>
    [Fact]
    [Trait("Category", "HeavyweightContainerPublish")]
    public async Task RealMultiRidArchiveContainsExactProvenanceInBothChildConfigs()
    {
        string root = CorrectiveOciProvenanceReleaseTests.FindRepositoryRoot();
        string temporary = Path.Combine(Path.GetTempPath(), $"eventstore-oci-{Guid.NewGuid():N}");
        Directory.CreateDirectory(temporary);
        try
        {
            string archive = Path.Combine(temporary, "eventstore.tar");
            string fixture = CorrectiveOciProvenanceReleaseTests.WriteContainerFixtureProject(root, temporary);
            (int exitCode, string output, string error) = await CorrectiveOciProvenanceReleaseTests.RunProcessAsync(
                root,
                "dotnet",
                CorrectiveOciProvenanceReleaseTests.PublishTimeout,
                new[]
                {
                    "publish",
                    "--disable-build-servers",
                    fixture,
                    "--configuration", "Release",
                    "-t:PublishContainer",
                    "-m:1",
                    "-p:UseHexalithProjectReferences=false",
                    "-p:NuGetAudit=false",
                    "-p:MinVerVersionOverride=1.0.0",
                    "-p:RuntimeIdentifiers=\"linux-musl-x64;linux-musl-arm64\"",
                    "-p:ContainerRuntimeIdentifiers=\"linux-musl-x64;linux-musl-arm64\"",
                    "-p:ContainerImageFormat=OCI",
                    $"-p:ContainerArchiveOutputPath={archive}",
                    "-p:ContainerRegistry=registry.example.test",
                    "-p:ContainerRepository=eventstore",
                    $"-p:ContainerImageTag={CorrectiveOciProvenanceReleaseTests.Version}",
                    $"-p:Version={CorrectiveOciProvenanceReleaseTests.Version}",
                    $"-p:ContainerProvenanceSourceSha={CorrectiveOciProvenanceReleaseTests.SourceSha}",
                    $"-p:ContainerProvenanceReleaseVersion={CorrectiveOciProvenanceReleaseTests.Version}",
                    $"-p:ContainerProvenanceCreated={CorrectiveOciProvenanceReleaseTests.Created}",
                }).ConfigureAwait(true);
            exitCode.ShouldBe(0, output + error);

            Dictionary<string, byte[]> entries = CorrectiveOciProvenanceReleaseTests.ReadTarEntries(archive);
            using JsonDocument rootIndex = JsonDocument.Parse(entries["index.json"]);
            string nestedDigest = rootIndex.RootElement.GetProperty("manifests")[0]
                .GetProperty("digest").GetString().ShouldNotBeNull();
            using JsonDocument index = JsonDocument.Parse(entries[CorrectiveOciProvenanceReleaseTests.BlobPath(nestedDigest)]);
            JsonElement[] manifests = index.RootElement.GetProperty("manifests").EnumerateArray().ToArray();
            manifests.Length.ShouldBe(2);

            Dictionary<string, string> expected = CorrectiveOciProvenanceReleaseTests.ExpectedLabels();
            string[] platforms = manifests
                .Select(manifest => manifest.GetProperty("platform").GetProperty("architecture").GetString())
                .Where(architecture => architecture is not null)
                .Select(architecture => "linux/" + architecture)
                .Order(StringComparer.Ordinal)
                .ToArray()!;
            platforms.ShouldBe(["linux/amd64", "linux/arm64"]);
            List<Dictionary<string, string>> childLabels = [];
            foreach (JsonElement descriptor in manifests)
            {
                string manifestDigest = descriptor.GetProperty("digest").GetString().ShouldNotBeNull();
                using JsonDocument manifest = JsonDocument.Parse(entries[CorrectiveOciProvenanceReleaseTests.BlobPath(manifestDigest)]);
                string configDigest = manifest.RootElement.GetProperty("config").GetProperty("digest")
                    .GetString().ShouldNotBeNull();
                using JsonDocument config = JsonDocument.Parse(entries[CorrectiveOciProvenanceReleaseTests.BlobPath(configDigest)]);
                JsonElement labels = config.RootElement.GetProperty("config").GetProperty("Labels");
                CorrectiveOciProvenanceReleaseTests.ValidateLabels(labels, expected);
                childLabels.Add(labels.EnumerateObject().ToDictionary(
                    property => property.Name,
                    property => property.Value.GetString() ?? string.Empty,
                    StringComparer.Ordinal));
            }

            CorrectiveOciProvenanceReleaseTests.AssertNoLabelWasTruncatedAtItsFirstColon(childLabels);
        }
        finally
        {
            Directory.Delete(temporary, recursive: true);
        }
    }
}
