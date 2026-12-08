using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace Hexalith.EventStore.IntegrationTests.ContractTests;

/// <summary>
/// Owns a disposable two-host, two-sidecar fixture for callback retirement and independent state-store and SignalR proofs.
/// The component files are test-only and do not change the shipped AppHost or deployment profile.
/// </summary>
public sealed class SignalRDaprDistributionFixture : IAsyncDisposable
{
    private readonly string _componentsPath;

    private SignalRDaprDistributionFixture(string repositoryRoot)
    {
        RepositoryRoot = repositoryRoot;
        _componentsPath = Path.Combine(Path.GetTempPath(), $"eventstore-2-13-{Guid.NewGuid():N}");
        First = new SignalRDaprDistributionNode("first");
        Second = new SignalRDaprDistributionNode("second");
        Directory.CreateDirectory(_componentsPath);
    }

    /// <summary>Gets the repository root containing the product host binary.</summary>
    public string RepositoryRoot { get; }

    /// <summary>Gets the first product host and sidecar.</summary>
    public SignalRDaprDistributionNode First { get; }

    /// <summary>Gets the second product host and sidecar.</summary>
    public SignalRDaprDistributionNode Second { get; }

    /// <summary>Starts both real host/sidecar pairs with the same app identity.</summary>
    /// <param name="topics">Exact stale subscription topics, or an empty list for a state-only fixture.</param>
    /// <param name="cancellationToken">The startup cancellation token.</param>
    /// <param name="stateStorePort">The optional isolated network route for state-store calls.</param>
    /// <returns>The owned host and sidecar pairs.</returns>
    public static async Task<SignalRDaprDistributionFixture> StartAsync(
        IReadOnlyList<string> topics,
        CancellationToken cancellationToken,
        int? stateStorePort = null)
    {
        ArgumentNullException.ThrowIfNull(topics);
        int redisPort = SignalRDaprDistributionNode.ReadLoopbackPort("EVENTSTORE_TEST_REDIS_PORT", 6379);

        string root = FindRepositoryRoot();
        var fixture = new SignalRDaprDistributionFixture(root);
        try
        {
            await fixture.WriteComponentsAsync(topics, stateStorePort ?? redisPort, redisPort, cancellationToken).ConfigureAwait(false);
            await fixture.First.StartAsync(
                root, fixture._componentsPath, cancellationToken).ConfigureAwait(false);
            await fixture.Second.StartAsync(
                root, fixture._componentsPath, cancellationToken).ConfigureAwait(false);
            if (fixture.First.ApplicationProcessId == fixture.Second.ApplicationProcessId
                || fixture.First.SidecarProcessId == fixture.Second.SidecarProcessId)
            {
                throw new InvalidOperationException("The fixture requires two independent host and sidecar processes.");
            }

            return fixture;
        }
        catch
        {
            await fixture.DisposeAsync().ConfigureAwait(false);
            throw;
        }
    }

    /// <summary>Starts the previously stopped second replica with its original sidecar configuration.</summary>
    internal Task StartSecondAsync(CancellationToken cancellationToken) => Second.StartAsync(RepositoryRoot, _componentsPath, cancellationToken);

