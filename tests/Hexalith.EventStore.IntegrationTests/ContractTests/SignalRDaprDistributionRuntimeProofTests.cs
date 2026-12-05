using System.Diagnostics;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Threading.Channels;

using Dapr;
using Dapr.Actors;
using Dapr.Actors.Client;
using Dapr.Client;

using Hexalith.EventStore.Client.Conventions;
using Hexalith.EventStore.Client.Projections;
using Hexalith.EventStore.Contracts.Projections;
using Hexalith.EventStore.IntegrationTests.Helpers;
using Hexalith.EventStore.Server.Actors;
using Hexalith.EventStore.SignalRHub;

using Microsoft.AspNetCore.SignalR;
using Microsoft.AspNetCore.SignalR.Client;

using Shouldly;

namespace Hexalith.EventStore.IntegrationTests.ContractTests;

/// <summary>Verifies stale subscription refusal and independent two-sidecar state-store and local SignalR behavior.</summary>
/// <remarks>
/// Story 2.13's experimental exact-topic distribution observations are historical.
/// This fixture deliberately retains one stale subscription to prove withdrawal, not distribution support.
/// </remarks>
[Trait("Category", "E2E")]
[Trait("Tier", "3")]
[Collection("SignalRDaprDistributionProofTests")]
public sealed class SignalRDaprDistributionRuntimeProofTests
{
    private const string StateStoreName = "statestore";

