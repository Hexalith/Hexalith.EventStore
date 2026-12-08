using System.Diagnostics;
using System.Text.Json;
using System.Text.Json.Nodes;
using Dapr.Client;
using Grpc.Core;
using Hexalith.EventStore.Client.Projections;
using Hexalith.EventStore.Server.LiveSidecar.Tests.Fixtures;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;
using Shouldly;
using StackExchange.Redis;

namespace Hexalith.EventStore.Server.LiveSidecar.Tests.Integration;

/// <summary>Qualifies physical retention and replaced-coordinator recovery against disposable fixture-owned Dapr/Redis state.</summary>
[Trait("Category", "LiveSidecar")]
public sealed partial class ProjectionExpiryAndScratchRecoveryLiveTests(DaprStateSidecarFixture fixture)
    : IClassFixture<DaprStateSidecarFixture>, IAsyncLifetime
{
    private ConnectionMultiplexer _redis = null!;
    private HashSet<RedisKey> _before = [];

    public async ValueTask InitializeAsync()
    {
        fixture.ThrowIfHostStopped();
        _redis = await ConnectionMultiplexer.ConnectAsync(DaprTestContainerFixture.RedisEndpoint);
        _before = Keys();
        TestContext.Current.TestOutputHelper!.WriteLine($"fixture-app-id={fixture.AppId}; disposable-namespace={fixture.AppId}||*; replacement-scope=new-Dapr-clients-stores-coordinators");
    }

    public async ValueTask DisposeAsync()
    {
        HashSet<RedisKey> owned = Keys();
        owned.ExceptWith(_before);
        if (owned.Count > 0) await _redis.GetDatabase().KeyDeleteAsync(owned.ToArray());
        Keys().Except(_before).ShouldBeEmpty("all newly created fixture-owned keys must be removed after qualification");
        TestContext.Current.TestOutputHelper!.WriteLine($"fixture-app-id={fixture.AppId}; newly-owned-keys-removed={owned.Count}; newly-owned-keys-remaining=0");
        await _redis.DisposeAsync();
    }

    private HashSet<RedisKey> Keys() => [.. _redis.GetServer(_redis.GetEndPoints().Single()).Keys(pattern: fixture.AppId + "||*")];
    private RedisKey Key(string logical) => fixture.AppId + "||" + logical;
    private DaprClient Client() => new DaprClientBuilder().UseGrpcEndpoint(fixture.DaprGrpcEndpoint).Build();
    private static JsonObject Value(int count) => new() { ["count"] = count };

    /// <summary>Checks persisted state and retry refusal after a stale Redis transaction on the observed Dapr runtime.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task UnqualifiedRedisTransactionRefusesSuccessForBothDeadlineAndLegacyPartialExecution(bool deadlineBearing)
    {
        new ReadModelBatchOptions().GetProfile("statestore").ShouldBe(ReadModelBatchStoreProfile.Resumable);
        string observedRuntime = await DaprTestContainerFixture.ReadObservedDaprRuntimeVersionAsync();
        if (!Version.TryParse(observedRuntime, out Version? runtime))
        {
            throw new InvalidOperationException($"Cannot select the Redis transaction expectation for Dapr '{observedRuntime}'.");
        }

        // Dapr 1.19.2 made standalone Redis validate all ETags before applying any transaction write.
        bool atomicRejection = runtime >= new Version(1, 19, 2);
        using DaprClient client = Client();
        var clock = new FakeTimeProvider(DateTimeOffset.UtcNow);
        DateTimeOffset deadline = clock.GetUtcNow().AddSeconds(30);
        var options = new ReadModelBatchOptions { TimeProvider = clock };
        options.StoreProfiles["statestore"] = ReadModelBatchStoreProfile.TransactionQualified;
        string tenant = "unqualified-transaction-" + Guid.NewGuid().ToString("N");
        string model = tenant + ":model";
        string guarded = tenant + ":guarded";
        await client.SaveStateAsync("statestore", guarded, Value(2));
        (_, string staleETag) = await client.GetStateAndETagAsync<JsonObject>("statestore", guarded);
        await client.SaveStateAsync("statestore", guarded, Value(3));
        IDatabase db = _redis.GetDatabase();
        byte[] newerGuard = ((byte[]?)await db.HashGetAsync(Key(guarded), "data")).ShouldNotBeNull();
        ReadModelBatchOperation operation = deadlineBearing
            ? ReadModelBatchOperation.WriteExpiring(model, Value(1), ReadModelBatchConcurrency.LastWrite, expiresAtUtc: deadline)
            : ReadModelBatchOperation.Write(model, Value(1), ReadModelBatchConcurrency.LastWrite);
        var batch = new ReadModelBatch(new("statestore", tenant, "widget", "owner", "detail", "provider-probe"),
            [operation, ReadModelBatchOperation.Write(guarded, Value(9), ReadModelBatchConcurrency.Match(staleETag))]);
        Exception? nativeFailure = null;
        var observed = new ObservedTransactionLiveAccessor(new DaprReadModelBatchStateAccessor(client, "statestore"),
            error => nativeFailure = error);
        long firstAttemptStarted = Stopwatch.GetTimestamp();
        ReadModelBatchResult result = await new ReadModelBatchProtocol(observed, options, NullLogger.Instance)
            .ExecuteAsync(batch, null, TestContext.Current.CancellationToken);
        observed.TransactionCalls.ShouldBe(1);
        RedisKey markerKey = Key(batch.Scope.ComputeMarkerKey());
        byte[] markerBytes = ((byte[]?)await db.HashGetAsync(markerKey, "data")).ShouldNotBeNull();
        ReadModelBatchMarker marker = ReadModelBatchMarker.ReadProof(markerBytes).ShouldNotBeNull();
        Dapr.DaprException rejection = nativeFailure.ShouldBeOfType<Dapr.DaprException>();
        TestContext.Current.TestOutputHelper!.WriteLine(
            $"runtime={runtime}; deadline={deadlineBearing}; status={result.Status}; reason={result.RecoveryReason}; marker={marker.Status}");
        result.IsSuccess.ShouldBeFalse();
        ((byte[]?)await db.HashGetAsync(Key(guarded), "data")).ShouldBe(newerGuard);
        if (atomicRejection)
        {
            rejection.InnerException.ShouldBeOfType<RpcException>().Status.Detail.ShouldContain("etag mismatch", Case.Insensitive);
            result.Status.ShouldBe(ReadModelBatchStatus.Conflict);
            result.ConflictKind.ShouldBe(ReadModelBatchConflictKind.Optimistic);
            result.RecoveryReason.ShouldBe("transaction-precondition");
            marker.Status.ShouldBe(ReadModelBatchMarkerStatus.Aborted);
        }
        else
        {
            rejection.ToString().ShouldContain($"failed to set key {Key(guarded)}");
            result.Status.ShouldBe(ReadModelBatchStatus.Indeterminate);
            result.RecoveryReason.ShouldBe("transaction-partial");
            marker.Status.ShouldBe(ReadModelBatchMarkerStatus.Completed);
        }

        (byte[]? originalModel, TimeSpan? originalTtl) = await AssertModelAsync();
        if (originalTtl.HasValue)
        {
            // Separate the PTTL reads enough to detect a refresh, even on a fast local retry.
            await Task.Delay(TimeSpan.FromMilliseconds(100), TestContext.Current.CancellationToken);
        }

        ReadModelBatchResult retry = await new ReadModelBatchProtocol(observed, options, NullLogger.Instance)
            .ExecuteAsync(batch, null, TestContext.Current.CancellationToken);
        observed.TransactionCalls.ShouldBe(1, "retry must use persisted evidence instead of redispatching");
        retry.IsSuccess.ShouldBeFalse();
        retry.Status.ShouldBe(result.Status);
        retry.ConflictKind.ShouldBe(result.ConflictKind);
        retry.RecoveryReason.ShouldBe(atomicRejection ? "transaction-precondition" : "transaction-partial-on-retry");
        ((byte[]?)await db.HashGetAsync(markerKey, "data")).ShouldBe(markerBytes);
        ((byte[]?)await db.HashGetAsync(Key(guarded), "data")).ShouldBe(newerGuard);
        (byte[]? modelAfterRetry, TimeSpan? ttlAfterRetry) = await AssertModelAsync();
        modelAfterRetry.ShouldBe(originalModel);
        if (originalTtl is TimeSpan before)
        {
            ttlAfterRetry.ShouldNotBeNull().ShouldBeLessThan(before);
        }

        async Task<(byte[]? Model, TimeSpan? Ttl)> AssertModelAsync()
        {
            if (atomicRejection)
            {
                (await db.KeyExistsAsync(Key(model))).ShouldBeFalse();
                (await db.KeyTimeToLiveAsync(Key(model))).ShouldBeNull();
                return (null, null);
            }

            byte[] persisted = ((byte[]?)await db.HashGetAsync(Key(model), "data"))
                .ShouldNotBeNull("legacy Redis persists the unguarded write before rejecting the stale guarded write");
            (await new DaprReadModelStore(client, Options.Create(options)).GetAsync<JsonObject>("statestore", model))
                .Value!["count"]!.GetValue<int>().ShouldBe(1);
            if (deadlineBearing)
            {
                ReadModelBatchExpiringValue.Decode(persisted).Deadline.ShouldBe(deadline);
                TimeSpan ttl = (await db.KeyTimeToLiveAsync(Key(model))).ShouldNotBeNull();
                ttl.ShouldBeGreaterThan(TimeSpan.Zero);
                ttl.ShouldBeGreaterThan(TimeSpan.FromSeconds(29) - Stopwatch.GetElapsedTime(firstAttemptStarted));
                ttl.ShouldBeLessThanOrEqualTo(TimeSpan.FromSeconds(30));
                return (persisted, ttl);
            }

            (await db.KeyTimeToLiveAsync(Key(model))).ShouldBeNull();
            return (persisted, null);
        }
    }

    [Theory]
    [InlineData(ReadModelBatchStoreProfile.Resumable)]
    public async Task DelayedInstallationKeepsRemainingPhysicalTtlAndInclusiveDeadline(ReadModelBatchStoreProfile profile)
    {
        using DaprClient client = Client();
        var clock = new FakeTimeProvider(DateTimeOffset.UtcNow);
        DateTimeOffset deadline = clock.GetUtcNow().AddSeconds(30);
        string tenant = "expiry-" + Guid.NewGuid().ToString("N");
        string model = tenant + ":model", receipt = tenant + ":receipt", checkpoint = tenant + ":checkpoint";
        var options = new ReadModelBatchOptions { TimeProvider = clock };
        options.StoreProfiles["statestore"] = profile;
        var store = new DaprReadModelStore(client, Options.Create(options));
        var batch = new ReadModelBatch(new("statestore", tenant, "widget", "owner", "detail", "expiry"),
        [ReadModelBatchOperation.WriteExpiring(model, Value(1), ReadModelBatchConcurrency.LastWrite, expiresAtUtc: deadline),
            ReadModelBatchOperation.WriteExpiring(receipt, Value(1), ReadModelBatchConcurrency.LastWrite, expiresAtUtc: deadline),
            ReadModelBatchOperation.Write(checkpoint, Value(1), ReadModelBatchConcurrency.LastWrite)]);
        if (profile == ReadModelBatchStoreProfile.Resumable)
            (await store.StageAsync(batch)).Status.ShouldBe(ReadModelBatchStagingStatus.Prepared);
        clock.Advance(TimeSpan.FromSeconds(26));
        using DaprClient replacement = Client();
        store = new DaprReadModelStore(replacement, Options.Create(options));
        if (profile == ReadModelBatchStoreProfile.Resumable)
            (await store.CommitAsync(batch)).Status.ShouldBe(ReadModelBatchStagingStatus.Committed);

        IDatabase db = _redis.GetDatabase();
        TimeSpan ttl = (await db.KeyTimeToLiveAsync(Key(model))).ShouldNotBeNull();
        ttl.ShouldBeGreaterThan(TimeSpan.Zero);
        ttl.ShouldBeLessThanOrEqualTo(TimeSpan.FromSeconds(4));
        (await db.KeyTimeToLiveAsync(Key(checkpoint))).ShouldBeNull();
        ReadModelBatchExpiringValue.Decode((byte[])(await db.HashGetAsync(Key(model), "data"))!).Deadline.ShouldBe(deadline);
        clock.Advance(TimeSpan.FromSeconds(4).Subtract(TimeSpan.FromTicks(1)));
        (await store.GetAsync<JsonObject>("statestore", model)).Value.ShouldNotBeNull();
        clock.Advance(TimeSpan.FromTicks(1));
        (await store.GetManyAsync<JsonObject>("statestore", [model, receipt], 1)).All(item => item.Value is null).ShouldBeTrue();
        (await store.ExecuteAsync(batch)).Status.ShouldBe(ReadModelBatchStatus.AlreadyCompleted);
        await Task.Delay(ttl + TimeSpan.FromMilliseconds(300), TestContext.Current.CancellationToken);
        (await db.KeyExistsAsync(Key(model))).ShouldBeFalse();
        (await db.KeyExistsAsync(Key(receipt))).ShouldBeFalse();
        (await db.KeyExistsAsync(Key(checkpoint))).ShouldBeTrue();
        TestContext.Current.TestOutputHelper!.WriteLine($"profile={profile}; remaining-ttl-ms={ttl.TotalMilliseconds}; physical-model-and-receipt-absent=true; checkpoint-retained=true");
    }

    [Theory]
    [InlineData(ReadModelBatchPhase.BeforeCommit)]
    [InlineData(ReadModelBatchPhase.BeforeCompaction)]
    [InlineData(ReadModelBatchPhase.RecoveryManifestReclaimed)]
    public async Task ReplacedStoreRecoversOriginalManifestAfterDeadlineWithoutInstallingExpiredRows(ReadModelBatchPhase phase)
    {
        using DaprClient client = Client();
        var clock = new FakeTimeProvider(DateTimeOffset.UtcNow);
        DateTimeOffset deadline = clock.GetUtcNow().AddSeconds(30);
        var options = new ReadModelBatchOptions { TimeProvider = clock };
        string tenant = "expiry-recovery-" + Guid.NewGuid().ToString("N");
        string model = tenant + ":model", checkpoint = tenant + ":checkpoint";
        var batch = new ReadModelBatch(new("statestore", tenant, "widget", "owner", "detail", "expiry-recovery"),
        [ReadModelBatchOperation.Write(checkpoint, Value(1), ReadModelBatchConcurrency.CreateOnly),
            ReadModelBatchOperation.WriteExpiring(model, Value(1), ReadModelBatchConcurrency.CreateOnly, expiresAtUtc: deadline)]) { RetainManifestForRecovery = true };
        var protocol = new ReadModelBatchProtocol(new DaprReadModelBatchStateAccessor(client, "statestore"), options, NullLogger.Instance);
        int ordinal = phase == ReadModelBatchPhase.BeforeCommit ? -1 : 1;
        await Should.ThrowAsync<InvalidOperationException>(() => protocol.ExecuteAsync(batch,
            new RetainedBatchLiveFaultInjector(phase, ordinal), CancellationToken.None));
        clock.Advance(TimeSpan.FromSeconds(31));
        using DaprClient replacement = Client();
        var store = new DaprReadModelStore(replacement, Options.Create(options));
        (await store.RecoverPendingAsync(batch.Scope with { BatchId = "replacement" }, model)).IsResolved.ShouldBeTrue();
        (await store.ExecuteAsync(batch)).Status.ShouldBe(ReadModelBatchStatus.AlreadyCompleted);
        (await _redis.GetDatabase().KeyExistsAsync(Key(model))).ShouldBeFalse();
        (await _redis.GetDatabase().KeyExistsAsync(Key(checkpoint))).ShouldBeTrue();
        (await store.GetAsync<JsonObject>("statestore", model)).Value.ShouldBeNull();
        TestContext.Current.TestOutputHelper!.WriteLine($"phase={phase}; original-deadline-enforced=true; physical-model-absent=true; checkpoint-retained=true");
    }

    [Fact]
    public async Task AbortedReplacementRestoresOnlyOriginalRemainingPhysicalTtlThenExpires()
    {
        using DaprClient client = Client();
        var clock = new FakeTimeProvider(DateTimeOffset.UtcNow);
        DateTimeOffset deadline = clock.GetUtcNow().AddSeconds(30);
        var options = new ReadModelBatchOptions { TimeProvider = clock };
        var store = new DaprReadModelStore(client, Options.Create(options));
        string tenant = "abort-expiry-" + Guid.NewGuid().ToString("N");
        string key = tenant + ":model";
        var original = new ReadModelBatch(new("statestore", tenant, "widget", "owner", "detail", "original"),
            [ReadModelBatchOperation.WriteExpiring(key, Value(1), ReadModelBatchConcurrency.CreateOnly, deadline)]);
        (await store.ExecuteAsync(original)).IsSuccess.ShouldBeTrue();
        ReadModelEntry<JsonObject> previous = await store.GetAsync<JsonObject>("statestore", key);
        var replacement = new ReadModelBatch(original.Scope with { BatchId = "replacement" },
            [ReadModelBatchOperation.Write(key, Value(99), ReadModelBatchConcurrency.Match(previous.ETag!))]);
        (await store.StageAsync(replacement)).Status.ShouldBe(ReadModelBatchStagingStatus.Prepared);
        clock.Advance(TimeSpan.FromSeconds(27));
        using DaprClient replaced = Client();
        store = new DaprReadModelStore(replaced, Options.Create(options));
        (await store.AbortAsync(replacement)).Status.ShouldBe(ReadModelBatchStagingStatus.Aborted);
        (await store.AbortAsync(replacement)).Status.ShouldBe(ReadModelBatchStagingStatus.Aborted);
        TimeSpan ttl = (await _redis.GetDatabase().KeyTimeToLiveAsync(Key(key))).ShouldNotBeNull();
        ttl.ShouldBeGreaterThan(TimeSpan.Zero); ttl.ShouldBeLessThanOrEqualTo(TimeSpan.FromSeconds(3));
        ReadModelBatchExpiringValue.Decode((byte[])(await _redis.GetDatabase().HashGetAsync(Key(key), "data"))!).Deadline.ShouldBe(deadline);
        (await store.GetAsync<JsonObject>("statestore", key)).Value!["count"]!.GetValue<int>().ShouldBe(1);
        await Task.Delay(ttl + TimeSpan.FromMilliseconds(300), TestContext.Current.CancellationToken);
        (await _redis.GetDatabase().KeyExistsAsync(Key(key))).ShouldBeFalse();
        TestContext.Current.TestOutputHelper!.WriteLine($"aborted-previous-restored=true; original-deadline={deadline:O}; remaining-ttl-ms={ttl.TotalMilliseconds}; physically-expired=true");
    }

}
