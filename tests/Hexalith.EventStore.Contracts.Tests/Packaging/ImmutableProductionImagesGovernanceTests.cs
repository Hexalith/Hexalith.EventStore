using System.Diagnostics;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Xml.Linq;

using YamlDotNet.RepresentationModel;

namespace Hexalith.EventStore.Contracts.Tests.Packaging;

/// <summary>
/// Enforces Story 7.9 immutable production image matrix parity, dynamic container release ownership,
/// third-party digest pins, AD-26 exclusions, and deployment documentation guards in managed CI.
/// </summary>
public sealed class ImmutableProductionImagesGovernanceTests
{
    private static readonly Regex StrictDigestRefPattern = new(
        @"^[a-z0-9]+(?:[._-][a-z0-9]+)*(?:\.[a-z0-9]+(?:[._-][a-z0-9]+)*)+(?::[0-9]+)?(?:/[a-z0-9]+(?:[._-][a-z0-9]+)*)+@sha256:[0-9a-f]{64}$",
        RegexOptions.CultureInvariant,
        TimeSpan.FromSeconds(1));

    private static readonly string[] RequiredWorkloadIds =
    [
        "eventstore", "eventstore-admin", "eventstore-admin-ui", "eventstore-operations",
        "sample", "sample-api", "sample-blazor-ui", "tenants", "tenants-api",
        "eventstore-test-subscriber", "docker-dashboard", "k8s-dashboard", "keycloak",
        "daprd", "dapr-operator", "dapr-injector", "dapr-sentry", "dapr-placement", "dapr-scheduler",
        "openbao", "postgresql", "kafka", "redis", "rabbitmq", "cosmosdb", "servicebus", "external-oidc",
    ];

    /// <summary>
    /// Dynamically discovers every <c>&lt;EnableContainer&gt;true&lt;/EnableContainer&gt;</c> project
    /// under <c>src/</c> and <c>samples/</c>, verifies the canonical image matrix matches MSBuild
    /// release opt-in properties, and blocks unreleased projects such as <c>eventstore-admin-ui</c>.
    /// </summary>
    [Fact]
    public void ImageMatrixMatchesDynamicMsBuildContainerReleaseOwnership()
    {
        string root = FindRepositoryRoot();
        string[] discoveredProjects = DiscoverContainerEnabledProjects(root);
        discoveredProjects.ShouldNotBeEmpty();

        YamlMappingNode matrix = LoadMatrix(root);
        Dictionary<string, YamlMappingNode> byProject = GetWorkloads(matrix)
            .Where(static entry => GetOptionalScalar(entry, "projectPath") is not null)
            .ToDictionary(
                static entry => GetOptionalScalar(entry, "projectPath")!,
                static entry => entry,
                StringComparer.Ordinal);

        PackagingMsBuildEvaluationCache.Prewarm(
            root,
            discoveredProjects.Select(static project => (project, "Release", false)));

        byProject.Keys.OrderBy(static path => path, StringComparer.Ordinal).ShouldBe(
            discoveredProjects.OrderBy(static path => path, StringComparer.Ordinal));

        foreach (string projectPath in discoveredProjects)
        {
            PackagingMsBuildProjectEvaluation evaluated = PackagingMsBuildEvaluationCache.Evaluate(
                root,
                projectPath,
                "Release",
                useHexalithProjectReferences: false);
            YamlMappingNode entry = byProject[projectPath];

            string repoName = evaluated.GetProperty("ContainerRepository");
            repoName.ShouldNotBeNullOrWhiteSpace();
            GetScalar(entry, "repository").ShouldBe($"registry.hexalith.com/{repoName}");

            bool isPublished = string.Equals(
                evaluated.GetProperty("HexalithPublishContainer"),
                "true",
                StringComparison.OrdinalIgnoreCase);
            GetScalar(entry, "hexalithPublishContainer").ShouldBe(isPublished ? "true" : "false");

            if (isPublished)
            {
                projectPath.ShouldBe("src/Hexalith.EventStore/Hexalith.EventStore.csproj");
                GetScalar(entry, "productionPosture").ShouldBe("release-identity-digest-required");
                GetScalar(entry, "ad22IdentityMapping").ShouldBe($"registry.hexalith.com/{repoName}");
                GetScalar(entry, "requiredProductionDigest").ShouldBe("from-validated-release-identity");
            }
            else
            {
                GetOptionalScalar(entry, "ad22IdentityMapping").ShouldBeNull();
                GetScalar(entry, "productionPosture").ShouldBeOneOf("blocked-unreleased", "excluded-non-production");
            }
        }
    }