    /// <summary>Checks two independent hosts refuse the retired callback before mutating durable ETags or SignalR groups.</summary>
    [Fact]
    public async Task StaleProjectionSubscription_BothHostsRefuseWithoutETagOrSignalRChanges()
    {
        DateTimeOffset startedUtc = DateTimeOffset.UtcNow;
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        cancellation.CancelAfter(TimeSpan.FromMinutes(3));
        CancellationToken token = cancellation.Token;

        string tenant = $"tenant-a-{Guid.NewGuid():N}";
        string otherTenant = $"tenant-b-{Guid.NewGuid():N}";
        const string projection = "counter";
        const string scope = "counter-status";
        string topic = NamingConventionEngine.GetProjectionChangedTopic(projection, tenant);

        await using SignalRDaprDistributionFixture fixture = await SignalRDaprDistributionFixture
            .StartAsync([topic], token).ConfigureAwait(true);
        var firstFactory = new ActorProxyFactory(new ActorProxyOptions { HttpEndpoint = fixture.First.DaprHttpEndpoint.ToString() });
        var secondFactory = new ActorProxyFactory(new ActorProxyOptions { HttpEndpoint = fixture.Second.DaprHttpEndpoint.ToString() });
        ActorId actorId = new($"{projection}:{tenant}");
        IETagActor firstETag = firstFactory.CreateActorProxy<IETagActor>(actorId, ETagActor.ETagActorTypeName);
        IETagActor secondETag = secondFactory.CreateActorProxy<IETagActor>(actorId, ETagActor.ETagActorTypeName);
        string before = await firstETag.RegenerateAsync().WaitAsync(token).ConfigureAwait(true);
        (await secondETag.GetCurrentETagAsync().WaitAsync(token).ConfigureAwait(true)).ShouldBe(before);

        var unexpected = Channel.CreateUnbounded<string>();
        await using HubConnection first = CreateConnection(fixture.First.AppEndpoint, tenant, unexpected.Writer);
        await using HubConnection second = CreateConnection(fixture.Second.AppEndpoint, tenant, unexpected.Writer);
        await using HubConnection foreign = CreateConnection(fixture.Second.AppEndpoint, otherTenant, unexpected.Writer);
        foreach (HubConnection connection in new[] { first, second, foreign })
        {
            await connection.StartAsync(token).ConfigureAwait(true);
        }

        foreach (HubConnection authorized in new[] { first, second })
        {
            await authorized.InvokeAsync("JoinGroup", projection, tenant, token).ConfigureAwait(true);
            await authorized.InvokeAsync("JoinGroupScoped", projection, tenant, scope, token).ConfigureAwait(true);
        }
        await foreign.InvokeAsync("JoinGroup", projection, otherTenant, token).ConfigureAwait(true);
        await foreign.InvokeAsync("JoinGroupScoped", projection, otherTenant, scope, token).ConfigureAwait(true);
        await Should.ThrowAsync<HubException>(() => foreign.InvokeAsync("JoinGroupScoped", projection, tenant, scope, token))
            .ConfigureAwait(true);

        foreach (SignalRDaprDistributionNode node in new[] { fixture.First, fixture.Second })
        {
            var runtime = await node.GetRuntimeMetadataAsync(token).ConfigureAwait(true);
            var subscriptions = runtime.GetProperty("subscriptions").EnumerateArray().ToArray();
            subscriptions.ShouldContain(subscription => subscription.GetProperty("topic").GetString() == topic);
            subscriptions.ShouldNotContain(subscription => subscription.GetProperty("topic").GetString() == "*.*.projection-changed");
        }

        string eventId = Guid.NewGuid().ToString("N");
        using (var publisher = new HttpClient { BaseAddress = fixture.First.DaprHttpEndpoint })
        {
            using var envelope = JsonContent.Create(new
            {
                specversion = "1.0",
                id = eventId,
                source = "urn:eventstore:legacy-subscription-fixture",
                type = "fixture.projection-changed",
                datacontenttype = "application/json",
                data = new ProjectionChangedNotification(projection, tenant, GroupScope: scope),
            }, new MediaTypeHeaderValue("application/cloudevents+json"));
            using HttpResponseMessage accepted = await publisher.PostAsync($"/v1.0/publish/pubsub/{topic}", envelope, token).ConfigureAwait(true);
            accepted.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        }

        await Task.WhenAll(fixture.First.WaitForRetiredDeliveryAsync(eventId, token),
            fixture.Second.WaitForRetiredDeliveryAsync(eventId, token)).ConfigureAwait(true);

        foreach (SignalRDaprDistributionNode node in new[] { fixture.First, fixture.Second })
        {
            using var client = new HttpClient { BaseAddress = node.AppEndpoint };
            // Evict any activation so the final assertion observes the persisted value, not just an old cache.
            using var deactivate = new HttpRequestMessage(HttpMethod.Delete, $"/actors/{ETagActor.ETagActorTypeName}/{actorId}");
            deactivate.Headers.Add("dapr-api-token", node.AppChannelToken);
            using HttpResponseMessage deactivated = await client.SendAsync(deactivate, token).ConfigureAwait(true);
            deactivated.StatusCode.ShouldBe(HttpStatusCode.OK);
        }

        (await firstETag.GetCurrentETagAsync().WaitAsync(token).ConfigureAwait(true)).ShouldBe(before);
        (await secondETag.GetCurrentETagAsync().WaitAsync(token).ConfigureAwait(true)).ShouldBe(before);

        await AssertNoNotificationAsync(unexpected.Reader, token).ConfigureAwait(true);

        await fixture.CaptureEvidenceAsync("projection-subscription-withdrawal", startedUtc, new
        {
            Topic = topic,
            EventId = eventId,
            CallbackStatus = 404,
            ObservedNonRetryableCallbackOnBothSidecars = true,
            PersistedETagUnchanged = true,
            SignalRDeliveryObserved = false,
            Scope = "local-retirement-proof-only",
        }, token).ConfigureAwait(true);
    }

