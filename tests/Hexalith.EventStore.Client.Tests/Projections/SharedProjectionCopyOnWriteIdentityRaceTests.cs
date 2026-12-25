using System.Text.Json;
using System.Text.Json.Nodes;

using Hexalith.EventStore.Client.Projections;

using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

using Shouldly;

namespace Hexalith.EventStore.Client.Tests.Projections;

/// <summary>
/// Verifies that <see cref="SharedProjectionEpochCoordinator"/> resolves the copy-on-write pointer/anchor
/// visibility race without producing false <see cref="ReadModelBatchConflictKind.Identity"/> refusals,
/// while preserving hot-path read counts, legacy pre-copy-on-write anchors, fail-closed generation fences,
/// genuine identity conflicts, and independent checkpoint integrity.
/// </summary>
/// <param name="output">Receives metadata-only verification evidence for each test case.</param>
public sealed class SharedProjectionCopyOnWriteIdentityRaceTests(ITestOutputHelper output)
{
    private static readonly DateTimeOffset s_now = new(2026, 12, 25, 18, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset s_deadline = s_now.AddDays(400);
    private static readonly DateTimeOffset s_legacyDeadline = s_now.AddDays(120);
    private static readonly JsonSerializerOptions s_jsonOptions = new(JsonSerializerDefaults.Web);

    private static SharedProjectionScope CreateScope(string family) =>
        new("statestore", "tenant-a", "folders", family, ["writer"]) { CopyOnWrite = true };

    private static SharedProjectionDelivery CreateDelivery(string owner = "folder-after-replay") =>
        new(owner, 1, [1], [1], OwnerSequenceNumber: 1);

    private static IReadOnlyList<ReadModelBatchOperation> CreateMutations(string rowKind) =>
        rowKind switch
        {
            "durable" =>
            [
                ReadModelBatchOperation.Write(
                    "checkpoint",
                    new JsonObject { ["sequence"] = 1, ["status"] = "active" },
                    ReadModelBatchConcurrency.LastWrite),
            ],
            "expiring" =>
            [
                ReadModelBatchOperation.WriteExpiring(
                    "lifecycle",
                    new JsonObject { ["sequence"] = 1, ["phase"] = "ready" },
                    ReadModelBatchConcurrency.LastWrite,
                    expiresAtUtc: s_deadline),
            ],
            "mixed" =>
            [
                ReadModelBatchOperation.WriteExpiring(
                    "lifecycle",
                    new JsonObject { ["sequence"] = 1, ["phase"] = "ready" },
                    ReadModelBatchConcurrency.LastWrite,
                    expiresAtUtc: s_deadline),
                ReadModelBatchOperation.Write(
                    "checkpoint",
                    new JsonObject { ["sequence"] = 1, ["status"] = "active" },
                    ReadModelBatchConcurrency.LastWrite),
            ],
            _ => throw new ArgumentOutOfRangeException(nameof(rowKind), rowKind, "Unsupported row kind."),
        };

    private static string FirstLogicalKey(string rowKind) =>
        rowKind == "durable" ? "checkpoint" : "lifecycle";

    /// <summary>
    /// Verifies that pausing a second coordinator between an absent pointer lookup and its anchor lookup while
    /// a peer commits produces the exact same operations and fingerprint as both uninterrupted orders and succeeds.
    /// </summary>
    /// <param name="rowKind">The logical row set under test (durable, expiring, or mixed).</param>
    /// <param name="peerStage">Whether the peer reaches Committed (pre-compaction) or Completed (post-compaction) during the pause.</param>
    [Theory]
    [InlineData("durable", "committed")]
    [InlineData("durable", "completed")]
    [InlineData("expiring", "committed")]
    [InlineData("expiring", "completed")]
    [InlineData("mixed", "committed")]
    [InlineData("mixed", "completed")]
    public async Task PausedBuilderBetweenMissingPointerAndAnchorReadRebuildsIdenticalBatchAndSucceeds(
        string rowKind,
        string peerStage)
    {
        CancellationToken token = TestContext.Current.CancellationToken;
        SharedProjectionScope scope = CreateScope("cow-race-" + rowKind + "-" + peerStage);
        string racedLogicalKey = FirstLogicalKey(rowKind);
        string racedPointerKey = scope.CopyOnWritePointerKey(racedLogicalKey);
        IReadOnlyList<ReadModelBatchOperation> mutations = CreateMutations(rowKind);

        CopyOnWriteBatchExecutionRecord orderAfterCommit = await RunUninterruptedPostCommitOrderAsync(
            scope,
            mutations,
            token).ConfigureAwait(true);

        using var client = new RecordingDaprClient { PersistTypedState = true };
        var clock = new ProjectionDeadlineTimeProvider(s_now);
        var options = new ReadModelBatchOptions { TimeProvider = clock };
        var peerStore = new CopyOnWriteRaceReadModelStore(client, options);
        var racedStore = new CopyOnWriteRaceReadModelStore(client, options);
        var peer = new SharedProjectionEpochCoordinator(peerStore, peerStore, clock);
        var raced = new SharedProjectionEpochCoordinator(racedStore, racedStore, clock);

        SharedProjectionLease lease = await peer.RegisterWriterAsync(scope, "writer", token).ConfigureAwait(true);
        (await peer.JournalAsync(scope, lease, CreateDelivery(), token).ConfigureAwait(true))
            .ShouldBe(SharedProjectionJournalResult.Journaled);

        var racedPaused = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var releaseRaced = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var racedDone = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        Task<int>? racedTask = null;

        racedStore.OnMissingPointerReadAsync = async (key, ct) =>
        {
            if (string.Equals(key, racedPointerKey, StringComparison.Ordinal))
            {
                racedPaused.TrySetResult();
                await releaseRaced.Task.WaitAsync(ct).ConfigureAwait(false);
            }
        };

        peerStore.BeforeExecuteAsync = async (_, ct) =>
        {
            if (racedTask is null)
            {
                racedTask = raced.CatchUpAsync(
                    scope,
                    (_, _, _) => throw new InvalidOperationException("Prepared journal must not be re-folded."),
                    ct);
                await racedPaused.Task.WaitAsync(ct).ConfigureAwait(false);
            }
        };

        if (string.Equals(peerStage, "committed", StringComparison.Ordinal))
        {
            peerStore.FaultInjector = new DelegatingBatchFaultInjector(async (phase, _, ct) =>
            {
                if (phase == ReadModelBatchPhase.AfterCommit)
                {
                    releaseRaced.TrySetResult();
                    await racedDone.Task.WaitAsync(ct).ConfigureAwait(false);
                }
            });
        }

        Task<int> peerTask = peer.CatchUpAsync(
            scope,
            (_, _, _) => Task.FromResult(mutations),
            token);

        if (string.Equals(peerStage, "completed", StringComparison.Ordinal))
        {
            (await peerTask.ConfigureAwait(true)).ShouldBe(1);
            releaseRaced.TrySetResult();
        }

        await racedPaused.Task.WaitAsync(token).ConfigureAwait(true);
        Assert.NotNull(racedTask);

        int racedProcessed = await racedTask.ConfigureAwait(true);
        if (string.Equals(peerStage, "committed", StringComparison.Ordinal))
        {
            racedProcessed.ShouldBe(1);
            racedDone.TrySetResult();
            // Raced coordinator completed compaction and dequeued the sole journaled delivery.
            (await peerTask.ConfigureAwait(true)).ShouldBe(0);
        }
        else
        {
            // Peer already dequeued the journal; raced coordinator completed its batch verification cleanly.
            racedProcessed.ShouldBe(0);
        }

        CopyOnWriteBatchExecutionRecord orderBeforeCommit = peerStore.Executions.ShouldHaveSingleItem();
        CopyOnWriteBatchExecutionRecord orderInterleaved = racedStore.Executions.ShouldHaveSingleItem();

        orderBeforeCommit.Result.IsSuccess.ShouldBeTrue();
        orderAfterCommit.Result.IsSuccess.ShouldBeTrue();
        orderInterleaved.Result.IsSuccess.ShouldBeTrue();

        AssertBatchesIdentical(orderBeforeCommit, orderAfterCommit);
        AssertBatchesIdentical(orderBeforeCommit, orderInterleaved);

        DateTimeOffset? expectedRowDeadline = rowKind == "durable" ? null : s_deadline;
        SharedProjectionCopyOnWritePointer pointer = DeserializePointer(
            orderInterleaved.Batch.Operations.Single(op => op.Key == racedPointerKey));
        pointer.LatestGeneration.ShouldBe(0);
        pointer.LatestDeleted.ShouldBeFalse();
        pointer.PreviousGeneration.ShouldBe(0);
        pointer.PreviousDeleted.ShouldBeTrue();
        pointer.PreviousExpiresAtUtc.ShouldBeNull();
        pointer.LatestExpiresAtUtc.ShouldBe(expectedRowDeadline);
        pointer.RetiredGeneration.ShouldBeNull();

        racedStore.PointerReadCounts[racedPointerKey].ShouldBe(2);

        output.WriteLine(
            $"FIXED rowKind={rowKind} peerStage={peerStage} racedKey={racedLogicalKey} " +
            $"fp={orderInterleaved.Fingerprint} result={orderInterleaved.Result.Status}");

        await VerifyIndependentCommittedStateAsync(client, options, clock, scope, rowKind, token).ConfigureAwait(true);
    }

    /// <summary>
    /// Verifies that pausing on the second (durable) key in a mixed batch still reconstructs the identical batch
    /// and succeeds without a false identity conflict.
    /// </summary>
    [Fact]
    public async Task CopyOnWriteRaceOnSecondKeyInMixedBatchRebuildsIdenticalBatchAndSucceeds()
    {
        CancellationToken token = TestContext.Current.CancellationToken;
        SharedProjectionScope scope = CreateScope("cow-race-mixed-second-key");
        IReadOnlyList<ReadModelBatchOperation> mutations = CreateMutations("mixed");
        string secondPointerKey = scope.CopyOnWritePointerKey("checkpoint");

        using var client = new RecordingDaprClient { PersistTypedState = true };
        var clock = new ProjectionDeadlineTimeProvider(s_now);
        var options = new ReadModelBatchOptions { TimeProvider = clock };
        var peerStore = new CopyOnWriteRaceReadModelStore(client, options);
        var racedStore = new CopyOnWriteRaceReadModelStore(client, options);
        var peer = new SharedProjectionEpochCoordinator(peerStore, peerStore, clock);
        var raced = new SharedProjectionEpochCoordinator(racedStore, racedStore, clock);

        SharedProjectionLease lease = await peer.RegisterWriterAsync(scope, "writer", token).ConfigureAwait(true);
        (await peer.JournalAsync(scope, lease, CreateDelivery(), token).ConfigureAwait(true))
            .ShouldBe(SharedProjectionJournalResult.Journaled);

        var racedPaused = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var releaseRaced = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var racedDone = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        Task<int>? racedTask = null;

        racedStore.OnMissingPointerReadAsync = async (key, ct) =>
        {
            if (string.Equals(key, secondPointerKey, StringComparison.Ordinal))
            {
                racedPaused.TrySetResult();
                await releaseRaced.Task.WaitAsync(ct).ConfigureAwait(false);
            }
        };

        peerStore.BeforeExecuteAsync = async (_, ct) =>
        {
            if (racedTask is null)
            {
                racedTask = raced.CatchUpAsync(
                    scope,
                    (_, _, _) => throw new InvalidOperationException("Prepared journal must not be re-folded."),
                    ct);
                await racedPaused.Task.WaitAsync(ct).ConfigureAwait(false);
            }
        };

        peerStore.FaultInjector = new DelegatingBatchFaultInjector(async (phase, _, ct) =>
        {
            if (phase == ReadModelBatchPhase.AfterCommit)
            {
                releaseRaced.TrySetResult();
                await racedDone.Task.WaitAsync(ct).ConfigureAwait(false);
            }
        });

        Task<int> peerTask = peer.CatchUpAsync(scope, (_, _, _) => Task.FromResult(mutations), token);
        await racedPaused.Task.WaitAsync(token).ConfigureAwait(true);
        Assert.NotNull(racedTask);

        (await racedTask.ConfigureAwait(true)).ShouldBe(1);
        racedDone.TrySetResult();
        (await peerTask.ConfigureAwait(true)).ShouldBe(0);

        CopyOnWriteBatchExecutionRecord orderBeforeCommit = peerStore.Executions.ShouldHaveSingleItem();
        CopyOnWriteBatchExecutionRecord orderInterleaved = racedStore.Executions.ShouldHaveSingleItem();
        orderInterleaved.Result.IsSuccess.ShouldBeTrue();
        AssertBatchesIdentical(orderBeforeCommit, orderInterleaved);

        await VerifyIndependentCommittedStateAsync(client, options, clock, scope, "mixed", token).ConfigureAwait(true);
    }

    /// <summary>
    /// Verifies that a concurrent delete over a pre-copy-on-write legacy anchor row between an absent pointer read
    /// and the anchor read re-checks the pointer, preserves the legacy predecessor history, and succeeds.
    /// </summary>
    /// <param name="expiringLegacy">Whether the pre-copy-on-write legacy anchor row carried a deadline.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task PausedDeleteOverLegacyPreCopyOnWriteAnchorRebuildsIdenticalBatchAndSucceeds(bool expiringLegacy)
    {
        CancellationToken token = TestContext.Current.CancellationToken;
        SharedProjectionScope scope = CreateScope("cow-race-delete-legacy-" + (expiringLegacy ? "expiring" : "durable"));
        string legacyKey = "legacy-row";
        string pointerKey = scope.CopyOnWritePointerKey(legacyKey);
        IReadOnlyList<ReadModelBatchOperation> mutations =
        [
            ReadModelBatchOperation.Delete(legacyKey, ReadModelBatchConcurrency.IdempotentAbsent),
        ];

        using var client = new RecordingDaprClient { PersistTypedState = true };
        var clock = new ProjectionDeadlineTimeProvider(s_now);
        var options = new ReadModelBatchOptions { TimeProvider = clock };
        var seedStore = new DaprReadModelStore(client, Options.Create(options), NullLogger<DaprReadModelStore>.Instance);
        var peerStore = new CopyOnWriteRaceReadModelStore(client, options);
        var racedStore = new CopyOnWriteRaceReadModelStore(client, options);
        var peer = new SharedProjectionEpochCoordinator(peerStore, peerStore, clock);
        var raced = new SharedProjectionEpochCoordinator(racedStore, racedStore, clock);

        SharedProjectionLease lease = await peer.RegisterWriterAsync(scope, "writer", token).ConfigureAwait(true);

        // Seed a pre-copy-on-write anchor row at generation 0 with no pointer key.
        string physicalLegacyKey = scope.PhysicalKey(0, legacyKey);
        if (expiringLegacy)
        {
            var seedBatch = new ReadModelBatch(
                new(scope.StoreName, scope.TenantId, scope.Domain, "seed", "seed", "legacy-seed"),
                [ReadModelBatchOperation.WriteExpiring(
                    physicalLegacyKey,
                    new JsonObject { ["legacy"] = true },
                    ReadModelBatchConcurrency.LastWrite,
                    expiresAtUtc: s_legacyDeadline)]);
            (await seedStore.ExecuteAsync(seedBatch, token).ConfigureAwait(true)).IsSuccess.ShouldBeTrue();
        }
        else
        {
            await seedStore.SaveAsync(scope.StoreName, physicalLegacyKey, new JsonObject { ["legacy"] = true }, token)
                .ConfigureAwait(true);
        }

        (await peer.JournalAsync(scope, lease, CreateDelivery(), token).ConfigureAwait(true))
            .ShouldBe(SharedProjectionJournalResult.Journaled);

        var racedPaused = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var releaseRaced = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var racedDone = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        Task<int>? racedTask = null;

        racedStore.OnMissingPointerReadAsync = async (key, ct) =>
        {
            if (string.Equals(key, pointerKey, StringComparison.Ordinal))
            {
                racedPaused.TrySetResult();
                await releaseRaced.Task.WaitAsync(ct).ConfigureAwait(false);
            }
        };

        peerStore.BeforeExecuteAsync = async (_, ct) =>
        {
            if (racedTask is null)
            {
                racedTask = raced.CatchUpAsync(
                    scope,
                    (_, _, _) => throw new InvalidOperationException("Prepared journal must not be re-folded."),
                    ct);
                await racedPaused.Task.WaitAsync(ct).ConfigureAwait(false);
            }
        };

        peerStore.FaultInjector = new DelegatingBatchFaultInjector(async (phase, _, ct) =>
        {
            if (phase == ReadModelBatchPhase.AfterCommit)
            {
                releaseRaced.TrySetResult();
                await racedDone.Task.WaitAsync(ct).ConfigureAwait(false);
            }
        });

        Task<int> peerTask = peer.CatchUpAsync(scope, (_, _, _) => Task.FromResult(mutations), token);
        await racedPaused.Task.WaitAsync(token).ConfigureAwait(true);
        Assert.NotNull(racedTask);

        (await racedTask.ConfigureAwait(true)).ShouldBe(1);
        racedDone.TrySetResult();
        (await peerTask.ConfigureAwait(true)).ShouldBe(0);

        CopyOnWriteBatchExecutionRecord orderBeforeCommit = peerStore.Executions.ShouldHaveSingleItem();
        CopyOnWriteBatchExecutionRecord orderInterleaved = racedStore.Executions.ShouldHaveSingleItem();
        orderInterleaved.Result.IsSuccess.ShouldBeTrue();
        AssertBatchesIdentical(orderBeforeCommit, orderInterleaved);

        SharedProjectionCopyOnWritePointer pointer = DeserializePointer(
            orderInterleaved.Batch.Operations.Single(op => op.Key == pointerKey));
        pointer.LatestDeleted.ShouldBeTrue();
        pointer.PreviousDeleted.ShouldBeFalse();
        pointer.PreviousExpiresAtUtc.ShouldBe(expiringLegacy ? s_legacyDeadline : null);

        var reader = new SharedProjectionEpochCoordinator(seedStore, seedStore, clock);
        SharedProjectionReadResult<JsonObject> deleted = await reader.ReadAsync<JsonObject>(scope, legacyKey, token)
            .ConfigureAwait(true);
        deleted.IsAvailable.ShouldBeTrue();
        deleted.IsStale.ShouldBeFalse();
        deleted.Value.ShouldBeNull();
        (await reader.GetCheckpointAsync(scope, "folder-after-replay", token).ConfigureAwait(true))
            .ShouldNotBeNull().Position.ShouldBe(1);
    }

    /// <summary>
    /// Verifies that migrating a genuine pre-copy-on-write legacy anchor row without a concurrent peer
    /// preserves PreviousDeleted=false and PreviousExpiresAtUtc.
    /// </summary>
    [Fact]
    public async Task GenuineLegacyPreCopyOnWriteAnchorPreservesPreviousState()
    {
        CancellationToken token = TestContext.Current.CancellationToken;
        SharedProjectionScope scope = CreateScope("cow-genuine-legacy-anchor");
        string legacyKey = "legacy-expiring";

        using var client = new RecordingDaprClient { PersistTypedState = true };
        var clock = new ProjectionDeadlineTimeProvider(s_now);
        var options = new ReadModelBatchOptions { TimeProvider = clock };
        var store = new CopyOnWriteRaceReadModelStore(client, options);
        var seedStore = new DaprReadModelStore(client, Options.Create(options), NullLogger<DaprReadModelStore>.Instance);
        var coordinator = new SharedProjectionEpochCoordinator(store, store, clock);

        SharedProjectionLease lease = await coordinator.RegisterWriterAsync(scope, "writer", token).ConfigureAwait(true);

        var seedBatch = new ReadModelBatch(
            new(scope.StoreName, scope.TenantId, scope.Domain, "seed", "seed", "legacy-expiring-seed"),
            [ReadModelBatchOperation.WriteExpiring(
                scope.PhysicalKey(0, legacyKey),
                new JsonObject { ["version"] = 0 },
                ReadModelBatchConcurrency.LastWrite,
                expiresAtUtc: s_legacyDeadline)]);
        (await seedStore.ExecuteAsync(seedBatch, token).ConfigureAwait(true)).IsSuccess.ShouldBeTrue();

        (await coordinator.JournalAsync(scope, lease, CreateDelivery(), token).ConfigureAwait(true))
            .ShouldBe(SharedProjectionJournalResult.Journaled);
        (await coordinator.CatchUpAsync(
            scope,
            (_, _, _) => Task.FromResult<IReadOnlyList<ReadModelBatchOperation>>(
            [
                ReadModelBatchOperation.WriteExpiring(
                    legacyKey,
                    new JsonObject { ["version"] = 1 },
                    ReadModelBatchConcurrency.LastWrite,
                    expiresAtUtc: s_deadline),
            ]),
            token).ConfigureAwait(true)).ShouldBe(1);

        CopyOnWriteBatchExecutionRecord execution = store.Executions.ShouldHaveSingleItem();
        SharedProjectionCopyOnWritePointer pointer = DeserializePointer(
            execution.Batch.Operations.Single(op => op.Key == scope.CopyOnWritePointerKey(legacyKey)));
        pointer.LatestGeneration.ShouldBe(0);
        pointer.PreviousGeneration.ShouldBe(0);
        pointer.PreviousDeleted.ShouldBeFalse();
        pointer.PreviousExpiresAtUtc.ShouldBe(s_legacyDeadline);
        pointer.LatestExpiresAtUtc.ShouldBe(s_deadline);
    }

    /// <summary>
    /// Verifies that an uncontested write to a brand-new key performs exactly one pointer read (zero extra GETs on the hot path).
    /// </summary>
    [Fact]
    public async Task NormalNewKeyWriteMakesNoExtraPointerReadWhenAnchorIsAbsent()
    {
        CancellationToken token = TestContext.Current.CancellationToken;
        SharedProjectionScope scope = CreateScope("cow-hot-path-read-count");
        IReadOnlyList<ReadModelBatchOperation> mutations = CreateMutations("mixed");

        using var client = new RecordingDaprClient { PersistTypedState = true };
        var clock = new ProjectionDeadlineTimeProvider(s_now);
        var options = new ReadModelBatchOptions { TimeProvider = clock };
        var store = new CopyOnWriteRaceReadModelStore(client, options);
        var coordinator = new SharedProjectionEpochCoordinator(store, store, clock);

        SharedProjectionLease lease = await coordinator.RegisterWriterAsync(scope, "writer", token).ConfigureAwait(true);
        (await coordinator.JournalAsync(scope, lease, CreateDelivery(), token).ConfigureAwait(true))
            .ShouldBe(SharedProjectionJournalResult.Journaled);
        (await coordinator.CatchUpAsync(scope, (_, _, _) => Task.FromResult(mutations), token).ConfigureAwait(true))
            .ShouldBe(1);

        store.PointerReadCounts[scope.CopyOnWritePointerKey("lifecycle")].ShouldBe(1);
        store.PointerReadCounts[scope.CopyOnWritePointerKey("checkpoint")].ShouldBe(1);
    }

    /// <summary>
    /// Verifies that if a newer generation promotes a pointer between the absent pointer lookup and the anchor lookup,
    /// batch construction fails closed instead of synthesizing a predecessor from another generation.
    /// </summary>
    [Fact]
    public async Task ConcurrentGenerationPromotionDuringAnchorReadFailsClosed()
    {
        CancellationToken token = TestContext.Current.CancellationToken;
        SharedProjectionScope scope = CreateScope("cow-race-newer-generation");
        string key = "checkpoint";
        string pointerKey = scope.CopyOnWritePointerKey(key);
        IReadOnlyList<ReadModelBatchOperation> mutations = CreateMutations("durable");

        using var client = new RecordingDaprClient { PersistTypedState = true };
        var clock = new ProjectionDeadlineTimeProvider(s_now);
        var options = new ReadModelBatchOptions { TimeProvider = clock };
        var store = new CopyOnWriteRaceReadModelStore(client, options);
        var rawStore = new DaprReadModelStore(client, Options.Create(options), NullLogger<DaprReadModelStore>.Instance);
        var coordinator = new SharedProjectionEpochCoordinator(store, store, clock);

        SharedProjectionLease lease = await coordinator.RegisterWriterAsync(scope, "writer", token).ConfigureAwait(true);
        (await coordinator.JournalAsync(scope, lease, CreateDelivery(), token).ConfigureAwait(true))
            .ShouldBe(SharedProjectionJournalResult.Journaled);

        bool injected = false;
        store.OnMissingPointerReadAsync = async (readKey, ct) =>
        {
            if (!injected && string.Equals(readKey, pointerKey, StringComparison.Ordinal))
            {
                injected = true;
                // Simulate a concurrent write and generation promotion leaving a newer generation pointer.
                await rawStore.SaveAsync(
                    scope.StoreName,
                    scope.PhysicalKey(0, key),
                    new JsonObject { ["sequence"] = 1 },
                    ct).ConfigureAwait(false);
                await rawStore.SaveAsync(
                    scope.StoreName,
                    pointerKey,
                    new SharedProjectionCopyOnWritePointer(1, false, 0, false),
                    ct).ConfigureAwait(false);
            }
        };

        SharedProjectionReadUnavailableException refusal = await Should.ThrowAsync<SharedProjectionReadUnavailableException>(
            () => coordinator.CatchUpAsync(scope, (_, _, _) => Task.FromResult(mutations), token)).ConfigureAwait(true);
        refusal.InnerException.ShouldNotBeNull();
        refusal.InnerException.Message.ShouldBe("The inherited copy-on-write value is not provable.");
        store.Executions.ShouldBeEmpty();
    }

    /// <summary>
    /// Verifies that genuine identity conflicts (different payload or different deadline under the same batch scope)
    /// are still refused with Conflict/Identity and leave committed rows and checkpoints untouched.
    /// </summary>
    /// <param name="tamperingKind">Whether to tamper with the durable payload or the expiring deadline.</param>
    [Theory]
    [InlineData("payload")]
    [InlineData("deadline")]
    public async Task GenuineIdentityConflictIsStillRefusedAndPreservesCommittedCheckpoint(string tamperingKind)
    {
        CancellationToken token = TestContext.Current.CancellationToken;
        SharedProjectionScope scope = CreateScope("cow-genuine-conflict-" + tamperingKind);
        IReadOnlyList<ReadModelBatchOperation> mutations = CreateMutations("mixed");

        using var client = new RecordingDaprClient { PersistTypedState = true };
        var clock = new ProjectionDeadlineTimeProvider(s_now);
        var options = new ReadModelBatchOptions { TimeProvider = clock };
        var store = new CopyOnWriteRaceReadModelStore(client, options);
        var coordinator = new SharedProjectionEpochCoordinator(store, store, clock);

        SharedProjectionLease lease = await coordinator.RegisterWriterAsync(scope, "writer", token).ConfigureAwait(true);
        (await coordinator.JournalAsync(scope, lease, CreateDelivery(), token).ConfigureAwait(true))
            .ShouldBe(SharedProjectionJournalResult.Journaled);
        (await coordinator.CatchUpAsync(scope, (_, _, _) => Task.FromResult(mutations), token).ConfigureAwait(true))
            .ShouldBe(1);

        CopyOnWriteBatchExecutionRecord committed = store.Executions.ShouldHaveSingleItem();
        committed.Result.IsSuccess.ShouldBeTrue();

        ReadModelBatch conflictingBatch = BuildTamperedBatch(committed.Batch, scope, tamperingKind);
        ReadModelBatchFingerprint.Compute(conflictingBatch).ShouldNotBe(committed.Fingerprint);

        var accessor = new DaprReadModelBatchStateAccessor(client, scope.StoreName);
        var protocol = new ReadModelBatchProtocol(accessor, options, NullLogger.Instance);
        ReadModelBatchResult conflict = await protocol.ExecuteAsync(conflictingBatch, null, token).ConfigureAwait(true);

        conflict.Status.ShouldBe(ReadModelBatchStatus.Conflict);
        conflict.ConflictKind.ShouldBe(ReadModelBatchConflictKind.Identity);

        await VerifyIndependentCommittedStateAsync(client, options, clock, scope, "mixed", token).ConfigureAwait(true);
    }

    private static async Task<CopyOnWriteBatchExecutionRecord> RunUninterruptedPostCommitOrderAsync(
        SharedProjectionScope scope,
        IReadOnlyList<ReadModelBatchOperation> mutations,
        CancellationToken token)
    {
        using var client = new RecordingDaprClient { PersistTypedState = true };
        var clock = new ProjectionDeadlineTimeProvider(s_now);
        var options = new ReadModelBatchOptions { TimeProvider = clock };
        var peerStore = new CopyOnWriteRaceReadModelStore(client, options);
        var followerStore = new CopyOnWriteRaceReadModelStore(client, options);
        var peer = new SharedProjectionEpochCoordinator(peerStore, peerStore, clock);
        var follower = new SharedProjectionEpochCoordinator(followerStore, followerStore, clock);

        SharedProjectionLease lease = await peer.RegisterWriterAsync(scope, "writer", token).ConfigureAwait(true);
        (await peer.JournalAsync(scope, lease, CreateDelivery(), token).ConfigureAwait(true))
            .ShouldBe(SharedProjectionJournalResult.Journaled);

        var committed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var followerDone = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        peerStore.FaultInjector = new DelegatingBatchFaultInjector(async (phase, _, ct) =>
        {
            if (phase == ReadModelBatchPhase.AfterCommit)
            {
                committed.TrySetResult();
                await followerDone.Task.WaitAsync(ct).ConfigureAwait(false);
            }
        });

        Task<int> peerTask = peer.CatchUpAsync(scope, (_, _, _) => Task.FromResult(mutations), token);
        await committed.Task.WaitAsync(token).ConfigureAwait(true);

        (await follower.CatchUpAsync(
            scope,
            (_, _, _) => throw new InvalidOperationException("Prepared journal must not be re-folded."),
            token).ConfigureAwait(true)).ShouldBe(1);

        followerDone.TrySetResult();
        (await peerTask.ConfigureAwait(true)).ShouldBe(0);

        return followerStore.Executions.ShouldHaveSingleItem();
    }

    private static ReadModelBatch BuildTamperedBatch(
        ReadModelBatch original,
        SharedProjectionScope scope,
        string tamperingKind)
    {
        var operations = new List<ReadModelBatchOperation>(original.Operations.Count);
        foreach (ReadModelBatchOperation operation in original.Operations)
        {
            if (string.Equals(tamperingKind, "payload", StringComparison.Ordinal)
                && string.Equals(operation.Key, scope.PhysicalKey(0, "checkpoint"), StringComparison.Ordinal))
            {
                operations.Add(ReadModelBatchOperation.Write(
                    operation.Key,
                    new JsonObject { ["sequence"] = 999, ["status"] = "tampered" },
                    operation.Concurrency));
            }
            else if (string.Equals(tamperingKind, "deadline", StringComparison.Ordinal)
                && string.Equals(operation.Key, scope.PhysicalKey(0, "lifecycle"), StringComparison.Ordinal))
            {
                operations.Add(ReadModelBatchOperation.WriteExpiring(
                    operation.Key,
                    new JsonObject { ["sequence"] = 1, ["phase"] = "ready" },
                    operation.Concurrency,
                    expiresAtUtc: s_deadline.AddHours(1)));
            }
            else
            {
                operations.Add(operation);
            }
        }

        return new ReadModelBatch(original.Scope, operations);
    }

    private static void AssertBatchesIdentical(
        CopyOnWriteBatchExecutionRecord expected,
        CopyOnWriteBatchExecutionRecord actual)
    {
        actual.Batch.Scope.ShouldBe(expected.Batch.Scope);
        actual.Fingerprint.ShouldBe(expected.Fingerprint);
        actual.Batch.Operations.Count.ShouldBe(expected.Batch.Operations.Count);
        for (int index = 0; index < expected.Batch.Operations.Count; index++)
        {
            ReadModelBatchOperation left = expected.Batch.Operations[index];
            ReadModelBatchOperation right = actual.Batch.Operations[index];
            right.Key.ShouldBe(left.Key);
            right.Kind.ShouldBe(left.Kind);
            right.ValueTypeName.ShouldBe(left.ValueTypeName);
            right.Concurrency.ShouldBe(left.Concurrency);
            right.ExpiresAtUtc.ShouldBe(left.ExpiresAtUtc);
            right.CanonicalValue.Span.SequenceEqual(left.CanonicalValue.Span).ShouldBeTrue();
        }
    }

    private static SharedProjectionCopyOnWritePointer DeserializePointer(ReadModelBatchOperation operation) =>
        JsonSerializer.Deserialize<SharedProjectionCopyOnWritePointer>(
            operation.CanonicalValue.Span,
            s_jsonOptions).ShouldNotBeNull();

    private static async Task VerifyIndependentCommittedStateAsync(
        RecordingDaprClient client,
        ReadModelBatchOptions options,
        ProjectionDeadlineTimeProvider clock,
        SharedProjectionScope scope,
        string rowKind,
        CancellationToken token)
    {
        var readerStore = new DaprReadModelStore(client, Options.Create(options), NullLogger<DaprReadModelStore>.Instance);
        var reader = new SharedProjectionEpochCoordinator(readerStore, readerStore, clock);

        SharedProjectionEpochStatus status = await reader.GetStatusAsync(scope, token).ConfigureAwait(true);
        status.PendingDeliveryCount.ShouldBe(0);
        status.ActiveGeneration.ShouldBe(0);

        SharedProjectionCheckpoint? checkpoint = await reader.GetCheckpointAsync(
            scope,
            "folder-after-replay",
            token).ConfigureAwait(true);
        checkpoint.ShouldNotBeNull();
        checkpoint.Position.ShouldBe(1);
        checkpoint.OwnerSequenceNumber.ShouldBe(1);

        if (rowKind is "durable" or "mixed")
        {
            SharedProjectionReadResult<JsonObject> durable = await reader.ReadAsync<JsonObject>(
                scope,
                "checkpoint",
                token).ConfigureAwait(true);
            durable.IsAvailable.ShouldBeTrue();
            durable.IsStale.ShouldBeFalse();
            durable.Value.ShouldNotBeNull();
            durable.Value["sequence"]!.GetValue<int>().ShouldBe(1);
            durable.Value["status"]!.GetValue<string>().ShouldBe("active");

            ReadModelEntry<SharedProjectionCopyOnWritePointer> pointer = await readerStore
                .GetAsync<SharedProjectionCopyOnWritePointer>(
                    scope.StoreName,
                    scope.CopyOnWritePointerKey("checkpoint"),
                    token).ConfigureAwait(true);
            pointer.Value.ShouldNotBeNull();
            pointer.Value.PreviousDeleted.ShouldBeTrue();
            pointer.Value.PreviousExpiresAtUtc.ShouldBeNull();
        }

        if (rowKind is "expiring" or "mixed")
        {
            SharedProjectionReadResult<JsonObject> expiring = await reader.ReadAsync<JsonObject>(
                scope,
                "lifecycle",
                token).ConfigureAwait(true);
            expiring.IsAvailable.ShouldBeTrue();
            expiring.IsStale.ShouldBeFalse();
            expiring.Value.ShouldNotBeNull();
            expiring.Value["sequence"]!.GetValue<int>().ShouldBe(1);
            expiring.Value["phase"]!.GetValue<string>().ShouldBe("ready");

            ReadModelEntry<JsonObject> physical = await readerStore.GetAsync<JsonObject>(
                scope.StoreName,
                scope.PhysicalKey(0, "lifecycle"),
                token).ConfigureAwait(true);
            physical.Value.ShouldNotBeNull();
            physical.ExpiresAtUtc.ShouldBe(s_deadline);

            ReadModelEntry<SharedProjectionCopyOnWritePointer> pointer = await readerStore
                .GetAsync<SharedProjectionCopyOnWritePointer>(
                    scope.StoreName,
                    scope.CopyOnWritePointerKey("lifecycle"),
                    token).ConfigureAwait(true);
            pointer.Value.ShouldNotBeNull();
            pointer.Value.PreviousDeleted.ShouldBeTrue();
            pointer.Value.PreviousExpiresAtUtc.ShouldBeNull();
            pointer.Value.LatestExpiresAtUtc.ShouldBe(s_deadline);

            clock.UtcNow = s_deadline.AddTicks(-1);
            (await reader.ReadAsync<JsonObject>(scope, "lifecycle", token).ConfigureAwait(true))
                .Value.ShouldNotBeNull();

            clock.UtcNow = s_deadline;
            SharedProjectionReadResult<JsonObject> expired = await reader.ReadAsync<JsonObject>(
                scope,
                "lifecycle",
                token).ConfigureAwait(true);
            expired.IsAvailable.ShouldBeTrue();
            expired.Value.ShouldBeNull();

            if (rowKind == "mixed")
            {
                (await reader.ReadAsync<JsonObject>(scope, "checkpoint", token).ConfigureAwait(true))
                    .Value.ShouldNotBeNull();
            }
        }
    }
}
