extern alias admin;

using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;

using Hexalith.EventStore.Server.Tests.TestUtilities;

using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;

using System.Diagnostics;
using System.Globalization;
using System.Text.Json;

using Dapr;
using Dapr.Actors;
using Dapr.Actors.Client;
using Dapr.Client;

using Hexalith.Commons.UniqueIds;
using Hexalith.EventStore.Admin.Abstractions.Models.Common;
using Hexalith.EventStore.Admin.Abstractions.Models.Storage;
using Hexalith.EventStore.Admin.Abstractions.Models.Streams;
using Hexalith.EventStore.Admin.Abstractions.Services;
using Hexalith.EventStore.Admin.Server.Configuration;
using Hexalith.EventStore.Admin.Server.Services;
using Hexalith.EventStore.Commands;
using Hexalith.EventStore.Contracts.Commands;
using Hexalith.EventStore.Contracts.Identity;
using Hexalith.EventStore.Contracts.Routing;
using Hexalith.EventStore.Indexes;
using Hexalith.EventStore.Server.Actors;
using Hexalith.EventStore.Server.Commands;
using Hexalith.EventStore.Server.Configuration;
using Hexalith.EventStore.Server.Events;
using Hexalith.EventStore.Server.Identity;
using Hexalith.EventStore.Server.LiveSidecar.Tests.Fixtures;
using Hexalith.EventStore.Server.Pipeline;
using Hexalith.EventStore.Server.Pipeline.Commands;
using Hexalith.EventStore.Server.Projections;
using Hexalith.EventStore.ServiceDefaults.Authentication;
using Hexalith.EventStore.Services;
using Hexalith.EventStore.Testing.Integration;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;

using NSubstitute;

using Shouldly;

namespace Hexalith.EventStore.Server.LiveSidecar.Tests.Integration;

/// <summary>Verifies the stream activity index against a live Dapr Redis store.</summary>
[Trait("Category", "LiveSidecar")]
public sealed class StreamActivityLiveSidecarTests(ITestOutputHelper output)
{
    private const string Store = "statestore";
    private const string LegacyRecentKey = "admin:stream-activity:all";
    private static readonly JsonSerializerOptions _json = new(JsonSerializerDefaults.Web);