    /// <summary>Proves both sidecars fail within a bounded read budget and recover the same persisted state.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task SharedStateStore_OutageBoundsBothReadsAndPreservesVersionAndETag(bool blackhole)
    {
        DateTimeOffset startedUtc = DateTimeOffset.UtcNow;
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        cancellation.CancelAfter(TimeSpan.FromMinutes(2));
        CancellationToken token = cancellation.Token;
        int redisPort = SignalRDaprDistributionNode.ReadLoopbackPort("EVENTSTORE_TEST_REDIS_PORT", 6379);
        await using var network = new SignalRDaprNetworkFaultProxy(redisPort);
        await using var fixture = await SignalRDaprDistributionFixture.StartAsync([], token, stateStorePort: network.Port).ConfigureAwait(true);
        using DaprClient firstClient = CreateStateClient(fixture.First);
        using DaprClient secondClient = CreateStateClient(fixture.Second);
        var firstStore = new DaprReadModelStore(firstClient);
        var secondStore = new DaprReadModelStore(secondClient);
        string key = $"state-outage:{Guid.NewGuid():N}";
        await SaveVersionAsync(firstStore, key, 1, token).ConfigureAwait(true);
        ReadModelEntry<Dictionary<string, int>> before = await ReadbackAsync(firstStore, key, token).ConfigureAwait(true);
        AssertState(before, 1);
        AssertState(await ReadbackAsync(secondStore, key, token).ConfigureAwait(true), 1, before.ETag);
        network.ActiveConnections.ShouldBeGreaterThanOrEqualTo(2);

        (string Failure, double Milliseconds)[] failures;
        try
        {
            if (blackhole)
            {
                network.Blackhole();
                network.ActiveConnections.ShouldBeGreaterThanOrEqualTo(2);
            }
            else
            {
                await network.BlockAsync(token).ConfigureAwait(true);
                network.ActiveConnections.ShouldBe(0);
                network.DisconnectedConnections.ShouldBeGreaterThanOrEqualTo(2);
            }

            failures = await Task.WhenAll(
                ObserveBoundedReadFailureAsync(firstStore, key, token),
                ObserveBoundedReadFailureAsync(secondStore, key, token)).ConfigureAwait(true);

            if (blackhole)
            {
                network.BlackholedBytes.ShouldBeGreaterThan(0, "real sidecar traffic must reach the silent fault");
                network.DisconnectedConnections.ShouldBe(0);
                network.RejectedConnections.ShouldBe(0);
            }
            else
            {
                network.RejectedConnections.ShouldBeGreaterThan(0);
            }
        }
        finally
        {
            network.Restore();
        }

        ReadModelEntry<Dictionary<string, int>>[] after = await Task.WhenAll(
            ReadbackAsync(firstStore, key, token), ReadbackAsync(secondStore, key, token)).ConfigureAwait(true);
        foreach (ReadModelEntry<Dictionary<string, int>> readback in after)
        {
            AssertState(readback, 1, before.ETag);
        }

        await SaveVersionAsync(firstStore, key, 2, token).ConfigureAwait(true);
        ReadModelEntry<Dictionary<string, int>> updated = await ReadbackAsync(firstStore, key, token).ConfigureAwait(true);
        AssertState(updated, 2);
        updated.ETag.ShouldNotBe(before.ETag);
        AssertState(await ReadbackAsync(secondStore, key, token).ConfigureAwait(true), 2, updated.ETag);

        await fixture.CaptureEvidenceAsync(blackhole ? "shared-state-store-blackhole" : "shared-state-store-reset", startedUtc, new
        {
            FirstRead = new { failures[0].Failure, failures[0].Milliseconds },
            SecondRead = new { failures[1].Failure, failures[1].Milliseconds },
            network.DisconnectedConnections,
            network.RejectedConnections,
            network.BlackholedBytes,
            PersistedVersion = 1,
            PersistedETagUnchangedOnBothSidecars = true,
            PostRecoveryVersion = 2,
            PostRecoveryETagChangedAndAgreesOnBothSidecars = true,
            Scope = "state-store-only",
        }, token).ConfigureAwait(true);
    }

    /// <summary>Reads state persisted by the surviving sidecar while the second replica was stopped.</summary>
    [Fact]
    public async Task SharedStateStore_RestartedReplicaReadsVersionPersistedWhileOffline()
    {
        DateTimeOffset startedUtc = DateTimeOffset.UtcNow;
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        cancellation.CancelAfter(TimeSpan.FromMinutes(2));
        CancellationToken token = cancellation.Token;
        await using var fixture = await SignalRDaprDistributionFixture.StartAsync([], token).ConfigureAwait(true);
        using DaprClient firstClient = CreateStateClient(fixture.First);
        using DaprClient originalSecondClient = CreateStateClient(fixture.Second);
        var firstStore = new DaprReadModelStore(firstClient);
        var secondStore = new DaprReadModelStore(originalSecondClient);
        string key = $"state-restart:{Guid.NewGuid():N}";
        await SaveVersionAsync(firstStore, key, 1, token).ConfigureAwait(true);
        ReadModelEntry<Dictionary<string, int>> before = await ReadbackAsync(secondStore, key, token).ConfigureAwait(true);
        AssertState(before, 1);

        int originalApp = fixture.Second.ApplicationProcessId;
        int originalSidecar = fixture.Second.SidecarProcessId;
        await fixture.Second.StopAsync().ConfigureAwait(true);
        await SaveVersionAsync(firstStore, key, 2, token).ConfigureAwait(true);
        ReadModelEntry<Dictionary<string, int>> updated = await ReadbackAsync(firstStore, key, token).ConfigureAwait(true);
        AssertState(updated, 2);
        updated.ETag.ShouldNotBe(before.ETag);

        await fixture.StartSecondAsync(token).ConfigureAwait(true);
        fixture.Second.ApplicationProcessId.ShouldNotBe(originalApp);
        fixture.Second.SidecarProcessId.ShouldNotBe(originalSidecar);
        AssertState(await ReadbackAsync(secondStore, key, token).ConfigureAwait(true), 2, updated.ETag);

        await fixture.CaptureEvidenceAsync("replica-restart-state-readback", startedUtc, new
        {
            OriginalApplicationProcessId = originalApp,
            OriginalSidecarProcessId = originalSidecar,
            RestartedApplicationProcessId = fixture.Second.ApplicationProcessId,
            RestartedSidecarProcessId = fixture.Second.SidecarProcessId,
            PersistedVersion = 2,
            PersistedETagMatchesSurvivingSidecar = true,
            Scope = "state-store-only",
        }, token).ConfigureAwait(true);
    }