    /// <summary>Retains exact component bytes, redacted process logs, and source/binary identities when requested.</summary>
    /// <param name="scenario">The scenario or failure-diagnostic label.</param>
    /// <param name="startedUtc">The UTC start of the observed scenario.</param>
    /// <param name="observations">The bounded, credential-free observations to retain.</param>
    /// <param name="cancellationToken">The cancellation token bounding evidence capture.</param>
    /// <param name="scenarioAssertionsPassed">Whether assertions passed; false labels diagnostics without a passing verdict.</param>
    public async Task CaptureEvidenceAsync(
        string scenario,
        DateTimeOffset startedUtc,
        object observations,
        CancellationToken cancellationToken,
        bool scenarioAssertionsPassed = true)
    {
        string? destination = Environment.GetEnvironmentVariable("HEXALITH_STORY_2_13_EVIDENCE_DIRECTORY");
        if (string.IsNullOrWhiteSpace(destination))
        {
            return;
        }

        string directory = Path.Combine(
            Path.GetFullPath(destination, RepositoryRoot),
            $"{scenario}-{startedUtc:yyyyMMddTHHmmssfffffffZ}-{Guid.NewGuid():N}");
        Directory.CreateDirectory(directory);
        foreach (string component in Directory.GetFiles(_componentsPath, "*.yaml").Order(StringComparer.Ordinal))
        {
            File.Copy(component, Path.Combine(directory, Path.GetFileName(component)), overwrite: false);
        }

        await File.WriteAllTextAsync(Path.Combine(directory, "first.log"), First.SnapshotRedactedLogs(), cancellationToken).ConfigureAwait(false);
        await File.WriteAllTextAsync(Path.Combine(directory, "second.log"), Second.SnapshotRedactedLogs(), cancellationToken).ConfigureAwait(false);
        foreach (SignalRDaprDistributionNode node in new[] { First, Second })
        {
            JsonElement metadata = await node.GetRuntimeMetadataAsync(cancellationToken).ConfigureAwait(false);
            await File.WriteAllTextAsync(
                Path.Combine(directory, $"{node.Name}-sidecar.json"),
                JsonSerializer.Serialize(metadata, new JsonSerializerOptions { WriteIndented = true }) + "\n",
                cancellationToken).ConfigureAwait(false);
        }
        string[] sources = [
            "tests/Hexalith.EventStore.IntegrationTests/ContractTests/SignalRDaprDistributionFixture.cs",
            "tests/Hexalith.EventStore.IntegrationTests/ContractTests/SignalRDaprDistributionNode.cs",
            "tests/Hexalith.EventStore.IntegrationTests/ContractTests/SignalRDaprNetworkFaultProxy.cs",
            "tests/Hexalith.EventStore.IntegrationTests/ContractTests/SignalRDaprDistributionRuntimeProofTests.cs",
            "tests/Hexalith.EventStore.IntegrationTests/ContractTests/SignalRDaprProjectionDispatchProofTests.cs",
            "src/Hexalith.EventStore/Controllers/ProjectionNotificationController.cs",
            "src/Hexalith.EventStore/Extensions/ProjectionNotificationEndpointExtensions.cs",
            "src/Hexalith.EventStore/Authentication/ProjectionNotificationProvenanceVerifier.cs",
            "src/Hexalith.EventStore/Validation/ProjectionChangedNotificationValidator.cs",
            "src/Hexalith.EventStore/SignalRHub/ProjectionChangedHub.cs",
            "src/Hexalith.EventStore/SignalRHub/SignalROptions.cs",
            "src/Hexalith.EventStore/SignalRHub/ValidateSignalROptions.cs",
            "src/Hexalith.EventStore/SignalRHub/SignalRServiceCollectionExtensions.cs",
            "src/Hexalith.EventStore/SignalRHub/SignalRRuntimeProofEndpoints.cs",
            "src/Hexalith.EventStore/SignalRHub/SignalRRuntimeProofIdentity.cs",
            "src/Hexalith.EventStore/SignalRHub/SignalRRuntimeProofBroadcastRequest.cs",
            "src/Hexalith.EventStore/SignalRHub/SignalRRuntimeProofBroadcastResult.cs",
            "src/Hexalith.EventStore/SignalRHub/SignalRProjectionChangedBroadcaster.cs",
            "src/Hexalith.EventStore.Server/Projections/DaprProjectionChangeNotifier.cs",
            "src/Hexalith.EventStore.Server/Actors/ETagActor.cs",
            "src/Hexalith.EventStore.Server/Actors/IETagActor.cs",
            "src/Hexalith.EventStore.Contracts/Projections/ProjectionResponse.cs",
            "src/Hexalith.EventStore.Server/Actors/ProjectionState.cs",
            "src/Hexalith.EventStore.Server/Actors/EventReplayProjectionActor.cs",
            "src/Hexalith.EventStore.Server/Actors/EventReplayProjectionActor.Notifications.cs",
            "src/Hexalith.EventStore.Server/Actors/EventReplayProjectionActor.ReplayPublication.cs",
            "src/Hexalith.EventStore.Server/Projections/ProjectionUpdateOrchestrator.cs",
            "src/Hexalith.EventStore.Server/Projections/ProjectionUpdateOrchestrator.LegacyReplay.cs",
            "samples/Hexalith.EventStore.Sample/Counter/Projections/CounterProjectionHandler.cs",
            "tests/Hexalith.EventStore.Contracts.Tests/Projections/ProjectionDispatchContractTests.cs",
            "tests/Hexalith.EventStore.Server.Tests/Actors/ProjectionStateTests.cs",
            "tests/Hexalith.EventStore.Server.Tests/Actors/LegacyProjectionState.cs",
            "tests/Hexalith.EventStore.Server.Tests/Actors/EventReplayProjectionActorTests.Notifications.cs",
            "tests/Hexalith.EventStore.Sample.Tests/Counter/Projections/CounterProjectionHandlerTests.cs",
            "src/Hexalith.EventStore.Contracts/Projections/ProjectionChangedMetadataLimits.cs",
            "src/Hexalith.EventStore.Server/Configuration/ProjectionChangeNotifierOptions.cs",
            "src/Hexalith.EventStore.Server/Configuration/ValidateProjectionChangeNotifierOptions.cs",
            "src/Hexalith.EventStore.Server/Configuration/ProjectionChangeTransport.cs",
            "src/Hexalith.EventStore/Hexalith.EventStore.csproj",
            "src/Hexalith.EventStore.Gateway/Hexalith.EventStore.Gateway.csproj",
            "src/Hexalith.EventStore.AppHost/Program.cs",
            "src/Hexalith.EventStore.AppHost/DaprComponents/pubsub.yaml",
            "src/Hexalith.EventStore/Controllers/RetiredProjectionNotificationAttribute.cs",
            "_bmad-output/implementation-artifacts/spec-2-13-dapr-notification-distribution-qualification.md",
            "_bmad-output/implementation-artifacts/2-13-dapr-notification-distribution-qualification.md",
            "_bmad-output/planning-artifacts/architecture.md",
            "references/Hexalith.Builds/Props/Directory.Packages.props",
        ];
        string configuration = Assembly.GetExecutingAssembly()
            .GetCustomAttribute<AssemblyConfigurationAttribute>()?.Configuration ?? "Debug";
        string[] binaries = [
            $"src/Hexalith.EventStore/bin/{configuration}/net11.0/Hexalith.EventStore.dll",
            $"src/Hexalith.EventStore/bin/{configuration}/net11.0/Hexalith.EventStore.Gateway.dll",
            $"src/Hexalith.EventStore/bin/{configuration}/net11.0/Hexalith.EventStore.Server.dll",
            $"src/Hexalith.EventStore/bin/{configuration}/net11.0/Dapr.Actors.dll",
            $"src/Hexalith.EventStore/bin/{configuration}/net11.0/Dapr.Actors.AspNetCore.dll",
            $"src/Hexalith.EventStore/bin/{configuration}/net11.0/Dapr.Client.dll",
            $"src/Hexalith.EventStore/bin/{configuration}/net11.0/Hexalith.EventStore.deps.json",
            $"tests/Hexalith.EventStore.IntegrationTests/bin/{configuration}/net11.0/Hexalith.EventStore.IntegrationTests.dll",
        ];
        Dictionary<string, string> retainedSourcePaths = sources.ToDictionary(
            path => path,
            path => "sources/" + (Path.GetExtension(path) is ".props" or ".targets" or ".csproj" or ".slnx"
                ? path + ".source" : path),
            StringComparer.Ordinal);
        foreach (string source in sources)
        {
            string retained = Path.Combine(directory, retainedSourcePaths[source]);
            Directory.CreateDirectory(Path.GetDirectoryName(retained)!);
            File.Copy(Path.Combine(RepositoryRoot, source), retained, overwrite: false);
        }

        var manifest = new
        {
            SchemaVersion = 1,
            Scenario = scenario,
            StartedUtc = startedUtc,
            CompletedUtc = DateTimeOffset.UtcNow,
            Result = scenarioAssertionsPassed ? "passed-scenario-assertions-only" : "failed-scenario-diagnostics-only",
            Runtime = Environment.Version.ToString(),
            AppId = "eventstore",
            FirstSidecarExecutablePath = First.SidecarExecutablePath,
            FirstSidecarExecutableSha256 = First.SidecarExecutableSha256,
            SecondSidecarExecutablePath = Second.SidecarExecutablePath,
            SecondSidecarExecutableSha256 = Second.SidecarExecutableSha256,
            FirstHostProcessId = First.ApplicationProcessId,
            SecondHostProcessId = Second.ApplicationProcessId,
            FirstSidecarProcessId = First.SidecarProcessId,
            SecondSidecarProcessId = Second.SidecarProcessId,
            FirstHostPort = First.AppPort,
            SecondHostPort = Second.AppPort,
            FirstSidecarHttpPort = First.DaprHttpPort,
            FirstSidecarGrpcPort = First.DaprGrpcPort,
            FirstSidecarInternalGrpcPort = First.DaprInternalGrpcPort,
            SecondSidecarHttpPort = Second.DaprHttpPort,
            SecondSidecarGrpcPort = Second.DaprGrpcPort,
            SecondSidecarInternalGrpcPort = Second.DaprInternalGrpcPort,
            Sources = sources.ToDictionary(path => path, path => HashFile(Path.Combine(RepositoryRoot, path)), StringComparer.Ordinal),
            RetainedSourcePaths = retainedSourcePaths,
            Binaries = binaries.ToDictionary(path => path, path => HashFile(Path.Combine(RepositoryRoot, path)), StringComparer.Ordinal),
            Artifacts = Directory.GetFiles(directory, "*", SearchOption.AllDirectories).Order(StringComparer.Ordinal)
                .ToDictionary(path => Path.GetRelativePath(directory, path).Replace(Path.DirectorySeparatorChar, '/'), HashFile, StringComparer.Ordinal),
            Observations = observations,
        };
        await File.WriteAllTextAsync(
            Path.Combine(directory, "manifest.json"),
            JsonSerializer.Serialize(manifest, new JsonSerializerOptions { WriteIndented = true }) + "\n",
            cancellationToken).ConfigureAwait(false);
    }

