namespace Hexalith.EventStore.Contracts.Tests.Packaging;

/// <summary>
/// Deterministic AD-34 Dapr infrastructure boundary guard validating the authoritative inventory,
/// Builds gitlink and catalog pins, exception register schema/triggers, Debug/source and Release/package
/// MSBuild evaluations, cross-artifact consistency, and isolated AC4 negative/positive fixtures.
/// </summary>
public sealed class DaprInfrastructureBoundaryTests
{
    private static readonly Lazy<string> _repositoryRoot = new(DaprInfrastructureBoundaryEvaluator.FindRepositoryRoot);

    private static readonly Lazy<DaprBoundaryCatalogSnapshot> _liveCatalog = new(
        () => DaprInfrastructureBoundaryEvaluator.LoadBuildsCatalogSnapshot(_repositoryRoot.Value));

    /// <summary>
    /// Verifies that the production exception register satisfies strict schema, path-bound, and pin-equality rules.
    /// </summary>
    [Fact]
    public void ProductionExceptionRegisterPassesStrictSchemaAndPinEquality()
    {
        string root = _repositoryRoot.Value;
        string registerPath = Path.Combine(root, "docs", "architecture", "dapr-infrastructure-exceptions.yaml");

        IReadOnlyList<DaprBoundaryViolation> violations = DaprInfrastructureBoundaryEvaluator.ValidateExceptionRegister(
            registerPath,
            root,
            _liveCatalog.Value,
            allowSyntheticIds: false,
            out IReadOnlyList<DaprBoundaryExceptionEntry> entries);

        violations.ShouldBeEmpty(FormatViolations(violations));
        entries.Select(e => e.Id).ShouldBe(
            [
                "signalr-replica-distribution",
                "payload-production-key-operations",
                "postgresql-append-write-once-trigger",
            ],
            ignoreOrder: true);

        DaprBoundaryExceptionEntry signalR = entries.Single(e => e.Id == "signalr-replica-distribution");
        signalR.AllowedPackages["Microsoft.AspNetCore.SignalR.StackExchangeRedis"].ShouldBe("11.0.1");

        DaprBoundaryExceptionEntry azure = entries.Single(e => e.Id == "payload-production-key-operations");
        azure.AllowedPackages["Azure.Core"].ShouldBe("1.65.1");
        azure.AllowedPackages["Azure.Identity"].ShouldBe("1.21.0");
        azure.AllowedPackages["Azure.Security.KeyVault.Keys"].ShouldBe("4.11.0");
    }

    /// <summary>
    /// Verifies that the live inventory covers the closed 74-project universe, Builds gitlink, actor-state matrix,
    /// and runtime/source/configuration boundary with zero unexpected violations.
    /// </summary>
    [Fact]
    public void LiveInventoryPassesClosedUniverseBuildsGitlinkActorMatrixAndBoundaryScan()
    {
        string root = _repositoryRoot.Value;
        string registerPath = Path.Combine(root, "docs", "architecture", "dapr-infrastructure-exceptions.yaml");

        IReadOnlyList<DaprBoundaryViolation> registerViolations = DaprInfrastructureBoundaryEvaluator.ValidateExceptionRegister(
            registerPath,
            root,
            _liveCatalog.Value,
            allowSyntheticIds: false,
            out IReadOnlyList<DaprBoundaryExceptionEntry> exceptions);
        registerViolations.ShouldBeEmpty(FormatViolations(registerViolations));

        DaprBoundaryEvaluationReport report = DaprInfrastructureBoundaryEvaluator.ValidateLiveInventory(
            root,
            _liveCatalog.Value,
            exceptions);

        report.Violations.ShouldBeEmpty(FormatViolations(report.Violations));
        report.EvaluatedProjects.ShouldBe(74);
        report.EvaluatedOperations.ShouldBeGreaterThanOrEqualTo(18);
        report.EvaluatedActorMatrixEntries.ShouldBeGreaterThanOrEqualTo(9);
        report.EvaluatedExceptions.ShouldBe(3);
    }

    /// <summary>
    /// Verifies that a bound catalog version change in Hexalith.Builds fails the inventory guard until requalified (AD-34),
    /// while an unrelated central Builds gitlink bump with unchanged bound versions passes.
    /// </summary>
    [Fact]
    public void DriftedBoundVersionFailsInventoryValidation()
    {
        string root = _repositoryRoot.Value;
        string registerPath = Path.Combine(root, "docs", "architecture", "dapr-infrastructure-exceptions.yaml");

        _ = DaprInfrastructureBoundaryEvaluator.ValidateExceptionRegister(
            registerPath,
            root,
            _liveCatalog.Value,
            allowSyntheticIds: false,
            out IReadOnlyList<DaprBoundaryExceptionEntry> exceptions);

        DaprBoundaryCatalogSnapshot bumpedPinSameCatalog = _liveCatalog.Value with
        {
            BuildsGitlink = "0000000000000000000000000000000000000000",
        };

        DaprBoundaryEvaluationReport unchangedReport = DaprInfrastructureBoundaryEvaluator.ValidateLiveInventory(
            root,
            bumpedPinSameCatalog,
            exceptions);
        unchangedReport.Violations.ShouldBeEmpty(FormatViolations(unchangedReport.Violations));

        Dictionary<string, string> driftedProperties = new(_liveCatalog.Value.Properties, StringComparer.OrdinalIgnoreCase)
        {
            ["HexalithDaprRuntimeVersion"] = "1.99.0",
        };
        DaprBoundaryCatalogSnapshot driftedCatalog = _liveCatalog.Value with
        {
            Properties = driftedProperties,
        };

        DaprBoundaryEvaluationReport driftedReport = DaprInfrastructureBoundaryEvaluator.ValidateLiveInventory(
            root,
            driftedCatalog,
            exceptions);

        driftedReport.IsValid.ShouldBeFalse();
        driftedReport.Violations.ShouldContain(v => v.ReasonCode == "INVENTORY_BOUND_VERSION_DRIFT");
    }

