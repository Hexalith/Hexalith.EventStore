using global::Aspire.Hosting;
using global::Aspire.Hosting.ApplicationModel;
using global::Aspire.Hosting.Testing;

using Hexalith.EventStore.AppHost;
using Hexalith.EventStore.Contracts.Routing;
using Hexalith.EventStore.IntegrationTests.Helpers;
using Hexalith.EventStore.IntegrationTests.Security;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

using StackExchange.Redis;

namespace Hexalith.EventStore.IntegrationTests.Fixtures;

public sealed class AspirePubSubProofTestFixture : IAsyncLifetime {
    internal const string LiveTopic = "tenant-a.counter.events";
    internal const string SubscriberRoute = "/events/tenant-a-counter-events";
    internal const string NoEffectCorrelationPrefix = "subscriber-proof-no-effect-";
    private const string AuthHeaderName = "dapr-api-token";
    private static readonly TimeSpan s_sampleInvocationReadinessTimeout = TimeSpan.FromSeconds(90);

    private readonly PrivateAuthenticationInfrastructure _infrastructure = new();
    private ProjectionDeliveryWriterProtocolTestLease? _writerProtocolLease;

    private DistributedApplication? _app;
    private IDistributedApplicationTestingBuilder? _builder;
    private HttpClient? _eventStoreClient;
    private HttpClient? _subscriberClient;
    private IConnectionMultiplexer? _redis;
    private LocalAuthenticationTestInvocation? _localAuthenticationTestInvocation;

    private readonly Dictionary<string, string?> _envSnapshot = new(StringComparer.Ordinal);

    public HttpClient EventStoreClient => _eventStoreClient ?? throw new InvalidOperationException(
        "Test infrastructure not initialized. Ensure InitializeAsync has completed.");

    /// <summary>Creates a client transport that validates the fixture gateway's certificate and hostname.</summary>
    internal HttpMessageHandler CreateGatewayTransportHandler() => _infrastructure.CreateTransportHandler();

    public HttpClient SubscriberClient => _subscriberClient ?? throw new InvalidOperationException(
        "Test subscriber not initialized. Ensure InitializeAsync has completed.");

    public Uri EventStoreSidecarEndpoint => (_app ?? throw new InvalidOperationException("Test infrastructure was not initialized."))
        .GetEndpoint("eventstore-dapr-cli", "http");

    internal Uri OperationsSidecarEndpoint => (_app ?? throw new InvalidOperationException("Test infrastructure was not initialized."))
        .GetEndpoint(PrivateAuthenticationInfrastructure.ProofOperations + "-dapr-cli", "http");

    /// <summary>Resolves the application or sidecar HTTP listener allocated by the private AppHost.</summary>
    internal Uri GetHttpEndpoint(string resource) => (_app ?? throw new InvalidOperationException("Test infrastructure was not initialized."))
        .GetEndpoint(resource, "http");

    public IDatabase RedisDatabase => (_redis ?? throw new InvalidOperationException(
        "Redis multiplexer not initialized. Ensure InitializeAsync has completed.")).GetDatabase();

    public string FaultFilePath { get; } = Path.Combine(
        Path.GetTempPath(),
        $"hexalith-r4a5-pubsub-fault-{Guid.NewGuid():N}.flag");

    public string SubscriberAuthSecret { get; } = Guid.NewGuid().ToString("N");

    public string AggregateActorTypeName { get; } = $"AggregateActorIntegration{Guid.NewGuid():N}";

    public async Task RestartSubscriberAsync(CancellationToken cancellationToken)
    {
        const string subscriber = "eventstore-test-subscriber";
        await SetResourceRunningAsync(subscriber, running: false, cancellationToken).ConfigureAwait(false);
        await SetResourceRunningAsync(subscriber, running: true, cancellationToken).ConfigureAwait(false);
    }

    internal Task SetOperationsRunningAsync(bool running, CancellationToken cancellationToken)
        => SetResourceRunningAsync(PrivateAuthenticationInfrastructure.ProofOperations, running, cancellationToken);

    internal RouteCatalogGenerationReadback ReadCommittedCatalog() => _infrastructure.ReadCommittedGateway();

    private async Task SetResourceRunningAsync(string resourceName, bool running, CancellationToken cancellationToken)
    {
        DistributedApplication app = _app ?? throw new InvalidOperationException("Test infrastructure was not initialized.");
        ExecuteCommandResult result = await app.ResourceCommands.ExecuteCommandAsync(resourceName,
            running ? KnownResourceCommands.StartCommand : KnownResourceCommands.StopCommand, cancellationToken).ConfigureAwait(false);
        if (!result.Success)
        {
            throw new InvalidOperationException($"The private {resourceName} resource lifecycle command failed.");
        }

        if (running)
            _ = await app.ResourceNotifications.WaitForResourceHealthyAsync(resourceName, cancellationToken).ConfigureAwait(false);
        else
            _ = await app.ResourceNotifications.WaitForResourceAsync(resourceName, KnownResourceStates.TerminalStates, cancellationToken).ConfigureAwait(false);
    }

