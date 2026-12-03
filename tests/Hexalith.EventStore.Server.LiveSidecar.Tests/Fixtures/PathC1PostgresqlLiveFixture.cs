using System.Diagnostics;
using System.Globalization;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;

using Dapr.Actors;
using Dapr.Actors.Client;
using Dapr.Client;

using Hexalith.EventStore.Contracts.Effects;
using Hexalith.EventStore.Contracts.Events;
using Hexalith.EventStore.Contracts.Identity;
using Hexalith.EventStore.Contracts.Results;
using Hexalith.EventStore.Contracts.Snapshots;
using Hexalith.EventStore.DomainService;
using Hexalith.EventStore.Server.Actors;
using Hexalith.EventStore.Server.Commands;
using Hexalith.EventStore.Server.Configuration;
using Hexalith.EventStore.Server.DomainServices;
using Hexalith.EventStore.Server.Events;
using Hexalith.EventStore.Server.Governed;
using Hexalith.EventStore.Server.Projections;
using Hexalith.EventStore.Testing.Fakes;

using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Server.Kestrel.Core;
using Microsoft.Extensions.DependencyInjection;

namespace Hexalith.EventStore.Server.LiveSidecar.Tests.Fixtures;

/// <summary>
/// Disposable Docker PostgreSQL + Dapr <c>state.postgresql</c> v1 live-sidecar fixture for Story 4.16 Path C1
/// candidate-feasibility tests. Installs the test-only reference AD-5 PL/pgSQL trigger inside the disposable
/// PostgreSQL container and exposes fresh owning-actor proxies plus raw Dapr actor-state API helpers.
/// </summary>
public sealed class PathC1PostgresqlLiveFixture : IAsyncLifetime
{
    internal const string GovernedComponent = "governed-owner-state";
    private const string PostgresImage = "postgres@sha256:a02db8cac496f15b094798a38254f14d6e00741f709360e5e00bb6668ea31636";
    private const string OwnerLabel = "hexalith.pathc1.owner";
    private const int HealthTimeoutSeconds = 60;
    private const int WarmUpTimeoutSeconds = 45;
    private static readonly int[] PlacementPortCandidates = DaprTestInfrastructurePorts.ReadCandidates("EVENTSTORE_TEST_PLACEMENT_PORT", 50005, 6050);
    private static readonly int[] SchedulerPortCandidates = DaprTestInfrastructurePorts.ReadCandidates("EVENTSTORE_TEST_SCHEDULER_PORT", 50006, 6060);
    private static readonly int RedisPort = DaprTestInfrastructurePorts.Read("EVENTSTORE_TEST_REDIS_PORT", 6379);
    private static readonly JsonSerializerOptions ReadJsonOptions = new(JsonSerializerDefaults.Web);

    private string? _postgresContainerId;
    private string _postgresContainerName = string.Empty;
    private int _postgresHostPort;
    private string _postgresPassword = string.Empty;
    private string _postgresConnectionString = string.Empty;
    private PathC1PostgresqlWireFaultProxy? _wireFaultProxy;
    private int _placementPort;
    private int _schedulerPort;
    private int _appPort;
    private int _daprHttpPort;
    private int _daprGrpcPort;
    private int _daprInternalGrpcPort;
    private int _daprMetricsPort;
    private int _daprProfilePort;
    private string? _componentsDir;
    private string? _runtimeConfigurationPath;
    private WebApplication? _testHost;
    private Process? _daprProcess;
    private string? _previousDaprHttpPort;
    private string? _previousDaprGrpcPort;
    private readonly StringBuilder _daprStdout = new();
    private readonly StringBuilder _daprStderr = new();

    /// <summary>Gets the isolated Dapr application ID for this disposable run.</summary>
    public string AppId { get; } = $"eventstore-pathc1-{Guid.NewGuid():N}";

    /// <summary>Gets the isolated aggregate actor type name registered by this fixture run.</summary>
    public string AggregateActorTypeName { get; } = $"PathC1AggregateActor{Guid.NewGuid():N}";

    /// <summary>Gets the Dapr HTTP endpoint for actor proxy and raw Dapr API calls.</summary>
    public string DaprHttpEndpoint => $"http://127.0.0.1:{_daprHttpPort}";

    /// <summary>Gets the Kestrel actor-host HTTP endpoint for actor lifecycle operations.</summary>
    public string AppHttpEndpoint => $"http://127.0.0.1:{_appPort}";

    /// <summary>Gets the loopback PostgreSQL v3 wire-fault proxy routing <c>daprd</c> to PostgreSQL.</summary>
    public PathC1PostgresqlWireFaultProxy WireFaultProxy => _wireFaultProxy
        ?? throw new InvalidOperationException("The Path C1 PostgreSQL wire fault proxy is not running.");

    /// <summary>Gets the fake domain service invoker for configuring per-test responses.</summary>
    public FakeDomainServiceInvoker DomainServiceInvoker { get; } = new();

    /// <summary>Gets the fake event publisher for test assertions.</summary>
    public FakeEventPublisher EventPublisher { get; } = new();

    /// <summary>Gets the fake dead-letter publisher for test assertions.</summary>
    public FakeDeadLetterPublisher DeadLetterPublisher { get; } = new();

    /// <summary>Gets the in-memory command status store for test assertions.</summary>
    public InMemoryCommandStatusStore CommandStatusStore { get; } = new();

    /// <summary>Gets the deterministic append-durability race gate for suspended-actor races.</summary>
    public AppendDurabilityRaceControl AppendDurabilityRaceControl { get; } = new();

    /// <summary>Gets the running host's DI service provider.</summary>
    public IServiceProvider Services => _testHost?.Services
        ?? throw new InvalidOperationException("The Path C1 live-sidecar test host is not running.");

