using System.Collections.Concurrent;

namespace Hexalith.EventStore.Contracts.Tests.Packaging;

/// <summary>
/// Pre-evaluates the 3 missing-input and 27 malformed-input provenance MSBuild target cases
/// with bounded MSBuild server reuse for <see cref="CorrectiveOciProvenanceReleaseTests"/>.
/// </summary>
public sealed class CorrectiveOciProvenanceFixture : IAsyncLifetime
{
    private const int MaxEvaluationParallelism = 4;

    private static readonly string[] _missingProperties = ["source", "version", "created"];

    private static readonly (string Property, string Value, bool UseEnvironment)[] _malformedCases =
    [
        ("ContainerProvenanceSourceSha", "DDDDDDDDDDDDDDDDDDDDDDDDDDDDDDDDDDDDDDDD", false),
        ("ContainerProvenanceReleaseVersion", "01.2.3", false),
        ("ContainerImageTag", "0.0.0-other", false),
        ("ContainerImageTag", "0.0.0-CI-TEST", false),
        ("ContainerImageTags", "latest", false),
        ("ContainerImageTags", "0.0.0-CI-TEST", false),
        ("ContainerProvenanceSourceSha", CorrectiveOciProvenanceReleaseTests.SourceSha + "\n", true),
        ("ContainerProvenanceReleaseVersion", CorrectiveOciProvenanceReleaseTests.Version + "\n", true),
        ("ContainerProvenanceCreated", "2026-08-21T09:15Z", false),
        ("ContainerProvenanceCreated", "2026-02-31T09:15:00Z", false),
        ("ContainerProvenanceCreated", "1900-02-29T09:15:00Z", false),
        ("ContainerProvenanceCreated", "2026-04-31T09:15:00Z", false),
        ("ContainerProvenanceCreated", "0000-01-01T09:15:00Z", false),
        ("ContainerProvenanceRepositoryUrl", "https", false),
        ("ContainerProvenanceReleaseUrl", "https", false),
        ("ContainerProvenanceDocumentationUrl", "https", false),
        ("ContainerProvenanceRepositoryUrl", "http://github.com/Hexalith/Hexalith.EventStore", false),
        ("ContainerProvenanceRepositoryUrl", "https://.", false),
        ("ContainerProvenanceRepositoryUrl", "https://github.com/Hexalith/Hexalith.EventStore\n", false),
        ("ContainerProvenanceRepositoryUrl", "https", true),
        ("ContainerProvenanceReleaseUrl", "https", true),
        ("ContainerProvenanceDocumentationUrl", "https", true),
        ("ContainerProvenanceRepositoryUrl", "https://other.example/Hexalith/Hexalith.EventStore", false),
        ("ContainerProvenanceReleaseUrl", "https://other.example/Hexalith/Hexalith.EventStore/releases/tag/v0.0.0-ci-test", true),
        ("ContainerProvenanceReleaseUrl", "https://github.com/Hexalith/Hexalith.EventStore/releases/tag/v0.0.0-CI-TEST", false),
        ("ContainerProvenanceDocumentationUrl", "https://github.com/Hexalith/Hexalith.EventStore/blob/dddddddddddddddddddddddddddddddddddddddd/%ZZ.md", true),
        ("ContainerProvenanceDocumentationUrl", "https://github.com/Hexalith/Hexalith.EventStore/blob/eeeeeeeeeeeeeeeeeeeeeeeeeeeeeeeeeeeeeeee/README.md", false),
    ];

    private readonly ConcurrentDictionary<string, (int ExitCode, string Output, string Error)> _missingResults = new(StringComparer.Ordinal);
    private readonly ConcurrentDictionary<(string Property, string Value, bool UseEnvironment), (int ExitCode, string Output, string Error)> _malformedResults = new();

    /// <inheritdoc/>
    public async ValueTask InitializeAsync()
    {
        // Warm the MSBuild server once before bounded concurrent evaluations so child
        // invocations reuse a live server without cold-start pipe races.
        string firstMissing = _missingProperties[0];
        _missingResults[firstMissing] = await CorrectiveOciProvenanceReleaseTests
            .EvaluateMissingProvenanceAsync(firstMissing)
            .ConfigureAwait(false);

        int maxParallelism = Math.Min(PackagingMsBuildEvaluationCache.MaxParallelism, MaxEvaluationParallelism);
        using SemaphoreSlim gate = new(maxParallelism);
        List<Task> tasks = [];

        foreach (string missingProperty in _missingProperties.Skip(1))
        {
            tasks.Add(Task.Run(async () =>
            {
                await gate.WaitAsync().ConfigureAwait(false);
                try
                {
                    _missingResults[missingProperty] = await CorrectiveOciProvenanceReleaseTests
                        .EvaluateMissingProvenanceAsync(missingProperty)
                        .ConfigureAwait(false);
                }
                finally
                {
                    _ = gate.Release();
                }
            }));
        }

        foreach ((string property, string value, bool useEnvironment) in _malformedCases)
        {
            tasks.Add(Task.Run(async () =>
            {
                await gate.WaitAsync().ConfigureAwait(false);
                try
                {
                    _malformedResults[(property, value, useEnvironment)] =
                        CorrectiveOciProvenanceReleaseTests.EvaluateMalformedProvenance(property, value, useEnvironment);
                }
                finally
                {
                    _ = gate.Release();
                }
            }));
        }

        await Task.WhenAll(tasks).ConfigureAwait(false);
    }

    /// <inheritdoc/>
    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    internal (int ExitCode, string Output, string Error) GetMissingResult(string missingProperty)
        => _missingResults[missingProperty];

    internal (int ExitCode, string Output, string Error) GetMalformedResult(string property, string value, bool useEnvironment)
        => _malformedResults[(property, value, useEnvironment)];
}