    public async ValueTask InitializeAsync() {
        SnapshotAndSet("EnableKeycloak", "false");
        _localAuthenticationTestInvocation = LocalAuthenticationCredentials.RegisterTestInvocation(
            TestJwtTokenGenerator.SigningKey);
        _localAuthenticationTestInvocation.Activate();
        SnapshotAndSet("ASPNETCORE_ENVIRONMENT", "Development");
        SnapshotAndSet("DOTNET_ENVIRONMENT", "Development");
        SnapshotAndSet("EventStore__Actors__AggregateActorTypeName", AggregateActorTypeName);
        SnapshotAndSet("EnablePubSubTestSubscriber", "true");
        SnapshotAndSet("EVENTSTORE_TEST_SUBSCRIBER_TOPIC", LiveTopic);
        SnapshotAndSet("EVENTSTORE_TEST_SUBSCRIBER_AUTH_SECRET", SubscriberAuthSecret);
        SnapshotAndSet("EventStore__Publisher__TestPublishFaultFilePath", FaultFilePath);
        SnapshotAndSet("EventStore__Publisher__TestPublishFaultCorrelationIdPrefix", null);
        SnapshotAndSet("EventStore__Drain__InitialDrainDelay", "00:00:01");
        SnapshotAndSet("EventStore__Drain__DrainPeriod", "00:00:01");
        SnapshotAndSet("EventStore__Drain__MaxDrainPeriod", "00:00:05");
        SnapshotAndSet("EventStore__Drain__MaxDrainAttempts", "50");

        // Clear any leftover fault file from a previous crashed run before launching the AppHost
        // so EventStore does not see a ghost fault on first publish.
        TryDeleteFaultFile();

        try {
            using var cts = new CancellationTokenSource(TimeSpan.FromMinutes(3));
            await _infrastructure.StartAsync(cts.Token).ConfigureAwait(false);
            _writerProtocolLease = new ProjectionDeliveryWriterProtocolTestLease(_infrastructure.RedisEndpoint);

            _builder = await DistributedApplicationTestingBuilder
                .CreateAsync<Projects.Hexalith_EventStore_AppHost>()
                .ConfigureAwait(false);
            _infrastructure.Configure(_builder, includePubSubSubscriber: true);

            _ = _builder.Services.AddLogging(logging => {
                _ = logging.SetMinimumLevel(LogLevel.Debug);
                _ = logging.AddFilter(_builder.Environment.ApplicationName, LogLevel.Debug);
                _ = logging.AddFilter("Aspire.", LogLevel.Warning);
            });

            _ = _builder.Services.ConfigureHttpClientDefaults(clientBuilder => _ = clientBuilder.AddStandardResilienceHandler(options => {
                options.AttemptTimeout.Timeout = TimeSpan.FromSeconds(60);
                options.TotalRequestTimeout.Timeout = TimeSpan.FromSeconds(180);
                options.CircuitBreaker.SamplingDuration = TimeSpan.FromSeconds(120);
            }));

            _app = await _builder.BuildAsync().ConfigureAwait(false);
            await _app.StartAsync(cts.Token).ConfigureAwait(false);

            _eventStoreClient = _infrastructure.CreateClient(_app.GetEndpoint("eventstore", "https"));
            _eventStoreClient.Timeout = TimeSpan.FromSeconds(60);
            string sourceCommit = await ProjectionDeliveryWriterProtocolTestLease
                .ReadExactSourceCommitAsync(cts.Token)
                .ConfigureAwait(false);
            string administratorToken = TestJwtTokenGenerator.GenerateToken(
                subject: "fixture-admin",
                globalAdministrator: true);
            await _writerProtocolLease.ActivateAsync(
                _eventStoreClient,
                administratorToken,
                sourceCommit,
                "disposable-aspire-pubsub-proof-fixture-backup",
                cts.Token).ConfigureAwait(false);

            _ = await _app.ResourceNotifications
                .WaitForResourceHealthyAsync("eventstore", cts.Token)
                .WaitAsync(TimeSpan.FromMinutes(3), cts.Token)
                .ConfigureAwait(false);

            _ = await _app.ResourceNotifications
                .WaitForResourceHealthyAsync("sample", cts.Token)
                .WaitAsync(TimeSpan.FromMinutes(3), cts.Token)
                .ConfigureAwait(false);

            _ = await _app.ResourceNotifications
                .WaitForResourceHealthyAsync("eventstore-test-subscriber", cts.Token)
                .WaitAsync(TimeSpan.FromMinutes(3), cts.Token)
                .ConfigureAwait(false);

            _ = await _app.ResourceNotifications
                .WaitForResourceHealthyAsync(PrivateAuthenticationInfrastructure.ProofOperations, cts.Token)
                .ConfigureAwait(false);

            // Resource health alone does not prove the Dapr invocation boundary is usable; the
            // fixed `sample` app-id can still resolve to a torn-down instance from a previous
            // collection. Probe the exact boundary before any test issues a command.
            using var sidecar = new HttpClient { BaseAddress = EventStoreSidecarEndpoint };
            await DaprInvocationReadinessProbe.WaitAsync(
                expectedReady: true,
                probeAsync: token => sidecar.GetAsync("/v1.0/invoke/sample/method/health", token),
                s_sampleInvocationReadinessTimeout,
                TimeSpan.FromMilliseconds(250),
                cts.Token).ConfigureAwait(false);

            _subscriberClient = _app.CreateHttpClient("eventstore-test-subscriber");
            _subscriberClient.Timeout = TimeSpan.FromSeconds(60);
            _ = _subscriberClient.DefaultRequestHeaders.TryAddWithoutValidation(AuthHeaderName, SubscriberAuthSecret);

            // Read only from this run's own Redis, never the developer's ambient Dapr store.
            _redis = await ConnectionMultiplexer.ConnectAsync(new ConfigurationOptions {
                EndPoints = { _infrastructure.RedisEndpoint },
                ConnectTimeout = 5_000,
                SyncTimeout = 5_000,
                AbortOnConnectFail = false,
                AllowAdmin = false,
            }).ConfigureAwait(false);
        }
        catch (Exception initializationException) {
            // xUnit does not invoke DisposeAsync when InitializeAsync throws, so restore the env-var
            // block here to keep this fixture's mutations from polluting downstream test collections.
            try {
                await SafeShutdownAsync().ConfigureAwait(false);
            }
            catch (Exception cleanupException) {
                throw new AggregateException(initializationException, cleanupException);
            }
            finally {
                RestoreEnvironmentSnapshot();
            }
            throw;
        }
    }