    /// <summary>Checks two hosts, real persisted bytes and native side effects through a state outage.</summary>
    [Fact]
    public async Task InvocationOnlyReadsPersistedPositionsWithoutMutation()
    {
        const string path = "/api/v1/admin/streams/GetRecentlyActiveStreams?tenantId=TENANT-A";
        var ct = TestContext.Current.CancellationToken;
        await using var fixture = new DaprTestContainerFixture();
        await fixture.InitializeAsync();
        fixture.SetupCounterDomain();
        DaprClient state = fixture.Services.GetRequiredService<DaprClient>();
        SubmitCommandHandler tracked = CreateSubmission(fixture, CreateTracker(state));
        foreach (var stream in new[]
        {
            new AggregateIdentity("tenant-a", "counter", "Case"),
            new AggregateIdentity("tenant-a", "counter", "case"),
            new AggregateIdentity("all", "counter", "outside"),
        })
        {
            _ = await SubmitAndReadStatusAsync(fixture, tracked, stream, ct);
        }

        async Task<byte[]> ReadBytesAsync()
            => (await fixture.Services.GetRequiredService<DaprClient>().GetByteStateAsync(
                Store, StreamActivityIndexKeys.VerifiedRecent, ConsistencyMode.Strong, cancellationToken: ct)).ToArray();

        byte[] before = await ReadBytesAsync();
        var rows = JsonSerializer.Deserialize<List<StreamSummary>>(before, _json).ShouldNotBeNull();
        rows.Count.ShouldBe(3);
        // Record attempts before transport, including when there is no sidecar to emit metrics.
        // Only the verified strong read is forwarded. Readback above uses the fixture client directly.
        using DaprClient observed = Substitute.For<DaprClient>();
        observed.JsonSerializerOptions.Returns(state.JsonSerializerOptions);
        observed.GetByteStateAsync(Store, StreamActivityIndexKeys.VerifiedRecent, ConsistencyMode.Strong,
            cancellationToken: Arg.Any<CancellationToken>()).Returns(call => state.GetByteStateAsync(
                Store, StreamActivityIndexKeys.VerifiedRecent, ConsistencyMode.Strong,
                cancellationToken: call.Arg<CancellationToken>()));
        Type[] protectedServices =
        [
            typeof(IActorProxyFactory), typeof(IStreamActivityTracker), typeof(IProjectionRebuildOrchestrator),
            typeof(INamedProjectionCatalogRefresher), typeof(IIdempotencyAdmissionCoordinator),
            typeof(IIdentityAdmissionSigner), typeof(ITrustedEffectAuditSink), typeof(IProjectionDeliveryRetryScheduler),
            typeof(IProjectionActivationOutbox),
        ];
        var observers = protectedServices.ToDictionary(type => type, type => Substitute.For([type], []));
        var ownerIssuer = Substitute.For<IWorkloadAssertionIssuer>();
        // Hold both app clocks steady so periodic projection scans cannot run during the outage.
        // The real sidecar and the HTTP cancellation deadlines still use wall time.
        var clock = new FakeTimeProvider(DateTimeOffset.UtcNow);
        await using var owner = new ActivityOwnerFactory(observed, services =>
        {
            services.AddSingleton<TimeProvider>(clock);
            foreach (var (type, observer) in observers) services.AddSingleton(type, observer);
            services.AddSingleton(ownerIssuer);
            // Simulate an existing healthy dependency without probing the state store.
            services.Configure<HealthCheckServiceOptions>(checks => checks.Registrations.Clear());
            services.AddHealthChecks().AddCheck("fixture", () => HealthCheckResult.Healthy(), tags: ["ready"]);
        });
        int port = new Uri(fixture.DaprHttpEndpoint).Port;
        string sidecarToken = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
        using var channel = new ActivityAppChannel(owner, port, sidecarToken);
        var issuer = Substitute.For<IWorkloadAssertionIssuer>();
        await using var host = new WebApplicationFactory<admin::Program>().WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Development");
            builder.ConfigureAppConfiguration((_, config) => config.AddInMemoryCollection(owner.Settings)
                .AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["DAPR_HTTP_PORT"] = port.ToString(CultureInfo.InvariantCulture),
                    ["DAPR_API_TOKEN"] = sidecarToken,
                }));
            builder.ConfigureServices(services =>
            {
                services.AddSingleton<TimeProvider>(clock);
                services.AddKeyedSingleton<HttpMessageHandler>("eventstore-admin-local-sidecar", channel);
                services.AddSingleton<JwtWorkloadAssertionIssuer>();
                services.AddSingleton<IWorkloadAssertionIssuer>(provider =>
                {
                    var real = provider.GetRequiredService<JwtWorkloadAssertionIssuer>();
                    issuer.IssueAsync(Arg.Any<WorkloadAssertionRequest>(), Arg.Any<CancellationToken>())
                        .Returns(call => real.IssueAsync(call.Arg<WorkloadAssertionRequest>(), call.Arg<CancellationToken>()));
                    return issuer;
                });
            });
        });
        using HttpClient client = host.CreateClient();
        using HttpClient receiver = owner.CreateClient();
        var registrations = host.Services.GetRequiredService<IServiceProviderIsService>();
        foreach (Type type in protectedServices.Append(typeof(DaprClient)).Append(typeof(IConsistencyCommandService))
            .Append(typeof(IProjectionCommandService)).Append(typeof(IStorageCommandService)))
        {
            registrations.IsService(type).ShouldBeFalse(type.Name);
        }

        void AssertReadOnly(int reads)
        {
            foreach (var (type, observer) in observers)
            {
                observer.ReceivedCalls().Select(call => call.GetMethodInfo().Name).ShouldBeEmpty(type.Name);
            }
            ownerIssuer.ReceivedCalls().ShouldBeEmpty();
            issuer.ReceivedCalls().Count().ShouldBe(2); // Only the two Admin readiness probes.
            var calls = observed.ReceivedCalls().Select(call => call.GetMethodInfo().Name)
                .Where(name => name is not (nameof(DaprClient.GetConfiguration) or "get_JsonSerializerOptions"));
            calls.ShouldBe(Enumerable.Repeat(nameof(DaprClient.GetByteStateAsync), reads));
        }

        var attempts = await fixture.CaptureNativeAttemptsAsync();
        (await client.GetAsync("/ready", ct)).StatusCode.ShouldBe(HttpStatusCode.ServiceUnavailable);
        (await receiver.GetAsync("/ready", ct)).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await client.GetAsync("/ready", ct)).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await client.GetAsync(path, ct)).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        client.DefaultRequestHeaders.Authorization = new("Bearer", owner.Human(permission: "query:read", domain: "counter"));
        (await client.GetAsync(path, ct)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        channel.Calls.ShouldBe(0);
        AssertReadOnly(0);
        (await ReadBytesAsync()).ShouldBe(before);
        client.DefaultRequestHeaders.Authorization = new("Bearer", owner.Human(domain: "counter"));
        const string paged = path + "&count=1";
        var first = (await client.GetFromJsonAsync<StreamActivityPage>(paged, ct)).ShouldNotBeNull();
        first.TotalCount.ShouldBe(2);
        var second = (await client.GetFromJsonAsync<StreamActivityPage>(
            paged + "&continuationToken=" + first.ContinuationToken.ShouldNotBeNull(), ct)).ShouldNotBeNull();
        second.TotalCount.ShouldBe(2);
        second.ContinuationToken.ShouldBeNull();
        StreamActivity[] selected = [first.Items.Single(), second.Items.Single()];
        selected.Select(x => x.AggregateId).ShouldBe(rows.Where(x => x.TenantId == "tenant-a").Select(x => x.AggregateId));
        selected.Select(x => x.AggregateId).Order(StringComparer.Ordinal).ShouldBe(["Case", "case"]);
        foreach (StreamActivity item in selected)
        {
            item.TenantId.ShouldBe("tenant-a");
            StreamSummary saved = rows.Single(x => x.TenantId == "tenant-a" && x.AggregateId == item.AggregateId);
            item.CommittedPosition.ShouldBe(saved.LastEventSequence);
            item.LastActivityUtc.ShouldBe(saved.LastActivityUtc);
        }
        (await ReadBytesAsync()).ShouldBe(before);
        string allPath = path.Replace("TENANT-A", "ALL", StringComparison.Ordinal);
        (await client.GetAsync(allPath, ct)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        channel.Calls.ShouldBe(2);
        AssertReadOnly(2);
        (await ReadBytesAsync()).ShouldBe(before);
        // Bypass Admin admission while retaining the sidecar channel and a valid human for the wrong tenant.
        using var direct = new HttpClient(channel, disposeHandler: false)
        {
            BaseAddress = new Uri($"http://127.0.0.1:{port}/v1.0/invoke/eventstore/method/internal/admin/v1/"),
        };
        direct.DefaultRequestHeaders.Add("dapr-api-token", sidecarToken);
        direct.DefaultRequestHeaders.Authorization = client.DefaultRequestHeaders.Authorization;
        (await direct.GetAsync("streams/activity?tenantId=all", ct)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        channel.Calls.ShouldBe(3);
        AssertReadOnly(2);
        (await ReadBytesAsync()).ShouldBe(before);

        client.DefaultRequestHeaders.Authorization = new("Bearer", owner.Human(tenant: "all", domain: "counter"));
        var literal = (await client.GetFromJsonAsync<StreamActivityPage>(allPath, ct)).ShouldNotBeNull();
        literal.TotalCount.ShouldBe(1);
        literal.Items.Single().TenantId.ShouldBe("all");
        literal.Items.Single().AggregateId.ShouldBe("outside");
        literal.Items.Single().CommittedPosition.ShouldBe(rows.Single(row => row.TenantId == "all").LastEventSequence);
        AssertReadOnly(3);
        client.DefaultRequestHeaders.Authorization = new("Bearer", owner.Human(domain: "counter"));
        (await ReadBytesAsync()).ShouldBe(before);
        var delta = DaprTestContainerFixture.NativeAttemptDelta(attempts, await fixture.CaptureNativeAttemptsAsync());
        delta.Where(entry => entry.Value != 0 && (entry.Key.Contains("actor_method", StringComparison.Ordinal)
            || entry.Key.EndsWith("/SaveState", StringComparison.Ordinal)
            || entry.Key.EndsWith("/DeleteState", StringComparison.Ordinal)
            || entry.Key.EndsWith("/ExecuteStateTransaction", StringComparison.Ordinal))).ShouldBeEmpty();

        await fixture.StopPrimaryHostAndSidecarAsync();
        (await client.GetAsync(path, ct)).StatusCode.ShouldBe(HttpStatusCode.ServiceUnavailable);
        channel.Calls.ShouldBe(5);
        AssertReadOnly(4);
        await fixture.RestartHostAndSidecarAsync();
        state = fixture.Services.GetRequiredService<DaprClient>();
        (await client.GetAsync(path, ct)).StatusCode.ShouldBe(HttpStatusCode.OK);
        AssertReadOnly(5);
        (await ReadBytesAsync()).ShouldBe(before);
    }

    /// <summary>Matches case-distinct, evicted and replayed index entries to persisted actor events.</summary>
    [Fact]
    public async Task CommittedActivitySurvivesCaseDistinctionEvictionAndReplay()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        await using var fixture = new DaprTestContainerFixture();
        await fixture.InitializeAsync();
        fixture.SetupCounterDomain();
        DaprClient client = fixture.Services.GetRequiredService<DaprClient>();
        DaprStreamActivityTracker tracker = CreateTracker(client);
        DaprStreamQueryService tenantStreamQuery = CreateStreamQueryService(client);
        DaprStreamQueryService platformStreamQuery = CreateStreamQueryService(client, AdminPlatformScopeCatalog.Namespace);
        DaprStorageQueryService storageQuery = CreateStorageQueryService(client);
        DaprStorageQueryService platformStorageQuery = CreateStorageQueryService(client, AdminPlatformScopeCatalog.Namespace);
        SubmitCommandHandler untracked = CreateSubmission(fixture, tracker: null);
        SubmitCommandHandler tracked = CreateSubmission(fixture, tracker);
        var lower = new AggregateIdentity("TENANT-A", "COUNTER", "activity-case");
        var upper = new AggregateIdentity("tenant-a", "counter", "Activity-Case");
        var newest = new AggregateIdentity("tenant-a", "counter", "activity-eviction-trigger");

        var legacy = new StreamSummary(lower.TenantId, lower.Domain, "ACTIVITY-CASE", 99,
            DateTimeOffset.UtcNow, 99, HasSnapshot: false, StreamStatus.Active);
        await client.SaveStateAsync(Store, LegacyRecentKey, new[] { legacy }, cancellationToken: ct);
        await client.SaveStateAsync(Store, "admin:storage-overview:all",
            new StorageOverview(99, null, [new TenantStorageInfo(lower.TenantId, 99, null, null)], 1), cancellationToken: ct);
        (await tenantStreamQuery.GetRecentlyActiveStreamsAsync(lower.TenantId, null, 1000, ct)).Items.ShouldBeEmpty();
        (await storageQuery.GetStorageOverviewAsync(lower.TenantId, ct)).IndexStatus.ShouldBe(StorageIndexStatus.MissingWriter);
        (await storageQuery.GetHotStreamsAsync(lower.TenantId, 100, ct)).ShouldBeEmpty();

        for (int sequence = 1; sequence < 7; sequence++)
        {
            await untracked.Handle(NewIncrement(lower), ct);
        }

        CommandStatusRecord atSeven = await SubmitAndReadStatusAsync(fixture, tracked, lower, ct);
        atSeven.CommittedEventSequence.ShouldBe(7);
        _ = await SubmitAndReadStatusAsync(fixture, tracked, upper, ct);
        PagedResult<StreamSummary> beforeEvictionPage = await tenantStreamQuery.GetRecentlyActiveStreamsAsync("TENANT-A", null, 1000, ct);
        beforeEvictionPage.Items.Count.ShouldBe(2);
        await AssertCommittedStreamAsync(fixture, beforeEvictionPage.Items, lower, 7);
        await AssertCommittedStreamAsync(fixture, beforeEvictionPage.Items, upper, 1);
        await AssertStorageAsync(storageQuery, platformStorageQuery, ct, (lower, 7), (upper, 1));

        // Fill only the recent-view window so the next observed stream evicts the row at head 7.
        // The three observed actor streams still supply all evidence for the storage totals.
        DateTimeOffset newerThanSeven = atSeven.Timestamp.AddTicks(1);
        List<StreamSummary> beforeEviction = [.. beforeEvictionPage.Items];
        beforeEviction.AddRange(Enumerable.Range(1, 998).Select(i =>
            new StreamSummary(lower.TenantId, lower.Domain, $"window-fixture-{i}", 1, newerThanSeven, 1,
                HasSnapshot: false, StreamStatus.Active)));
        (_, string recentTag) = await client.GetStateAndETagAsync<List<StreamSummary>>(
            Store, StreamActivityIndexKeys.VerifiedRecent, ConsistencyMode.Strong, cancellationToken: ct);
        (await client.TrySaveStateAsync(Store, StreamActivityIndexKeys.VerifiedRecent, beforeEviction, recentTag,
            cancellationToken: ct)).ShouldBeTrue();
        _ = await SubmitAndReadStatusAsync(fixture, tracked, newest, ct);
        PagedResult<StreamSummary> evicted = await platformStreamQuery.GetRecentlyActiveStreamsAsync(null, null, 1000, ct);
        evicted.Items.Count.ShouldBe(1000);
        evicted.Items.ShouldNotContain(row => row.AggregateId == lower.AggregateId);
        (await GetActor(fixture, lower).GetStreamMetadataAsync()).CurrentSequence.ShouldBe(7);
        await AssertStorageAsync(storageQuery, platformStorageQuery, ct, (lower, 7), (upper, 1), (newest, 1));

        CommandStatusRecord atEight = await SubmitAndReadStatusAsync(fixture, tracked, lower, ct);
        atEight.CommittedEventSequence.ShouldBe(8);
        long newHead = atEight.CommittedEventSequence!.Value;
        DaprStreamActivityTracker replayTracker = CreateTracker(client);
        await replayTracker.TrackCommittedAsync(lower, newHead, atEight.EventCount!.Value, atEight.Timestamp.AddMinutes(5), ct);
        await replayTracker.TrackCommittedAsync(lower, atSeven.CommittedEventSequence!.Value, atSeven.EventCount!.Value,
            atEight.Timestamp.AddMinutes(10), ct);

        PagedResult<StreamSummary> afterReplay = await tenantStreamQuery.GetRecentlyActiveStreamsAsync(lower.TenantId, null, 1000, ct);
        afterReplay.Items.Count.ShouldBe(1000);
        afterReplay.Items[0].AggregateId.ShouldBe(lower.AggregateId);
        afterReplay.Items[0].LastActivityUtc.ShouldBe(atEight.Timestamp);
        await AssertCommittedStreamAsync(fixture, afterReplay.Items, lower, 8);
        await AssertCommittedStreamAsync(fixture, afterReplay.Items, upper, 1);
        await AssertCommittedStreamAsync(fixture, afterReplay.Items, newest, 1);
        await AssertStorageAsync(storageQuery, platformStorageQuery, ct, (lower, 8), (upper, 1), (newest, 1));
        (await ReadIndexAsync<List<StreamSummary>>(client, LegacyRecentKey, ct)).ShouldBe([legacy]);
    }

    /// <summary>Confirms legacy mirror overwrites after population cannot contaminate verified Admin queries or subsequent appends.</summary>
    [Fact]
    public async Task PostPopulationLegacyMirrorOverwritesDoNotContaminateVerifiedStorageQueriesOrNextAppend()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        await using var fixture = new DaprTestContainerFixture();
        await fixture.InitializeAsync();
        fixture.SetupCounterDomain();
        DaprClient client = fixture.Services.GetRequiredService<DaprClient>();
        DaprStreamActivityTracker tracker = CreateTracker(client);
        DaprStreamQueryService streamQuery = CreateStreamQueryService(client);
        DaprStorageQueryService storageQuery = CreateStorageQueryService(client);
        DaprStorageQueryService platformStorageQuery = CreateStorageQueryService(client, AdminPlatformScopeCatalog.Namespace);
        SubmitCommandHandler tracked = CreateSubmission(fixture, tracker);
        var stream = new AggregateIdentity("tenant-a", "counter", "rollback-isolation");

        CommandStatusRecord first = await SubmitAndReadStatusAsync(fixture, tracked, stream, ct);
        first.CommittedEventSequence.ShouldBe(1);
        await AssertStorageAsync(storageQuery, platformStorageQuery, ct, (stream, 1));

        // Simulate a legacy writer rollback overwriting legacy colliding keys after versioned generation population.
        var bogusHot = new List<StreamStorageInfo>
        {
            new(stream.TenantId, stream.Domain, "legacy-contaminated", "CounterAggregate", 999, null, false, null),
        };
        var bogusOverview = new StorageOverview(999, null, [new TenantStorageInfo(stream.TenantId, 999, null, null)], 50);
        foreach (string scope in new[] { "all", stream.TenantId })
        {
            await client.SaveStateAsync(Store, $"admin:storage-overview:{scope}", bogusOverview, cancellationToken: ct);
            await client.SaveStateAsync(Store, $"admin:storage-hot-streams:{scope}", bogusHot, cancellationToken: ct);
            await client.SaveStateAsync(Store, $"admin:storage-stream-count:{scope}", 50L, cancellationToken: ct);
        }

        await client.SaveStateAsync(Store, LegacyRecentKey,
            new[] { new StreamSummary(stream.TenantId, stream.Domain, "legacy-contaminated", 999, DateTimeOffset.UtcNow, 999, false, StreamStatus.Active) },
            cancellationToken: ct);

        // Verified Admin queries ignore the contaminated legacy keys.
        PagedResult<StreamSummary> beforeNextAppend = await streamQuery.GetRecentlyActiveStreamsAsync(stream.TenantId, null, 100, ct);
        await AssertCommittedStreamAsync(fixture, beforeNextAppend.Items, stream, 1);
        await AssertStorageAsync(storageQuery, platformStorageQuery, ct, (stream, 1));

        // Next verified append computes totals from isolated v3 scope + watermark and updates versioned v2 companion keys.
        CommandStatusRecord second = await SubmitAndReadStatusAsync(fixture, tracked, stream, ct);
        second.CommittedEventSequence.ShouldBe(2);

        PagedResult<StreamSummary> afterNextAppend = await streamQuery.GetRecentlyActiveStreamsAsync(stream.TenantId, null, 100, ct);
        await AssertCommittedStreamAsync(fixture, afterNextAppend.Items, stream, 2);
        await AssertStorageAsync(storageQuery, platformStorageQuery, ct, (stream, 2));
        foreach (string? targetTenant in new string?[] { null, stream.TenantId })
        {
            StorageOverview versionedOverview = await ReadIndexAsync<StorageOverview>(client, StorageIndexKeys.StorageOverview(targetTenant), ct);
            versionedOverview.TotalEventCount.ShouldBe(2);
            versionedOverview.TotalStreamCount.ShouldBe(1);
        }
    }

    /// <summary>Verifies Story 5.15 disjoint tenant-all/global persistence, poisoned legacy containment, and real-actor rebuild against live Dapr Redis.</summary>
    [Fact]
    public async Task DisjointTenantAllAndGlobalStorageIndexesSurvivePoisonedLegacyAndRebuildAgainstLiveRedis()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        await using var fixture = new DaprTestContainerFixture();
        await fixture.InitializeAsync();
        fixture.SetupCounterDomain();
        DaprClient client = fixture.Services.GetRequiredService<DaprClient>();
        DaprStreamActivityTracker tracker = CreateTracker(client);
        var policyRepo = new DaprSnapshotPolicyRepository(
            client,
            Options.Create(new CommandStatusOptions { StateStoreName = Store }),
            NullLogger<DaprSnapshotPolicyRepository>.Instance);
        DaprStorageQueryService tenantQuery = CreateStorageQueryService(client);
        DaprStorageQueryService globalQuery = CreateStorageQueryService(client, AdminPlatformScopeCatalog.Namespace);
        SubmitCommandHandler tracked = CreateSubmission(fixture, tracker);

        // Seed poisoned legacy ":all" buckets in live Redis before versioned writes.
        var poisonedOverview = new StorageOverview(9999, null, [new TenantStorageInfo("poison", 9999, null, null)], 99);
        await client.SaveStateAsync(Store, "admin:storage-overview:all", poisonedOverview, cancellationToken: ct);
        await client.SaveStateAsync(Store, StreamActivityIndexKeys.VerifiedStorageScope("all"),
            new VerifiedStreamStorageScope(poisonedOverview, [new("poison", "counter", "poison", "CounterAggregate", 9999, null, false, null)]),
            cancellationToken: ct);
        await client.SaveStateAsync(Store, "admin:storage-snapshot-policies:all",
            new List<SnapshotPolicy> { new("poison", "counter", "CounterAggregate", 999, DateTimeOffset.UtcNow) },
            cancellationToken: ct);

        // Before writes, tenant "all" and global do not read legacy ":all".
        (await tenantQuery.GetStorageOverviewAsync("all", ct)).IndexStatus.ShouldBe(StorageIndexStatus.MissingWriter);
        (await globalQuery.GetStorageOverviewAsync(null, ct)).IndexStatus.ShouldBe(StorageIndexStatus.MissingWriter);
        _ = await Should.ThrowAsync<HttpRequestException>(() => tenantQuery.GetSnapshotPoliciesAsync("all", ct));

        // Commit real events to literal tenant "all" and "tenant-a", plus snapshot policies.
        var allStream = new AggregateIdentity("ALL", "counter", "all-counter-1");
        var tenantAStream = new AggregateIdentity("tenant-a", "counter", "a-counter-1");
        _ = await SubmitAndReadStatusAsync(fixture, tracked, allStream, ct);
        _ = await SubmitAndReadStatusAsync(fixture, tracked, allStream, ct);
        _ = await SubmitAndReadStatusAsync(fixture, tracked, tenantAStream, ct);
        (await policyRepo.SetPolicyAsync(new SnapshotPolicySetRequest("ALL", "counter", "CounterAggregate", 20), ct)).Success.ShouldBeTrue();
        (await policyRepo.SetPolicyAsync(new SnapshotPolicySetRequest("tenant-a", "counter", "CounterAggregate", 50), ct)).Success.ShouldBeTrue();

        // Scoped and global queries return exact non-double-counted totals from disjoint Redis keys.
        StorageOverview allOverview = await tenantQuery.GetStorageOverviewAsync("all", ct);
        allOverview.IndexStatus.ShouldBe(StorageIndexStatus.Populated);
        allOverview.TotalEventCount.ShouldBe(2);
        allOverview.TotalStreamCount.ShouldBe(1);
        allOverview.TenantBreakdown.ShouldHaveSingleItem().TenantId.ShouldBe("all");

        StorageOverview globalOverview = await globalQuery.GetStorageOverviewAsync(null, ct);
        globalOverview.IndexStatus.ShouldBe(StorageIndexStatus.Populated);
        globalOverview.TotalEventCount.ShouldBe(3);
        globalOverview.TotalStreamCount.ShouldBe(2);
        globalOverview.TenantBreakdown.Select(t => (t.TenantId, t.EventCount)).ShouldBe([("all", 2L), ("tenant-a", 1L)]);

        IReadOnlyList<SnapshotPolicy> allPolicies = await tenantQuery.GetSnapshotPoliciesAsync("all", ct);
        allPolicies.ShouldHaveSingleItem().IntervalEvents.ShouldBe(20);
        IReadOnlyList<SnapshotPolicy> globalPolicies = await globalQuery.GetSnapshotPoliciesAsync(null, ct);
        globalPolicies.Select(p => (p.TenantId, p.IntervalEvents)).ShouldBe([("all", 20), ("tenant-a", 50)]);

        // Delete versioned storage-activity keys in Redis and rebuild from live AggregateActor metadata.
        await client.DeleteStateAsync(Store, StorageIndexKeys.TenantVerifiedStorageScope("all"), cancellationToken: ct);
        await client.DeleteStateAsync(Store, StorageIndexKeys.TenantVerifiedStorageScope("tenant-a"), cancellationToken: ct);
        await client.DeleteStateAsync(Store, StorageIndexKeys.GlobalVerifiedStorageScope, cancellationToken: ct);
        (await globalQuery.GetStorageOverviewAsync(null, ct)).IndexStatus.ShouldBe(StorageIndexStatus.MissingWriter);

        var rebuilder = new AdminStorageIndexRebuilder(
            client,
            Options.Create(new CommandStatusOptions { StateStoreName = Store }),
            NullLogger<AdminStorageIndexRebuilder>.Instance,
            fixture.CreateObservedActorProxyFactory(),
            actorOptions: Options.Create(new EventStoreActorOptions
            {
                AggregateActorTypeName = fixture.AggregateActorTypeName,
            }));
        StorageIndexRebuildResult rebuildResult = await rebuilder.RebuildAsync(
            new StorageIndexRebuildRequest(["all", "tenant-a"]), ct);
        rebuildResult.Completed.ShouldBeTrue();

        StorageOverview rebuiltAll = await tenantQuery.GetStorageOverviewAsync("all", ct);
        rebuiltAll.TotalEventCount.ShouldBe(2);
        rebuiltAll.TotalStreamCount.ShouldBe(1);

        StorageOverview rebuiltGlobal = await globalQuery.GetStorageOverviewAsync(null, ct);
        rebuiltGlobal.TotalEventCount.ShouldBe(3);
        rebuiltGlobal.TotalStreamCount.ShouldBe(2);
        rebuiltGlobal.TenantBreakdown.Select(t => (t.TenantId, t.EventCount)).ShouldBe([("all", 2L), ("tenant-a", 1L)]);

        // Legacy poisoned ":all" remains untouched in Redis.
        (await ReadIndexAsync<StorageOverview>(client, "admin:storage-overview:all", ct)).TotalEventCount.ShouldBe(9999);
    }

    /// <summary>Confirms the Redis transaction rejects both conflicting creates and stale updates atomically.</summary>
    [Fact]
    public async Task ConditionalStateTransactionRejectsPartialWrites()
    {
        const string RowKey = "activity-probe-row";
        const string PartnerKey = "activity-probe-partner";
        CancellationToken ct = TestContext.Current.CancellationToken;
        await using var fixture = new DaprTestContainerFixture();
        await fixture.InitializeAsync();
        DaprClient client = fixture.Services.GetRequiredService<DaprClient>();

        await client.ExecuteStateTransactionAsync(Store,
            [ConditionalWrite(RowKey, 1, string.Empty)], cancellationToken: ct);
        (_, string originalTag) = await client.GetStateAndETagAsync<int>(Store, RowKey, cancellationToken: ct);
        originalTag.ShouldNotBeNullOrWhiteSpace();

        await Should.ThrowAsync<DaprException>(() => client.ExecuteStateTransactionAsync(Store,
            [ConditionalWrite(PartnerKey, 10, string.Empty), ConditionalWrite(RowKey, 2, string.Empty)], cancellationToken: ct));
        (await client.GetStateAsync<int?>(Store, PartnerKey, cancellationToken: ct)).ShouldBeNull();
        (await client.GetStateAsync<int>(Store, RowKey, cancellationToken: ct)).ShouldBe(1);

        await client.ExecuteStateTransactionAsync(Store,
            [ConditionalWrite(RowKey, 2, originalTag), ConditionalWrite(PartnerKey, 10, string.Empty)], cancellationToken: ct);
        await Should.ThrowAsync<DaprException>(() => client.ExecuteStateTransactionAsync(Store,
            [ConditionalWrite("activity-probe-retry", 3, string.Empty), ConditionalWrite(RowKey, 3, originalTag)], cancellationToken: ct));
        (await client.GetStateAsync<int?>(Store, "activity-probe-retry", cancellationToken: ct)).ShouldBeNull();
        (await client.GetStateAsync<int>(Store, RowKey, cancellationToken: ct)).ShouldBe(2);
        (await client.GetStateAsync<int>(Store, PartnerKey, cancellationToken: ct)).ShouldBe(10);
    }

    /// <summary>Measures the real submission path against a fresh live-sidecar store.</summary>
    [DaprPerformanceFact]
    public async Task SequentialActivityCommandProfile()
    {
        const int Warmup = 16;
        const int Samples = 200;
        CancellationToken ct = TestContext.Current.CancellationToken;
        await using var fixture = new DaprTestContainerFixture();
        await fixture.InitializeAsync();
        fixture.SetupCounterDomain();
        DaprClient daprClient = fixture.Services.GetRequiredService<DaprClient>();
        SubmitCommandHandler submit = CreateSubmission(fixture, CreateTracker(daprClient));
        AggregateIdentity[] streams = [.. Enumerable.Range(1, 4)
            .Select(i => new AggregateIdentity("tenant-a", "counter", $"activity-profile-{i}"))];

        for (int i = 0; i < Warmup; i++)
        {
            await submit.Handle(NewIncrement(streams[i % streams.Length]), ct);
        }

        IReadOnlyDictionary<string, long> before = await fixture.CaptureNativeAttemptsAsync();
        double[] milliseconds = new double[Samples];
        for (int i = 0; i < Samples; i++)
        {
            SubmitCommand command = NewIncrement(streams[i % streams.Length]);
            long start = Stopwatch.GetTimestamp();
            await submit.Handle(command, ct);
            milliseconds[i] = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
        }

        IReadOnlyDictionary<string, long> after = await fixture.CaptureNativeAttemptsAsync();
        IReadOnlyDictionary<string, long> attempts = DaprTestContainerFixture.NativeAttemptDelta(before, after);
        Array.Sort(milliseconds);
        output.WriteLine(FormattableString.Invariant(
            $"eventstore-7.23-redis-live-sequential warmup={Warmup} samples={Samples} streams={streams.Length} min={milliseconds[0]:F3} p50={Percentile(milliseconds, 0.50):F3} p95={Percentile(milliseconds, 0.95):F3} p99={Percentile(milliseconds, 0.99):F3} max={milliseconds[^1]:F3} ms"));
        foreach ((string method, long count) in attempts.OrderBy(pair => pair.Key, StringComparer.Ordinal))
        {
            if (count > 0)
            {
                output.WriteLine($"{method}={count.ToString(CultureInfo.InvariantCulture)}");
            }
        }

        DaprStreamQueryService streamQuery = CreateStreamQueryService(daprClient);
        DaprStorageQueryService storageQuery = CreateStorageQueryService(daprClient);
        DaprStorageQueryService platformStorageQuery = CreateStorageQueryService(daprClient, AdminPlatformScopeCatalog.Namespace);
        PagedResult<StreamSummary> recent = await streamQuery.GetRecentlyActiveStreamsAsync("tenant-a", null, 1000, ct);
        int expectedPerStream = (Warmup + Samples) / streams.Length;
        foreach (AggregateIdentity stream in streams)
        {
            await AssertCommittedStreamAsync(fixture, recent.Items, stream, expectedPerStream);
        }

        await AssertStorageAsync(storageQuery, platformStorageQuery, ct, [.. streams.Select(stream => (stream, (long)expectedPerStream))]);
    }

    private static IAggregateActor GetActor(DaprTestContainerFixture fixture, AggregateIdentity stream)
        => fixture.CreateObservedActorProxyFactory().CreateActorProxy<IAggregateActor>(
            new ActorId(stream.ActorId), fixture.AggregateActorTypeName);

    private static async Task<T> ReadIndexAsync<T>(DaprClient client, string key, CancellationToken ct)
        where T : class
        => (await client.GetStateAsync<T>(Store, key, ConsistencyMode.Strong, cancellationToken: ct)).ShouldNotBeNull();

    private static async Task AssertCommittedStreamAsync(
        DaprTestContainerFixture fixture, IReadOnlyList<StreamSummary> recent, AggregateIdentity stream, int count)
    {
        IAggregateActor actor = GetActor(fixture, stream);
        EventEnvelope[] committed = await actor.ReadEventsBoundedRangeAsync(0, count, count, 128 * 1024);
        AggregateStreamMetadata metadata = await actor.GetStreamMetadataAsync();
        metadata.Exists.ShouldBeTrue();
        metadata.CurrentSequence.ShouldBe(count);
        committed.Length.ShouldBe(count);
        for (int index = 0; index < committed.Length; index++)
        {
            EventEnvelope envelope = committed[index];
            envelope.TenantId.ShouldBe(stream.TenantId);
            envelope.Domain.ShouldBe(stream.Domain);
            envelope.AggregateId.ShouldBe(stream.AggregateId);
            envelope.SequenceNumber.ShouldBe(index + 1);
        }

        StreamSummary row = recent.Single(entry => entry.AggregateId == stream.AggregateId);
        row.TenantId.ShouldBe(stream.TenantId);
        row.Domain.ShouldBe(stream.Domain);
        row.LastEventSequence.ShouldBe(metadata.CurrentSequence);
        row.EventCount.ShouldBe(committed.Length);
    }

    private static async Task AssertStorageAsync(
        DaprStorageQueryService storageQuery,
        DaprStorageQueryService platformStorageQuery,
        CancellationToken ct,
        params (AggregateIdentity Stream, long Count)[] streams)
    {
        long totalEvents = streams.Sum(stream => stream.Count);
        foreach ((DaprStorageQueryService service, string? scope) in new (DaprStorageQueryService, string?)[]
        {
            (platformStorageQuery, null),
            (storageQuery, streams[0].Stream.TenantId),
            (storageQuery, streams[0].Stream.TenantId.ToUpperInvariant()),
        })
        {
            StorageOverview overview = await service.GetStorageOverviewAsync(scope, ct);
            overview.IndexStatus.ShouldBe(StorageIndexStatus.Populated);
            overview.TotalEventCount.ShouldBe(totalEvents);
            overview.TotalStreamCount.ShouldBe(streams.Length);
            overview.TenantBreakdown.ShouldHaveSingleItem().EventCount.ShouldBe(totalEvents);
            IReadOnlyList<StreamStorageInfo> hotStreams = await service.GetHotStreamsAsync(scope, 100, ct);
            hotStreams.Count.ShouldBe(streams.Length);
            foreach ((AggregateIdentity stream, long count) in streams)
            {
                StreamStorageInfo row = hotStreams.Single(row => row.AggregateId == stream.AggregateId);
                row.TenantId.ShouldBe(stream.TenantId);
                row.Domain.ShouldBe(stream.Domain);
                row.EventCount.ShouldBe(count);
            }
        }

        (await storageQuery.GetStorageOverviewAsync("all", ct)).IndexStatus.ShouldBe(StorageIndexStatus.MissingWriter);
        (await storageQuery.GetHotStreamsAsync("all", 100, ct)).ShouldBeEmpty();
    }

    private static DaprStreamQueryService CreateStreamQueryService(DaprClient client, string? validatedPlatformScope = null)
    {
        IAdminAuthContext authContext = Substitute.For<IAdminAuthContext>();
        _ = authContext.GetValidatedPlatformScope().Returns(validatedPlatformScope);
        return new DaprStreamQueryService(
            client,
            Substitute.For<IHttpClientFactory>(),
            Options.Create(new AdminServerOptions { StateStoreName = Store }),
            authContext,
            NullLogger<DaprStreamQueryService>.Instance);
    }

    private static DaprStorageQueryService CreateStorageQueryService(DaprClient client, string? validatedPlatformScope = null)
    {
        IAdminAuthContext authContext = Substitute.For<IAdminAuthContext>();
        _ = authContext.GetValidatedPlatformScope().Returns(validatedPlatformScope);
        return new DaprStorageQueryService(
            client,
            Options.Create(new AdminServerOptions { StateStoreName = Store }),
            authContext,
            NullLogger<DaprStorageQueryService>.Instance);
    }

    private static async Task<CommandStatusRecord> SubmitAndReadStatusAsync(
        DaprTestContainerFixture fixture, SubmitCommandHandler submit, AggregateIdentity stream, CancellationToken ct)
    {
        SubmitCommand command = NewIncrement(stream);
        await submit.Handle(command, ct);
        return (await fixture.CommandStatusStore.ReadStatusAsync(stream.TenantId, command.MessageId, ct)).ShouldNotBeNull();
    }

    private static SubmitCommandHandler CreateSubmission(DaprTestContainerFixture fixture, IStreamActivityTracker? tracker)
    {
        DaprClient client = fixture.Services.GetRequiredService<DaprClient>();
        return new SubmitCommandHandler(
            fixture.Services.GetRequiredService<ICommandStatusStore>(),
            new DaprCommandArchiveStore(client, Options.Create(new CommandStatusOptions { StateStoreName = Store }),
                NullLogger<DaprCommandArchiveStore>.Instance),
            new CommandRouter(fixture.CreateObservedActorProxyFactory(), Options.Create(new EventStoreActorOptions
            {
                AggregateActorTypeName = fixture.AggregateActorTypeName,
            }), NullLogger<CommandRouter>.Instance),
            null, tracker, new NoOpProjectionUpdateOrchestrator(), NullLogger<SubmitCommandHandler>.Instance);
    }

    private static DaprStreamActivityTracker CreateTracker(DaprClient client)
        => new(client, Options.Create(new CommandStatusOptions { StateStoreName = Store }),
            NullLogger<DaprStreamActivityTracker>.Instance);

    private static SubmitCommand NewIncrement(AggregateIdentity stream)
    {
        string id = UniqueIdHelper.GenerateSortableUniqueStringId();
        return new SubmitCommand(id, stream.TenantId, stream.Domain, stream.AggregateId,
            "IncrementCounter", "{}"u8.ToArray(), id, "activity-test");
    }

    private static double Percentile(double[] sorted, double fraction)
        => sorted[checked((int)Math.Ceiling(sorted.Length * fraction) - 1)];

    private static StateTransactionRequest ConditionalWrite(string key, int value, string etag)
        => new(key, JsonSerializer.SerializeToUtf8Bytes(value, _json), StateOperationType.Upsert, etag,
            options: new StateOptions { Concurrency = ConcurrencyMode.FirstWrite, Consistency = ConsistencyMode.Strong });
}