    /// <inheritdoc/>
    public async ValueTask DisposeAsync()
    {
        await Second.DisposeAsync().ConfigureAwait(false);
        await First.DisposeAsync().ConfigureAwait(false);
        try
        {
            Directory.Delete(_componentsPath, recursive: true);
        }
        catch (DirectoryNotFoundException)
        {
        }
    }

    private async Task WriteComponentsAsync(IReadOnlyList<string> topics, int stateStorePort, int redisPort, CancellationToken cancellationToken)
    {
        string state = $"""
            apiVersion: dapr.io/v1alpha1
            kind: Component
            metadata:
              name: statestore
            spec:
              type: state.redis
              version: v1
              metadata:
                - name: redisHost
                  value: "127.0.0.1:{stateStorePort}"
                - name: redisPassword
                  value: ""
                - name: actorStateStore
                  value: "true"
                - name: keyPrefix
                  value: "none"
            scopes:
              - eventstore
            """;
        await File.WriteAllTextAsync(Path.Combine(_componentsPath, "statestore.yaml"), state + "\n", Encoding.UTF8, cancellationToken).ConfigureAwait(false);
        if (topics.Count == 0)
        {
            return;
        }

        string pubsub = $$"""
            apiVersion: dapr.io/v1alpha1
            kind: Component
            metadata:
              name: pubsub
            spec:
              type: pubsub.redis
              version: v1
              metadata:
                - name: redisHost
                  value: "127.0.0.1:{{redisPort}}"
                - name: redisPassword
                  value: ""
                - name: consumerID
                  value: "{uuid}"
            scopes:
              - eventstore
            """;
        await File.WriteAllTextAsync(Path.Combine(_componentsPath, "pubsub.yaml"), pubsub + "\n", Encoding.UTF8, cancellationToken).ConfigureAwait(false);
        for (int index = 0; index < topics.Count; index++)
        {
            await WriteSubscriptionAsync(topics[index], index, cancellationToken).ConfigureAwait(false);
        }
    }