    public async ValueTask DisposeAsync() {
        try {
            await SafeShutdownAsync().ConfigureAwait(false);
        }
        finally {
            RestoreEnvironmentSnapshot();
        }
    }

    private async Task SafeShutdownAsync() {
        Exception? markerRestorationException = null;
        try {
            if (_writerProtocolLease is not null) {
                await _writerProtocolLease.RestoreAsync().ConfigureAwait(false);
            }
        }
        catch (Exception ex) {
            markerRestorationException = ex;
        }

        TryDeleteFaultFile();

        if (_redis is not null) {
            try {
                await _redis.CloseAsync(allowCommandsToComplete: false).ConfigureAwait(false);
            }
            catch (RedisException) {
                // Already disconnected; nothing to do.
            }

            _redis.Dispose();
            _redis = null;
        }

        _eventStoreClient?.Dispose();
        _eventStoreClient = null;
        _subscriberClient?.Dispose();
        _subscriberClient = null;

        if (_app is not null) {
            try {
                await _app.DisposeAsync().ConfigureAwait(false);
            }
            catch (Exception) {
                // Ignore shutdown faults so the env-var restore in DisposeAsync still runs.
            }

            _app = null;
        }

        if (_builder is not null) {
            try {
                await _builder.DisposeAsync().ConfigureAwait(false);
            }
            catch (Exception) {
                // Ignore shutdown faults so the env-var restore in DisposeAsync still runs.
            }

            _builder = null;
        }

        await _infrastructure.DisposeAsync().ConfigureAwait(false);

        if (markerRestorationException is not null) {
            throw new InvalidOperationException(
                "The disposable pub/sub topology could not restore the store-global writer-protocol marker.",
                markerRestorationException);
        }
    }

    private void TryDeleteFaultFile() {
        try {
            if (File.Exists(FaultFilePath)) {
                File.Delete(FaultFilePath);
            }
        }
        catch (IOException) {
            // File locked / transient AV; not critical at fixture level.
        }
        catch (UnauthorizedAccessException) {
            // Same.
        }
    }

    private void SnapshotAndSet(string name, string? newValue) {
        if (!_envSnapshot.ContainsKey(name)) {
            _envSnapshot[name] = Environment.GetEnvironmentVariable(name);
        }

        Environment.SetEnvironmentVariable(name, newValue);
    }

    private void RestoreEnvironmentSnapshot() {
        foreach (KeyValuePair<string, string?> entry in _envSnapshot) {
            Environment.SetEnvironmentVariable(entry.Key, entry.Value);
        }

        _envSnapshot.Clear();
        _localAuthenticationTestInvocation?.Dispose();
        _localAuthenticationTestInvocation = null;
    }
}
