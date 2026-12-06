using System.Diagnostics;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Xml.Linq;

using YamlDotNet.RepresentationModel;

namespace Hexalith.EventStore.Contracts.Tests.Packaging;

/// <summary>
/// Evaluates the AD-34 Dapr infrastructure boundary across evaluated MSBuild graphs, linked and generated inputs,
/// configuration files, YAML inventory and exception registers, and isolated test fixtures.
/// </summary>
internal static partial class DaprInfrastructureBoundaryEvaluator
{
    private static readonly TimeSpan _msBuildTimeout = TimeSpan.FromSeconds(45);

    private static readonly HashSet<string> _validClassifications = new(StringComparer.Ordinal)
    {
        "shipped-runtime",
        "public-client-transport",
        "telemetry-transport",
        "provisioning-orchestration",
        "test-tooling-diagnostics",
        "accepted-scoped-exception",
        "unresolved",
    };

    private static readonly HashSet<string> _allowedExceptionRootKeys = new(StringComparer.Ordinal)
    {
        "schema_version",
        "updated",
        "status",
        "conformance_status",
        "policy",
        "inventory",
        "inventory_owner_story",
        "accepted_exceptions",
        "unresolved",
    };

    private static readonly HashSet<string> _allowedExceptionEntryKeys = new(StringComparer.Ordinal)
    {
        "id",
        "disposition",
        "accepted",
        "owner",
        "owner_story",
        "decision",
        "pin_refresh_decision",
        "retroactive",
        "retroactive_note",
        "purpose",
        "operations",
        "not_in_scope",
        "missing_guarantees",
        "alternatives",
        "isolated_adapter",
        "outage_behavior",
        "credential_boundary",
        "allowed_paths",
        "allowed_package",
        "allowed_packages",
        "tested_redis_server",
        "allowed_configuration",
        "service_api",
        "unresolved_guarantees",
        "not_granted",
        "evidence",
        "design",
        "correction",
        "normative_sha256",
        "correction_sha256",
        "diagnostic_policy_sha256",
        "diagnostic_policy",
        "diagnostic_policy_approval",
        "diagnostic_policy_decision",
        "guard_handoff",
        "review_removal_trigger",
    };

    private static readonly string[] _requiredExceptionEntryKeys =
    [
        "id",
        "disposition",
        "accepted",
        "owner",
        "owner_story",
        "decision",
        "operations",
        "missing_guarantees",
        "allowed_paths",
        "isolated_adapter",
        "credential_boundary",
        "not_granted",
        "evidence",
        "guard_handoff",
        "review_removal_trigger",
    ];

    private static readonly string[] _prohibitedDatabasePackages =
    [
        "Npgsql",
        "Microsoft.Data.SqlClient",
        "System.Data.SqlClient",
        "MySqlConnector",
        "MySql.Data",
        "Microsoft.EntityFrameworkCore",
        "Dapper",
        "MongoDB.Driver",
        "Oracle.ManagedDataAccess",
        "Microsoft.Data.Sqlite",
    ];

    private static readonly string[] _prohibitedProviderPackages =
    [
        "Confluent.Kafka",
        "RabbitMQ.Client",
        "StackExchange.Redis",
        "Microsoft.AspNetCore.SignalR.StackExchangeRedis",
        "Azure.Core",
        "Azure.Identity",
        "Azure.Security.KeyVault",
        "Azure.Messaging.ServiceBus",
        "Azure.Storage.",
        "Microsoft.Azure.Cosmos",
        "AWSSDK.",
        "Google.Cloud.",
    ];

    private static readonly string[] _orchestrationProviderPackages =
    [
        "Aspire.Hosting.Redis",
        "Aspire.Hosting.Keycloak",
        "Aspire.Hosting.Azure.",
        "Aspire.Hosting.Docker",
        "Aspire.Hosting.Kubernetes",
        "Aspire.Hosting.PostgreSQL",
        "Aspire.Hosting.Kafka",
        "Aspire.Hosting.RabbitMQ",
    ];

    private static readonly (string NamespacePrefix, string ReasonCode, string? ExceptionPackageId)[] _prohibitedNamespaces =
    [
        ("Npgsql", "PROHIBITED_DB_DRIVER", null),
        ("Microsoft.Data.SqlClient", "PROHIBITED_DB_DRIVER", null),
        ("System.Data.SqlClient", "PROHIBITED_DB_DRIVER", null),
        ("MongoDB.Driver", "PROHIBITED_DB_DRIVER", null),
        ("MySqlConnector", "PROHIBITED_DB_DRIVER", null),
        ("Confluent.Kafka", "PROHIBITED_PROVIDER_SDK", null),
        ("RabbitMQ.Client", "PROHIBITED_PROVIDER_SDK", null),
        ("StackExchange.Redis", "PROHIBITED_PROVIDER_SDK", "Microsoft.AspNetCore.SignalR.StackExchangeRedis"),
        ("Azure.Security.KeyVault", "PROHIBITED_PROVIDER_SDK", "Azure.Security.KeyVault.Keys"),
        ("Azure.Identity", "PROHIBITED_PROVIDER_SDK", "Azure.Identity"),
        ("Azure.Core", "PROHIBITED_PROVIDER_SDK", "Azure.Core"),
        ("Azure.Messaging.ServiceBus", "PROHIBITED_PROVIDER_SDK", null),
        ("Azure.Storage", "PROHIBITED_PROVIDER_SDK", null),
        ("Microsoft.Azure.Cosmos", "PROHIBITED_PROVIDER_SDK", null),
        ("Amazon.", "PROHIBITED_PROVIDER_SDK", null),
    ];

    private static readonly string[] _prohibitedCredentialKeyFragments =
    [
        "ConnectionStrings",
        "PostgresConnectionString",
        "SqlConnectionString",
        "CosmosDb",
        "ServiceBusConnection",
        "KafkaBootstrap",
        "RabbitMqConnection",
        "RedisConnectionString",
        "StorageAccountKey",
        "MasterKey",
        "SharedAccessKey",
    ];

    private static readonly string[] _prohibitedCredentialValueMarkers =
    [
        "AccountKey=",
        "SharedAccessKey=",
        "Password=",
        "Pwd=",
        "Host=",
        "Server=",
        "postgres://",
        "postgresql://",
        "redis://",
        "rediss://",
        "amqps://",
    ];

    /// <summary>
    /// Locates the EventStore repository root from the current working directory.
    /// </summary>
    /// <returns>The normalized absolute repository root path.</returns>
    internal static string FindRepositoryRoot()
    {
        DirectoryInfo? directory = new(Directory.GetCurrentDirectory());
        while (directory is not null)
        {
            if (File.Exists(Path.Combine(directory.FullName, "Directory.Packages.props"))
                && Directory.Exists(Path.Combine(directory.FullName, "src", "Hexalith.EventStore.Contracts")))
            {
                return directory.FullName;
            }

            directory = directory.Parent;
        }

        throw new DirectoryNotFoundException("Could not locate repository root from the test working directory.");
    }

    /// <summary>
    /// Loads the pinned <c>references/Hexalith.Builds</c> gitlink and central package version catalog.
    /// </summary>
    /// <param name="repositoryRoot">The repository root directory.</param>
    /// <returns>The live Builds catalog snapshot.</returns>
    internal static DaprBoundaryCatalogSnapshot LoadBuildsCatalogSnapshot(string repositoryRoot)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(repositoryRoot);

        string lsTree = Encoding.UTF8.GetString(
            PackagingRepositoryPaths.RunGit(repositoryRoot, "ls-tree", "HEAD", "references/Hexalith.Builds")).Trim();
        string[] parts = lsTree.Split([' ', '\t'], StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length < 4 || !string.Equals(parts[0], "160000", StringComparison.Ordinal))
        {
            throw new InvalidDataException($"Could not read references/Hexalith.Builds gitlink from git ls-tree output: '{lsTree}'.");
        }

        string gitlink = parts[2];
        string catalogPath = Path.Combine(repositoryRoot, "references", "Hexalith.Builds", "Props", "Directory.Packages.props");
        XDocument doc = XDocument.Load(catalogPath);

        Dictionary<string, string> properties = new(StringComparer.OrdinalIgnoreCase);
        foreach (XElement propertyGroup in doc.Descendants().Where(e => e.Name.LocalName == "PropertyGroup"))
        {
            foreach (XElement property in propertyGroup.Elements())
            {
                properties[property.Name.LocalName] = property.Value.Trim();
            }
        }

        Dictionary<string, string> packageVersions = new(StringComparer.OrdinalIgnoreCase);
        foreach (XElement packageVersion in doc.Descendants().Where(e => e.Name.LocalName == "PackageVersion"))
        {
            string? id = packageVersion.Attribute("Include")?.Value?.Trim();
            string? rawVersion = packageVersion.Attribute("Version")?.Value?.Trim();
            if (string.IsNullOrWhiteSpace(id) || string.IsNullOrWhiteSpace(rawVersion))
            {
                continue;
            }

            packageVersions[id] = ResolveSimplePropertySubstitution(rawVersion, properties);
        }