    /// <summary>
    /// Verifies third-party runtime image digests, child platform digests, OpenBao AD-24 floor,
    /// AD-26 Redis/RabbitMQ exclusions, 14-package release manifest, and 27-workload completeness.
    /// </summary>
    [Fact]
    public void ImageMatrixThirdPartyDigestsAndAd26PostureMatchAuthoritativePins()
    {
        string root = FindRepositoryRoot();
        YamlMappingNode matrix = LoadMatrix(root);
        Dictionary<string, YamlMappingNode> workloads = GetWorkloads(matrix)
            .ToDictionary(static entry => GetScalar(entry, "id"), static entry => entry, StringComparer.Ordinal);

        foreach (string requiredId in RequiredWorkloadIds)
        {
            workloads.ContainsKey(requiredId).ShouldBeTrue($"Image matrix must include '{requiredId}'.");
        }

        using JsonDocument releasePackages = JsonDocument.Parse(
            File.ReadAllText(Path.Combine(root, "tools/release-packages.json")));
        releasePackages.RootElement.GetProperty("packages").GetArrayLength().ShouldBe(14);

        using JsonDocument runtimeLock = JsonDocument.Parse(
            File.ReadAllText(Path.Combine(root, "deploy/dapr/qualification/runtime-lock-1.19.3.json")));
        JsonElement lockImages = runtimeLock.RootElement.GetProperty("images");

        Dictionary<string, string> lockMap = new(StringComparer.Ordinal)
        {
            ["daprd"] = "daprd",
            ["dapr-operator"] = "operator",
            ["dapr-injector"] = "injector",
            ["dapr-sentry"] = "sentry",
            ["dapr-placement"] = "placement",
            ["dapr-scheduler"] = "scheduler",
            ["kafka"] = "kafka",
            ["rabbitmq"] = "rabbitmq",
        };

        foreach ((string workloadId, string lockKey) in lockMap)
        {
            YamlMappingNode entry = workloads[workloadId];
            JsonElement lockImg = lockImages.GetProperty(lockKey);
            string expectedRef = lockImg.GetProperty("reference").GetString()!;
            if (GetScalar(entry, "productionPosture") == "pinned-third-party-digest-required")
            {
                string actualRef = GetScalar(entry, "requiredProductionDigest");
                StrictDigestRefPattern.IsMatch(actualRef).ShouldBeTrue($"'{workloadId}' must be digest-pinned.");
                actualRef.ShouldBe(expectedRef);
            }
            else
            {
                GetScalar(entry, "allowedStagingIdentity").ShouldContain(expectedRef);
            }

            YamlMappingNode children = (YamlMappingNode)entry.Children[new YamlScalarNode("pinnedChildren")];
            GetScalar(children, "linux/amd64").ShouldBe(lockImg.GetProperty("children").GetProperty("amd64").GetProperty("digest").GetString()!);
            GetScalar(children, "linux/arm64").ShouldBe(lockImg.GetProperty("children").GetProperty("arm64").GetProperty("digest").GetString()!);
        }

        string openBaoSource = File.ReadAllText(
            Path.Combine(root, "src/Hexalith.EventStore.Aspire/HexalithEventStoreOpenBaoOptions.cs"));
        Match openBaoMatch = Regex.Match(openBaoSource, @"DefaultImageSha256\s*=\s*""([0-9a-f]{64})""");
        openBaoMatch.Success.ShouldBeTrue();
        string openBaoDigest = GetScalar(workloads["openbao"], "requiredProductionDigest");
        StrictDigestRefPattern.IsMatch(openBaoDigest).ShouldBeTrue();
        openBaoDigest.ShouldBe($"quay.io/openbao/openbao@sha256:{openBaoMatch.Groups[1].Value}");
        openBaoDigest.ShouldNotBe(runtimeLock.RootElement.GetProperty("openbao").GetProperty("reference").GetString());

        YamlMappingNode openBaoContract = LoadYamlDocument(Path.Combine(root, "deploy/dapr/openbao-secret-contract.yaml"));
        YamlMappingNode openBaoFloor = (YamlMappingNode)openBaoContract.Children[new YamlScalarNode("openBaoSecurityFloor")];
        GetScalar(openBaoFloor, "pinnedLocalDevImage").ShouldEndWith($"@sha256:{openBaoMatch.Groups[1].Value}");

        string oq8Source = File.ReadAllText(
            Path.Combine(root, "tests/Hexalith.EventStore.Server.LiveSidecar.Tests/Fixtures/Oq8PostgresqlFixture.cs"));
        Match pgMatch = Regex.Match(oq8Source, @"PostgresImage\s*=\s*""postgres@(sha256:[0-9a-f]{64})""");
        pgMatch.Success.ShouldBeTrue();
        GetScalar(workloads["postgresql"], "requiredProductionDigest")
            .ShouldBe($"docker.io/library/postgres@{pgMatch.Groups[1].Value}");

        string ciChecksSource = File.ReadAllText(Path.Combine(root, "scripts/ci-product-checks.py"));
        Match redisMatch = Regex.Match(ciChecksSource, @"REDIS\s*=\s*""redis@(sha256:[0-9a-f]{64})""");
        redisMatch.Success.ShouldBeTrue();
        GetScalar(workloads["redis"], "productionPosture").ShouldBe("excluded-non-production");
        GetScalar(workloads["redis"], "allowedStagingIdentity").ShouldContain($"docker.io/library/redis@{redisMatch.Groups[1].Value}");
        GetScalar(workloads["rabbitmq"], "productionPosture").ShouldBe("excluded-non-production");

        foreach (YamlMappingNode entry in workloads.Values)
        {
            if (GetScalar(entry, "productionPosture") == "pinned-third-party-digest-required")
            {
                string pinned = GetScalar(entry, "requiredProductionDigest");
                StrictDigestRefPattern.IsMatch(pinned).ShouldBeTrue(
                    $"Third-party workload '{GetScalar(entry, "id")}' must use strict repository@sha256:<64 hex>.");
                GetScalar(entry, "updateOwner").ShouldNotBeNullOrWhiteSpace();
                GetScalar(entry, "verificationSource").ShouldNotBeNullOrWhiteSpace();
            }
        }
    }