    /// <summary>Gets the observed <c>daprd</c> runtime version string.</summary>
    public string ObservedDaprdVersion { get; private set; } = string.Empty;

    /// <inheritdoc/>
    public async ValueTask InitializeAsync()
    {
        _previousDaprHttpPort = Environment.GetEnvironmentVariable("DAPR_HTTP_PORT");
        _previousDaprGrpcPort = Environment.GetEnvironmentVariable("DAPR_GRPC_PORT");

        try
        {
            await VerifyPrerequisitesAsync().ConfigureAwait(false);
            ObservedDaprdVersion = await RunProcessAsync(ResolveDaprdPath(), ["--version"]).ConfigureAwait(false);
            await StartPostgresAsync().ConfigureAwait(false);
            _wireFaultProxy = new PathC1PostgresqlWireFaultProxy(_postgresHostPort);
            _wireFaultProxy.Start();
            _postgresConnectionString =
                $"host=127.0.0.1 port={_wireFaultProxy.ListenPort} user=postgres password={_postgresPassword} dbname=eventstore sslmode=disable connect_timeout=10";
            _componentsDir = CreateComponentFiles();
            _runtimeConfigurationPath = CreateRuntimeConfigurationFile(_componentsDir);

            await StartHostAndSidecarAsync().ConfigureAwait(false);

            // Install the test-only reference AD-5 PL/pgSQL trigger once Dapr has initialized public.state.
            await ExecutePostgresSqlAsync(PathC1PostgresqlTriggerSql.InstallScript).ConfigureAwait(false);
        }
        catch
        {
            await DisposeAsync().ConfigureAwait(false);
            throw;
        }
    }

    /// <inheritdoc/>
    public async ValueTask DisposeAsync()
    {
        try
        {
            await StopHostAndSidecarAsync().ConfigureAwait(false);
        }
        finally
        {
            if (_wireFaultProxy is not null)
            {
                PathC1PostgresqlWireFaultProxy proxy = _wireFaultProxy;
                _wireFaultProxy = null;
                try
                {
                    await proxy.DisposeAsync().ConfigureAwait(false);
                }
                catch
                {
                    // Best-effort cleanup of loopback wire fault proxy.
                }
            }

            await StopPostgresAsync().ConfigureAwait(false);
            if (_componentsDir is not null && Directory.Exists(_componentsDir))
            {
                try
                {
                    Directory.Delete(_componentsDir, recursive: true);
                }
                catch
                {
                    // Best-effort cleanup of temp component directory.
                }
            }

            _componentsDir = null;
            Environment.SetEnvironmentVariable("DAPR_HTTP_PORT", _previousDaprHttpPort);
            Environment.SetEnvironmentVariable("DAPR_GRPC_PORT", _previousDaprGrpcPort);
        }
    }

    internal LiveGovernedAuthority GovernedAuthority { get; } = new();
    internal LiveGovernedCounterContract GovernedContract { get; } = new();

    internal GovernedCommandOwner CreateGovernedOwner(DaprClient client)
        => new(client, GovernedAuthority, [GovernedContract], TimeProvider.System, new GovernedCommandDomains(["governed-counter"]));

    internal async Task<GovernedCommandInstallation> ProvisionGovernedAsync(CancellationToken token)
    {
        var client = Services.GetRequiredService<DaprClient>();
        var metadata = await client.GetMetadataAsync(token).ConfigureAwait(false);
        var installation = new GovernedCommandInstallation("tenant-gov-" + Guid.NewGuid().ToString("N"),
            Guid.NewGuid().ToString("N"), GovernedComponent, AppId, Guid.NewGuid().ToString("N"),
            metadata.Extended["daprRuntimeVersion"], DateTimeOffset.UtcNow.AddMinutes(10));
        GovernedAuthority.Installation = installation;
        GovernedAuthority.DeniedPhase = null;
        GovernedAuthority.ErasureApproved = false;
        GovernedContract.BeforeEvaluate = null;
        string address = DaprGovernedCommandStore.Address(installation, "owner-fence");
        var metadataEntries = new Dictionary<string, string> { ["partitionKey"] = installation.Tenant };
        // Qualification provisions one fresh namespace while no owner can execute. No runtime seeding API.
        await client.SaveStateAsync(GovernedComponent, address, new GovernedOwnerState(installation.InstallationId,
            installation.Fence, 1, []), metadata: metadataEntries, cancellationToken: token).ConfigureAwait(false);
        return installation;
    }

    internal Task<string> ExecuteGovernedSqlAsync(string sql) => ExecutePostgresSqlAsync(sql);

    /// <summary>Resets in-memory test fakes, race controls, and wire fault proxy state between tests.</summary>
    public void ResetTestState()
    {
        _wireFaultProxy?.Reset();
        AppendDurabilityRaceControl.Reset();
        DomainServiceInvoker.ClearAll();
        EventPublisher.Reset();
        DeadLetterPublisher.Reset();
        CommandStatusStore.Clear();
    }

    /// <summary>Configures default counter domain responses for lawful appends and no-ops.</summary>
    public void SetupCounterDomain()
    {
        DomainServiceInvoker.SetupResponse(
            "IncrementCounter",
            DomainResult.Success(new IEventPayload[]
            {
                new Hexalith.EventStore.Sample.Counter.Events.CounterIncremented(),
            }));

        DomainServiceInvoker.SetupResponse(
            "IncrementCounterTwo",
            DomainResult.Success(new IEventPayload[]
            {
                new Hexalith.EventStore.Sample.Counter.Events.CounterIncremented(),
                new Hexalith.EventStore.Sample.Counter.Events.CounterIncremented(),
            }));

        DomainServiceInvoker.SetupResponse("NoOpCounter", DomainResult.NoOp());
    }