    [Fact]
    public async Task SignalR_AppRestart_RequiresReauthorizationAndNewGroupMembership()
    {
        DateTimeOffset startedUtc = DateTimeOffset.UtcNow;
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        cancellation.CancelAfter(TimeSpan.FromMinutes(2));
        CancellationToken token = cancellation.Token;
        string tenant = $"tenant-a-{Guid.NewGuid():N}";
        string otherTenant = $"tenant-b-{Guid.NewGuid():N}";
        const string projection = "counter";
        const string scope = "counter-status";
        await using var fixture = await SignalRDaprDistributionFixture.StartAsync([], token).ConfigureAwait(true);
        SignalRDaprDistributionNode node = fixture.Second;
        using var client = new HttpClient { BaseAddress = node.AppEndpoint };
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer",
            TestJwtTokenGenerator.GenerateToken(tenants: [tenant], permissions: ["query:read"]));

        var notices = Channel.CreateUnbounded<string>();
        await using HubConnection original = CreateConnection(node.AppEndpoint, tenant, notices.Writer);
        await original.StartAsync(token).ConfigureAwait(true);
        await JoinAsync(original, tenant).ConfigureAwait(true);
        int firstProcess = node.ApplicationProcessId;
        await BroadcastAndReadAsync("before", firstProcess).ConfigureAwait(true);

        var disconnected = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        original.Closed += _ => { disconnected.TrySetResult(); return Task.CompletedTask; };
        await node.RestartApplicationAsync(token).ConfigureAwait(true);
        await disconnected.Task.WaitAsync(TimeSpan.FromSeconds(10), token).ConfigureAwait(true);
        int restartedProcess = node.ApplicationProcessId;
        restartedProcess.ShouldNotBe(firstProcess);

        await using HubConnection reconnected = CreateConnection(node.AppEndpoint, tenant, notices.Writer);
        var foreignNotices = Channel.CreateUnbounded<string>();
        await using HubConnection foreign = CreateConnection(node.AppEndpoint, otherTenant, foreignNotices.Writer);
        await reconnected.StartAsync(token).ConfigureAwait(true);
        await foreign.StartAsync(token).ConfigureAwait(true);
        await JoinAsync(foreign, otherTenant).ConfigureAwait(true);
        await AssertConnectionDenialsAsync(node.AppEndpoint, foreign, reconnected, tenant, projection, scope, token).ConfigureAwait(true);

        await BroadcastAsync("before-rejoin", restartedProcess).ConfigureAwait(true);
        await AssertNoNotificationAsync(notices.Reader, token).ConfigureAwait(true);
        await JoinAsync(reconnected, tenant).ConfigureAwait(true);
        await BroadcastAndReadAsync("after-rejoin", restartedProcess).ConfigureAwait(true);
        await AssertNoNotificationAsync(foreignNotices.Reader, token).ConfigureAwait(true);