    /// <summary>
    /// Runs the repository documentation scanner (<c>deploy/images.py scan-docs</c>) to confirm
    /// zero copy-pastable production paths reference mutable tags or permanently rejected releases.
    /// </summary>
    [Fact]
    public async Task DeploymentDocumentationScannerPassesWithZeroViolationsAsync()
    {
        string root = FindRepositoryRoot();
        File.Exists(Path.Combine(root, "docs/operations/immutable-production-images.md")).ShouldBeTrue();

        using Process process = new()
        {
            StartInfo = new ProcessStartInfo
            {
                FileName = "python3",
                WorkingDirectory = root,
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
            },
        };
        process.StartInfo.ArgumentList.Add("-B");
        process.StartInfo.ArgumentList.Add("deploy/images.py");
        process.StartInfo.ArgumentList.Add("scan-docs");

        process.Start().ShouldBeTrue("Could not start python3 deploy/images.py scan-docs.");
        using CancellationTokenSource timeout = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        timeout.CancelAfter(TimeSpan.FromMinutes(1));
        Task<string> stdoutTask = process.StandardOutput.ReadToEndAsync(timeout.Token);
        Task<string> stderrTask = process.StandardError.ReadToEndAsync(timeout.Token);
        try
        {
            await process.WaitForExitAsync(timeout.Token);
        }
        catch (OperationCanceledException)
        {
            process.Kill(entireProcessTree: true);
            Assert.Fail("deploy/images.py scan-docs timed out.");
        }

        string stdout = await stdoutTask;
        string stderr = await stderrTask;
        process.ExitCode.ShouldBe(0, $"deploy/images.py scan-docs failed.{Environment.NewLine}{stdout}{Environment.NewLine}{stderr}");

        using JsonDocument report = JsonDocument.Parse(stdout);
        report.RootElement.GetProperty("status").GetString().ShouldBe("valid");
        report.RootElement.GetProperty("violationCount").GetInt32().ShouldBe(0);
    }

    private static string[] DiscoverContainerEnabledProjects(string root)
    {
        List<string> results = [];
        foreach (string folder in new[] { "src", "samples" })
        {
            string baseDir = Path.Combine(root, folder);
            if (!Directory.Exists(baseDir))
            {
                continue;
            }

            foreach (string csproj in Directory.EnumerateFiles(baseDir, "*.csproj", SearchOption.AllDirectories))
            {
                XDocument doc = XDocument.Load(csproj);
                bool enabled = doc.Descendants()
                    .Any(static element =>
                        element.Name.LocalName == "EnableContainer"
                        && string.Equals(element.Value.Trim(), "true", StringComparison.OrdinalIgnoreCase));
                if (enabled)
                {
                    results.Add(Path.GetRelativePath(root, csproj).Replace('\\', '/'));
                }
            }
        }

        return [.. results.OrderBy(static path => path, StringComparer.Ordinal)];
    }

    private static YamlMappingNode LoadMatrix(string root)
        => LoadYamlDocument(Path.Combine(root, "deploy/immutable-image-matrix.yaml"));

    private static YamlMappingNode LoadYamlDocument(string path)
    {
        File.Exists(path).ShouldBeTrue($"Expected YAML contract file at {path}.");
        using StringReader reader = new(File.ReadAllText(path));
        YamlStream yaml = [];
        yaml.Load(reader);
        yaml.Documents.Count.ShouldBe(1);
        return (YamlMappingNode)yaml.Documents[0].RootNode;
    }

    private static IEnumerable<YamlMappingNode> GetWorkloads(YamlMappingNode matrix)
        => ((YamlSequenceNode)matrix.Children[new YamlScalarNode("workloads")]).Children.Cast<YamlMappingNode>();

    private static string GetScalar(YamlMappingNode mapping, string key)
        => GetOptionalScalar(mapping, key)
            ?? throw new InvalidOperationException($"Expected non-null scalar '{key}'.");

    private static string? GetOptionalScalar(YamlMappingNode mapping, string key)
    {
        YamlScalarNode node = (YamlScalarNode)mapping.Children[new YamlScalarNode(key)];
        return node.Value is null || string.Equals(node.Value, "null", StringComparison.Ordinal)
            ? null
            : node.Value;
    }

    private static string FindRepositoryRoot()
    {
        DirectoryInfo? directory = new(Directory.GetCurrentDirectory());
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "Hexalith.EventStore.slnx")))
        {
            directory = directory.Parent;
        }

        return directory?.FullName ?? throw new DirectoryNotFoundException("Hexalith.EventStore root not found.");
    }
}