    private async Task WriteSubscriptionAsync(string topic, int index, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(topic) || topic.Contains('"') || topic.Contains('\n') || topic.Contains('\r'))
        {
            throw new ArgumentException("Topics must be nonempty YAML-safe exact names.", nameof(topic));
        }

        string subscription = $"""
                apiVersion: dapr.io/v2alpha1
                kind: Subscription
                metadata:
                  name: legacy-projection-subscription-{index}
                spec:
                  pubsubname: pubsub
                  topic: "{topic}"
                  routes:
                    default: /projections/changed
                scopes:
                  - eventstore
                """;
        await File.WriteAllTextAsync(
            Path.Combine(_componentsPath, $"subscription-{index}.yaml"),
            subscription + "\n", Encoding.UTF8, cancellationToken).ConfigureAwait(false);
    }

    private static string FindRepositoryRoot()
    {
        DirectoryInfo? directory = new(AppContext.BaseDirectory);
        while (directory is not null)
        {
            if (File.Exists(Path.Combine(directory.FullName, "Hexalith.EventStore.slnx")))
            {
                return directory.FullName;
            }

            directory = directory.Parent;
        }

        throw new InvalidOperationException("EventStore repository root was not found.");
    }

    private static string HashFile(string path)
        => Convert.ToHexStringLower(SHA256.HashData(File.ReadAllBytes(path)));
}