    /// <summary>
    /// Verifies that strict evaluatedVersion == registerPin equality rejects catalog drift with no carve-out.
    /// </summary>
    [Fact]
    public void DriftedCatalogVersionFailsStrictExceptionPinEquality()
    {
        string root = _repositoryRoot.Value;
        string registerPath = Path.Combine(root, "docs", "architecture", "dapr-infrastructure-exceptions.yaml");

        Dictionary<string, string> driftedPackages = new(_liveCatalog.Value.PackageVersions, StringComparer.OrdinalIgnoreCase)
        {
            ["Microsoft.AspNetCore.SignalR.StackExchangeRedis"] = "11.0.0",
            ["Azure.Core"] = "1.66.0",
            ["Azure.Security.KeyVault.Keys"] = "4.10.2",
        };
        DaprBoundaryCatalogSnapshot driftedCatalog = _liveCatalog.Value with
        {
            PackageVersions = driftedPackages,
        };

        IReadOnlyList<DaprBoundaryViolation> violations = DaprInfrastructureBoundaryEvaluator.ValidateExceptionRegister(
            registerPath,
            root,
            driftedCatalog,
            allowSyntheticIds: false,
            out _);

        DaprBoundaryViolation[] mismatches = violations.Where(v => v.ReasonCode == "EXCEPTION_PACKAGE_PIN_MISMATCH").ToArray();
        mismatches.Length.ShouldBe(3);
        mismatches.ShouldContain(v => v.Detail.Contains("Microsoft.AspNetCore.SignalR.StackExchangeRedis==11.0.1", StringComparison.Ordinal));
        mismatches.ShouldContain(v => v.Detail.Contains("Azure.Core==1.65.1", StringComparison.Ordinal));
        mismatches.ShouldContain(v => v.Detail.Contains("Azure.Security.KeyVault.Keys==4.11.0", StringComparison.Ordinal));
    }