        await fixture.CaptureEvidenceAsync("local-signalr-application-restart", startedUtc, new
        {
            InitialProcessId = firstProcess,
            RestartedProcessId = restartedProcess,
            RequiresRejoin = true,
            ForeignTenantDenied = true,
            AnonymousAndExpiredDenied = true,
            TenantlessAndMalformedJoinsDenied = true,
            DenialsDoNotEchoRequestedTenant = true,
            Scope = "development-local-hub-only",
        }, token).ConfigureAwait(true);

        async Task JoinAsync(HubConnection connection, string scopeTenant)
        {
            await connection.InvokeAsync("JoinGroup", projection, scopeTenant, token).ConfigureAwait(true);
            await connection.InvokeAsync("JoinGroupScoped", projection, scopeTenant, scope, token).ConfigureAwait(true);
        }

        async Task BroadcastAsync(string marker, int process)
        {
            SignalRRuntimeProofBroadcastRequest[] requests = [new(projection, tenant),
                new(projection, tenant, scope, new Dictionary<string, string>(StringComparer.Ordinal) { ["marker"] = marker })];
            foreach (SignalRRuntimeProofBroadcastRequest request in requests)
            {
                using HttpResponseMessage response = await client.PostAsJsonAsync("/_test/signalr/runtime-proof/broadcast", request, token).ConfigureAwait(true);
                response.StatusCode.ShouldBe(HttpStatusCode.OK);
                (await response.Content.ReadFromJsonAsync<SignalRRuntimeProofBroadcastResult>(token).ConfigureAwait(true)).ShouldNotBeNull().ProcessId.ShouldBe(process);
            }
        }

