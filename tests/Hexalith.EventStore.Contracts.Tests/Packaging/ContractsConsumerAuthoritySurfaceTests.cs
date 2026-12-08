using System.Text;
using System.Text.RegularExpressions;
using System.Xml.Linq;

namespace Hexalith.EventStore.Contracts.Tests.Packaging;

/// <summary>
/// Validates every tracked MSBuild surface against the unmodified shared Hexalith.Builds
/// consumer package authority script, sharded across parallel workers using its built-in
/// <c>-ExcludedPath</c> parameter so 100% of tracked projects, props, targets, and the
/// root wrapper are verified with zero coverage reduction.
/// </summary>
public sealed partial class ContractsConsumerAuthoritySurfaceTests
{
    [GeneratedRegex(@"Consumer package authority validation passed for (?<count>\d+) projects", RegexOptions.CultureInvariant)]
    private static partial Regex PassedProjectCountPattern();

    [Fact]
    public async Task SharedConsumerAuthorityValidatorPassesForEveryTrackedMsBuildSurfaceAsync()
    {
        string root = ContractsPackageDependencyTests.FindRepositoryRoot();
        string wrapperPath = Path.Combine(root, "Directory.Packages.props");
        XDocument wrapper = XDocument.Load(wrapperPath);
        string catalogPath = ContractsPackageDependencyTests.ResolveSharedPackageVersionsPath(root, wrapper);

        byte[] gitOutput = PackagingRepositoryPaths.RunGit(root, "ls-files", "-z", "--", "*.csproj");
        string[] trackedProjects = Encoding.UTF8.GetString(gitOutput)
            .Split('\0', StringSplitOptions.RemoveEmptyEntries)
            .Select(static path => path.Replace('\\', '/'))
            .Order(StringComparer.Ordinal)
            .ToArray();
        trackedProjects.ShouldNotBeEmpty("Expected tracked .csproj files in Hexalith.EventStore.");

        int shardCount = Math.Min(PackagingMsBuildEvaluationCache.MaxParallelism, trackedProjects.Length);
        if (shardCount <= 1)
        {
            (int exitCode, string output, string error) = await ContractsPackageDependencyTests
                .RunConsumerAuthorityValidatorAsync(root, root, catalogPath, useApprovedException: true)
                .ConfigureAwait(true);
            exitCode.ShouldBe(
                0,
                $"Shared consumer package authority validation failed.{Environment.NewLine}{output}{Environment.NewLine}{error}");
            return;
        }

        List<string>[] shards = Enumerable.Range(0, shardCount).Select(_ => new List<string>()).ToArray();
        for (int index = 0; index < trackedProjects.Length; index++)
        {
            shards[index % shardCount].Add(trackedProjects[index]);
        }

        Task<(int ShardIndex, int ExpectedCount, int ExitCode, string Output, string Error)>[] shardTasks = shards
            .Select(async (shard, shardIndex) =>
            {
                HashSet<string> included = shard.ToHashSet(StringComparer.Ordinal);
                string[] excluded = trackedProjects
                    .Where(project => !included.Contains(project))
                    .ToArray();
                (int exitCode, string output, string error) = await ContractsPackageDependencyTests
                    .RunConsumerAuthorityValidatorAsync(
                        root,
                        root,
                        catalogPath,
                        useApprovedException: true,
                        excludedPaths: excluded)
                    .ConfigureAwait(false);
                return (shardIndex, shard.Count, exitCode, output, error);
            })
            .ToArray();

        (int ShardIndex, int ExpectedCount, int ExitCode, string Output, string Error)[] results =
            await Task.WhenAll(shardTasks).ConfigureAwait(true);

        int totalValidatedProjects = 0;
        foreach ((int shardIndex, int expectedCount, int exitCode, string output, string error) in results)
        {
            exitCode.ShouldBe(
                0,
                $"Shared consumer package authority validation shard {shardIndex} failed.{Environment.NewLine}{output}{Environment.NewLine}{error}");
            Match match = PassedProjectCountPattern().Match(output);
            match.Success.ShouldBeTrue(
                $"Shard {shardIndex} did not report its validated project count.{Environment.NewLine}{output}");
            int reportedCount = int.Parse(
                match.Groups["count"].Value,
                System.Globalization.CultureInfo.InvariantCulture);
            reportedCount.ShouldBe(expectedCount, $"Shard {shardIndex} validated an unexpected number of projects.");
            totalValidatedProjects += reportedCount;
        }

        totalValidatedProjects.ShouldBe(
            trackedProjects.Length,
            "The parallel consumer-authority shards must cover every tracked .csproj file exactly once.");
    }
}