    /// <summary>
    /// Evaluates key boundary projects with real MSBuild in both Debug/source and Release/package modes
    /// to verify linked compile inputs, packability, and absence of provider/SDK leaks.
    /// </summary>
    /// <param name="configuration">The MSBuild configuration (<c>Debug</c> or <c>Release</c>).</param>
    /// <param name="useHexalithProjectReferences">Whether source project references are selected.</param>
    [Theory]
    [InlineData("Debug", true)]
    [InlineData("Release", false)]
    public void EvaluatedMsBuildGraphMatchesLinkedAndGeneratedBoundariesInBothModes(
        string configuration,
        bool useHexalithProjectReferences)
    {
        string root = _repositoryRoot.Value;
        string[] projectsToEvaluate =
        [
            "src/Hexalith.EventStore/Hexalith.EventStore.csproj",
            "src/Hexalith.EventStore.Gateway/Hexalith.EventStore.Gateway.csproj",
            "src/Hexalith.EventStore.Server/Hexalith.EventStore.Server.csproj",
            "src/Hexalith.EventStore.PayloadProtection.AzureKeyVault/Hexalith.EventStore.PayloadProtection.AzureKeyVault.csproj",
            "src/Hexalith.EventStore.AppHost/Hexalith.EventStore.AppHost.csproj",
            "samples/Hexalith.EventStore.Sample.Api/Hexalith.EventStore.Sample.Api.csproj",
            "tools/ProductionProfileBridge/ProductionProfileBridge.csproj",
        ];

        Dictionary<string, DaprBoundaryProjectEvaluation> results = new(StringComparer.Ordinal);
        object gate = new();

        _ = Parallel.ForEach(
            projectsToEvaluate,
            new ParallelOptions { MaxDegreeOfParallelism = PackagingMsBuildEvaluationCache.MaxParallelism },
            projectPath =>
            {
                DaprBoundaryProjectEvaluation eval = DaprInfrastructureBoundaryEvaluator.EvaluateProjectWithMsBuild(
                    root,
                    projectPath,
                    configuration,
                    useHexalithProjectReferences);
                lock (gate)
                {
                    results[projectPath] = eval;
                }
            });

        DaprBoundaryProjectEvaluation eventStoreHost = results["src/Hexalith.EventStore/Hexalith.EventStore.csproj"];
        eventStoreHost.IsPackable.ShouldBeFalse();
        eventStoreHost.ProjectReferences.ShouldNotContain("src/Hexalith.EventStore.Testing/Hexalith.EventStore.Testing.csproj");

        DaprBoundaryProjectEvaluation gateway = results["src/Hexalith.EventStore.Gateway/Hexalith.EventStore.Gateway.csproj"];
        gateway.IsPackable.ShouldBeTrue();
        gateway.LinkedCompileItems.Count.ShouldBeGreaterThanOrEqualTo(140);
        gateway.LinkedCompileItems.ShouldContain("src/Hexalith.EventStore/SignalRHub/SignalRServiceCollectionExtensions.cs");
        gateway.PackageReferences.ShouldNotContain("StackExchange.Redis");
        gateway.PackageReferences.ShouldNotContain("Npgsql");

        DaprBoundaryProjectEvaluation server = results["src/Hexalith.EventStore.Server/Hexalith.EventStore.Server.csproj"];
        server.IsPackable.ShouldBeTrue();
        server.LinkedCompileItems.Count.ShouldBeGreaterThanOrEqualTo(165);
        server.LinkedCompileItems.ShouldContain("src/Hexalith.EventStore.PayloadProtection/DaprCryptographyGrpcTransport.cs");
        server.PackageReferences.ShouldNotContain("Azure.Core");
        server.PackageReferences.ShouldNotContain("Azure.Identity");
        server.PackageReferences.ShouldNotContain("Azure.Security.KeyVault.Keys");
        server.PackageReferences.ShouldNotContain("Npgsql");

        DaprBoundaryProjectEvaluation azureCompanion = results["src/Hexalith.EventStore.PayloadProtection.AzureKeyVault/Hexalith.EventStore.PayloadProtection.AzureKeyVault.csproj"];
        azureCompanion.IsPackable.ShouldBeFalse();
        azureCompanion.PackageReferences.ShouldContain("Azure.Core");
        azureCompanion.PackageReferences.ShouldContain("Azure.Identity");
        azureCompanion.PackageReferences.ShouldContain("Azure.Security.KeyVault.Keys");

        DaprBoundaryProjectEvaluation appHost = results["src/Hexalith.EventStore.AppHost/Hexalith.EventStore.AppHost.csproj"];
        appHost.IsPackable.ShouldBeFalse();

        DaprBoundaryProjectEvaluation sampleApi = results["samples/Hexalith.EventStore.Sample.Api/Hexalith.EventStore.Sample.Api.csproj"];
        sampleApi.IsPackable.ShouldBeFalse();
        sampleApi.PackageReferences.ShouldNotContain(pkg =>
            pkg.StartsWith("Npgsql", StringComparison.OrdinalIgnoreCase)
            || pkg.StartsWith("StackExchange.Redis", StringComparison.OrdinalIgnoreCase)
            || pkg.StartsWith("Azure.", StringComparison.OrdinalIgnoreCase)
            || pkg.StartsWith("Confluent.Kafka", StringComparison.OrdinalIgnoreCase)
            || pkg.StartsWith("Aspire.Hosting.", StringComparison.OrdinalIgnoreCase));

        DaprBoundaryProjectEvaluation bridge = results["tools/ProductionProfileBridge/ProductionProfileBridge.csproj"];
        bridge.IsPackable.ShouldBeFalse();
        bridge.LinkedCompileItems.Count.ShouldBeGreaterThanOrEqualTo(35);
    }

    /// <summary>
    /// Verifies that the inventory YAML, exception register YAML, and boundary guide markdown agree on
    /// status, denominator, Builds gitlink, accepted exceptions, unresolved follow-ups, and static analysis limits.
    /// </summary>
    [Fact]
    public void CrossArtifactConsistencyHoldsAcrossInventoryRegisterAndBoundaryGuide()
    {
        IReadOnlyList<DaprBoundaryViolation> violations =
            DaprInfrastructureBoundaryEvaluator.ValidateCrossArtifactConsistency(_repositoryRoot.Value);

        violations.ShouldBeEmpty(FormatViolations(violations));
    }