        return new DaprBoundaryCatalogSnapshot(gitlink, properties, packageVersions);
    }

    /// <summary>
    /// Evaluates a single MSBuild project using <c>dotnet msbuild -nologo -getProperty -getItem</c>.
    /// </summary>
    /// <param name="workingDirectory">The root directory used to resolve relative paths.</param>
    /// <param name="relativeProjectPath">The relative path to the <c>.csproj</c> file.</param>
    /// <param name="configuration">The build configuration (e.g., <c>Debug</c> or <c>Release</c>).</param>
    /// <param name="useHexalithProjectReferences">Whether to evaluate with <c>UseHexalithProjectReferences=true</c>.</param>
    /// <returns>The evaluated project metadata, references, and compiled source items.</returns>
    internal static DaprBoundaryProjectEvaluation EvaluateProjectWithMsBuild(
        string workingDirectory,
        string relativeProjectPath,
        string configuration,
        bool useHexalithProjectReferences)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(workingDirectory);
        ArgumentException.ThrowIfNullOrWhiteSpace(relativeProjectPath);
        ArgumentException.ThrowIfNullOrWhiteSpace(configuration);

        List<string> arguments =
        [
            relativeProjectPath,
            "-nologo",
            "-getProperty:IsPackable,TargetFramework,UseHexalithProjectReferences",
            "-getItem:Compile,PackageReference,ProjectReference",
            $"-p:Configuration={configuration}",
            $"-p:UseHexalithProjectReferences={(useHexalithProjectReferences ? "true" : "false")}",
        ];

        string json = RunMsBuild(workingDirectory, arguments);
        using JsonDocument document = JsonDocument.Parse(json);

        JsonElement properties = document.RootElement.GetProperty("Properties");
        bool isPackable = string.Equals(
            properties.GetProperty("IsPackable").GetString(),
            "true",
            StringComparison.OrdinalIgnoreCase);
        string targetFramework = properties.GetProperty("TargetFramework").GetString() ?? string.Empty;

        JsonElement items = document.RootElement.GetProperty("Items");
        string projectDirectory = Path.GetDirectoryName(Path.GetFullPath(Path.Combine(workingDirectory, relativeProjectPath)))
            ?? workingDirectory;

        List<string> packageReferences = ExtractItemIdentities(items, "PackageReference");
        List<string> projectReferences = ExtractItemIdentities(items, "ProjectReference")
            .Select(identity => NormalizeRelativePath(workingDirectory, Path.GetFullPath(Path.Combine(projectDirectory, identity))))
            .OrderBy(p => p, StringComparer.Ordinal)
            .ToList();

        List<string> compileItems = [];
        List<string> linkedCompileItems = [];
        if (items.TryGetProperty("Compile", out JsonElement compileCollection))
        {
            foreach (JsonElement item in compileCollection.EnumerateArray())
            {
                string? identity = item.GetProperty("Identity").GetString();
                if (string.IsNullOrWhiteSpace(identity))
                {
                    continue;
                }

                string normalized = NormalizeRelativePath(workingDirectory, Path.GetFullPath(Path.Combine(projectDirectory, identity)));
                compileItems.Add(normalized);

                bool hasLink = item.TryGetProperty("Link", out JsonElement linkElement)
                    && !string.IsNullOrWhiteSpace(linkElement.GetString());
                if (hasLink || identity.Contains("..", StringComparison.Ordinal))
                {
                    linkedCompileItems.Add(normalized);
                }
            }
        }

        return new DaprBoundaryProjectEvaluation(
            NormalizePathSeparators(relativeProjectPath),
            isPackable,
            targetFramework,
            packageReferences,
            projectReferences,
            compileItems,
            linkedCompileItems);
    }

    /// <summary>
    /// Validates an exception register YAML file against the strict AD-34 schema, path bounds, and Builds catalog pins.
    /// </summary>
    /// <param name="exceptionsYamlPath">The path to the exception register YAML file.</param>
    /// <param name="workspaceRoot">The root directory used to resolve allowed paths.</param>
    /// <param name="catalog">The central package catalog snapshot to compare pins against.</param>
    /// <param name="allowSyntheticIds">Whether synthetic fixture exception IDs are allowed (false for production register).</param>
    /// <param name="parsedEntries">Outputs the parsed exception entries when valid or partially valid.</param>
    /// <returns>The list of deterministic schema and trigger violations.</returns>
    internal static IReadOnlyList<DaprBoundaryViolation> ValidateExceptionRegister(
        string exceptionsYamlPath,
        string workspaceRoot,
        DaprBoundaryCatalogSnapshot catalog,
        bool allowSyntheticIds,
        out IReadOnlyList<DaprBoundaryExceptionEntry> parsedEntries)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(exceptionsYamlPath);
        ArgumentException.ThrowIfNullOrWhiteSpace(workspaceRoot);
        ArgumentNullException.ThrowIfNull(catalog);

        List<DaprBoundaryViolation> violations = [];
        List<DaprBoundaryExceptionEntry> entries = [];
        parsedEntries = entries;

        string relativeRegisterPath = NormalizeRelativePath(workspaceRoot, exceptionsYamlPath);
        if (!File.Exists(exceptionsYamlPath))
        {
            violations.Add(new DaprBoundaryViolation("EXCEPTION_REGISTER_MISSING", relativeRegisterPath, "Exception register file does not exist."));
            return violations;
        }

        YamlMappingNode? root = LoadYamlRoot(exceptionsYamlPath, relativeRegisterPath, violations);
        if (root is null)
        {
            return violations;
        }

        foreach (KeyValuePair<YamlNode, YamlNode> pair in root.Children)
        {
            string key = ScalarText(pair.Key);
            if (!_allowedExceptionRootKeys.Contains(key))
            {
                violations.Add(new DaprBoundaryViolation(
                    "EXCEPTION_UNKNOWN_FIELD",
                    relativeRegisterPath,
                    $"Unknown top-level field '{key}' in exception register."));
            }
        }

        if (!string.Equals(GetScalar(root, "schema_version"), "1", StringComparison.Ordinal))
        {
            violations.Add(new DaprBoundaryViolation(
                "EXCEPTION_SCHEMA_VERSION",
                relativeRegisterPath,
                "Exception register schema_version must equal 1."));
        }

        if (root.Children.TryGetValue(new YamlScalarNode("unresolved"), out YamlNode? unresolvedNode))
        {
            if (unresolvedNode is not YamlSequenceNode unresolvedSeq || unresolvedSeq.Children.Count > 0)
            {
                violations.Add(new DaprBoundaryViolation(
                    "EXCEPTION_SYNTHETIC_OR_UNRESOLVED_PROMOTION",
                    relativeRegisterPath,
                    "Unresolved gaps must not be promoted into dapr-infrastructure-exceptions.yaml; keep 'unresolved: []'."));
            }
        }

        if (!root.Children.TryGetValue(new YamlScalarNode("accepted_exceptions"), out YamlNode? acceptedNode)
            || acceptedNode is not YamlSequenceNode acceptedSequence)
        {
            violations.Add(new DaprBoundaryViolation(
                "EXCEPTION_MISSING_REQUIRED_FIELD",
                relativeRegisterPath,
                "Missing required 'accepted_exceptions' sequence."));
            return violations;
        }

        HashSet<string> seenIds = new(StringComparer.OrdinalIgnoreCase);

        foreach (YamlNode itemNode in acceptedSequence.Children)
        {
            if (itemNode is not YamlMappingNode entryMap)
            {
                violations.Add(new DaprBoundaryViolation(
                    "EXCEPTION_INVALID_ENTRY",
                    relativeRegisterPath,
                    "Each accepted_exceptions entry must be a YAML mapping."));
                continue;
            }

            string id = GetScalar(entryMap, "id");
            string entryLabel = string.IsNullOrWhiteSpace(id) ? "<missing-id>" : id;

            foreach (KeyValuePair<YamlNode, YamlNode> field in entryMap.Children)
            {
                string fieldName = ScalarText(field.Key);
                if (!_allowedExceptionEntryKeys.Contains(fieldName))
                {
                    violations.Add(new DaprBoundaryViolation(
                        "EXCEPTION_UNKNOWN_FIELD",
                        relativeRegisterPath,
                        $"Entry '{entryLabel}' contains unknown field '{fieldName}'."));
                }
            }

            foreach (string requiredField in _requiredExceptionEntryKeys)
            {
                if (!HasNonEmptyField(entryMap, requiredField))
                {
                    violations.Add(new DaprBoundaryViolation(
                        "EXCEPTION_MISSING_REQUIRED_FIELD",
                        relativeRegisterPath,
                        $"Entry '{entryLabel}' is missing required field '{requiredField}'."));
                }
            }

            if (!string.IsNullOrWhiteSpace(id))
            {
                if (!seenIds.Add(id))
                {
                    violations.Add(new DaprBoundaryViolation(
                        "EXCEPTION_DUPLICATE_ID",
                        relativeRegisterPath,
                        $"Duplicate accepted exception id '{id}'."));
                }

                if (!allowSyntheticIds
                    && (id.StartsWith("synthetic-", StringComparison.OrdinalIgnoreCase)
                        || id.StartsWith("fixture-", StringComparison.OrdinalIgnoreCase)
                        || id.StartsWith("test-", StringComparison.OrdinalIgnoreCase)))
                {
                    violations.Add(new DaprBoundaryViolation(
                        "EXCEPTION_SYNTHETIC_OR_UNRESOLVED_PROMOTION",
                        relativeRegisterPath,
                        $"Synthetic or test fixture exception '{id}' must never enter the production register."));
                }
            }

            string disposition = GetScalar(entryMap, "disposition");
            if (!string.Equals(disposition, "accepted-scoped-exception", StringComparison.Ordinal))
            {
                violations.Add(new DaprBoundaryViolation(
                    "EXCEPTION_INVALID_DISPOSITION",
                    relativeRegisterPath,
                    $"Entry '{entryLabel}' has invalid disposition '{disposition}'; only 'accepted-scoped-exception' is permitted."));
            }

            string trigger = GetScalar(entryMap, "review_removal_trigger");
            if (IsPlaceholderOrInvalidTrigger(trigger))
            {
                violations.Add(new DaprBoundaryViolation(
                    "EXCEPTION_TRIGGER_INVALIDATED",
                    relativeRegisterPath,
                    $"Entry '{entryLabel}' has an empty, placeholder, or invalidated review_removal_trigger."));
            }

            List<string> allowedPaths = GetStringSequence(entryMap, "allowed_paths");
            foreach (string rawPath in allowedPaths)
            {
                string normalizedPath = NormalizePathSeparators(rawPath).Trim();
                if (IsOverbroadOrUnsafeExceptionPath(normalizedPath))
                {
                    violations.Add(new DaprBoundaryViolation(
                        "EXCEPTION_BROADENED_PATH",
                        relativeRegisterPath,
                        $"Entry '{entryLabel}' declares an overbroad or unsafe allowed_path '{rawPath}'."));
                    continue;
                }

                string fullTarget = Path.Combine(workspaceRoot, normalizedPath.TrimEnd('/'));
                if (!File.Exists(fullTarget) && !Directory.Exists(fullTarget))
                {
                    violations.Add(new DaprBoundaryViolation(
                        "EXCEPTION_TRIGGER_INVALIDATED",
                        relativeRegisterPath,
                        $"Entry '{entryLabel}' references non-existent allowed_path '{rawPath}' (stale or invalidated trigger)."));
                }
            }

            Dictionary<string, string> allowedPackages = ExtractExceptionPackages(entryMap, entryLabel, relativeRegisterPath, violations);
            foreach (KeyValuePair<string, string> pkg in allowedPackages)
            {
                if (!catalog.PackageVersions.TryGetValue(pkg.Key, out string? catalogVersion))
                {
                    violations.Add(new DaprBoundaryViolation(
                        "EXCEPTION_PACKAGE_PIN_MISMATCH",
                        relativeRegisterPath,
                        $"Entry '{entryLabel}' pins package '{pkg.Key}' ({pkg.Value}) which is not present in the central Builds catalog."));
                    continue;
                }

                if (!string.Equals(catalogVersion, pkg.Value, StringComparison.Ordinal))
                {
                    violations.Add(new DaprBoundaryViolation(
                        "EXCEPTION_PACKAGE_PIN_MISMATCH",
                        relativeRegisterPath,
                        $"Entry '{entryLabel}' pin '{pkg.Key}=={pkg.Value}' does not strictly equal evaluated catalog version '{catalogVersion}'."));
                }
            }

            List<string> allowedConfigKeys = GetStringOrSequence(entryMap, "allowed_configuration");
            entries.Add(new DaprBoundaryExceptionEntry(id, disposition, allowedPaths, allowedPackages, allowedConfigKeys));
        }

        return violations;
    }

    /// <summary>
    /// Validates the authoritative <c>docs/architecture/dapr-infrastructure-inventory.yaml</c> against the live repository,
    /// Builds gitlink/catalog, closed 74-project universe, actor-state matrix, and exception register.
    /// </summary>
    /// <param name="repositoryRoot">The repository root path.</param>
    /// <param name="catalog">The live Builds catalog snapshot.</param>
    /// <param name="exceptions">The validated accepted-exception entries.</param>
    /// <returns>The complete evaluation report.</returns>
    internal static DaprBoundaryEvaluationReport ValidateLiveInventory(
        string repositoryRoot,
        DaprBoundaryCatalogSnapshot catalog,
        IReadOnlyList<DaprBoundaryExceptionEntry> exceptions)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(repositoryRoot);
        ArgumentNullException.ThrowIfNull(catalog);
        ArgumentNullException.ThrowIfNull(exceptions);

        List<DaprBoundaryViolation> violations = [];
        string inventoryPath = Path.Combine(repositoryRoot, "docs", "architecture", "dapr-infrastructure-inventory.yaml");
        const string relativeInventoryPath = "docs/architecture/dapr-infrastructure-inventory.yaml";

        if (!File.Exists(inventoryPath))
        {
            violations.Add(new DaprBoundaryViolation("INVENTORY_MISSING", relativeInventoryPath, "Inventory file does not exist."));
            return new DaprBoundaryEvaluationReport(violations, 0, 0, 0, exceptions.Count);
        }

        YamlMappingNode? root = LoadYamlRoot(inventoryPath, relativeInventoryPath, violations);
        if (root is null)
        {
            return new DaprBoundaryEvaluationReport(violations, 0, 0, 0, exceptions.Count);
        }

        // 1. Schema version and Builds gitlink lock
        if (!string.Equals(GetScalar(root, "schema_version"), "1", StringComparison.Ordinal))
        {
            violations.Add(new DaprBoundaryViolation("INVENTORY_SCHEMA_VERSION", relativeInventoryPath, "schema_version must equal 1."));
        }

        string inventoryGitlink = GetScalar(root, "builds_gitlink");
        if (!string.Equals(inventoryGitlink, catalog.BuildsGitlink, StringComparison.Ordinal))
        {
            violations.Add(new DaprBoundaryViolation(
                "INVENTORY_STALE_BUILDS_GITLINK",
                relativeInventoryPath,
                $"Inventory builds_gitlink '{inventoryGitlink}' does not match live references/Hexalith.Builds gitlink '{catalog.BuildsGitlink}'."));
        }

        // 2. Bound versions vs live Builds catalog
        ValidateBoundVersions(root, catalog, relativeInventoryPath, violations);

        // 3. Closed universe (74 tracked csproj, 64 slnx, 14 release packages)
        IReadOnlyList<string> trackedProjects = DiscoverTrackedRepositoryProjects(repositoryRoot);
        IReadOnlySet<string> slnxProjects = LoadSolutionProjects(repositoryRoot);
        IReadOnlySet<string> releaseProjects = LoadReleasePackageProjects(repositoryRoot);

        Dictionary<string, string> inventoryProjectClassifications = ValidateEvaluatedUniverse(
            root,
            trackedProjects,
            slnxProjects,
            releaseProjects,
            relativeInventoryPath,
            violations);

        // 4. Operations and unresolved conformance status
        Dictionary<string, DaprBoundaryExceptionEntry> exceptionById = exceptions
            .ToDictionary(e => e.Id, StringComparer.OrdinalIgnoreCase);

        (int operationCount, bool hasUnresolvedRow, HashSet<string> operationRowIds) = ValidateOperations(
            root,
            repositoryRoot,
            exceptionById,
            relativeInventoryPath,
            violations);

        string conformanceStatus = GetScalar(root, "conformance_status");
        if (hasUnresolvedRow && !string.Equals(conformanceStatus, "partial-unresolved", StringComparison.Ordinal))
        {
            violations.Add(new DaprBoundaryViolation(
                "INVENTORY_PREMATURE_CONFORMANCE_CLAIM",
                relativeInventoryPath,
                $"conformance_status must remain 'partial-unresolved' while unresolved rows exist (observed '{conformanceStatus}')."));
        }

        // 5. Direct non-Dapr package edges across all 74 tracked projects
        ValidateDirectNonDaprPackageEdges(
            root,
            repositoryRoot,
            trackedProjects,
            catalog,
            operationRowIds,
            exceptionById,
            relativeInventoryPath,
            violations);

        // 6. Actor-state matrix completeness (3 actor hosts, all 20 concrete actors in src/, 5 out-of-band paths, zero secrets)
        int actorMatrixCount = ValidateActorStateMatrix(root, repositoryRoot, relativeInventoryPath, violations);

        // 7. Evidence boundaries and static analysis limits
        ValidateEvidenceBoundariesAndLimits(root, relativeInventoryPath, violations);

        // 8. Live repository workspace scan (source, linked inputs, transitive edges, appsettings credentials)
        HashSet<string> allowedToolingProjects = inventoryProjectClassifications
            .Where(kvp => kvp.Value is "test-tooling-diagnostics" or "provisioning-orchestration")
            .Where(kvp => !kvp.Key.StartsWith("samples/", StringComparison.OrdinalIgnoreCase))
            .Select(kvp => kvp.Key)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        HashSet<string> allowedRedisToolingProjects = new(StringComparer.OrdinalIgnoreCase)
        {
            "tests/Hexalith.EventStore.IntegrationTests/Hexalith.EventStore.IntegrationTests.csproj",
        };

        HashSet<string> knownUnresolvedProjectPackagePairs = new(StringComparer.OrdinalIgnoreCase)
        {
            "src/Hexalith.EventStore.Testing.Integration/Hexalith.EventStore.Testing.Integration.csproj|StackExchange.Redis",
            "tests/Hexalith.EventStore.Platform.IntegrationTests/Hexalith.EventStore.Platform.IntegrationTests.csproj|StackExchange.Redis",
        };

        HashSet<string> knownUnresolvedSourcePaths = new(StringComparer.OrdinalIgnoreCase)
        {
            "src/Hexalith.EventStore.Testing.Integration/TestEnvironmentStreamReader.cs",
            "tests/Hexalith.EventStore.Platform.IntegrationTests/GatewayPersistenceTests.cs",
        };

        IReadOnlyList<DaprBoundaryViolation> scanViolations = ScanWorkspace(
            repositoryRoot,
            trackedProjects,
            exceptions,
            allowedToolingProjects,
            allowedRedisToolingProjects,
            knownUnresolvedProjectPackagePairs,
            knownUnresolvedSourcePaths);

        violations.AddRange(scanViolations);

        return new DaprBoundaryEvaluationReport(
            violations,
            trackedProjects.Count,
            operationCount,
            actorMatrixCount,
            exceptions.Count);
    }

    /// <summary>
    /// Scans an arbitrary repository or isolated fixture workspace for prohibited direct/transitive provider packages,
    /// linked runtime source violations, generated-host provider leaks, raw provider HTTP bypasses, application provider
    /// credentials, test-to-runtime leakage, and unauthorized exception path expansion.
    /// </summary>
    /// <param name="workspaceRoot">The root directory of the workspace to scan.</param>
    /// <param name="projectRelativePaths">The project files within the workspace to evaluate.</param>
    /// <param name="exceptions">The active accepted-exception entries.</param>
    /// <param name="allowedToolingProjects">Optional set of project paths classified as tooling or orchestration.</param>
    /// <param name="allowedRedisToolingProjects">Optional set of tooling projects explicitly authorized to reference <c>StackExchange.Redis</c>.</param>
    /// <param name="knownUnresolvedProjectPackagePairs">Optional known tracked unresolved <c>project|package</c> pairs.</param>
    /// <param name="knownUnresolvedSourcePaths">Optional known tracked unresolved source paths.</param>
    /// <returns>All detected boundary violations.</returns>
    internal static IReadOnlyList<DaprBoundaryViolation> ScanWorkspace(
        string workspaceRoot,
        IReadOnlyList<string> projectRelativePaths,
        IReadOnlyList<DaprBoundaryExceptionEntry> exceptions,
        IReadOnlySet<string>? allowedToolingProjects = null,
        IReadOnlySet<string>? allowedRedisToolingProjects = null,
        IReadOnlySet<string>? knownUnresolvedProjectPackagePairs = null,
        IReadOnlySet<string>? knownUnresolvedSourcePaths = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(workspaceRoot);
        ArgumentNullException.ThrowIfNull(projectRelativePaths);
        ArgumentNullException.ThrowIfNull(exceptions);

        List<DaprBoundaryViolation> violations = [];
        allowedToolingProjects ??= new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        allowedRedisToolingProjects ??= new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        knownUnresolvedProjectPackagePairs ??= new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        knownUnresolvedSourcePaths ??= new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        Dictionary<string, HashSet<string>> directPackagesByProject = new(StringComparer.OrdinalIgnoreCase);
        Dictionary<string, List<string>> projectRefsByProject = new(StringComparer.OrdinalIgnoreCase);
        Dictionary<string, List<string>> linkedFilesByProject = new(StringComparer.OrdinalIgnoreCase);

        foreach (string relProj in projectRelativePaths)
        {
            string fullProj = Path.Combine(workspaceRoot, relProj.Replace('/', Path.DirectorySeparatorChar));
            if (!File.Exists(fullProj))
            {
                continue;
            }

            XDocument doc = XDocument.Load(fullProj);
            string projDir = Path.GetDirectoryName(fullProj) ?? workspaceRoot;

            HashSet<string> pkgs = new(StringComparer.OrdinalIgnoreCase);
            foreach (XElement pkgRef in doc.Descendants().Where(e => e.Name.LocalName == "PackageReference"))
            {
                string? id = pkgRef.Attribute("Include")?.Value ?? pkgRef.Attribute("Update")?.Value;
                if (!string.IsNullOrWhiteSpace(id))
                {
                    pkgs.Add(id.Trim());
                }
            }

            directPackagesByProject[relProj] = pkgs;

            List<string> refs = [];
            foreach (XElement projRef in doc.Descendants().Where(e => e.Name.LocalName == "ProjectReference"))
            {
                string? inc = projRef.Attribute("Include")?.Value;
                if (string.IsNullOrWhiteSpace(inc))
                {
                    continue;
                }

                // Unresolved MSBuild property paths (e.g., $(HexalithCommonsRoot), $(HexalithTenantsBasePath))
                // are evaluated by MSBuild mode rather than literal path resolution in XML scanning.
                if (inc.Contains("$(", StringComparison.Ordinal))
                {
                    continue;
                }

                // Skip opt-in Debug-only proof ItemGroups gated by EnablePrivateCatalogInvocationProof.
                string? parentCondition = projRef.Parent?.Attribute("Condition")?.Value;
                if (parentCondition is not null
                    && parentCondition.Contains("EnablePrivateCatalogInvocationProof", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                string resolvedRef = NormalizeRelativePath(workspaceRoot, Path.GetFullPath(Path.Combine(projDir, inc.Replace('\\', Path.DirectorySeparatorChar))));
                refs.Add(resolvedRef);

                // Runtime/sample project referencing a tests/ project is a test-to-runtime leak
                bool isTestSupportProject = relProj.StartsWith("src/Hexalith.EventStore.Testing", StringComparison.OrdinalIgnoreCase);
                if (!isTestSupportProject
                    && IsRuntimeOrSampleProject(relProj, allowedToolingProjects)
                    && (resolvedRef.StartsWith("tests/", StringComparison.OrdinalIgnoreCase)
                        || resolvedRef.Contains("/Tests/", StringComparison.OrdinalIgnoreCase)
                        || resolvedRef.Contains("Hexalith.EventStore.Aspire", StringComparison.OrdinalIgnoreCase)
                        || resolvedRef.Contains("Hexalith.EventStore.Testing", StringComparison.OrdinalIgnoreCase)))
                {
                    violations.Add(new DaprBoundaryViolation(
                        "PROHIBITED_TEST_TO_RUNTIME_LEAK",
                        relProj,
                        $"Runtime or sample project references test/orchestration project '{resolvedRef}'."));
                }
            }

            projectRefsByProject[relProj] = refs;

            List<string> linkedFiles = [];
            foreach (XElement compile in doc.Descendants().Where(e => e.Name.LocalName == "Compile"))
            {
                string? inc = compile.Attribute("Include")?.Value;
                if (string.IsNullOrWhiteSpace(inc))
                {
                    continue;
                }

                bool isLinked = inc.Contains("..", StringComparison.Ordinal)
                    || compile.Attribute("Link") is not null
                    || compile.Elements().Any(c => c.Name.LocalName == "Link");
                if (!isLinked)
                {
                    continue;
                }

                foreach (string expanded in ExpandCompileInclude(workspaceRoot, projDir, inc, compile.Attribute("Exclude")?.Value))
                {
                    linkedFiles.Add(expanded);

                    if (IsRuntimeOrSampleProject(relProj, allowedToolingProjects)
                        && (expanded.StartsWith("tests/", StringComparison.OrdinalIgnoreCase)
                            || Path.GetFileName(expanded).Contains("PathC1Postgresql", StringComparison.OrdinalIgnoreCase)))
                    {
                        violations.Add(new DaprBoundaryViolation(
                            "PROHIBITED_TEST_TO_RUNTIME_LEAK",
                            relProj,
                            $"Runtime project links test or fault-injection source file '{expanded}'."));
                    }
                }
            }

            linkedFilesByProject[relProj] = linkedFiles;
        }

        // Check direct and transitive packages per project
        foreach (string relProj in projectRelativePaths)
        {
            if (!directPackagesByProject.TryGetValue(relProj, out HashSet<string>? directPkgs))
            {
                continue;
            }

            bool isToolingOrOrchestration = allowedToolingProjects.Contains(relProj);
            bool isGeneratedHost = relProj.Contains("RestApi.Generators", StringComparison.OrdinalIgnoreCase)
                || relProj.Contains("Sample.Api", StringComparison.OrdinalIgnoreCase)
                || relProj.Contains("GeneratedHost", StringComparison.OrdinalIgnoreCase);

            foreach (string pkg in directPkgs)
            {
                if (knownUnresolvedProjectPackagePairs.Contains($"{relProj}|{pkg}"))
                {
                    continue;
                }

                if (IsDatabasePackage(pkg))
                {
                    string code = isGeneratedHost ? "PROHIBITED_GENERATED_HOST_PROVIDER" : "PROHIBITED_DB_DRIVER";
                    violations.Add(new DaprBoundaryViolation(
                        code,
                        relProj,
                        $"Direct database driver package '{pkg}' is prohibited by AD-34."));
                    continue;
                }

                if (IsProviderPackage(pkg))
                {
                    if (string.Equals(pkg, "StackExchange.Redis", StringComparison.OrdinalIgnoreCase)
                        && allowedRedisToolingProjects.Contains(relProj))
                    {
                        continue;
                    }

                    if (!IsPackageAuthorizedByException(relProj, pkg, exceptions, out bool exceptionExistsForPackage))
                    {
                        string code = isGeneratedHost
                            ? "PROHIBITED_GENERATED_HOST_PROVIDER"
                            : exceptionExistsForPackage
                                ? "PROHIBITED_EXCEPTION_PATH_EXPANSION"
                                : "PROHIBITED_PROVIDER_SDK";
                        violations.Add(new DaprBoundaryViolation(
                            code,
                            relProj,
                            $"Package '{pkg}' is not authorized for project '{relProj}'."));
                    }

                    continue;
                }

                if (IsOrchestrationPackage(pkg) && !isToolingOrOrchestration)
                {
                    string code = isGeneratedHost ? "PROHIBITED_GENERATED_HOST_PROVIDER" : "PROHIBITED_PROVIDER_SDK";
                    violations.Add(new DaprBoundaryViolation(
                        code,
                        relProj,
                        $"Orchestration/provisioning provider package '{pkg}' must not enter runtime project '{relProj}'."));
                }
            }

            // Transitive provider edges into runtime/sample/generated-host projects
            if (!isToolingOrOrchestration)
            {
                HashSet<string> visited = new(StringComparer.OrdinalIgnoreCase) { relProj };
                Queue<string> queue = new(projectRefsByProject.GetValueOrDefault(relProj, []));
                while (queue.Count > 0)
                {
                    string depProj = queue.Dequeue();
                    if (!visited.Add(depProj))
                    {
                        continue;
                    }

                    if (directPackagesByProject.TryGetValue(depProj, out HashSet<string>? depPkgs))
                    {
                        foreach (string depPkg in depPkgs)
                        {
                            if (!IsDatabasePackage(depPkg) && !IsProviderPackage(depPkg) && !IsOrchestrationPackage(depPkg))
                            {
                                continue;
                            }

                            // Authorization must be checked against the consuming project (relProj), never depProj alone.
                            if (IsPackageAuthorizedByException(relProj, depPkg, exceptions, out _))
                            {
                                continue;
                            }

                            if (knownUnresolvedProjectPackagePairs.Contains($"{relProj}|{depPkg}")
                                || knownUnresolvedProjectPackagePairs.Contains($"{depProj}|{depPkg}"))
                            {
                                continue;
                            }

                            string code = isGeneratedHost ? "PROHIBITED_GENERATED_HOST_PROVIDER" : "PROHIBITED_TRANSITIVE_PROVIDER";
                            violations.Add(new DaprBoundaryViolation(
                                code,
                                relProj,
                                $"Project '{relProj}' transitively pulls prohibited provider package '{depPkg}' via '{depProj}'."));
                        }
                    }

                    foreach (string next in projectRefsByProject.GetValueOrDefault(depProj, []))
                    {
                        queue.Enqueue(next);
                    }
                }

                // Inspect restored transitive NuGet libraries in obj/project.assets.json when present
                string projDirForAssets = Path.GetDirectoryName(Path.Combine(workspaceRoot, relProj.Replace('/', Path.DirectorySeparatorChar)))
                    ?? workspaceRoot;
                ScanProjectAssetsTransitivePackages(
                    relProj,
                    projDirForAssets,
                    isGeneratedHost,
                    directPkgs,
                    exceptions,
                    knownUnresolvedProjectPackagePairs,
                    violations);
            }

            // Scan AppHost appsettings*.json even though AppHost is provisioning-orchestration
            if (isToolingOrOrchestration
                && relProj.Contains("AppHost", StringComparison.OrdinalIgnoreCase)
                && !relProj.StartsWith("tests/", StringComparison.OrdinalIgnoreCase))
            {
                string appHostDir = Path.GetDirectoryName(Path.Combine(workspaceRoot, relProj.Replace('/', Path.DirectorySeparatorChar)))
                    ?? workspaceRoot;
                if (Directory.Exists(appHostDir))
                {
                    foreach (string settingsFile in Directory.EnumerateFiles(appHostDir, "appsettings*.json", SearchOption.TopDirectoryOnly))
                    {
                        string relSettings = NormalizeRelativePath(workspaceRoot, settingsFile);
                        ScanAppSettingsFile(relProj, relSettings, settingsFile, exceptions, violations);
                    }
                }
            }

            // Scan local & linked source files for runtime/sample/generated-host projects
            if (!isToolingOrOrchestration)
            {
                string projDirFull = Path.GetDirectoryName(Path.Combine(workspaceRoot, relProj.Replace('/', Path.DirectorySeparatorChar)))
                    ?? workspaceRoot;
                List<(string RelativeSourcePath, bool IsLinked)> sourcesToScan = [];

                if (Directory.Exists(projDirFull))
                {
                    foreach (string csFile in Directory.EnumerateFiles(projDirFull, "*.cs", SearchOption.AllDirectories))
                    {
                        string norm = NormalizeRelativePath(workspaceRoot, csFile);
                        if (norm.Contains("/bin/", StringComparison.OrdinalIgnoreCase)
                            || norm.Contains("/obj/", StringComparison.OrdinalIgnoreCase))
                        {
                            continue;
                        }

                        sourcesToScan.Add((norm, false));
                    }
                }

                foreach (string linked in linkedFilesByProject.GetValueOrDefault(relProj, []))
                {
                    sourcesToScan.Add((linked, true));
                }

                foreach ((string relSource, bool isLinked) in sourcesToScan)
                {
                    if (knownUnresolvedSourcePaths.Contains(relSource))
                    {
                        continue;
                    }

                    string fullSource = Path.Combine(workspaceRoot, relSource.Replace('/', Path.DirectorySeparatorChar));
                    if (!File.Exists(fullSource))
                    {
                        continue;
                    }

                    ScanSourceFile(relProj, relSource, fullSource, isLinked, isGeneratedHost, exceptions, violations);
                }

                // Scan appsettings*.json in project directory
                if (Directory.Exists(projDirFull))
                {
                    foreach (string settingsFile in Directory.EnumerateFiles(projDirFull, "appsettings*.json", SearchOption.TopDirectoryOnly))
                    {
                        string relSettings = NormalizeRelativePath(workspaceRoot, settingsFile);
                        ScanAppSettingsFile(relProj, relSettings, settingsFile, exceptions, violations);
                    }
                }
            }
        }

        return violations;
    }

    /// <summary>
    /// Validates cross-artifact agreement between the inventory YAML, exception register YAML, and boundary guide markdown.
    /// </summary>
    /// <param name="repositoryRoot">The repository root path.</param>
    /// <returns>All cross-artifact consistency violations.</returns>
    internal static IReadOnlyList<DaprBoundaryViolation> ValidateCrossArtifactConsistency(string repositoryRoot)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(repositoryRoot);

        List<DaprBoundaryViolation> violations = [];
        string inventoryPath = Path.Combine(repositoryRoot, "docs", "architecture", "dapr-infrastructure-inventory.yaml");
        string exceptionsPath = Path.Combine(repositoryRoot, "docs", "architecture", "dapr-infrastructure-exceptions.yaml");
        string guidePath = Path.Combine(repositoryRoot, "docs", "concepts", "dapr-infrastructure-boundary.md");

        YamlMappingNode? invRoot = LoadYamlRoot(inventoryPath, "docs/architecture/dapr-infrastructure-inventory.yaml", violations);
        YamlMappingNode? excRoot = LoadYamlRoot(exceptionsPath, "docs/architecture/dapr-infrastructure-exceptions.yaml", violations);
        if (invRoot is null || excRoot is null)
        {
            return violations;
        }

        if (!File.Exists(guidePath))
        {
            violations.Add(new DaprBoundaryViolation("CROSS_ARTIFACT_GUIDE_MISSING", "docs/concepts/dapr-infrastructure-boundary.md", "Boundary guide is missing."));
            return violations;
        }

        string guideText = File.ReadAllText(guidePath);

        string invStatus = GetScalar(invRoot, "conformance_status");
        string excStatus = GetScalar(excRoot, "conformance_status");
        if (!string.Equals(invStatus, "partial-unresolved", StringComparison.Ordinal)
            || !string.Equals(excStatus, "partial-unresolved", StringComparison.Ordinal)
            || !guideText.Contains("partial-unresolved", StringComparison.Ordinal))
        {
            violations.Add(new DaprBoundaryViolation(
                "CROSS_ARTIFACT_STATUS_MISMATCH",
                "docs/concepts/dapr-infrastructure-boundary.md",
                "Inventory, exception register, and boundary guide must all agree on conformance_status 'partial-unresolved'."));
        }

        string gitlink = GetScalar(invRoot, "builds_gitlink");
        if (!guideText.Contains(gitlink, StringComparison.Ordinal))
        {
            violations.Add(new DaprBoundaryViolation(
                "CROSS_ARTIFACT_GITLINK_MISMATCH",
                "docs/concepts/dapr-infrastructure-boundary.md",
                $"Boundary guide must reference the bound Hexalith.Builds gitlink '{gitlink}'."));
        }

        string[] requiredGuideTokens =
        [
            "dapr-infrastructure-inventory.yaml",
            "dapr-infrastructure-exceptions.yaml",
            "DaprInfrastructureBoundaryTests",
            "signalr-replica-distribution",
            "payload-production-key-operations",
            "postgresql-append-write-once-trigger",
            "11.0.0",
            "1.65.0",
            "fcf861aa3ba5d723ca589a8ac8a2a31c54a972fe96a28ec71db69e560ecc2394",
            "360da00f91d3134054e4ec3f18c0b96921a36911a89d5935e7d59409634ca07e",
            "a0a746aeab4de17c1b1b95cfa37fbf42a119e29af0c7354fe174d09512b389d9",
            "74-project",
            "14 packable release packages",
            "3.21",
            "4.16",
            "5.6",
            "5.7",
            "7.11",
            "8.6",
            "8.12",
            "## Static Analysis Limits",
            "Dynamic assembly loading",
            "Reflection",
            "Live network egress enforcement",
        ];

        foreach (string token in requiredGuideTokens)
        {
            if (!guideText.Contains(token, StringComparison.Ordinal))
            {
                violations.Add(new DaprBoundaryViolation(
                    "CROSS_ARTIFACT_MISSING_REQUIREMENT",
                    "docs/concepts/dapr-infrastructure-boundary.md",
                    $"Boundary guide is missing synchronized reference '{token}'."));
            }
        }

        // Verify inventory and register contain identical exception IDs
        HashSet<string> registerIds = [];
        if (excRoot.Children.TryGetValue(new YamlScalarNode("accepted_exceptions"), out YamlNode? excListNode)
            && excListNode is YamlSequenceNode excSeq)
        {
            foreach (YamlMappingNode entry in excSeq.Children.OfType<YamlMappingNode>())
            {
                registerIds.Add(GetScalar(entry, "id"));
            }
        }

        HashSet<string> inventoryExceptionIds = [];
        if (invRoot.Children.TryGetValue(new YamlScalarNode("operations"), out YamlNode? opsNode)
            && opsNode is YamlSequenceNode opsSeq)
        {
            foreach (YamlMappingNode op in opsSeq.Children.OfType<YamlMappingNode>())
            {
                if (string.Equals(GetScalar(op, "classification"), "accepted-scoped-exception", StringComparison.Ordinal))
                {
                    inventoryExceptionIds.Add(GetScalar(op, "exception_id"));
                }
            }
        }

        if (!registerIds.SetEquals(inventoryExceptionIds))
        {
            violations.Add(new DaprBoundaryViolation(
                "CROSS_ARTIFACT_EXCEPTION_DRIFT",
                "docs/architecture/dapr-infrastructure-inventory.yaml",
                $"Inventory accepted-scoped-exception IDs [{string.Join(", ", inventoryExceptionIds.OrderBy(x => x, StringComparer.Ordinal))}] do not match register IDs [{string.Join(", ", registerIds.OrderBy(x => x, StringComparer.Ordinal))}]."));
        }

        return violations;
    }

    /// <summary>
    /// Discovers all tracked <c>.csproj</c> files in the closed 5-folder solution universe
    /// (<c>src/</c>, <c>samples/</c>, <c>tests/</c>, <c>perf/</c>, <c>tools/</c>), excluding test fixture templates.
    /// </summary>
    /// <param name="repositoryRoot">The repository root path.</param>
    /// <returns>Sorted repository-relative <c>.csproj</c> paths.</returns>
    internal static IReadOnlyList<string> DiscoverTrackedRepositoryProjects(string repositoryRoot)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(repositoryRoot);

        string output = Encoding.UTF8.GetString(
            PackagingRepositoryPaths.RunGit(repositoryRoot, "ls-files", "*.csproj"));
        string[] allowedRoots = ["src/", "samples/", "tests/", "perf/", "tools/"];

        return output
            .Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries)
            .Select(NormalizePathSeparators)
            .Where(path => allowedRoots.Any(prefix => path.StartsWith(prefix, StringComparison.Ordinal)))
            .Where(path => !path.Contains("/Packaging/Fixtures/DaprBoundary/", StringComparison.OrdinalIgnoreCase))
            .OrderBy(path => path, StringComparer.Ordinal)
            .ToArray();
    }

    private static void ValidateBoundVersions(
        YamlMappingNode root,
        DaprBoundaryCatalogSnapshot catalog,
        string inventoryPath,
        List<DaprBoundaryViolation> violations)
    {
        if (!root.Children.TryGetValue(new YamlScalarNode("bound_versions"), out YamlNode? boundNode)
            || boundNode is not YamlMappingNode boundMap)
        {
            violations.Add(new DaprBoundaryViolation("INVENTORY_MISSING_BOUND_VERSIONS", inventoryPath, "Missing bound_versions mapping."));
            return;
        }

        (string InventoryKey, string? PropertyKey, string? PackageId)[] versionBindings =
        [
            ("dapr_runtime", "HexalithDaprRuntimeVersion", null),
            ("dapr_sdk", null, "Dapr.Client"),
            ("dapr_cli", "HexalithDaprCliVersion", null),
            ("aspire_apphost_sdk", "HexalithAspireAppHostSdkVersion", null),
            ("aspire_hosting_dapr", "HexalithAspireHostingDaprVersion", null),
            ("signalr_stackexchange_redis", null, "Microsoft.AspNetCore.SignalR.StackExchangeRedis"),
            ("stackexchange_redis", null, "StackExchange.Redis"),
            ("azure_core", null, "Azure.Core"),
            ("azure_identity", null, "Azure.Identity"),
            ("azure_security_keyvault_keys", null, "Azure.Security.KeyVault.Keys"),
            ("opentelemetry", null, "OpenTelemetry.Exporter.OpenTelemetryProtocol"),
        ];

        foreach ((string key, string? propKey, string? pkgId) in versionBindings)
        {
            string recorded = GetScalar(boundMap, key);
            string? expected = propKey is not null
                ? catalog.Properties.GetValueOrDefault(propKey)
                : catalog.PackageVersions.GetValueOrDefault(pkgId!);

            if (string.IsNullOrWhiteSpace(expected) || !string.Equals(recorded, expected, StringComparison.Ordinal))
            {
                violations.Add(new DaprBoundaryViolation(
                    "INVENTORY_BOUND_VERSION_DRIFT",
                    inventoryPath,
                    $"bound_versions.{key}='{recorded}' does not match live Builds catalog value '{expected ?? "<missing>"}'."));
            }
        }
    }

    private static Dictionary<string, string> ValidateEvaluatedUniverse(
        YamlMappingNode root,
        IReadOnlyList<string> trackedProjects,
        IReadOnlySet<string> slnxProjects,
        IReadOnlySet<string> releaseProjects,
        string inventoryPath,
        List<DaprBoundaryViolation> violations)
    {
        Dictionary<string, string> classifications = new(StringComparer.OrdinalIgnoreCase);

        if (!root.Children.TryGetValue(new YamlScalarNode("evaluated_universe"), out YamlNode? universeNode)
            || universeNode is not YamlMappingNode universe)
        {
            violations.Add(new DaprBoundaryViolation("INVENTORY_MISSING_UNIVERSE", inventoryPath, "Missing evaluated_universe mapping."));
            return classifications;
        }

        if (GetScalar(universe, "total_csproj") != trackedProjects.Count.ToString(System.Globalization.CultureInfo.InvariantCulture))
        {
            violations.Add(new DaprBoundaryViolation(
                "INVENTORY_DENOMINATOR_MISMATCH",
                inventoryPath,
                $"evaluated_universe.total_csproj='{GetScalar(universe, "total_csproj")}' does not match tracked count {trackedProjects.Count}."));
        }

        if (GetScalar(universe, "solution_projects") != slnxProjects.Count.ToString(System.Globalization.CultureInfo.InvariantCulture))
        {
            violations.Add(new DaprBoundaryViolation(
                "INVENTORY_DENOMINATOR_MISMATCH",
                inventoryPath,
                $"evaluated_universe.solution_projects='{GetScalar(universe, "solution_projects")}' does not match Hexalith.EventStore.slnx count {slnxProjects.Count}."));
        }

        if (GetScalar(universe, "release_packages") != releaseProjects.Count.ToString(System.Globalization.CultureInfo.InvariantCulture))
        {
            violations.Add(new DaprBoundaryViolation(
                "INVENTORY_DENOMINATOR_MISMATCH",
                inventoryPath,
                $"evaluated_universe.release_packages='{GetScalar(universe, "release_packages")}' does not match tools/release-packages.json count {releaseProjects.Count}."));
        }

        if (!universe.Children.TryGetValue(new YamlScalarNode("projects"), out YamlNode? projectsNode)
            || projectsNode is not YamlSequenceNode projectsSeq)
        {
            violations.Add(new DaprBoundaryViolation("INVENTORY_MISSING_PROJECT", inventoryPath, "Missing evaluated_universe.projects list."));
            return classifications;
        }

        HashSet<string> listedProjects = new(StringComparer.Ordinal);
        foreach (YamlMappingNode entry in projectsSeq.Children.OfType<YamlMappingNode>())
        {
            string path = GetScalar(entry, "path");
            string classification = GetScalar(entry, "classification");
            bool inSlnx = string.Equals(GetScalar(entry, "in_solution"), "true", StringComparison.OrdinalIgnoreCase);
            bool isRelease = string.Equals(GetScalar(entry, "release_package"), "true", StringComparison.OrdinalIgnoreCase);

            if (!listedProjects.Add(path))
            {
                violations.Add(new DaprBoundaryViolation("INVENTORY_DUPLICATE_PROJECT", inventoryPath, $"Duplicate project entry '{path}'."));
            }

            if (!_validClassifications.Contains(classification))
            {
                violations.Add(new DaprBoundaryViolation(
                    "INVENTORY_INVALID_CLASSIFICATION",
                    inventoryPath,
                    $"Project '{path}' has invalid classification '{classification}'."));
            }

            if (inSlnx != slnxProjects.Contains(path))
            {
                violations.Add(new DaprBoundaryViolation(
                    "INVENTORY_DENOMINATOR_MISMATCH",
                    inventoryPath,
                    $"Project '{path}' in_solution={inSlnx} disagrees with Hexalith.EventStore.slnx."));
            }

            if (isRelease != releaseProjects.Contains(path))
            {
                violations.Add(new DaprBoundaryViolation(
                    "INVENTORY_DENOMINATOR_MISMATCH",
                    inventoryPath,
                    $"Project '{path}' release_package={isRelease} disagrees with tools/release-packages.json."));
            }

            classifications[path] = classification;
        }

        foreach (string missing in trackedProjects.Where(p => !listedProjects.Contains(p)))
        {
            violations.Add(new DaprBoundaryViolation("INVENTORY_MISSING_PROJECT", missing, $"Tracked project '{missing}' is missing from evaluated_universe.projects."));
        }

        foreach (string extra in listedProjects.Where(p => !trackedProjects.Contains(p, StringComparer.Ordinal)))
        {
            violations.Add(new DaprBoundaryViolation("INVENTORY_EXTRA_PROJECT", extra, $"Inventory lists non-existent or untracked project '{extra}'."));
        }

        return classifications;
    }

    private static (int Count, bool HasUnresolved, HashSet<string> RowIds) ValidateOperations(
        YamlMappingNode root,
        string repositoryRoot,
        IReadOnlyDictionary<string, DaprBoundaryExceptionEntry> exceptionById,
        string inventoryPath,
        List<DaprBoundaryViolation> violations)
    {
        HashSet<string> rowIds = new(StringComparer.Ordinal);
        bool hasUnresolved = false;

        if (!root.Children.TryGetValue(new YamlScalarNode("operations"), out YamlNode? opsNode)
            || opsNode is not YamlSequenceNode opsSeq)
        {
            violations.Add(new DaprBoundaryViolation("INVENTORY_MISSING_OPERATIONS", inventoryPath, "Missing operations sequence."));
            return (0, false, rowIds);
        }

        string[] requiredOpKeys =
        [
            "row_id",
            "classification",
            "owning_project",
            "exact_paths",
            "provenance",
            "guarantees",
            "dapr_api_or_component",
            "profiles",
            "disposition",
            "owner",
            "owner_story",
            "qualification_evidence",
            "review_removal_trigger",
        ];

        foreach (YamlMappingNode op in opsSeq.Children.OfType<YamlMappingNode>())
        {
            string rowId = GetScalar(op, "row_id");
            if (string.IsNullOrWhiteSpace(rowId) || !rowIds.Add(rowId))
            {
                violations.Add(new DaprBoundaryViolation("INVENTORY_INVALID_ROW_ID", inventoryPath, $"Missing or duplicate operation row_id '{rowId}'."));
            }

            foreach (string key in requiredOpKeys)
            {
                if (!HasNonEmptyField(op, key))
                {
                    violations.Add(new DaprBoundaryViolation("INVENTORY_MISSING_OPERATION_FIELD", inventoryPath, $"Operation '{rowId}' is missing required field '{key}'."));
                }
            }

            string classification = GetScalar(op, "classification");
            if (!_validClassifications.Contains(classification))
            {
                violations.Add(new DaprBoundaryViolation("INVENTORY_INVALID_CLASSIFICATION", inventoryPath, $"Operation '{rowId}' has invalid classification '{classification}'."));
            }

            string disposition = GetScalar(op, "disposition");
            if (string.Equals(classification, "unresolved", StringComparison.Ordinal)
                || string.Equals(disposition, "unresolved", StringComparison.Ordinal))
            {
                hasUnresolved = true;
            }

            if (string.Equals(classification, "accepted-scoped-exception", StringComparison.Ordinal))
            {
                string exceptionId = GetScalar(op, "exception_id");
                if (string.IsNullOrWhiteSpace(exceptionId) || !exceptionById.ContainsKey(exceptionId))
                {
                    violations.Add(new DaprBoundaryViolation(
                        "INVENTORY_UNREGISTERED_EXCEPTION",
                        inventoryPath,
                        $"Operation '{rowId}' references missing exception_id '{exceptionId}'."));
                }
            }

            foreach (string relPath in GetStringSequence(op, "exact_paths"))
            {
                string target = Path.Combine(repositoryRoot, relPath.TrimEnd('/').Replace('/', Path.DirectorySeparatorChar));
                if (!File.Exists(target) && !Directory.Exists(target))
                {
                    violations.Add(new DaprBoundaryViolation(
                        "INVENTORY_MISSING_PATH",
                        relPath,
                        $"Operation '{rowId}' references missing repository path '{relPath}'."));
                }
            }
        }

        return (opsSeq.Children.Count, hasUnresolved, rowIds);
    }

    private static void ValidateDirectNonDaprPackageEdges(
        YamlMappingNode root,
        string repositoryRoot,
        IReadOnlyList<string> trackedProjects,
        DaprBoundaryCatalogSnapshot catalog,
        IReadOnlySet<string> operationRowIds,
        IReadOnlyDictionary<string, DaprBoundaryExceptionEntry> exceptionById,
        string inventoryPath,
        List<DaprBoundaryViolation> violations)
    {
        if (!root.Children.TryGetValue(new YamlScalarNode("direct_non_dapr_package_edges"), out YamlNode? edgesNode)
            || edgesNode is not YamlSequenceNode edgesSeq)
        {
            violations.Add(new DaprBoundaryViolation("INVENTORY_MISSING_PACKAGE_EDGES", inventoryPath, "Missing direct_non_dapr_package_edges sequence."));
            return;
        }

        Dictionary<string, YamlMappingNode> declaredEdges = new(StringComparer.OrdinalIgnoreCase);
        foreach (YamlMappingNode edge in edgesSeq.Children.OfType<YamlMappingNode>())
        {
            string project = GetScalar(edge, "project");
            string packageId = GetScalar(edge, "package_id");
            string version = GetScalar(edge, "catalog_version");
            string rowId = GetScalar(edge, "row_id");
            string classification = GetScalar(edge, "classification");
            string key = $"{project}|{packageId}";

            if (!declaredEdges.TryAdd(key, edge))
            {
                violations.Add(new DaprBoundaryViolation("INVENTORY_DUPLICATE_PACKAGE_EDGE", project, $"Duplicate direct_non_dapr_package_edges entry for '{key}'."));
            }

            if (!operationRowIds.Contains(rowId))
            {
                violations.Add(new DaprBoundaryViolation("INVENTORY_ORPHAN_PACKAGE_EDGE", project, $"Package edge '{key}' references unknown row_id '{rowId}'."));
            }

            if (!catalog.PackageVersions.TryGetValue(packageId, out string? actualVersion)
                || !string.Equals(actualVersion, version, StringComparison.Ordinal))
            {
                violations.Add(new DaprBoundaryViolation(
                    "INVENTORY_BOUND_VERSION_DRIFT",
                    project,
                    $"Package edge '{key}' records catalog_version '{version}' but live Builds catalog pins '{actualVersion ?? "<missing>"}'."));
            }

            if (string.Equals(classification, "accepted-scoped-exception", StringComparison.Ordinal))
            {
                string exceptionId = GetScalar(edge, "exception_id");
                if (!exceptionById.TryGetValue(exceptionId, out DaprBoundaryExceptionEntry? entry)
                    || !entry.AllowedPackages.TryGetValue(packageId, out string? registerPin)
                    || !string.Equals(registerPin, version, StringComparison.Ordinal))
                {
                    violations.Add(new DaprBoundaryViolation(
                        "EXCEPTION_PACKAGE_PIN_MISMATCH",
                        project,
                        $"Accepted exception edge '{key}' does not match registered pin in exception '{exceptionId}'."));
                }
            }
        }

        HashSet<string> observedEdges = new(StringComparer.OrdinalIgnoreCase);
        foreach (string relProj in trackedProjects)
        {
            string fullProj = Path.Combine(repositoryRoot, relProj.Replace('/', Path.DirectorySeparatorChar));
            XDocument doc = XDocument.Load(fullProj);
            foreach (XElement pkgRef in doc.Descendants().Where(e => e.Name.LocalName == "PackageReference"))
            {
                string? pkg = pkgRef.Attribute("Include")?.Value ?? pkgRef.Attribute("Update")?.Value;
                if (string.IsNullOrWhiteSpace(pkg))
                {
                    continue;
                }

                if (IsDatabasePackage(pkg) || IsProviderPackage(pkg) || IsOrchestrationPackage(pkg))
                {
                    string key = $"{relProj}|{pkg.Trim()}";
                    observedEdges.Add(key);
                    if (!declaredEdges.ContainsKey(key))
                    {
                        violations.Add(new DaprBoundaryViolation(
                            "INVENTORY_UNMAPPED_PROVIDER_EDGE",
                            relProj,
                            $"Direct non-Dapr provider/orchestration package '{pkg}' in '{relProj}' has no row in direct_non_dapr_package_edges."));
                    }
                }
            }
        }

        foreach (string stale in declaredEdges.Keys.Where(k => !observedEdges.Contains(k)))
        {
            violations.Add(new DaprBoundaryViolation(
                "INVENTORY_STALE_PROVIDER_EDGE",
                inventoryPath,
                $"Declared direct_non_dapr_package_edges entry '{stale}' is no longer present in the evaluated project file."));
        }
    }

    private static int ValidateActorStateMatrix(
        YamlMappingNode root,
        string repositoryRoot,
        string inventoryPath,
        List<DaprBoundaryViolation> violations)
    {
        if (!root.Children.TryGetValue(new YamlScalarNode("actor_state_matrix"), out YamlNode? matrixNode)
            || matrixNode is not YamlSequenceNode matrixSeq)
        {
            violations.Add(new DaprBoundaryViolation("ACTOR_MATRIX_MISSING", inventoryPath, "Missing actor_state_matrix sequence."));
            return 0;
        }

        string[] requiredMatrixKeys =
        [
            "entry_id",
            "app_id",
            "namespace_env",
            "actor_types",
            "component",
            "physical_target",
            "principal_ref",
            "key_prefix",
            "access_mode",
            "paths",
            "aliases_and_discrepancies",
            "disposition",
            "handoff_consumers",
        ];

        HashSet<string> appIds = new(StringComparer.OrdinalIgnoreCase);
        HashSet<string> exactActorTypes = new(StringComparer.Ordinal);
        HashSet<string> allMatrixPaths = new(StringComparer.OrdinalIgnoreCase);

        foreach (YamlMappingNode entry in matrixSeq.Children.OfType<YamlMappingNode>())
        {
            string entryId = GetScalar(entry, "entry_id");
            foreach (string key in requiredMatrixKeys)
            {
                if (!HasNonEmptyField(entry, key))
                {
                    violations.Add(new DaprBoundaryViolation(
                        "ACTOR_MATRIX_MISSING_FIELD",
                        inventoryPath,
                        $"Actor matrix entry '{entryId}' is missing required field '{key}'."));
                }
            }

            string appId = GetScalar(entry, "app_id");
            appIds.Add(appId);

            foreach (string actorType in GetStringSequence(entry, "actor_types"))
            {
                string leadingToken = ExtractLeadingIdentifier(actorType);
                if (!string.IsNullOrWhiteSpace(leadingToken))
                {
                    exactActorTypes.Add(leadingToken);
                }
            }

            foreach (string path in GetStringSequence(entry, "paths"))
            {
                allMatrixPaths.Add(path);
                string fullPath = Path.Combine(repositoryRoot, path.Replace('/', Path.DirectorySeparatorChar));
                if (!File.Exists(fullPath))
                {
                    violations.Add(new DaprBoundaryViolation("ACTOR_MATRIX_MISSING_PATH", path, $"Actor matrix entry '{entryId}' references non-existent file '{path}'."));
                }
            }

            HashSet<string> consumers = GetStringSequence(entry, "handoff_consumers").ToHashSet(StringComparer.Ordinal);
            foreach (string requiredConsumer in new[] { "4.16", "5.6", "5.7" })
            {
                if (!consumers.Contains(requiredConsumer))
                {
                    violations.Add(new DaprBoundaryViolation(
                        "ACTOR_MATRIX_MISSING_HANDOFF_CONSUMER",
                        inventoryPath,
                        $"Actor matrix entry '{entryId}' must declare handoff consumer '{requiredConsumer}'."));
                }
            }

            // Ensure zero literal secrets in principal_ref or physical_target
            string principalRef = GetScalar(entry, "principal_ref");
            string physicalTarget = GetScalar(entry, "physical_target");
            foreach (string forbiddenMarker in _prohibitedCredentialValueMarkers)
            {
                if (principalRef.Contains(forbiddenMarker, StringComparison.OrdinalIgnoreCase)
                    || physicalTarget.Contains(forbiddenMarker, StringComparison.OrdinalIgnoreCase))
                {
                    violations.Add(new DaprBoundaryViolation(
                        "PROHIBITED_SECRET_LITERAL",
                        inventoryPath,
                        $"Actor matrix entry '{entryId}' contains forbidden literal secret/connection marker '{forbiddenMarker}'."));
                }
            }
        }

        // Verify all 3 actor-hosting app IDs exist AND every src/ project calling MapActorsHandlers/RegisterActor is represented
        if (!appIds.Contains("eventstore")
            || !appIds.Contains("eventstore-operations")
            || !appIds.Any(id => id.Contains("DomainService", StringComparison.OrdinalIgnoreCase)))
        {
            violations.Add(new DaprBoundaryViolation(
                "ACTOR_MATRIX_MISSING_HOST",
                inventoryPath,
                "Actor matrix must cover eventstore, eventstore-operations, and DomainService reminder hosts."));
        }

        foreach (string hostFile in DiscoverActorRegistrationFiles(repositoryRoot))
        {
            if (!allMatrixPaths.Contains(hostFile))
            {
                violations.Add(new DaprBoundaryViolation(
                    "ACTOR_MATRIX_MISSING_HOST",
                    hostFile,
                    $"Actor-hosting registration file '{hostFile}' (MapActorsHandlers/RegisterActor) is not listed in actor_state_matrix."));
            }
        }

        // Discover every concrete Actor subclass in src/ and assert exact actor-type token membership
        foreach (string concreteActorClass in DiscoverConcreteSrcActorClasses(repositoryRoot))
        {
            if (!exactActorTypes.Contains(concreteActorClass))
            {
                violations.Add(new DaprBoundaryViolation(
                    "ACTOR_MATRIX_MISSING_ACTOR_TYPE",
                    inventoryPath,
                    $"Concrete Actor class '{concreteActorClass}' in src/ is not listed as an exact actor type in actor_state_matrix."));
            }
        }

        // Scan src/ deterministically for out-of-band raw/generic actor-state accessors (v1.0/actors/.../state, ComposeActorStateKey, || actor-key composition)
        HashSet<string> expectedOobPaths = new(DiscoverOutOfBandActorStateFiles(repositoryRoot), StringComparer.OrdinalIgnoreCase)
        {
            "src/Hexalith.EventStore.Admin.Server/Services/DaprInfrastructureQueryService.cs",
            "src/Hexalith.EventStore.Admin.Server/Services/DaprConsistencyCommandService.cs",
            "src/Hexalith.EventStore.Testing.Integration/Benchmarking/BenchmarkDatasetBuilder.cs",
            "src/Hexalith.EventStore.Testing.Integration/TestEnvironmentStreamReader.cs",
        };

        foreach (string oobPath in expectedOobPaths)
        {
            if (!allMatrixPaths.Contains(oobPath))
            {
                violations.Add(new DaprBoundaryViolation(
                    "ACTOR_MATRIX_MISSING_OOB_PATH",
                    oobPath,
                    $"Out-of-band actor-state reader/writer '{oobPath}' is missing from actor_state_matrix."));
            }
        }

        return matrixSeq.Children.Count;
    }

    private static void ValidateEvidenceBoundariesAndLimits(
        YamlMappingNode root,
        string inventoryPath,
        List<DaprBoundaryViolation> violations)
    {
        if (!root.Children.TryGetValue(new YamlScalarNode("evidence_boundaries"), out YamlNode? ebNode)
            || ebNode is not YamlMappingNode ebMap)
        {
            violations.Add(new DaprBoundaryViolation("INVENTORY_MISSING_EVIDENCE_BOUNDARIES", inventoryPath, "Missing evidence_boundaries section."));
        }
        else
        {
            foreach (string key in new[] { "proven_by_repository_today", "requires_platform_qualification", "requires_story_3_21_and_platform_4_17" })
            {
                if (!HasNonEmptyField(ebMap, key))
                {
                    violations.Add(new DaprBoundaryViolation("INVENTORY_MISSING_EVIDENCE_BOUNDARIES", inventoryPath, $"Missing evidence_boundaries.{key}."));
                }
            }
        }

        if (!root.Children.TryGetValue(new YamlScalarNode("analysis_limits"), out YamlNode? limitsNode)
            || limitsNode is not YamlSequenceNode limitsSeq
            || limitsSeq.Children.Count < 5)
        {
            violations.Add(new DaprBoundaryViolation("INVENTORY_MISSING_ANALYSIS_LIMITS", inventoryPath, "Missing explicit static analysis_limits entries."));
        }
    }

    /// <summary>
    /// Scans a single C# source file for prohibited provider namespaces (including <c>global using</c>, aliased <c>using</c>,
    /// and fully-qualified references), raw provider endpoints, and embedded PostgreSQL DDL/trigger SQL.
    /// </summary>
    /// <param name="relProj">The owning project relative path.</param>
    /// <param name="relSource">The source file relative path.</param>
    /// <param name="fullSource">The absolute path of the source file to scan.</param>
    /// <param name="isLinked">Whether the file is compiled via a linked <c>Compile</c> item.</param>
    /// <param name="isGeneratedHost">Whether the owning project is a generator or generated API host.</param>
    /// <param name="exceptions">Active accepted-exception entries.</param>
    /// <param name="violations">The target list receiving any detected violations.</param>
    internal static void ScanSourceFile(
        string relProj,
        string relSource,
        string fullSource,
        bool isLinked,
        bool isGeneratedHost,
        IReadOnlyList<DaprBoundaryExceptionEntry> exceptions,
        List<DaprBoundaryViolation> violations)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(relProj);
        ArgumentException.ThrowIfNullOrWhiteSpace(relSource);
        ArgumentException.ThrowIfNullOrWhiteSpace(fullSource);
        ArgumentNullException.ThrowIfNull(exceptions);
        ArgumentNullException.ThrowIfNull(violations);

        string content = File.ReadAllText(fullSource);
        string strippedCode = StripCommentsAndStrings(content);
        HashSet<string> reportedPrefixes = new(StringComparer.Ordinal);

        // 1. Check using, global using, using static, and aliased using directives
        foreach (Match match in UsingDirectiveRegex().Matches(content))
        {
            string ns = match.Groups[1].Value;
            foreach ((string prefix, string defaultReason, string? exceptionPkg) in _prohibitedNamespaces)
            {
                if (!ns.Equals(prefix, StringComparison.Ordinal)
                    && !ns.StartsWith(prefix + ".", StringComparison.Ordinal))
                {
                    continue;
                }

                if (IsPathAuthorizedByException(relSource, exceptionPkg, exceptions, out bool exceptionExistsForPackage))
                {
                    continue;
                }

                reportedPrefixes.Add(prefix);
                string code = isGeneratedHost
                    ? "PROHIBITED_GENERATED_HOST_PROVIDER"
                    : isLinked
                        ? "PROHIBITED_LINKED_RUNTIME_SOURCE"
                        : exceptionExistsForPackage
                            ? "PROHIBITED_EXCEPTION_PATH_EXPANSION"
                            : defaultReason;

                violations.Add(new DaprBoundaryViolation(
                    code,
                    relSource,
                    $"Source '{relSource}' (compiled by '{relProj}') imports prohibited provider namespace '{ns}'."));
            }
        }

        // 2. Check fully-qualified prohibited provider type/namespace references outside comments and string literals
        foreach ((string prefix, string defaultReason, string? exceptionPkg) in _prohibitedNamespaces)
        {
            if (reportedPrefixes.Contains(prefix))
            {
                continue;
            }

            if (IsPathAuthorizedByException(relSource, exceptionPkg, exceptions, out bool exceptionExistsForPackage))
            {
                continue;
            }

            string pattern = prefix.EndsWith('.')
                ? $@"\b{Regex.Escape(prefix)}[A-Za-z_][A-Za-z0-9_]*"
                : $@"\b{Regex.Escape(prefix)}\.[A-Za-z_][A-Za-z0-9_]*";

            if (!Regex.IsMatch(strippedCode, pattern, RegexOptions.CultureInvariant))
            {
                continue;
            }

            string code = isGeneratedHost
                ? "PROHIBITED_GENERATED_HOST_PROVIDER"
                : isLinked
                    ? "PROHIBITED_LINKED_RUNTIME_SOURCE"
                    : exceptionExistsForPackage
                        ? "PROHIBITED_EXCEPTION_PATH_EXPANSION"
                        : defaultReason;

            violations.Add(new DaprBoundaryViolation(
                code,
                relSource,
                $"Source '{relSource}' (compiled by '{relProj}') contains fully-qualified prohibited provider reference '{prefix}'."));
        }

        // 3. Check raw provider HTTP/connection URIs in runtime code (match actual host/target URIs,
        // avoiding false positives on bare scheme-redaction literals such as "redis://").
        foreach (Match uriMatch in ProhibitedRawProviderEndpointRegex().Matches(content))
        {
            string matchedEndpoint = uriMatch.Value;

            // Allow ONLY .vault.azure.net inside an exception that explicitly authorizes Azure.Security.KeyVault.Keys.
            // Never blanket-skip for postgresql-append-write-once-trigger or signalr-replica-distribution.
            bool isAuthorizedAzureKeyVaultOrigin =
                matchedEndpoint.Contains(".vault.azure.net", StringComparison.OrdinalIgnoreCase)
                && exceptions.Any(e =>
                    e.AllowedPackages.ContainsKey("Azure.Security.KeyVault.Keys")
                    && e.AllowedPaths.Any(allowed => PathMatchesAllowed(relSource, allowed)));
            if (isAuthorizedAzureKeyVaultOrigin)
            {
                continue;
            }

            // Ignore pure XML documentation comments or inline comments that discuss prohibition
            if (AllOccurrencesAreInComments(content, matchedEndpoint))
            {
                continue;
            }

            string code = isGeneratedHost
                ? "PROHIBITED_GENERATED_HOST_PROVIDER"
                : isLinked
                    ? "PROHIBITED_LINKED_RUNTIME_SOURCE"
                    : "PROHIBITED_RAW_PROVIDER_HTTP";

            violations.Add(new DaprBoundaryViolation(
                code,
                relSource,
                $"Runtime source '{relSource}' contains prohibited direct provider endpoint/protocol URI '{matchedEndpoint}'."));
        }

        // 4. Check raw SQL trigger / Path C1 test fault-injection leakage into runtime src/
        if (relSource.StartsWith("src/", StringComparison.OrdinalIgnoreCase)
            && !relSource.StartsWith("src/Hexalith.EventStore.Testing", StringComparison.OrdinalIgnoreCase)
            && (content.Contains("CREATE OR REPLACE FUNCTION", StringComparison.OrdinalIgnoreCase)
                || content.Contains("CREATE TRIGGER", StringComparison.OrdinalIgnoreCase)))
        {
            violations.Add(new DaprBoundaryViolation(
                "PROHIBITED_TEST_TO_RUNTIME_LEAK",
                relSource,
                $"Runtime source '{relSource}' must never embed PostgreSQL DDL/trigger SQL."));
        }
    }

    private static void ScanProjectAssetsTransitivePackages(
        string relProj,
        string projDirFull,
        bool isGeneratedHost,
        HashSet<string> directPkgs,
        IReadOnlyList<DaprBoundaryExceptionEntry> exceptions,
        IReadOnlySet<string> knownUnresolvedProjectPackagePairs,
        List<DaprBoundaryViolation> violations)
    {
        string assetsPath = Path.Combine(projDirFull, "obj", "project.assets.json");
        if (!File.Exists(assetsPath))
        {
            return;
        }

        using JsonDocument doc = JsonDocument.Parse(File.ReadAllText(assetsPath));
        if (!doc.RootElement.TryGetProperty("libraries", out JsonElement libraries)
            || libraries.ValueKind != JsonValueKind.Object)
        {
            return;
        }

        foreach (JsonProperty lib in libraries.EnumerateObject())
        {
            if (lib.Value.ValueKind == JsonValueKind.Object
                && lib.Value.TryGetProperty("type", out JsonElement typeElement)
                && !string.Equals(typeElement.GetString(), "package", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            int slashIndex = lib.Name.IndexOf('/');
            string pkgId = slashIndex > 0 ? lib.Name[..slashIndex] : lib.Name;
            if (directPkgs.Contains(pkgId))
            {
                continue;
            }

            if (!IsDatabasePackage(pkgId) && !IsProviderPackage(pkgId) && !IsOrchestrationPackage(pkgId))
            {
                continue;
            }

            if (IsPackageAuthorizedByException(relProj, pkgId, exceptions, out _)
                || IsKnownTransitiveExceptionPackage(relProj, pkgId, exceptions)
                || knownUnresolvedProjectPackagePairs.Contains($"{relProj}|{pkgId}"))
            {
                continue;
            }

            string code = isGeneratedHost ? "PROHIBITED_GENERATED_HOST_PROVIDER" : "PROHIBITED_TRANSITIVE_PROVIDER";
            violations.Add(new DaprBoundaryViolation(
                code,
                relProj,
                $"Resolved obj/project.assets.json for '{relProj}' contains prohibited transitive NuGet package '{lib.Name}'."));
        }
    }

    private static bool IsKnownTransitiveExceptionPackage(
        string relProj,
        string packageId,
        IReadOnlyList<DaprBoundaryExceptionEntry> exceptions)
    {
        if (string.Equals(packageId, "StackExchange.Redis", StringComparison.OrdinalIgnoreCase)
            && IsPackageAuthorizedByException(relProj, "Microsoft.AspNetCore.SignalR.StackExchangeRedis", exceptions, out _))
        {
            return true;
        }

        return false;
    }

    private static void ScanAppSettingsFile(
        string relProj,
        string relSettings,
        string fullSettings,
        IReadOnlyList<DaprBoundaryExceptionEntry> exceptions,
        List<DaprBoundaryViolation> violations)
    {
        // Scope allowed configuration keys strictly to exceptions whose allowed_paths cover this project or settings path.
        string projectDirectoryPrefix = Path.GetDirectoryName(relProj)?.Replace('\\', '/') + "/";
        HashSet<string> allowedConfigKeys = exceptions
            .Where(e => e.AllowedPaths.Any(allowed =>
                PathMatchesAllowed(relProj, allowed)
                || PathMatchesAllowed(relSettings, allowed)
                || (!string.IsNullOrEmpty(projectDirectoryPrefix)
                    && NormalizePathSeparators(allowed).StartsWith(projectDirectoryPrefix, StringComparison.OrdinalIgnoreCase))))
            .SelectMany(e => e.AllowedConfigurationKeys)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        using JsonDocument doc = JsonDocument.Parse(File.ReadAllText(fullSettings));
        ScanJsonElement(relSettings, string.Empty, doc.RootElement, allowedConfigKeys, violations);
    }

    private static void ScanJsonElement(
        string relSettings,
        string prefix,
        JsonElement element,
        IReadOnlySet<string> allowedConfigKeys,
        List<DaprBoundaryViolation> violations)
    {
        if (element.ValueKind == JsonValueKind.Object)
        {
            foreach (JsonProperty prop in element.EnumerateObject())
            {
                string keyPath = string.IsNullOrEmpty(prefix) ? prop.Name : $"{prefix}:{prop.Name}";
                if (allowedConfigKeys.Contains(keyPath))
                {
                    if (prop.Value.ValueKind == JsonValueKind.String)
                    {
                        if (!string.IsNullOrWhiteSpace(prop.Value.GetString()))
                        {
                            violations.Add(new DaprBoundaryViolation(
                                "PROHIBITED_PROVIDER_CREDENTIAL",
                                relSettings,
                                $"Allowed exception key '{keyPath}' must never hold a committed secret value in '{relSettings}'."));
                        }

                        continue;
                    }

                    // For object/array-valued allowed keys (e.g., EventStore:PayloadProtection:AzureKeyVault),
                    // continue recursing so committed secrets or credentials inside them are still caught.
                    ScanJsonElement(relSettings, keyPath, prop.Value, allowedConfigKeys, violations);
                    continue;
                }

                if (_prohibitedCredentialKeyFragments.Any(f => prop.Name.Contains(f, StringComparison.OrdinalIgnoreCase)))
                {
                    violations.Add(new DaprBoundaryViolation(
                        "PROHIBITED_PROVIDER_CREDENTIAL",
                        relSettings,
                        $"Prohibited provider connection/credential configuration key '{keyPath}' found in '{relSettings}'."));
                    continue;
                }

                ScanJsonElement(relSettings, keyPath, prop.Value, allowedConfigKeys, violations);
            }
        }
        else if (element.ValueKind == JsonValueKind.Array)
        {
            int index = 0;
            foreach (JsonElement item in element.EnumerateArray())
            {
                string itemPath = string.IsNullOrEmpty(prefix) ? $"[{index}]" : $"{prefix}[{index}]";
                ScanJsonElement(relSettings, itemPath, item, allowedConfigKeys, violations);
                index++;
            }
        }
        else if (element.ValueKind == JsonValueKind.String)
        {
            string? val = element.GetString();
            if (string.IsNullOrWhiteSpace(val))
            {
                return;
            }

            foreach (string marker in _prohibitedCredentialValueMarkers)
            {
                if (val.Contains(marker, StringComparison.OrdinalIgnoreCase))
                {
                    violations.Add(new DaprBoundaryViolation(
                        "PROHIBITED_PROVIDER_CREDENTIAL",
                        relSettings,
                        $"Configuration key '{prefix}' in '{relSettings}' contains prohibited provider connection/credential marker '{marker}'."));
                    break;
                }
            }
        }
    }

    /// <summary>
    /// Discovers every concrete <c>Actor</c> subclass declared under <c>src/</c> (excluding test fakes).
    /// </summary>
    /// <param name="repositoryRoot">The repository root path.</param>
    /// <returns>Sorted list of discovered concrete actor class names.</returns>
    internal static IReadOnlyList<string> DiscoverConcreteSrcActorClasses(string repositoryRoot)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(repositoryRoot);

        string srcRoot = Path.Combine(repositoryRoot, "src");
        List<string> actors = [];

        foreach (string csFile in Directory.EnumerateFiles(srcRoot, "*.cs", SearchOption.AllDirectories))
        {
            string rel = NormalizeRelativePath(repositoryRoot, csFile);
            if (rel.Contains("/bin/", StringComparison.OrdinalIgnoreCase)
                || rel.Contains("/obj/", StringComparison.OrdinalIgnoreCase)
                || rel.StartsWith("src/Hexalith.EventStore.Testing", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            string text = File.ReadAllText(csFile);
            foreach (Match match in ConcreteActorClassRegex().Matches(text))
            {
                string className = match.Groups[1].Value;
                if (!string.Equals(className, "CachingProjectionActor", StringComparison.Ordinal))
                {
                    actors.Add(className);
                }
            }
        }

        return actors.Distinct(StringComparer.Ordinal).OrderBy(x => x, StringComparer.Ordinal).ToArray();
    }

    /// <summary>
    /// Discovers all non-test <c>src/</c> files that register or map Dapr actors (<c>MapActorsHandlers</c> / <c>RegisterActor</c>).
    /// </summary>
    /// <param name="workspaceRoot">The repository or fixture root path.</param>
    /// <returns>Sorted list of relative file paths registering or mapping actors.</returns>
    internal static IReadOnlyList<string> DiscoverActorRegistrationFiles(string workspaceRoot)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(workspaceRoot);

        string srcRoot = Path.Combine(workspaceRoot, "src");
        if (!Directory.Exists(srcRoot))
        {
            return [];
        }

        List<string> files = [];
        foreach (string csFile in Directory.EnumerateFiles(srcRoot, "*.cs", SearchOption.AllDirectories))
        {
            string rel = NormalizeRelativePath(workspaceRoot, csFile);
            if (rel.Contains("/bin/", StringComparison.OrdinalIgnoreCase)
                || rel.Contains("/obj/", StringComparison.OrdinalIgnoreCase)
                || rel.StartsWith("src/Hexalith.EventStore.Testing", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            string stripped = StripCommentsAndStrings(File.ReadAllText(csFile));
            if (stripped.Contains("MapActorsHandlers(", StringComparison.Ordinal)
                || stripped.Contains(".RegisterActor<", StringComparison.Ordinal))
            {
                files.Add(rel);
            }
        }

        return files.OrderBy(x => x, StringComparer.Ordinal).ToArray();
    }

    /// <summary>
    /// Discovers all non-fake <c>src/</c> files accessing out-of-band raw or generic actor state
    /// (<c>v1.0/actors/.../state</c>, <c>ComposeActorStateKey</c>, or <c>||</c> actor-state key composition).
    /// </summary>
    /// <param name="workspaceRoot">The repository or fixture root path.</param>
    /// <returns>Sorted list of relative file paths performing out-of-band actor-state access.</returns>
    internal static IReadOnlyList<string> DiscoverOutOfBandActorStateFiles(string workspaceRoot)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(workspaceRoot);

        string srcRoot = Path.Combine(workspaceRoot, "src");
        if (!Directory.Exists(srcRoot))
        {
            return [];
        }

        List<string> files = [];
        foreach (string csFile in Directory.EnumerateFiles(srcRoot, "*.cs", SearchOption.AllDirectories))
        {
            string rel = NormalizeRelativePath(workspaceRoot, csFile);
            if (rel.Contains("/bin/", StringComparison.OrdinalIgnoreCase)
                || rel.Contains("/obj/", StringComparison.OrdinalIgnoreCase)
                || rel.StartsWith("src/Hexalith.EventStore.Testing/", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            string content = File.ReadAllText(csFile);
            if (ContainsOutOfBandActorStateAccess(content))
            {
                files.Add(rel);
            }
        }

        return files.OrderBy(x => x, StringComparer.Ordinal).ToArray();
    }

    private static bool ContainsOutOfBandActorStateAccess(string content)
    {
        foreach (string line in content.Split('\n'))
        {
            string trimmed = line.TrimStart();
            if (trimmed.StartsWith("//", StringComparison.Ordinal)
                || trimmed.StartsWith("*", StringComparison.Ordinal)
                || trimmed.StartsWith("/*", StringComparison.Ordinal))
            {
                continue;
            }

            if (line.Contains("ComposeActorStateKey", StringComparison.Ordinal)
                || line.Contains("||AggregateActor||", StringComparison.Ordinal)
                || OutOfBandActorStateHttpRegex().IsMatch(line)
                || CompositeActorStateKeyRegex().IsMatch(line))
            {
                return true;
            }
        }

        return false;
    }

    private static string ExtractLeadingIdentifier(string actorTypeEntry)
    {
        Match match = LeadingIdentifierRegex().Match(actorTypeEntry.Trim());
        return match.Success ? match.Groups[1].Value : string.Empty;
    }

    private static string StripCommentsAndStrings(string source)
    {
        StringBuilder sb = new(source.Length);
        int i = 0;
        while (i < source.Length)
        {
            char c = source[i];
            char next = i + 1 < source.Length ? source[i + 1] : '\0';

            if (c == '/' && next == '/')
            {
                while (i < source.Length && source[i] != '\n')
                {
                    i++;
                }

                sb.Append('\n');
                continue;
            }

            if (c == '/' && next == '*')
            {
                i += 2;
                while (i + 1 < source.Length && !(source[i] == '*' && source[i + 1] == '/'))
                {
                    if (source[i] == '\n')
                    {
                        sb.Append('\n');
                    }

                    i++;
                }

                i = Math.Min(i + 2, source.Length);
                continue;
            }

            if (c == '@' && next == '"')
            {
                i += 2;
                sb.Append(' ');
                while (i < source.Length)
                {
                    if (source[i] == '"')
                    {
                        if (i + 1 < source.Length && source[i + 1] == '"')
                        {
                            i += 2;
                            continue;
                        }

                        i++;
                        break;
                    }

                    i++;
                }

                continue;
            }

            if (c == '"')
            {
                i++;
                sb.Append(' ');
                while (i < source.Length)
                {
                    if (source[i] == '\\')
                    {
                        i += 2;
                        continue;
                    }

                    if (source[i] == '"')
                    {
                        i++;
                        break;
                    }

                    i++;
                }

                continue;
            }

            sb.Append(c);
            i++;
        }

        return sb.ToString();
    }

    private static IReadOnlySet<string> LoadSolutionProjects(string repositoryRoot)
    {
        XDocument slnx = XDocument.Load(Path.Combine(repositoryRoot, "Hexalith.EventStore.slnx"));
        return slnx
            .Descendants("Project")
            .Select(e => e.Attribute("Path")?.Value)
            .OfType<string>()
            .Select(NormalizePathSeparators)
            .ToHashSet(StringComparer.Ordinal);
    }

    private static IReadOnlySet<string> LoadReleasePackageProjects(string repositoryRoot)
    {
        using JsonDocument doc = JsonDocument.Parse(File.ReadAllText(Path.Combine(repositoryRoot, "tools", "release-packages.json")));
        return doc.RootElement
            .GetProperty("packages")
            .EnumerateArray()
            .Select(p => p.GetProperty("project").GetString())
            .OfType<string>()
            .Select(NormalizePathSeparators)
            .ToHashSet(StringComparer.Ordinal);
    }

    private static bool IsPackageAuthorizedByException(
        string relProj,
        string packageId,
        IReadOnlyList<DaprBoundaryExceptionEntry> exceptions,
        out bool exceptionExistsForPackage)
    {
        exceptionExistsForPackage = exceptions.Any(e => e.AllowedPackages.ContainsKey(packageId));
        return exceptions.Any(e =>
            e.AllowedPackages.ContainsKey(packageId)
            && e.AllowedPaths.Any(allowed => PathMatchesAllowed(relProj, allowed)));
    }

    private static bool IsPathAuthorizedByException(
        string relSource,
        string? exceptionPackageId,
        IReadOnlyList<DaprBoundaryExceptionEntry> exceptions,
        out bool exceptionExistsForPackage)
    {
        exceptionExistsForPackage = exceptionPackageId is not null
            && exceptions.Any(e => e.AllowedPackages.ContainsKey(exceptionPackageId));

        if (exceptionPackageId is null)
        {
            return false;
        }

        return exceptions.Any(e =>
            e.AllowedPackages.ContainsKey(exceptionPackageId)
            && e.AllowedPaths.Any(allowed => PathMatchesAllowed(relSource, allowed)));
    }

    private static bool PathMatchesAllowed(string candidatePath, string allowedPath)
    {
        string candidate = NormalizePathSeparators(candidatePath);
        string allowed = NormalizePathSeparators(allowedPath);

        if (allowed.EndsWith('/'))
        {
            return candidate.StartsWith(allowed, StringComparison.OrdinalIgnoreCase);
        }

        return string.Equals(candidate, allowed, StringComparison.OrdinalIgnoreCase);
    }

    private static bool IsOverbroadOrUnsafeExceptionPath(string normalizedPath)
    {
        if (string.IsNullOrWhiteSpace(normalizedPath)
            || Path.IsPathRooted(normalizedPath)
            || normalizedPath.Contains('*', StringComparison.Ordinal)
            || normalizedPath.Contains('?', StringComparison.Ordinal)
            || normalizedPath.Split('/').Any(seg => seg is "." or ".."))
        {
            return true;
        }

        string trimmed = normalizedPath.TrimEnd('/');
        string[] forbiddenTopLevel = ["src", "tests", "samples", "tools", "perf", "deploy", "docs"];
        return forbiddenTopLevel.Contains(trimmed, StringComparer.OrdinalIgnoreCase);
    }

    private static bool IsPlaceholderOrInvalidTrigger(string trigger)
    {
        if (string.IsNullOrWhiteSpace(trigger) || trigger.Trim().Length < 12)
        {
            return true;
        }

        string trimmed = trigger.Trim();
        return trimmed.Equals("TBD", StringComparison.OrdinalIgnoreCase)
            || trimmed.Equals("TODO", StringComparison.OrdinalIgnoreCase)
            || trimmed.Equals("none", StringComparison.OrdinalIgnoreCase)
            || trimmed.Equals("N/A", StringComparison.OrdinalIgnoreCase)
            || trimmed.Contains("NEVER_REMOVE", StringComparison.OrdinalIgnoreCase);
    }

    private static bool IsRuntimeOrSampleProject(string relProj, IReadOnlySet<string> allowedToolingProjects)
    {
        if (allowedToolingProjects.Contains(relProj))
        {
            return false;
        }

        return relProj.StartsWith("src/", StringComparison.OrdinalIgnoreCase)
            || relProj.StartsWith("samples/", StringComparison.OrdinalIgnoreCase);
    }

    private static bool IsDatabasePackage(string packageId)
        => _prohibitedDatabasePackages.Any(p =>
            packageId.Equals(p, StringComparison.OrdinalIgnoreCase)
            || packageId.StartsWith(p + ".", StringComparison.OrdinalIgnoreCase));

    private static bool IsProviderPackage(string packageId)
        => _prohibitedProviderPackages.Any(p =>
            p.EndsWith('.')
                ? packageId.StartsWith(p, StringComparison.OrdinalIgnoreCase)
                : packageId.Equals(p, StringComparison.OrdinalIgnoreCase)
                    || packageId.StartsWith(p + ".", StringComparison.OrdinalIgnoreCase));

    private static bool IsOrchestrationPackage(string packageId)
        => _orchestrationProviderPackages.Any(p =>
            p.EndsWith('.')
                ? packageId.StartsWith(p, StringComparison.OrdinalIgnoreCase)
                : packageId.Equals(p, StringComparison.OrdinalIgnoreCase)
                    || packageId.StartsWith(p + ".", StringComparison.OrdinalIgnoreCase));

    private static bool AllOccurrencesAreInComments(string content, string marker)
    {
        foreach (string line in content.Split('\n'))
        {
            int idx = line.IndexOf(marker, StringComparison.OrdinalIgnoreCase);
            if (idx < 0)
            {
                continue;
            }

            string before = line[..idx].TrimStart();
            if (!before.StartsWith("//", StringComparison.Ordinal)
                && !before.StartsWith("*", StringComparison.Ordinal)
                && !before.StartsWith("/*", StringComparison.Ordinal))
            {
                return false;
            }
        }

        return true;
    }

    private static IEnumerable<string> ExpandCompileInclude(string workspaceRoot, string projDir, string includePattern, string? excludePattern)
    {
        List<string> results = [];
        foreach (string part in includePattern.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            if (part.Contains("$(", StringComparison.Ordinal))
            {
                continue;
            }

            string normalizedPart = part.Replace('\\', Path.DirectorySeparatorChar);
            if (normalizedPart.Contains('*', StringComparison.Ordinal))
            {
                int wildcardIndex = normalizedPart.IndexOf('*', StringComparison.Ordinal);
                string basePart = wildcardIndex > 0
                    ? normalizedPart[..wildcardIndex].TrimEnd(Path.DirectorySeparatorChar, '/')
                    : string.Empty;
                string searchRoot = Path.GetFullPath(Path.Combine(projDir, basePart));
                if (!Directory.Exists(searchRoot))
                {
                    continue;
                }

                SearchOption searchOption = normalizedPart.Contains("**", StringComparison.Ordinal)
                    ? SearchOption.AllDirectories
                    : SearchOption.TopDirectoryOnly;

                foreach (string file in Directory.EnumerateFiles(searchRoot, "*.cs", searchOption))
                {
                    string rel = NormalizeRelativePath(workspaceRoot, file);
                    if (rel.Contains("/bin/", StringComparison.OrdinalIgnoreCase)
                        || rel.Contains("/obj/", StringComparison.OrdinalIgnoreCase))
                    {
                        continue;
                    }

                    if (excludePattern is not null && excludePattern.Contains("Program.cs", StringComparison.OrdinalIgnoreCase)
                        && rel.EndsWith("/Program.cs", StringComparison.OrdinalIgnoreCase))
                    {
                        continue;
                    }

                    results.Add(rel);
                }
            }
            else
            {
                string full = Path.GetFullPath(Path.Combine(projDir, normalizedPart));
                if (File.Exists(full))
                {
                    results.Add(NormalizeRelativePath(workspaceRoot, full));
                }
            }
        }

        return results;
    }

    private static Dictionary<string, string> ExtractExceptionPackages(
        YamlMappingNode entryMap,
        string entryLabel,
        string relativeRegisterPath,
        List<DaprBoundaryViolation> violations)
    {
        Dictionary<string, string> result = new(StringComparer.OrdinalIgnoreCase);

        if (entryMap.Children.TryGetValue(new YamlScalarNode("allowed_package"), out YamlNode? singleNode)
            && singleNode is YamlMappingNode singleMap)
        {
            string id = GetScalar(singleMap, "id");
            string ver = GetScalar(singleMap, "version");
            if (!string.IsNullOrWhiteSpace(id) && !result.TryAdd(id, ver))
            {
                violations.Add(new DaprBoundaryViolation(
                    "EXCEPTION_DUPLICATE_PACKAGE",
                    relativeRegisterPath,
                    $"Entry '{entryLabel}' declares duplicate package id '{id}'."));
            }
        }

        if (entryMap.Children.TryGetValue(new YamlScalarNode("allowed_packages"), out YamlNode? multiNode)
            && multiNode is YamlSequenceNode multiSeq)
        {
            foreach (YamlMappingNode pkgMap in multiSeq.Children.OfType<YamlMappingNode>())
            {
                string id = GetScalar(pkgMap, "id");
                string ver = GetScalar(pkgMap, "version");
                if (!string.IsNullOrWhiteSpace(id) && !result.TryAdd(id, ver))
                {
                    violations.Add(new DaprBoundaryViolation(
                        "EXCEPTION_DUPLICATE_PACKAGE",
                        relativeRegisterPath,
                        $"Entry '{entryLabel}' declares duplicate package id '{id}' across allowed_package/allowed_packages."));
                }
            }
        }

        return result;
    }

    private static YamlMappingNode? LoadYamlRoot(string filePath, string displayPath, List<DaprBoundaryViolation> violations)
    {
        try
        {
            YamlStream yaml = new();
            using StreamReader reader = File.OpenText(filePath);
            yaml.Load(reader);
            if (yaml.Documents.Count == 0 || yaml.Documents[0].RootNode is not YamlMappingNode root)
            {
                violations.Add(new DaprBoundaryViolation("YAML_INVALID_ROOT", displayPath, "YAML document root must be a mapping."));
                return null;
            }

            return root;
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            violations.Add(new DaprBoundaryViolation("YAML_PARSE_ERROR", displayPath, $"Failed to parse YAML: {ex.Message}"));
            return null;
        }
    }

    private static string ResolveSimplePropertySubstitution(string value, IReadOnlyDictionary<string, string> properties)
    {
        if (value.StartsWith("$(", StringComparison.Ordinal) && value.EndsWith(')'))
        {
            string propName = value[2..^1];
            if (properties.TryGetValue(propName, out string? resolved))
            {
                return resolved;
            }
        }

        return value;
    }

    private static string RunMsBuild(string workingDirectory, IEnumerable<string> arguments)
    {
        using Process process = new()
        {
            StartInfo = new ProcessStartInfo
            {
                FileName = "dotnet",
                RedirectStandardError = true,
                RedirectStandardOutput = true,
                UseShellExecute = false,
                WorkingDirectory = workingDirectory,
            },
        };

        process.StartInfo.ArgumentList.Add("msbuild");
        foreach (string arg in arguments)
        {
            process.StartInfo.ArgumentList.Add(arg);
        }

        if (!process.Start())
        {
            throw new InvalidOperationException("Could not start dotnet msbuild for Dapr boundary evaluation.");
        }

        Task<string> outputTask = process.StandardOutput.ReadToEndAsync();
        Task<string> errorTask = process.StandardError.ReadToEndAsync();

        if (!process.WaitForExit((int)_msBuildTimeout.TotalMilliseconds))
        {
            process.Kill(entireProcessTree: true);
            throw new TimeoutException($"Dapr boundary MSBuild evaluation timed out after {_msBuildTimeout}.");
        }

        string output = outputTask.GetAwaiter().GetResult();
        string error = errorTask.GetAwaiter().GetResult();
        if (process.ExitCode != 0)
        {
            throw new InvalidOperationException($"Dapr boundary MSBuild evaluation failed (exit {process.ExitCode}): {output}{Environment.NewLine}{error}");
        }

        return output;
    }

    private static List<string> ExtractItemIdentities(JsonElement items, string itemName)
    {
        if (!items.TryGetProperty(itemName, out JsonElement collection))
        {
            return [];
        }

        return collection
            .EnumerateArray()
            .Select(item => item.GetProperty("Identity").GetString())
            .OfType<string>()
            .ToList();
    }

    private static string ScalarText(YamlNode node)
        => node is YamlScalarNode scalar ? scalar.Value ?? string.Empty : string.Empty;

    private static string GetScalar(YamlMappingNode map, string key)
        => map.Children.TryGetValue(new YamlScalarNode(key), out YamlNode? node) ? ScalarText(node) : string.Empty;

    private static bool HasNonEmptyField(YamlMappingNode map, string key)
    {
        if (!map.Children.TryGetValue(new YamlScalarNode(key), out YamlNode? node))
        {
            return false;
        }

        return node switch
        {
            YamlScalarNode scalar => !string.IsNullOrWhiteSpace(scalar.Value),
            YamlSequenceNode seq => seq.Children.Count > 0,
            YamlMappingNode nested => nested.Children.Count > 0,
            _ => false,
        };
    }

    private static List<string> GetStringSequence(YamlMappingNode map, string key)
    {
        if (!map.Children.TryGetValue(new YamlScalarNode(key), out YamlNode? node)
            || node is not YamlSequenceNode seq)
        {
            return [];
        }

        return seq.Children.Select(ScalarText).Where(s => !string.IsNullOrWhiteSpace(s)).ToList();
    }

    private static List<string> GetStringOrSequence(YamlMappingNode map, string key)
    {
        if (!map.Children.TryGetValue(new YamlScalarNode(key), out YamlNode? node))
        {
            return [];
        }

        return node switch
        {
            YamlScalarNode scalar when !string.IsNullOrWhiteSpace(scalar.Value) => [scalar.Value],
            YamlSequenceNode seq => seq.Children.Select(ScalarText).Where(s => !string.IsNullOrWhiteSpace(s)).ToList(),
            _ => [],
        };
    }

    private static string NormalizeRelativePath(string root, string fullPath)
        => NormalizePathSeparators(Path.GetRelativePath(root, fullPath));

    private static string NormalizePathSeparators(string path)
        => path.Replace('\\', '/');

    [GeneratedRegex(@"(?:(?:postgres(?:ql)?|rediss?|amqps?)://[A-Za-z0-9_.\-@:]+|[A-Za-z0-9\-]+\.(?:vault\.azure\.net|documents\.azure\.com|servicebus\.windows\.net|blob\.core\.windows\.net|amazonaws\.com))", RegexOptions.IgnoreCase)]
    private static partial Regex ProhibitedRawProviderEndpointRegex();

    [GeneratedRegex(@"^\s*(?:global\s+)?using\s+(?:static\s+)?(?:[A-Za-z_][A-Za-z0-9_]*\s*=\s*)?([A-Za-z0-9_.]+)\s*;", RegexOptions.Multiline)]
    private static partial Regex UsingDirectiveRegex();

    [GeneratedRegex(@"\b(?:public|internal)\s+(?:sealed\s+|partial\s+)*class\s+([A-Za-z0-9_]+)(?:\s*\((?:[^()]|\([^()]*\))*\))?\s*:\s*(?:Actor\b|CachingProjectionActor\b)", RegexOptions.Multiline)]
    private static partial Regex ConcreteActorClassRegex();

    [GeneratedRegex(@"v1\.0/actors/[^\r\n""']*/state\b", RegexOptions.IgnoreCase)]
    private static partial Regex OutOfBandActorStateHttpRegex();

    [GeneratedRegex(@"\{[^}]+\}\|\|\{[^}]+\}\|\|\{[^}]+\}\|\|\{[^}]+\}")]
    private static partial Regex CompositeActorStateKeyRegex();

    [GeneratedRegex(@"^([A-Za-z_][A-Za-z0-9_]*)")]
    private static partial Regex LeadingIdentifierRegex();
}