    /// <summary>Creates a fresh owning-actor proxy backed by the running Dapr sidecar.</summary>
    /// <param name="identity">The aggregate identity.</param>
    /// <returns>A fresh <see cref="IAggregateActor"/> proxy.</returns>
    public IAggregateActor CreateAggregateActorProxy(AggregateIdentity identity)
    {
        ArgumentNullException.ThrowIfNull(identity);

        var proxyFactory = new ActorProxyFactory(new ActorProxyOptions
        {
            HttpEndpoint = DaprHttpEndpoint,
            RequestTimeout = TimeSpan.FromSeconds(30),
        });
        return proxyFactory.CreateActorProxy<IAggregateActor>(
            new ActorId(identity.ActorId),
            AggregateActorTypeName);
    }

    /// <summary>
    /// Invokes <see cref="IAggregateActor.CreateManualSnapshotAsync"/> through the Dapr JSON actor method
    /// endpoint so <see cref="ManualSnapshotResult"/> is serialized using JSON rather than DataContract XML.
    /// </summary>
    /// <param name="identity">The aggregate identity.</param>
    /// <param name="correlationId">The optional correlation identifier.</param>
    /// <returns>The manual snapshot result.</returns>
    public Task<ManualSnapshotResult> InvokeManualSnapshotAsync(AggregateIdentity identity, string? correlationId)
    {
        ArgumentNullException.ThrowIfNull(identity);

        var proxyFactory = new ActorProxyFactory(new ActorProxyOptions
        {
            HttpEndpoint = DaprHttpEndpoint,
            RequestTimeout = TimeSpan.FromSeconds(30),
        });
        ActorProxy proxy = proxyFactory.Create(new ActorId(identity.ActorId), AggregateActorTypeName);
        return proxy.InvokeMethodAsync<string?, ManualSnapshotResult>("CreateManualSnapshotAsync", correlationId);
    }

    /// <summary>Restarts both the Kestrel actor host and <c>daprd</c> sidecar against the same PostgreSQL database.</summary>
    public async Task RestartHostAndSidecarAsync()
    {
        await StopHostAndSidecarAsync().ConfigureAwait(false);
        await StartHostAndSidecarAsync().ConfigureAwait(false);
    }