    /// <summary>
    /// Verifies that every isolated AC4 negative fixture fails deterministically with its expected reason code.
    /// </summary>
    /// <param name="fixtureDirectoryName">The fixture folder name under <c>Packaging/Fixtures/DaprBoundary/</c>.</param>
    /// <param name="expectedReasonCode">The exact expected boundary violation reason code.</param>
    [Theory]
    [InlineData("neg-direct-db-driver", "PROHIBITED_DB_DRIVER")]
    [InlineData("neg-broker-cloud-sdk", "PROHIBITED_PROVIDER_SDK")]
    [InlineData("neg-transitive-provider", "PROHIBITED_TRANSITIVE_PROVIDER")]
    [InlineData("neg-transitive-exception-leak", "PROHIBITED_TRANSITIVE_PROVIDER")]
    [InlineData("neg-transitive-nuget-assets", "PROHIBITED_TRANSITIVE_PROVIDER")]
    [InlineData("neg-linked-runtime-source", "PROHIBITED_LINKED_RUNTIME_SOURCE")]
    [InlineData("neg-generated-host-provider", "PROHIBITED_GENERATED_HOST_PROVIDER")]
    [InlineData("neg-raw-provider-http", "PROHIBITED_RAW_PROVIDER_HTTP")]
    [InlineData("neg-app-provider-credentials", "PROHIBITED_PROVIDER_CREDENTIAL")]
    [InlineData("neg-test-to-runtime-leak", "PROHIBITED_TEST_TO_RUNTIME_LEAK")]
    [InlineData("neg-expanded-exception-path", "PROHIBITED_EXCEPTION_PATH_EXPANSION")]
    public void NegativeFixturesFailWithExpectedActionableReasonCodes(
        string fixtureDirectoryName,
        string expectedReasonCode)
    {
        string registerPath = Path.Combine(_repositoryRoot.Value, "docs", "architecture", "dapr-infrastructure-exceptions.yaml");
        _ = DaprInfrastructureBoundaryEvaluator.ValidateExceptionRegister(
            registerPath,
            _repositoryRoot.Value,
            _liveCatalog.Value,
            allowSyntheticIds: false,
            out IReadOnlyList<DaprBoundaryExceptionEntry> productionExceptions);

        string materializedRoot = MaterializeFixtureWorkspace(fixtureDirectoryName);
        try
        {
            IReadOnlyList<string> projects = DiscoverWorkspaceProjects(materializedRoot);
            projects.ShouldNotBeEmpty($"Fixture '{fixtureDirectoryName}' must contain at least one project.");

            IReadOnlyList<DaprBoundaryViolation> violations = DaprInfrastructureBoundaryEvaluator.ScanWorkspace(
                materializedRoot,
                projects,
                productionExceptions);

            violations.ShouldNotBeEmpty($"Negative fixture '{fixtureDirectoryName}' unexpectedly passed.");
            violations.ShouldContain(
                v => v.ReasonCode == expectedReasonCode,
                $"Expected reason code '{expectedReasonCode}' for fixture '{fixtureDirectoryName}', got:{Environment.NewLine}{FormatViolations(violations)}");
        }
        finally
        {
            CleanupDirectory(materializedRoot);
        }
    }

    /// <summary>
    /// Verifies that invalid exception register schema, broadened paths, pin drift, and invalidated triggers
    /// are rejected deterministically.
    /// </summary>
    /// <param name="yamlFileName">The fixture YAML file name under <c>neg-exception-schema-invalid/</c>.</param>
    /// <param name="allowSyntheticIds">Whether synthetic IDs are allowed for this case.</param>
    /// <param name="expectedReasonCode">The exact expected schema or trigger rejection code.</param>
    [Theory]
    [InlineData("exceptions-duplicate-id.yaml", true, "EXCEPTION_DUPLICATE_ID")]
    [InlineData("exceptions-duplicate-package.yaml", true, "EXCEPTION_DUPLICATE_PACKAGE")]
    [InlineData("exceptions-unknown-field.yaml", true, "EXCEPTION_UNKNOWN_FIELD")]
    [InlineData("exceptions-invalid-disposition.yaml", true, "EXCEPTION_INVALID_DISPOSITION")]
    [InlineData("exceptions-missing-owner-trigger.yaml", true, "EXCEPTION_MISSING_REQUIRED_FIELD")]
    [InlineData("exceptions-broadened-path.yaml", true, "EXCEPTION_BROADENED_PATH")]
    [InlineData("exceptions-pin-drift.yaml", true, "EXCEPTION_PACKAGE_PIN_MISMATCH")]
    [InlineData("exceptions-invalidated-trigger.yaml", true, "EXCEPTION_TRIGGER_INVALIDATED")]
    [InlineData("exceptions-unresolved-promoted.yaml", false, "EXCEPTION_SYNTHETIC_OR_UNRESOLVED_PROMOTION")]
    public void NegativeExceptionRegisterSchemaFixturesFailDeterministically(
        string yamlFileName,
        bool allowSyntheticIds,
        string expectedReasonCode)
    {
        // Materialize pos-valid-dapr so valid allowed_paths in schema fixtures resolve to an existing file on disk.
        string workspaceRoot = MaterializeFixtureWorkspace("pos-valid-dapr");
        try
        {
            string fixtureYaml = Path.Combine(
                GetFixtureSourceRoot(),
                "neg-exception-schema-invalid",
                yamlFileName);

            IReadOnlyList<DaprBoundaryViolation> violations = DaprInfrastructureBoundaryEvaluator.ValidateExceptionRegister(
                fixtureYaml,
                workspaceRoot,
                _liveCatalog.Value,
                allowSyntheticIds,
                out _);

            violations.ShouldNotBeEmpty($"Invalid exception fixture '{yamlFileName}' unexpectedly passed.");
            violations.ShouldContain(
                v => v.ReasonCode == expectedReasonCode,
                $"Expected reason code '{expectedReasonCode}' for '{yamlFileName}', got:{Environment.NewLine}{FormatViolations(violations)}");
        }
        finally
        {
            CleanupDirectory(workspaceRoot);
        }
    }