        async Task BroadcastAndReadAsync(string marker, int process)
        {
            await BroadcastAsync(marker, process).ConfigureAwait(true);
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(token);
            timeout.CancelAfter(TimeSpan.FromSeconds(10));
            (await notices.Reader.ReadAsync(timeout.Token).ConfigureAwait(true)).ShouldBe($"{projection}:{tenant}");
            (await notices.Reader.ReadAsync(timeout.Token).ConfigureAwait(true)).ShouldBe($"{projection}:{tenant}:{scope}:{marker}");
        }
    }

    private static async Task AssertConnectionDenialsAsync(
        Uri endpoint, HubConnection foreign, HubConnection authorized, string tenant, string projection, string scope, CancellationToken token)
    {
        Uri hubUri = new(endpoint, "/hubs/projection-changes");
        await using HubConnection anonymous = new HubConnectionBuilder().WithUrl(hubUri).Build();
        (await Should.ThrowAsync<HttpRequestException>(() => anonymous.StartAsync(token)).ConfigureAwait(true))
            .StatusCode.ShouldBe(HttpStatusCode.Unauthorized);

        string expiredToken = TestJwtTokenGenerator.GenerateToken(
            tenants: [tenant], permissions: ["query:read"], expires: DateTime.UtcNow.AddMinutes(-10));
        await using HubConnection expired = new HubConnectionBuilder()
            .WithUrl(hubUri, options => options.AccessTokenProvider = () => Task.FromResult<string?>(expiredToken)).Build();
        (await Should.ThrowAsync<HttpRequestException>(() => expired.StartAsync(token)).ConfigureAwait(true))
            .StatusCode.ShouldBe(HttpStatusCode.Unauthorized);

        string tenantlessToken = TestJwtTokenGenerator.GenerateToken(tenants: [], permissions: ["query:read"]);
        await using HubConnection tenantless = new HubConnectionBuilder()
            .WithUrl(hubUri, options => options.AccessTokenProvider = () => Task.FromResult<string?>(tenantlessToken)).Build();
        await tenantless.StartAsync(token).ConfigureAwait(true);
        foreach (HubConnection denied in new[] { foreign, tenantless })
        {
            (await Should.ThrowAsync<HubException>(() => denied.InvokeAsync("JoinGroup", projection, tenant, token)).ConfigureAwait(true))
                .Message.ShouldNotContain(tenant);
            (await Should.ThrowAsync<HubException>(() => denied.InvokeAsync("JoinGroupScoped", projection, tenant, scope, token)).ConfigureAwait(true))
                .Message.ShouldNotContain(tenant);
        }

        const string malformed = "malformed:tenant";
        (await Should.ThrowAsync<HubException>(() => authorized.InvokeAsync("JoinGroup", projection, malformed, token)).ConfigureAwait(true))
            .Message.ShouldNotContain(malformed);
    }

    private static DaprClient CreateStateClient(SignalRDaprDistributionNode node) => new DaprClientBuilder()
        .UseGrpcEndpoint(node.DaprGrpcEndpoint).Build();

    private static Task SaveVersionAsync(DaprReadModelStore store, string key, int version, CancellationToken token) =>
        store.SaveAsync(StateStoreName, key, new Dictionary<string, int>(StringComparer.Ordinal) { ["version"] = version }, token);

    private static void AssertState(ReadModelEntry<Dictionary<string, int>> entry, int version, string? expectedETag = null)
    {
        entry.Value.ShouldNotBeNull()["version"].ShouldBe(version);
        entry.ETag.ShouldNotBeNullOrWhiteSpace();
        if (expectedETag is not null)
        {
            entry.ETag.ShouldBe(expectedETag);
        }
    }

    private static async Task<(string Failure, double Milliseconds)> ObserveBoundedReadFailureAsync(
        DaprReadModelStore store, string key, CancellationToken token)
    {
        TimeSpan readBudget = TimeSpan.FromSeconds(2);
        using var budget = CancellationTokenSource.CreateLinkedTokenSource(token);
        budget.CancelAfter(readBudget);
        long started = Stopwatch.GetTimestamp();
        try
        {
            _ = await store.GetAsync<Dictionary<string, int>>(StateStoreName, key, budget.Token)
                .WaitAsync(TimeSpan.FromSeconds(5), token).ConfigureAwait(false);
        }
        catch (Exception exception) when (!token.IsCancellationRequested &&
            (exception is DaprException || (exception is OperationCanceledException && budget.IsCancellationRequested)))
        {
            TimeSpan elapsed = Stopwatch.GetElapsedTime(started);
            elapsed.ShouldBeLessThanOrEqualTo(readBudget + TimeSpan.FromMilliseconds(500),
                "the Dapr client must complete near the cancellation deadline, allowing for timer and continuation scheduling");
            return (exception.GetType().Name, elapsed.TotalMilliseconds);
        }

        throw new InvalidOperationException("A read completed successfully while the sidecar's only state-store route was faulted.");
    }

    private static async Task<ReadModelEntry<Dictionary<string, int>>> ReadbackAsync(DaprReadModelStore store, string key, CancellationToken token)
    {
        using var budget = CancellationTokenSource.CreateLinkedTokenSource(token);
        budget.CancelAfter(TimeSpan.FromSeconds(15));
        while (true)
        {
            try
            {
                return await store.GetAsync<Dictionary<string, int>>(StateStoreName, key, budget.Token).ConfigureAwait(false);
            }
            catch (DaprException) when (!budget.IsCancellationRequested)
            {
                await Task.Delay(TimeSpan.FromMilliseconds(250), budget.Token).ConfigureAwait(false);
            }
        }
    }

    private static async Task AssertNoNotificationAsync(ChannelReader<string> reader, CancellationToken token)
    {
        using var quiet = CancellationTokenSource.CreateLinkedTokenSource(token);
        quiet.CancelAfter(TimeSpan.FromSeconds(1));
        try
        {
            (await reader.WaitToReadAsync(quiet.Token).ConfigureAwait(true)).ShouldBeFalse();
        }
        catch (OperationCanceledException) when (!token.IsCancellationRequested)
        {
            // The observation window elapsed with no notification.
        }
    }

    private static HubConnection CreateConnection(Uri endpoint, string tenant, ChannelWriter<string> unexpected)
    {
        string token = TestJwtTokenGenerator.GenerateToken(tenants: [tenant], permissions: ["query:read"]);
        HubConnection connection = new HubConnectionBuilder()
            .WithUrl(new Uri(endpoint, "/hubs/projection-changes"), options =>
                options.AccessTokenProvider = () => Task.FromResult<string?>(token))
            .Build();
        connection.On<string, string>("ProjectionChanged", (projection, scopeTenant) => unexpected.TryWrite($"{projection}:{scopeTenant}"));
        connection.On<string, string, string?, IReadOnlyDictionary<string, string>>("ProjectionChangedDetail",
            (projection, scopeTenant, scope, metadata) => unexpected.TryWrite($"{projection}:{scopeTenant}:{scope}:{metadata.GetValueOrDefault("marker")}"));
        return connection;
    }
}