    /// <summary>Executes a raw Dapr actor-state transaction against this fixture's sidecar.</summary>
    /// <param name="identity">The target aggregate actor identity.</param>
    /// <param name="operationsJson">The JSON array of Dapr actor-state transaction operations.</param>
    /// <returns>The HTTP status code and response body returned by <c>daprd</c>.</returns>
    public async Task<(HttpStatusCode StatusCode, string Body)> ExecuteRawActorStateTransactionAsync(
        AggregateIdentity identity,
        string operationsJson)
    {
        ArgumentNullException.ThrowIfNull(identity);
        ArgumentException.ThrowIfNullOrWhiteSpace(operationsJson);

        using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(30) };
        string url = $"{DaprHttpEndpoint}/v1.0/actors/{Uri.EscapeDataString(AggregateActorTypeName)}/{Uri.EscapeDataString(identity.ActorId)}/state";
        using var request = new HttpRequestMessage(HttpMethod.Post, url)
        {
            Content = new StringContent(operationsJson, Encoding.UTF8, "application/json"),
        };
        using HttpResponseMessage response = await http.SendAsync(request).ConfigureAwait(false);
        string body = await response.Content.ReadAsStringAsync().ConfigureAwait(false);
        return (response.StatusCode, body);
    }

    /// <summary>Executes a raw Dapr generic state-store HTTP POST against <c>/v1.0/state/statestore</c>.</summary>
    /// <param name="relativePath">The path suffix under <c>/v1.0/state/statestore</c> (empty or <c>"/transaction"</c>).</param>
    /// <param name="payloadJson">The JSON request body.</param>
    /// <returns>The HTTP status code and response body returned by <c>daprd</c>.</returns>
    public async Task<(HttpStatusCode StatusCode, string Body)> ExecuteRawGenericStatePostAsync(
        string relativePath,
        string payloadJson)
    {
        ArgumentNullException.ThrowIfNull(relativePath);
        ArgumentException.ThrowIfNullOrWhiteSpace(payloadJson);

        using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(30) };
        string url = $"{DaprHttpEndpoint}/v1.0/state/statestore{relativePath}";
        using var request = new HttpRequestMessage(HttpMethod.Post, url)
        {
            Content = new StringContent(payloadJson, Encoding.UTF8, "application/json"),
        };
        using HttpResponseMessage response = await http.SendAsync(request).ConfigureAwait(false);
        string body = await response.Content.ReadAsStringAsync().ConfigureAwait(false);
        return (response.StatusCode, body);
    }

    /// <summary>Gets the physical composite PostgreSQL key Dapr uses for an actor state entry.</summary>
    /// <param name="identity">The aggregate identity.</param>
    /// <param name="stateKey">The actor state key.</param>
    /// <returns>The composite key (<c>{appId}||{actorType}||{actorId}||{stateKey}</c>).</returns>
    public string GetCompositeActorStateKey(AggregateIdentity identity, string stateKey)
    {
        ArgumentNullException.ThrowIfNull(identity);
        ArgumentException.ThrowIfNullOrWhiteSpace(stateKey);
        return $"{AppId}||{AggregateActorTypeName}||{identity.ActorId}||{stateKey}";
    }

    /// <summary>
    /// Gets the generic state-store key that aliases an actor state entry under Dapr's default <c>appid</c> key prefix
    /// (<c>{actorType}||{actorId}||{stateKey}</c>, which Dapr prefixes with <c>{appId}||</c>).
    /// </summary>
    /// <param name="identity">The aggregate identity.</param>
    /// <param name="stateKey">The actor state key.</param>
    /// <returns>The generic state-store alias key.</returns>
    public string GetGenericStateActorAliasKey(AggregateIdentity identity, string stateKey)
    {
        ArgumentNullException.ThrowIfNull(identity);
        ArgumentException.ThrowIfNullOrWhiteSpace(stateKey);
        return $"{AggregateActorTypeName}||{identity.ActorId}||{stateKey}";
    }

    /// <summary>Reads one actor-state key through the Dapr HTTP API.</summary>
    /// <param name="identity">The target aggregate actor identity.</param>
    /// <param name="stateKey">The actor state key.</param>
    /// <returns>The HTTP status code, raw body, and ETag header if present.</returns>
    public async Task<(HttpStatusCode StatusCode, string Body, string? ETag)> GetRawActorStateAsync(
        AggregateIdentity identity,
        string stateKey)
    {
        ArgumentNullException.ThrowIfNull(identity);
        ArgumentException.ThrowIfNullOrWhiteSpace(stateKey);

        using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(30) };
        string url = $"{DaprHttpEndpoint}/v1.0/actors/{Uri.EscapeDataString(AggregateActorTypeName)}/{Uri.EscapeDataString(identity.ActorId)}/state/{Uri.EscapeDataString(stateKey)}";
        using HttpResponseMessage response = await http.GetAsync(url).ConfigureAwait(false);
        string body = await response.Content.ReadAsStringAsync().ConfigureAwait(false);
        string? etag = response.Headers.ETag?.Tag?.Trim('"');
        if (string.IsNullOrEmpty(etag) && response.Headers.TryGetValues("ETag", out IEnumerable<string>? values))
        {
            etag = values.FirstOrDefault()?.Trim('"');
        }

        return (response.StatusCode, body, etag);
    }

    /// <summary>Reads and deserializes the persisted <see cref="AggregateMetadata"/> via Dapr HTTP actor state API.</summary>
    /// <param name="identity">The aggregate identity.</param>
    /// <returns>The metadata, or <see langword="null"/> if absent.</returns>
    public async Task<AggregateMetadata?> TryReadActorMetadataAsync(AggregateIdentity identity)
    {
        ArgumentNullException.ThrowIfNull(identity);
        (HttpStatusCode status, string body, _) = await GetRawActorStateAsync(identity, identity.MetadataKey).ConfigureAwait(false);
        if (status == HttpStatusCode.NoContent || string.IsNullOrWhiteSpace(body))
        {
            return null;
        }

        if (status != HttpStatusCode.OK)
        {
            throw new InvalidOperationException($"Unexpected HTTP {(int)status} reading metadata: {body}");
        }

        return JsonSerializer.Deserialize<AggregateMetadata>(body, ReadJsonOptions);
    }

    /// <summary>Toggles a single trigger barrier in PostgreSQL for AC10 falsification tests.</summary>
    /// <param name="barrierName">One of the constants on <see cref="PathC1PostgresqlTriggerSql"/>.</param>
    /// <param name="enabled"><see langword="true"/> to enable; <see langword="false"/> to disable.</param>
    public Task SetBarrierEnabledAsync(string barrierName, bool enabled)
        => ExecutePostgresSqlAsync(PathC1PostgresqlTriggerSql.SetBarrierSql(barrierName, enabled));

    /// <summary>Queries the current PostgreSQL <c>expiredate</c> column for an actor state key (diagnostic only).</summary>
    /// <param name="identity">The aggregate identity.</param>
    /// <param name="stateKey">The actor state key.</param>
    /// <returns>The trimmed query result (empty when NULL or absent).</returns>
    public Task<string> QueryDiagnosticExpireDateAsync(AggregateIdentity identity, string stateKey)
    {
        ArgumentNullException.ThrowIfNull(identity);
        ArgumentException.ThrowIfNullOrWhiteSpace(stateKey);

        string compositeKey = GetCompositeActorStateKey(identity, stateKey);
        string escaped = compositeKey.Replace("'", "''", StringComparison.Ordinal);
        return ExecutePostgresSqlAsync($"SELECT COALESCE(expiredate::text, '') FROM public.state WHERE key = '{escaped}';");
    }

    /// <summary>Queries the current PostgreSQL <c>xmin</c> system column used as the ETag by Dapr <c>state.postgresql</c> v1 (diagnostic only).</summary>
    /// <param name="identity">The aggregate identity.</param>
    /// <param name="stateKey">The actor state key.</param>
    /// <returns>The trimmed ETag value stored by Dapr <c>state.postgresql</c>.</returns>
    public Task<string> QueryDiagnosticETagAsync(AggregateIdentity identity, string stateKey)
    {
        ArgumentNullException.ThrowIfNull(identity);
        ArgumentException.ThrowIfNullOrWhiteSpace(stateKey);

        string compositeKey = GetCompositeActorStateKey(identity, stateKey);
        string escaped = compositeKey.Replace("'", "''", StringComparison.Ordinal);
        return ExecutePostgresSqlAsync($"SELECT COALESCE(xmin::text, '') FROM public.state WHERE key = '{escaped}';");
    }

    /// <summary>Creates a signed <see cref="TrustedEffectAggregateErasure"/> authorized by the host's key ring.</summary>
    /// <param name="target">The target aggregate identity.</param>
    /// <param name="effectIdentity">The effect identity to erase.</param>
    /// <returns>A signed erasure request.</returns>
    public async Task<TrustedEffectAggregateErasure> CreateSignedErasureAsync(
        AggregateIdentity target,
        EffectIdentity effectIdentity)
    {
        ArgumentNullException.ThrowIfNull(target);
        ArgumentNullException.ThrowIfNull(effectIdentity);

        ITrustedEffectErasureAuthority authority = Services.GetRequiredService<ITrustedEffectErasureAuthority>();
        DateTimeOffset now = DateTimeOffset.UtcNow;
        TrustedEffectAggregateErasure unsigned = TrustedEffectErasureInventory.Build(
                effectIdentity.Tenant, [effectIdentity], now.AddDays(-401), now)
            .Single(request => request.Aggregate == target.AggregateId);
        return unsigned with { Capability = await authority.IssueAsync(unsigned).ConfigureAwait(false) };
    }

    /// <summary>Creates a signed <see cref="SourceProofBootstrapRequest"/> authorized by the host's key ring.</summary>
    /// <param name="identity">The aggregate identity.</param>
    /// <param name="expectedHead">The expected head sequence.</param>
    /// <returns>A signed source-proof bootstrap request.</returns>
    public Task<SourceProofBootstrapRequest> CreateSignedBootstrapAsync(
        AggregateIdentity identity,
        long expectedHead)
    {
        ArgumentNullException.ThrowIfNull(identity);

        SourceProofBootstrapAuthority authority = Services.GetRequiredService<SourceProofBootstrapAuthority>();
        var unsigned = new SourceProofBootstrapRequest(
            identity.TenantId,
            identity.Domain,
            identity.AggregateId,
            expectedHead,
            "operator-pathc1",
            new string('a', 40),
            "verified-backup-pathc1",
            "78e453a7af3daca5191731c2a6aff5e631db73d6d91993ca1686b6ebd70b8711",
            true,
            true,
            default,
            string.Empty,
            string.Empty);
        return authority.AuthorizeAsync(unsigned, CancellationToken.None);
    }

    private async Task StartHostAndSidecarAsync()
    {
        int[] ports = GetAvailablePorts(6);
        _appPort = ports[0];
        _daprHttpPort = ports[1];
        _daprGrpcPort = ports[2];
        _daprInternalGrpcPort = ports[3];
        _daprMetricsPort = ports[4];
        _daprProfilePort = ports[5];

        Environment.SetEnvironmentVariable("DAPR_HTTP_PORT", _daprHttpPort.ToString(CultureInfo.InvariantCulture));
        Environment.SetEnvironmentVariable("DAPR_GRPC_PORT", _daprGrpcPort.ToString(CultureInfo.InvariantCulture));

        await StartTestHostAsync().ConfigureAwait(false);
        StartDaprSidecar();
        await WaitForDaprHealthAsync().ConfigureAwait(false);
        await Task.Delay(1500).ConfigureAwait(false);
        await ActivateProjectionDeliveryWriterProtocolAsync().ConfigureAwait(false);
        await WarmUpActorRuntimeAsync().ConfigureAwait(false);
    }

    private async Task StopHostAndSidecarAsync()
    {
        if (_daprProcess is not null)
        {
            try
            {
                if (!_daprProcess.HasExited)
                {
                    _daprProcess.Kill(entireProcessTree: true);
                    await _daprProcess.WaitForExitAsync().ConfigureAwait(false);
                }
            }
            catch
            {
                // Best-effort process stop.
            }
            finally
            {
                _daprProcess.Dispose();
                _daprProcess = null;
            }
        }

        if (_testHost is not null)
        {
            WebApplication host = _testHost;
            _testHost = null;
            try
            {
                await host.StopAsync().ConfigureAwait(false);
            }
            finally
            {
                await host.DisposeAsync().ConfigureAwait(false);
            }
        }
    }

    private async Task StartTestHostAsync()
    {
        WebApplicationBuilder builder = WebApplication.CreateBuilder(new WebApplicationOptions
        {
            EnvironmentName = "Testing",
        });

        builder.Configuration["DAPR_HTTP_PORT"] = _daprHttpPort.ToString(CultureInfo.InvariantCulture);
        builder.Configuration["DAPR_GRPC_PORT"] = _daprGrpcPort.ToString(CultureInfo.InvariantCulture);
        builder.Configuration["Dapr:HttpPort"] = _daprHttpPort.ToString(CultureInfo.InvariantCulture);
        builder.Configuration["Dapr:GrpcPort"] = _daprGrpcPort.ToString(CultureInfo.InvariantCulture);
        builder.Configuration["EventStore:Actors:AggregateActorTypeName"] = AggregateActorTypeName;
        builder.Configuration["EventStore:GovernedCommandDomains:0"] = "governed-counter";
        builder.Configuration["EventStore:Drain:InitialDrainDelay"] = "00:00:01";
        builder.Configuration["EventStore:Drain:DrainPeriod"] = "00:00:01";
        builder.Configuration["EventStore:ProjectionDispatch:RetryWorkerInterval"] = "00:10:00";
        builder.Configuration["EventStore:IdempotencyAdmission:Enabled"] = "true";
        builder.Configuration["EventStore:IdempotencyAdmission:ActiveDigestKeyVersion"] = "pathc1-v1";
        builder.Configuration["EventStore:IdempotencyAdmission:DigestKeySource"] = "Configuration";
        builder.Configuration["EventStore:IdempotencyAdmission:DigestKeys:pathc1-v1"] =
            "MDEyMzQ1Njc4OWFiY2RlZjAxMjM0NTY3ODlhYmNkZWY=";

        _ = builder.WebHost.ConfigureKestrel(serverOptions => serverOptions.ListenLocalhost(
            _appPort,
            listenOptions => listenOptions.Protocols = HttpProtocols.Http1));

        _ = builder.Services.AddSingleton(
            new DaprClientBuilder()
                .UseHttpEndpoint($"http://127.0.0.1:{_daprHttpPort}")
                .UseGrpcEndpoint($"http://127.0.0.1:{_daprGrpcPort}")
                .Build());
        _ = builder.Services.AddSingleton(AppendDurabilityRaceControl);
        _ = builder.Services.AddSingleton<IGlobalPositionAllocator, LiveSidecarGlobalPositionAllocator>();
        _ = builder.Services.AddEventStoreServer(builder.Configuration);
        _ = builder.Services.AddSingleton(sp => CreateGovernedOwner(sp.GetRequiredService<DaprClient>()));
        _ = builder.Services.AddSingleton<ITrustedEffectErasureAuthority, TrustedEffectErasureCapability>();
        _ = builder.Services.AddSingleton<IAggregateStateReconstructor, PathC1CounterReconstructor>();
        _ = builder.Services.AddEventStoreFoldedSnapshotQualification<Hexalith.EventStore.Sample.Counter.State.CounterState>(
            "counter", "counter", "pathc1-counter-v1", "pathc1-replay-parity", CreateSnapshotLimits());
        _ = builder.Services.AddSingleton<IDomainServiceInvoker>(DomainServiceInvoker);
        _ = builder.Services.AddSingleton<IEventPublisher>(EventPublisher);
        _ = builder.Services.AddSingleton<IDeadLetterPublisher>(DeadLetterPublisher);
        _ = builder.Services.AddSingleton<ICommandStatusStore>(CommandStatusStore);
        _ = builder.Services.Configure<SnapshotOptions>(o => o.DomainIntervals["counter"] = 10);

        _testHost = builder.Build();
        _ = _testHost.MapActorsHandlers();
        _ = _testHost.MapGet("/healthz", () => Microsoft.AspNetCore.Http.Results.Ok("healthy"));
        await _testHost.StartAsync().ConfigureAwait(false);
    }

    private async Task ActivateProjectionDeliveryWriterProtocolAsync()
    {
        IProjectionDeliveryCutover cutover = Services.GetRequiredService<IProjectionDeliveryCutover>();
        ProjectionDeliveryCutoverStatus status = await cutover.ActivateAsync(
            new ProjectionDeliveryCutoverRequest(
                "2794ecba4c435de5e53603aa6080b8d32d669858",
                "disposable-pathc1-pg-backup",
                WritersQuiesced: true,
                RetryWorkersQuiesced: true,
                DowngradeProhibitedAcknowledged: true)).ConfigureAwait(false);
        if (status != ProjectionDeliveryCutoverStatus.Activated)
        {
            throw new InvalidOperationException("Projection delivery writer protocol v2 could not be activated for the Path C1 fixture.");
        }
    }

    private async Task WarmUpActorRuntimeAsync()
    {
        var factory = new ActorProxyFactory(new ActorProxyOptions
        {
            HttpEndpoint = DaprHttpEndpoint,
            RequestTimeout = TimeSpan.FromSeconds(15),
        });
        IETagActor proxy = factory.CreateActorProxy<IETagActor>(
            new ActorId($"warmup-pathc1:{Guid.NewGuid():N}"),
            ETagActor.ETagActorTypeName);

        var sw = Stopwatch.StartNew();
        Exception? lastError = null;
        while (sw.Elapsed < TimeSpan.FromSeconds(WarmUpTimeoutSeconds))
        {
            try
            {
                _ = await proxy.RegenerateAsync().ConfigureAwait(false);
                return;
            }
            catch (Exception ex)
            {
                lastError = ex;
                await Task.Delay(500).ConfigureAwait(false);
            }
        }

        throw new InvalidOperationException(
            $"Path C1 actor runtime failed to warm up against PostgreSQL within {WarmUpTimeoutSeconds}s.\nstderr:\n{GetCapturedStderr()}",
            lastError);
    }

    private void StartDaprSidecar()
    {
        lock (_daprStdout) { _ = _daprStdout.Clear(); }
        lock (_daprStderr) { _ = _daprStderr.Clear(); }

        var startInfo = new ProcessStartInfo
        {
            FileName = ResolveDaprdPath(),
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true,
        };
        foreach (string arg in new[]
        {
            "--app-id", AppId,
            "--app-port", _appPort.ToString(CultureInfo.InvariantCulture),
            "--app-protocol", "http",
            "--app-channel-address", "127.0.0.1",
            "--dapr-http-port", _daprHttpPort.ToString(CultureInfo.InvariantCulture),
            "--dapr-grpc-port", _daprGrpcPort.ToString(CultureInfo.InvariantCulture),
            "--dapr-internal-grpc-port", _daprInternalGrpcPort.ToString(CultureInfo.InvariantCulture),
            "--metrics-port", _daprMetricsPort.ToString(CultureInfo.InvariantCulture),
            "--profile-port", _daprProfilePort.ToString(CultureInfo.InvariantCulture),
            "--resources-path", _componentsDir!,
            "--log-level", "info",
            "--placement-host-address", $"localhost:{_placementPort}",
            "--scheduler-host-address", $"localhost:{_schedulerPort}",
        })
        {
            startInfo.ArgumentList.Add(arg);
        }

        if (_runtimeConfigurationPath is not null)
        {
            startInfo.ArgumentList.Add("--config");
            startInfo.ArgumentList.Add(_runtimeConfigurationPath);
        }

        startInfo.Environment["NAMESPACE"] = AppId;

        _daprProcess = new Process { StartInfo = startInfo, EnableRaisingEvents = true };
        _daprProcess.OutputDataReceived += (_, e) =>
        {
            if (e.Data is not null)
            {
                lock (_daprStdout) { _ = _daprStdout.AppendLine(e.Data); }
            }
        };
        _daprProcess.ErrorDataReceived += (_, e) =>
        {
            if (e.Data is not null)
            {
                lock (_daprStderr) { _ = _daprStderr.AppendLine(e.Data); }
            }
        };
        _ = _daprProcess.Start();
        _daprProcess.BeginOutputReadLine();
        _daprProcess.BeginErrorReadLine();
    }

    private async Task WaitForDaprHealthAsync()
    {
        using var http = new HttpClient();
        string healthUrl = $"{DaprHttpEndpoint}/v1.0/healthz/outbound";
        for (int i = 0; i < HealthTimeoutSeconds; i++)
        {
            if (_daprProcess?.HasExited == true)
            {
                throw new InvalidOperationException(
                    $"daprd exited with code {_daprProcess.ExitCode} during health check.\nstderr:\n{GetCapturedStderr()}");
            }

            try
            {
                using HttpResponseMessage response = await http.GetAsync(healthUrl).ConfigureAwait(false);
                if (response.IsSuccessStatusCode)
                {
                    return;
                }
            }
            catch
            {
                // Sidecar still starting.
            }

            await Task.Delay(1000).ConfigureAwait(false);
        }

        throw new InvalidOperationException($"daprd did not become healthy within {HealthTimeoutSeconds}s.\nstderr:\n{GetCapturedStderr()}");
    }

    private string CreateComponentFiles()
    {
        string tempDir = Path.Combine(Path.GetTempPath(), $"dapr-pathc1-pg-{Guid.NewGuid():N}");
        _ = Directory.CreateDirectory(tempDir);

        string stateStoreYaml = $$"""
            apiVersion: dapr.io/v1alpha1
            kind: Component
            metadata:
              name: statestore
            spec:
              type: state.postgresql
              version: v1
              metadata:
                - name: connectionString
                  value: "{{_postgresConnectionString}}"
                - name: actorStateStore
                  value: "true"
            scopes:
              - {{AppId}}
            """;

        string governedYaml = $$"""
            apiVersion: dapr.io/v1alpha1
            kind: Component
            metadata:
              name: {{GovernedComponent}}
            spec:
              type: state.postgresql
              version: v1
              metadata:
                - name: connectionString
                  value: "{{_postgresConnectionString}}"
                - name: tableName
                  value: "governed_state"
                - name: metadataTableName
                  value: "governed_state_metadata"
            scopes:
              - {{AppId}}
            """;

        string pubSubYaml = $$"""
            apiVersion: dapr.io/v1alpha1
            kind: Component
            metadata:
              name: pubsub
            spec:
              type: pubsub.redis
              version: v1
              metadata:
                - name: redisHost
                  value: "localhost:{{RedisPort}}"
                - name: redisPassword
                  value: ""
            scopes:
              - {{AppId}}
            """;

        File.WriteAllText(Path.Combine(tempDir, "statestore.yaml"), stateStoreYaml);
        File.WriteAllText(Path.Combine(tempDir, "pubsub.yaml"), pubSubYaml);
        File.WriteAllText(Path.Combine(tempDir, "governed.yaml"), governedYaml);
        return tempDir;
    }

    private static string CreateRuntimeConfigurationFile(string componentDirectory)
    {
        // Enable ActorStateTTL in the disposable test sidecar so raw TTL actor-state requests
        // actually reach PostgreSQL's expiredate column and prove the trigger's TTL barrier (AC7/AC10).
        string? hotReload = DaprTestRuntimeConfiguration.NormalizeHotReload(
            Environment.GetEnvironmentVariable("EVENTSTORE_TEST_DAPR_HOT_RELOAD"));
        string hotReloadFeature = hotReload is null
            ? string.Empty
            : $"\n    - name: HotReload\n      enabled: {hotReload.ToLowerInvariant()}";
        string path = Path.Combine(componentDirectory, "pathc1-runtime-config.yaml");
        File.WriteAllText(path, $$"""
            apiVersion: dapr.io/v1alpha1
            kind: Configuration
            metadata:
              name: pathc1-test-runtime
            spec:
              features:
                - name: ActorStateTTL
                  enabled: true{{hotReloadFeature}}
            """ + "\n");
        return path;
    }

    private async Task StartPostgresAsync()
    {
        _postgresContainerName = $"eventstore-pathc1-pg-{Guid.NewGuid():N}";
        string password = $"pathc1-{Guid.NewGuid():N}";

        string containerId = await RunProcessAsync(
            "docker",
            [
                "run", "--rm", "-d",
                "--name", _postgresContainerName,
                "--label", $"{OwnerLabel}={_postgresContainerName}",
                "-e", $"POSTGRES_PASSWORD={password}",
                "-e", "POSTGRES_DB=eventstore",
                "-p", "127.0.0.1::5432",
                PostgresImage,
            ]).ConfigureAwait(false);

        _postgresContainerId = containerId.Trim();
        string portMapping = await RunProcessAsync("docker", ["port", _postgresContainerId, "5432/tcp"]).ConfigureAwait(false);
        string firstLine = portMapping.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries)[0].Trim();
        int colon = firstLine.LastIndexOf(':');
        int hostPort = int.Parse(firstLine[(colon + 1)..], CultureInfo.InvariantCulture);

        _postgresHostPort = hostPort;
        _postgresPassword = password;

        Exception? lastError = null;
        for (int attempt = 0; attempt < 60; attempt++)
        {
            try
            {
                _ = await RunProcessAsync(
                    "docker",
                    ["exec", _postgresContainerId, "pg_isready", "-h", "127.0.0.1", "-p", "5432", "-U", "postgres", "-d", "eventstore"])
                    .ConfigureAwait(false);
                return;
            }
            catch (Exception ex)
            {
                lastError = ex;
                await Task.Delay(500).ConfigureAwait(false);
            }
        }

        throw new InvalidOperationException("Disposable Path C1 PostgreSQL container did not become ready.", lastError);
    }

    private async Task StopPostgresAsync()
    {
        if (string.IsNullOrWhiteSpace(_postgresContainerId))
        {
            return;
        }

        string id = _postgresContainerId;
        _postgresContainerId = null;
        try
        {
            _ = await RunProcessAsync("docker", ["rm", "--force", id]).ConfigureAwait(false);
        }
        catch
        {
            // Best-effort cleanup of disposable container.
        }
    }

    private async Task<string> ExecutePostgresSqlAsync(string sql)
    {
        if (string.IsNullOrWhiteSpace(_postgresContainerId))
        {
            throw new InvalidOperationException("Disposable PostgreSQL container is not running.");
        }

        var startInfo = new ProcessStartInfo("docker")
        {
            UseShellExecute = false,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true,
        };
        foreach (string arg in new[]
        {
            "exec", "-i", _postgresContainerId,
            "psql", "-U", "postgres", "-d", "eventstore",
            "-v", "ON_ERROR_STOP=1", "-t", "-A",
        })
        {
            startInfo.ArgumentList.Add(arg);
        }

        using var process = new Process { StartInfo = startInfo };
        _ = process.Start();
        await process.StandardInput.WriteAsync(sql).ConfigureAwait(false);
        process.StandardInput.Close();
        Task<string> stdoutTask = process.StandardOutput.ReadToEndAsync();
        Task<string> stderrTask = process.StandardError.ReadToEndAsync();
        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(30));
        try
        {
            await process.WaitForExitAsync(cts.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            try
            {
                if (!process.HasExited)
                {
                    process.Kill(entireProcessTree: true);
                }
            }
            catch
            {
                // Best-effort cleanup of timed-out psql process tree.
            }

            throw;
        }
        string stdout = await stdoutTask.ConfigureAwait(false);
        string stderr = await stderrTask.ConfigureAwait(false);
        if (process.ExitCode != 0)
        {
            throw new InvalidOperationException($"psql exited with code {process.ExitCode}: {stderr}");
        }

        return stdout.Trim();
    }

    private async Task VerifyPrerequisitesAsync()
    {
        _placementPort = await ResolveReachablePortAsync(PlacementPortCandidates).ConfigureAwait(false);
        _schedulerPort = await ResolveReachablePortAsync(SchedulerPortCandidates).ConfigureAwait(false);
        if (_placementPort == 0 || _schedulerPort == 0)
        {
            throw new InvalidOperationException("Dapr placement or scheduler service is not reachable. Run 'dapr init'.");
        }
    }

    private static async Task<int> ResolveReachablePortAsync(int[] candidates)
    {
        foreach (int candidate in candidates)
        {
            try
            {
                using var client = new TcpClient();
                using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(3));
                await client.ConnectAsync("127.0.0.1", candidate, cts.Token).ConfigureAwait(false);
                return candidate;
            }
            catch
            {
                // Try next candidate port.
            }
        }

        return 0;
    }

    private static string ResolveDaprdPath()
    {
        string? configured = Environment.GetEnvironmentVariable("EVENTSTORE_TEST_DAPRD_PATH");
        if (!string.IsNullOrWhiteSpace(configured) && File.Exists(configured))
        {
            return configured;
        }

        string userProfile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        string defaultPath = Path.Combine(userProfile, ".dapr", "bin", OperatingSystem.IsWindows() ? "daprd.exe" : "daprd");
        return File.Exists(defaultPath) ? defaultPath : "daprd";
    }

    private static int[] GetAvailablePorts(int count)
    {
        var listeners = new TcpListener[count];
        int[] ports = new int[count];
        try
        {
            for (int i = 0; i < count; i++)
            {
                listeners[i] = new TcpListener(IPAddress.Loopback, 0);
                listeners[i].Start();
                ports[i] = ((IPEndPoint)listeners[i].LocalEndpoint).Port;
            }

            return ports;
        }
        finally
        {
            foreach (TcpListener? listener in listeners)
            {
                listener?.Stop();
            }
        }
    }

    private static async Task<string> RunProcessAsync(string fileName, string[] arguments)
    {
        var startInfo = new ProcessStartInfo(fileName)
        {
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true,
        };
        foreach (string argument in arguments)
        {
            startInfo.ArgumentList.Add(argument);
        }

        using var process = new Process { StartInfo = startInfo };
        _ = process.Start();
        Task<string> stdoutTask = process.StandardOutput.ReadToEndAsync();
        Task<string> stderrTask = process.StandardError.ReadToEndAsync();
        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(60));
        try
        {
            await process.WaitForExitAsync(cts.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            try
            {
                if (!process.HasExited)
                {
                    process.Kill(entireProcessTree: true);
                }
            }
            catch
            {
                // Best-effort cleanup of timed-out child process tree.
            }

            throw;
        }
        string stdout = await stdoutTask.ConfigureAwait(false);
        string stderr = await stderrTask.ConfigureAwait(false);
        if (process.ExitCode != 0)
        {
            throw new InvalidOperationException($"Command '{fileName}' failed with exit code {process.ExitCode}: {stderr}");
        }

        return stdout.Trim();
    }

    private string GetCapturedStderr()
    {
        lock (_daprStderr)
        {
            return _daprStderr.ToString();
        }
    }

    private static FoldedSnapshotCaptureLimits CreateSnapshotLimits() => new(
        maximumCaptureWorkspaceBytes: 64L * 1024 * 1024,
        maximumPreCommandStateGraphBytes: 1024 * 1024,
        maximumWorkingStateGraphBytes: 1024 * 1024,
        maximumDetachedEventGraphBytes: 2 * 1024 * 1024,
        maximumEventCount: 1000,
        maximumEventBytes: 1024 * 1024,
        maximumStateJsonBytes: 1024 * 1024,
        maximumDomainParsedStateGraphBytes: 8L * 1024 * 1024,
        maximumEscapedWireStateBytes: 6 * 1024 * 1024 + 2,
        maximumActorParsedStateBytes: 1024 * 1024,
        maximumActorParsedGraphBytes: 8L * 1024 * 1024,
        maximumCanonicalStateMeasurementBytes: 1024 * 1024,
        maximumCanonicalEnvelopeBytes: 1024 * 1024 + 4096,
        maximumNodeCount: 100_000,
        maximumDepth: 64,
        maximumSerializerScratchBytes: 32L * 1024 * 1024,
        maximumSimultaneousLiveBytes: 64L * 1024 * 1024,
        maximumActorWorkspaceBytes: 64L * 1024 * 1024);
}