    /// <summary>
    /// Verifies that the positive-control valid Dapr fixture passes with zero violations.
    /// </summary>
    [Fact]
    public void PositiveControlValidDaprFixturePasses()
    {
        string workspaceRoot = MaterializeFixtureWorkspace("pos-valid-dapr");
        try
        {
            IReadOnlyList<string> projects = DiscoverWorkspaceProjects(workspaceRoot);
            IReadOnlyList<DaprBoundaryViolation> violations = DaprInfrastructureBoundaryEvaluator.ScanWorkspace(
                workspaceRoot,
                projects,
                []);

            violations.ShouldBeEmpty(FormatViolations(violations));
        }
        finally
        {
            CleanupDirectory(workspaceRoot);
        }
    }

    /// <summary>
    /// Verifies that bounded test tooling passes only when explicitly classified, proving no blanket <c>tests/</c> exemption.
    /// </summary>
    [Fact]
    public void PositiveControlBoundedToolingPassesOnlyWhenExplicitlyClassified()
    {
        string workspaceRoot = MaterializeFixtureWorkspace("pos-bounded-tooling");
        try
        {
            IReadOnlyList<string> projects = DiscoverWorkspaceProjects(workspaceRoot);

            // Without explicit tooling classification, even a tests/ project fails (no blanket tests/ allowlist).
            IReadOnlyList<DaprBoundaryViolation> unclassifiedViolations = DaprInfrastructureBoundaryEvaluator.ScanWorkspace(
                workspaceRoot,
                projects,
                []);
            unclassifiedViolations.ShouldContain(v => v.ReasonCode == "PROHIBITED_PROVIDER_SDK");

            // With explicit test-tooling-diagnostics AND explicit Redis tooling authorization, the bounded tool passes.
            HashSet<string> classified = projects.ToHashSet(StringComparer.OrdinalIgnoreCase);
            IReadOnlyList<DaprBoundaryViolation> toolingOnlyViolations = DaprInfrastructureBoundaryEvaluator.ScanWorkspace(
                workspaceRoot,
                projects,
                [],
                allowedToolingProjects: classified);
            toolingOnlyViolations.ShouldContain(v => v.ReasonCode == "PROHIBITED_PROVIDER_SDK");

            IReadOnlyList<DaprBoundaryViolation> classifiedViolations = DaprInfrastructureBoundaryEvaluator.ScanWorkspace(
                workspaceRoot,
                projects,
                [],
                allowedToolingProjects: classified,
                allowedRedisToolingProjects: classified);
            classifiedViolations.ShouldBeEmpty(FormatViolations(classifiedViolations));
        }
        finally
        {
            CleanupDirectory(workspaceRoot);
        }
    }

    /// <summary>
    /// Verifies that an isolated synthetic accepted exception passes only its exact fixture scope
    /// and is rejected from entering the production exception register.
    /// </summary>
    [Fact]
    public void PositiveControlSyntheticExceptionPassesInIsolationAndIsRejectedByProductionMode()
    {
        string workspaceRoot = MaterializeFixtureWorkspace("pos-synthetic-exception");
        try
        {
            string syntheticRegister = Path.Combine(workspaceRoot, "synthetic-exceptions.yaml");

            // Production mode (allowSyntheticIds: false) rejects synthetic exception IDs.
            IReadOnlyList<DaprBoundaryViolation> prodModeViolations = DaprInfrastructureBoundaryEvaluator.ValidateExceptionRegister(
                syntheticRegister,
                workspaceRoot,
                _liveCatalog.Value,
                allowSyntheticIds: false,
                out _);
            prodModeViolations.ShouldContain(v => v.ReasonCode == "EXCEPTION_SYNTHETIC_OR_UNRESOLVED_PROMOTION");

            // Isolated fixture mode (allowSyntheticIds: true) validates and authorizes only src/SyntheticAdapter/*.
            IReadOnlyList<DaprBoundaryViolation> fixtureSchemaViolations = DaprInfrastructureBoundaryEvaluator.ValidateExceptionRegister(
                syntheticRegister,
                workspaceRoot,
                _liveCatalog.Value,
                allowSyntheticIds: true,
                out IReadOnlyList<DaprBoundaryExceptionEntry> syntheticEntries);
            fixtureSchemaViolations.ShouldBeEmpty(FormatViolations(fixtureSchemaViolations));

            IReadOnlyList<string> projects = DiscoverWorkspaceProjects(workspaceRoot);
            IReadOnlyList<DaprBoundaryViolation> scanViolations = DaprInfrastructureBoundaryEvaluator.ScanWorkspace(
                workspaceRoot,
                projects,
                syntheticEntries);
            scanViolations.ShouldBeEmpty(FormatViolations(scanViolations));
        }
        finally
        {
            CleanupDirectory(workspaceRoot);
        }
    }

    /// <summary>
    /// Verifies that <c>Hexalith.EventStore.RestApi.Generators</c> and emitted <c>*.g.cs</c> files target
    /// <c>IEventStoreGatewayClient</c> and pass the full prohibited-provider and raw-endpoint source scanner.
    /// </summary>
    [Fact]
    public void GeneratedRestApiGeneratorEmitsGatewayClientWithoutProviderDependencies()
    {
        string root = _repositoryRoot.Value;
        string generatorDir = Path.Combine(root, "src", "Hexalith.EventStore.RestApi.Generators");
        string[] sourceFiles = Directory.GetFiles(generatorDir, "*.cs", SearchOption.AllDirectories)
            .Where(p => !p.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}", StringComparison.OrdinalIgnoreCase)
                && !p.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}", StringComparison.OrdinalIgnoreCase))
            .ToArray();

        sourceFiles.ShouldNotBeEmpty();
        bool referencesGatewayClient = false;
        List<DaprBoundaryViolation> violations = [];

        foreach (string file in sourceFiles)
        {
            string content = File.ReadAllText(file);
            if (content.Contains("IEventStoreGatewayClient", StringComparison.Ordinal))
            {
                referencesGatewayClient = true;
            }

            string relSource = Path.GetRelativePath(root, file).Replace('\\', '/');
            DaprInfrastructureBoundaryEvaluator.ScanSourceFile(
                "src/Hexalith.EventStore.RestApi.Generators/Hexalith.EventStore.RestApi.Generators.csproj",
                relSource,
                file,
                isLinked: false,
                isGeneratedHost: true,
                [],
                violations);
        }

        // Also scan any emitted RestApi.Generators *.g.cs files under Sample.Api and Sample.Api.GeneratedCodeQuality
        string[] sampleApiDirs =
        [
            Path.Combine(root, "samples", "Hexalith.EventStore.Sample.Api", "obj"),
            Path.Combine(root, "samples", "Hexalith.EventStore.Sample.Api.GeneratedCodeQuality", "obj"),
        ];
        foreach (string objDir in sampleApiDirs)
        {
            if (!Directory.Exists(objDir))
            {
                continue;
            }

            foreach (string generatedFile in Directory.EnumerateFiles(objDir, "*.g.cs", SearchOption.AllDirectories))
            {
                if (!generatedFile.Contains("Hexalith.EventStore.RestApi.Generators", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                string relGenerated = Path.GetRelativePath(root, generatedFile).Replace('\\', '/');
                DaprInfrastructureBoundaryEvaluator.ScanSourceFile(
                    "samples/Hexalith.EventStore.Sample.Api/Hexalith.EventStore.Sample.Api.csproj",
                    relGenerated,
                    generatedFile,
                    isLinked: false,
                    isGeneratedHost: true,
                    [],
                    violations);
            }
        }

        referencesGatewayClient.ShouldBeTrue("RestApi.Generators must emit controllers targeting IEventStoreGatewayClient.");
        violations.ShouldBeEmpty(FormatViolations(violations));
    }

    /// <summary>
    /// Verifies that <see cref="DaprInfrastructureBoundaryEvaluator.DiscoverConcreteSrcActorClasses"/> discovers
    /// all 20 concrete <c>src/</c> actor types including primary constructors with nested attribute parentheses
    /// (<c>IdentityActorRegistryActor</c>).
    /// </summary>
    [Fact]
    public void ConcreteSrcActorDiscoveryFindsAllTwentyActorsIncludingIdentityActorRegistryActor()
    {
        IReadOnlyList<string> discovered =
            DaprInfrastructureBoundaryEvaluator.DiscoverConcreteSrcActorClasses(_repositoryRoot.Value);

        discovered.Count.ShouldBe(20);
        discovered.ShouldContain("IdentityActorRegistryActor");
        discovered.ShouldContain("AggregateActor");
        discovered.ShouldContain("DeadLetterDrainActor");
        discovered.ShouldContain("ReminderActor");
    }

    /// <summary>
    /// Verifies that raw DB/provider endpoints inside <c>src/Hexalith.EventStore.Server/Actors/</c> (covered by
    /// <c>postgresql-append-write-once-trigger</c>) are still rejected and never blanket-skipped.
    /// </summary>
    [Fact]
    public void RawProviderEndpointInsidePostgresqlTriggerAllowedPathIsRejected()
    {
        string registerPath = Path.Combine(_repositoryRoot.Value, "docs", "architecture", "dapr-infrastructure-exceptions.yaml");
        _ = DaprInfrastructureBoundaryEvaluator.ValidateExceptionRegister(
            registerPath,
            _repositoryRoot.Value,
            _liveCatalog.Value,
            allowSyntheticIds: false,
            out IReadOnlyList<DaprBoundaryExceptionEntry> productionExceptions);

        string tempRoot = Path.Combine(Path.GetTempPath(), "hexalith-dapr-raw-actor-endpoint", Guid.NewGuid().ToString("N"));
        try
        {
            string fakeActorPath = Path.Combine(tempRoot, "src", "Hexalith.EventStore.Server", "Actors", "RogueDbActor.cs");
            Directory.CreateDirectory(Path.GetDirectoryName(fakeActorPath).ShouldNotBeNull());
            File.WriteAllText(
                fakeActorPath,
                """
                namespace Hexalith.EventStore.Server.Actors;

                internal sealed class RogueDbActor
                {
                    public static string Connection => "postgresql://db.internal:5432/eventstore";
                }
                """);

            List<DaprBoundaryViolation> violations = [];
            DaprInfrastructureBoundaryEvaluator.ScanSourceFile(
                "src/Hexalith.EventStore.Server/Hexalith.EventStore.Server.csproj",
                "src/Hexalith.EventStore.Server/Actors/RogueDbActor.cs",
                fakeActorPath,
                isLinked: false,
                isGeneratedHost: false,
                productionExceptions,
                violations);

            violations.ShouldContain(v => v.ReasonCode == "PROHIBITED_RAW_PROVIDER_HTTP");
        }
        finally
        {
            CleanupDirectory(tempRoot);
        }
    }

    /// <summary>
    /// Verifies that <c>global using</c>, aliased <c>using</c>, and fully-qualified prohibited provider references
    /// are detected deterministically.
    /// </summary>
    /// <param name="sourceSnippet">The C# source snippet containing a prohibited provider reference.</param>
    /// <param name="expectedReasonCode">The expected violation reason code.</param>
    [Theory]
    [InlineData("global using Npgsql;\nnamespace S; public sealed class A {}", "PROHIBITED_DB_DRIVER")]
    [InlineData("using Pg = Npgsql;\nnamespace S; public sealed class A {}", "PROHIBITED_DB_DRIVER")]
    [InlineData("namespace S; public sealed class A { public static string T() => nameof(Npgsql.NpgsqlConnection); }", "PROHIBITED_DB_DRIVER")]
    [InlineData("namespace S; public sealed class A { public static string T() => nameof(StackExchange.Redis.ConnectionMultiplexer); }", "PROHIBITED_EXCEPTION_PATH_EXPANSION")]
    public void SourceScannerDetectsGlobalAliasedAndFullyQualifiedProviderReferences(
        string sourceSnippet,
        string expectedReasonCode)
    {
        string registerPath = Path.Combine(_repositoryRoot.Value, "docs", "architecture", "dapr-infrastructure-exceptions.yaml");
        _ = DaprInfrastructureBoundaryEvaluator.ValidateExceptionRegister(
            registerPath,
            _repositoryRoot.Value,
            _liveCatalog.Value,
            allowSyntheticIds: false,
            out IReadOnlyList<DaprBoundaryExceptionEntry> productionExceptions);

        string tempRoot = Path.Combine(Path.GetTempPath(), "hexalith-dapr-qualified-refs", Guid.NewGuid().ToString("N"));
        try
        {
            string filePath = Path.Combine(tempRoot, "src", "SampleService", "Probe.cs");
            Directory.CreateDirectory(Path.GetDirectoryName(filePath).ShouldNotBeNull());
            File.WriteAllText(filePath, sourceSnippet);

            List<DaprBoundaryViolation> violations = [];
            DaprInfrastructureBoundaryEvaluator.ScanSourceFile(
                "src/SampleService/SampleService.csproj",
                "src/SampleService/Probe.cs",
                filePath,
                isLinked: false,
                isGeneratedHost: false,
                productionExceptions,
                violations);

            violations.ShouldContain(
                v => v.ReasonCode == expectedReasonCode,
                $"Expected '{expectedReasonCode}', got:{Environment.NewLine}{FormatViolations(violations)}");
        }
        finally
        {
            CleanupDirectory(tempRoot);
        }
    }

    /// <summary>
    /// Verifies that <see cref="DaprInfrastructureBoundaryEvaluator.DiscoverOutOfBandActorStateFiles"/> catches an
    /// unlisted raw HTTP actor-state writer in <c>src/</c>.
    /// </summary>
    [Fact]
    public void OutOfBandActorStateScannerDetectsUnlistedRawActorStateWriter()
    {
        string tempRoot = Path.Combine(Path.GetTempPath(), "hexalith-dapr-oob-actor", Guid.NewGuid().ToString("N"));
        try
        {
            string rogueWriter = Path.Combine(tempRoot, "src", "RogueService", "RogueActorStateWriter.cs");
            Directory.CreateDirectory(Path.GetDirectoryName(rogueWriter).ShouldNotBeNull());
            File.WriteAllText(
                rogueWriter,
                """
                namespace RogueService;

                internal sealed class RogueActorStateWriter
                {
                    public static string BuildUri(string actorId) => $"http://localhost:3500/v1.0/actors/AggregateActor/{actorId}/state";
                }
                """);

            IReadOnlyList<string> discovered = DaprInfrastructureBoundaryEvaluator.DiscoverOutOfBandActorStateFiles(tempRoot);
            discovered.ShouldContain("src/RogueService/RogueActorStateWriter.cs");
        }
        finally
        {
            CleanupDirectory(tempRoot);
        }
    }

    /// <summary>
    /// Verifies that appsettings scanning recurses into JSON arrays, scopes exception config keys strictly to authorized
    /// projects, and inspects nested secrets inside object-valued allowed keys.
    /// </summary>
    [Fact]
    public void AppSettingsScannerCatchesArrayCredentialsUnscopedAllowedKeysAndNestedObjectSecrets()
    {
        string registerPath = Path.Combine(_repositoryRoot.Value, "docs", "architecture", "dapr-infrastructure-exceptions.yaml");
        _ = DaprInfrastructureBoundaryEvaluator.ValidateExceptionRegister(
            registerPath,
            _repositoryRoot.Value,
            _liveCatalog.Value,
            allowSyntheticIds: false,
            out IReadOnlyList<DaprBoundaryExceptionEntry> productionExceptions);

        string tempRoot = Path.Combine(Path.GetTempPath(), "hexalith-dapr-appsettings-edge", Guid.NewGuid().ToString("N"));
        try
        {
            string projDir = Path.Combine(tempRoot, "src", "Hexalith.EventStore.PayloadProtection.AzureKeyVault");
            Directory.CreateDirectory(projDir);
            File.WriteAllText(
                Path.Combine(projDir, "Hexalith.EventStore.PayloadProtection.AzureKeyVault.csproj"),
                "<Project Sdk=\"Microsoft.NET.Sdk\"><PropertyGroup><TargetFramework>net11.0</TargetFramework></PropertyGroup></Project>");
            string fixturePassword = Guid.NewGuid().ToString("N");
            File.WriteAllText(
                Path.Combine(projDir, "appsettings.json"),
                System.Text.Json.JsonSerializer.Serialize(new
                {
                    EventStore = new
                    {
                        PayloadProtection = new { AzureKeyVault = new { ClientSecret = $"Password={fixturePassword}" } },
                        SignalR = new { BackplaneRedisConnectionString = "redis://unscoped-host:6379" },
                    },
                    Endpoints = new[] { "https://safe.example.com", $"postgres://user:{fixturePassword}@db.internal:5432/events" },
                }));

            IReadOnlyList<DaprBoundaryViolation> violations = DaprInfrastructureBoundaryEvaluator.ScanWorkspace(
                tempRoot,
                ["src/Hexalith.EventStore.PayloadProtection.AzureKeyVault/Hexalith.EventStore.PayloadProtection.AzureKeyVault.csproj"],
                productionExceptions);

            violations.Count(v => v.ReasonCode == "PROHIBITED_PROVIDER_CREDENTIAL").ShouldBeGreaterThanOrEqualTo(3);
            violations.ShouldContain(v => v.Detail.Contains("AzureKeyVault:ClientSecret", StringComparison.Ordinal));
            violations.ShouldContain(v => v.Detail.Contains("BackplaneRedisConnectionString", StringComparison.Ordinal));
            violations.ShouldContain(v => v.Detail.Contains("Endpoints[1]", StringComparison.Ordinal));
        }
        finally
        {
            CleanupDirectory(tempRoot);
        }
    }

    private static string GetFixtureSourceRoot()
        => Path.Combine(
            _repositoryRoot.Value,
            "tests",
            "Hexalith.EventStore.Contracts.Tests",
            "Packaging",
            "Fixtures",
            "DaprBoundary");

    private static string MaterializeFixtureWorkspace(string fixtureDirectoryName)
    {
        string sourceDir = Path.Combine(GetFixtureSourceRoot(), fixtureDirectoryName);
        Directory.Exists(sourceDir).ShouldBeTrue($"Fixture directory does not exist: {sourceDir}");

        string tempRoot = Path.Combine(
            Path.GetTempPath(),
            "hexalith-dapr-boundary-fixture",
            fixtureDirectoryName,
            Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tempRoot);

        foreach (string sourceFile in Directory.EnumerateFiles(sourceDir, "*", SearchOption.AllDirectories))
        {
            string rel = Path.GetRelativePath(sourceDir, sourceFile);
            if (rel.EndsWith(".fixture", StringComparison.OrdinalIgnoreCase))
            {
                rel = rel[..^".fixture".Length];
            }

            rel = rel
                .Replace($"{Path.DirectorySeparatorChar}obj-fixture{Path.DirectorySeparatorChar}", $"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}", StringComparison.OrdinalIgnoreCase)
                .Replace("/obj-fixture/", "/obj/", StringComparison.OrdinalIgnoreCase);

            string destination = Path.Combine(tempRoot, rel);
            Directory.CreateDirectory(Path.GetDirectoryName(destination).ShouldNotBeNull());
            File.Copy(sourceFile, destination, overwrite: true);
        }

        return tempRoot;
    }

    private static IReadOnlyList<string> DiscoverWorkspaceProjects(string workspaceRoot)
        => Directory.EnumerateFiles(workspaceRoot, "*.csproj", SearchOption.AllDirectories)
            .Select(file => Path.GetRelativePath(workspaceRoot, file).Replace('\\', '/'))
            .OrderBy(p => p, StringComparer.Ordinal)
            .ToArray();

    private static void CleanupDirectory(string path)
    {
        if (Directory.Exists(path))
        {
            Directory.Delete(path, recursive: true);
        }
    }

    private static string FormatViolations(IReadOnlyList<DaprBoundaryViolation> violations)
        => string.Join(
            Environment.NewLine,
            violations.Select(v => $"[{v.ReasonCode}] {v.Path}: {v.Detail}"));
}
