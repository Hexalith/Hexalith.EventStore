using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

using Hexalith.EventStore.Client.Projections;
using Hexalith.EventStore.Testing.Fakes;

using NSubstitute;

using Shouldly;

namespace Hexalith.EventStore.Client.Tests.Projections;

public sealed partial class SharedProjectionBoundedIdentityTests
{
    private static readonly SharedProjectionScope s_scope = new("statestore", "tenant-a", "widget", "bounded", ["writer"]);

    [Theory]
    [InlineData(10_001)]
    [InlineData(32_769)]
    public async Task CompleteOriginalOwnerUsesBoundedNodesAndRetainsHistoricalProofAfterGrowth(int count)
    {
        var store = new InMemoryReadModelStore();
        var coordinator = await BeginAsync(store, "large", count);
        var reference = await CaptureAsync(coordinator, "large", count);
        reference.Count.ShouldBe(count);
        reference.Height.ShouldBeGreaterThan(0);
        JsonSerializer.SerializeToUtf8Bytes(reference).Length.ShouldBeLessThan(1024);
        await PromoteAsync(coordinator, "large", count, reference);
        coordinator = new SharedProjectionEpochCoordinator(store, store);
        var lease = await coordinator.RefreshLeaseAsync(s_scope, "writer");
        foreach (long sequence in new long[] { 1, 64, 65, count / 2, count })
            (await coordinator.JournalAsync(s_scope, lease, Delivery(sequence))).ShouldBe(SharedProjectionJournalResult.AlreadyCaptured);
        (await coordinator.JournalAsync(s_scope, lease, Delivery(count + 1))).ShouldBe(SharedProjectionJournalResult.Journaled);
        (await coordinator.GetCheckpointAsync(s_scope, "owner-a"))!.CapturedIdentityReference.ShouldBe(reference);
        _ = await coordinator.CatchUpAsync(s_scope, Fold);
        (await coordinator.ReadAsync<JsonObject>(s_scope, "view")).Value!["count"]!.GetValue<long>().ShouldBe(count + 1);
        (await coordinator.JournalAsync(s_scope, lease, Delivery(1) with { CanonicalPayload = [99] })).ShouldBe(SharedProjectionJournalResult.IdentityConflict);
        (await coordinator.GetStatusAsync(s_scope)).DeliveryConflicts.ShouldNotBeEmpty();
        (await coordinator.GetCheckpointAsync(s_scope, "owner-a"))!.OwnerSequenceNumber.ShouldBe(count + 1);
        for (long sequence = 1; sequence <= count; sequence += SharedProjectionCapturedIdentityStore.EntriesPerPage)
        {
            var page = await coordinator.CapturedIdentities.ReadPageAsync(s_scope, reference, sequence);
            page.Count.ShouldBeLessThanOrEqualTo(128);
            JsonSerializer.SerializeToUtf8Bytes(page).Length.ShouldBeLessThan(16_384);
            store.SnapshotRaw(s_scope.StoreName, SharedProjectionCapturedIdentityStore.NodeKey(reference,
                Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(page)))))!.Length.ShouldBeLessThan(16_384);
        }
    }

    [Theory]
    [InlineData(1)]
    [InlineData(64)]
    [InlineData(65)]
    [InlineData(129)]
    public async Task EveryRetainedPrefixPageIncludingPartialLeafIsComparedBeforePromotion(int changed)
    {
        var store = new InMemoryReadModelStore();
        var coordinator = await BeginAsync(store, "first", 129);
        var first = await CaptureAsync(coordinator, "first", 129);
        await PromoteAsync(coordinator, "first", 129, first);
        _ = await coordinator.BeginAsync(s_scope, "next", "inventory-next", new Dictionary<string, long> { ["owner-a"] = 260 });
        var next = await CaptureAsync(coordinator, "next", 130, changed);
        (await coordinator.CanPromoteCapturedOwnerIdentityAsync(s_scope, "next", "owner-a", 130, next)).ShouldBeFalse();
        (await coordinator.GetStatusAsync(s_scope)).ActiveGeneration.ShouldBe(first.Epoch);
        (await coordinator.GetCheckpointAsync(s_scope, "owner-a"))!.CapturedIdentityReference.ShouldBe(first);
    }

    [Fact]
    public async Task LegacyInlinePrefixUpgradesAndMalformedInlineFailsClosed()
    {
        var store = new InMemoryReadModelStore();
        var coordinator = await BeginAsync(store, "upgrade", 130);
        var reference = await CaptureAsync(coordinator, "upgrade", 130);
        byte[] inline = Enumerable.Range(1, 65).SelectMany(sequence => Digest(sequence)).ToArray();
        var checkpoint = new SharedProjectionCheckpoint(130, [1], 65, inline);
        (await coordinator.CapturedIdentities.MatchesPrefixAsync(s_scope, reference, checkpoint)).ShouldBeTrue();
        inline[^1] ^= 1;
        (await coordinator.CapturedIdentities.MatchesPrefixAsync(s_scope, reference, checkpoint)).ShouldBeFalse();
        await Should.ThrowAsync<InvalidOperationException>(() => coordinator.CapturedIdentities.MatchesPrefixAsync(
            s_scope, reference, checkpoint with { CapturedEventDigests = new byte[33] }));
        await Should.ThrowAsync<InvalidOperationException>(() => coordinator.CapturedIdentities.MatchesPrefixAsync(
            s_scope, reference, checkpoint with { OwnerSequenceNumber = 1, CapturedEventDigests = new byte[64] }));
        await Should.ThrowAsync<InvalidOperationException>(() => coordinator.CapturedIdentities.ReadPageAsync(
            s_scope with { TenantId = "other-tenant" }, reference, 1));
    }

    [Fact]
    public async Task DistantMessageDuplicatesMissingAndCorruptNodesFailClosed()
    {
        var store = new InMemoryReadModelStore();
        var coordinator = await BeginAsync(store, "duplicate", 130);
        var reserved = await coordinator.CapturedIdentities.BeginAsync(s_scope, "duplicate", "owner-a", 130);
        await AppendAsync(coordinator, "duplicate", reserved, 1, 64);
        await Should.ThrowAsync<InvalidOperationException>(() => AppendAsync(coordinator, "duplicate", reserved, 65, 64, repeatedMessage: 1));
        await Should.ThrowAsync<InvalidOperationException>(() => coordinator.CapturedIdentities.SealAsync(s_scope, "duplicate", reserved));
        await AppendAsync(coordinator, "duplicate", reserved, 65, 64);
        await AppendAsync(coordinator, "duplicate", reserved, 129, 2);
        var reference = await coordinator.CapturedIdentities.SealAsync(s_scope, "duplicate", reserved);
        string rootKey = SharedProjectionCapturedIdentityStore.NodeKey(reference, reference.RootDigest);
        var root = (await store.GetAsync<SharedProjectionCapturedIdentityPage>(s_scope.StoreName, rootKey)).Value!;
        store.SeedRaw(s_scope.StoreName, rootKey, root with { LastPosition = 259 });
        await Should.ThrowAsync<InvalidOperationException>(() => coordinator.CapturedIdentities.ReadPageAsync(s_scope, reference, 1));
        store.SeedRaw(s_scope.StoreName, rootKey, root);
        var first = (await coordinator.CapturedIdentities.ReadPageAsync(s_scope, reference, 1));
        string firstKey = SharedProjectionCapturedIdentityStore.NodeKey(reference, Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(first))));
        var entry = await store.GetAsync<SharedProjectionCapturedIdentityPage>(s_scope.StoreName, firstKey);
        (await store.TryEraseAsync(s_scope.StoreName, firstKey, entry.ETag!)).ShouldBeTrue();
        await Should.ThrowAsync<InvalidOperationException>(() => coordinator.CapturedIdentities.ValidateCompleteAsync(s_scope, reference));
    }

    [Theory]
    [InlineData(ReadModelBatchPhase.MarkerPrepared, -1)]
    [InlineData(ReadModelBatchPhase.AfterInstallOperation, 0)]
    [InlineData(ReadModelBatchPhase.AfterInstallOperation, 1)]
    [InlineData(ReadModelBatchPhase.BeforeCommit, -1)]
    public async Task AbortRetiresPreparedPagesWithoutAllowingDelayedInstallers(ReadModelBatchPhase phase, int ordinal)
    {
        var store = new InMemoryReadModelStore();
        var coordinator = await BeginAsync(store, "retire", 64);
        var reference = await coordinator.CapturedIdentities.BeginAsync(s_scope, "retire", "owner-a", 64);
        store.BatchFaultHook = (current, index, _) => current == phase && index == ordinal
            ? throw new InvalidOperationException("interrupted identity process") : Task.CompletedTask;
        await Should.ThrowAsync<InvalidOperationException>(() => AppendAsync(coordinator, "retire", reference, 1, 64));
        store.BatchFaultHook = null;
        coordinator = new SharedProjectionEpochCoordinator(store, store);
        await coordinator.AbortAsync(s_scope, "retire", Fold, deferOpen: true);
        await coordinator.CapturedIdentities.RetireAsync(s_scope, reference);
        await coordinator.CompleteAbortAsync(s_scope, "retire");
        await coordinator.CapturedIdentities.RetireAsync(s_scope, reference);
        (await store.GetAsync<SharedProjectionCapturedIdentityInventory>(s_scope.StoreName,
            SharedProjectionCapturedIdentityStore.InventoryKey(reference))).Value!.Retired.ShouldBeTrue();
        await Should.ThrowAsync<InvalidOperationException>(() => AppendAsync(coordinator, "retire", reference, 1, 64));
        (await coordinator.GetStatusAsync(s_scope)).ActiveGeneration.ShouldBe(0);
    }

    [Fact]
    public async Task InheritedOwnerProofCannotBeRetiredByAnOlderGeneration()
    {
        var store = new InMemoryReadModelStore();
        var coordinator = await BeginAsync(store, "first", 65);
        var first = await CaptureAsync(coordinator, "first", 65);
        await PromoteAsync(coordinator, "first", 65, first);
        _ = await coordinator.BeginAsync(s_scope, "later", "inventory-later", new Dictionary<string, long> { ["owner-a"] = 130 });
        await coordinator.StageAsync(s_scope, "later", [ReadModelBatchOperation.Write("view", new JsonObject { ["count"] = 65 }, ReadModelBatchConcurrency.LastWrite)]);
        await coordinator.CommitAsync(s_scope, "later");
        await Should.ThrowAsync<InvalidOperationException>(() => coordinator.CapturedIdentities.RetireAsync(s_scope, first));
        (await coordinator.GetCheckpointAsync(s_scope, "owner-a"))!.CapturedIdentityReference.ShouldBe(first);
        await coordinator.CapturedIdentities.ValidateCompleteAsync(s_scope, first);
    }

    [Fact]
    public async Task MultipleOriginalOwnersKeepDistinctProofAndCoveredPendingJournalCatchUp()
    {
        var store = new InMemoryReadModelStore();
        var coordinator = new SharedProjectionEpochCoordinator(store, store);
        var lease = await coordinator.RegisterWriterAsync(s_scope, "writer");
        (await coordinator.JournalAsync(s_scope, lease, Delivery(1))).ShouldBe(SharedProjectionJournalResult.Journaled);
        _ = await coordinator.BeginAsync(s_scope, "owners", "inventory", new Dictionary<string, long>
            { ["owner-a"] = 130, ["owner-b"] = 130 }, allowCoveredJournal: true);
        var references = new Dictionary<string, SharedProjectionCapturedIdentityReference>();
        foreach (string owner in new[] { "owner-a", "owner-b" })
        {
            var reserved = await coordinator.CapturedIdentities.BeginAsync(s_scope, "owners", owner, 65);
            for (int first = 1; first <= 65; first += 64)
            {
                int count = Math.Min(64, 66 - first);
                await coordinator.CapturedIdentities.AppendAsync(s_scope, "owners", reserved, first,
                    Enumerable.Range(first, count).Select(sequence => sequence * 2L).ToArray(),
                    Enumerable.Range(first, count).SelectMany(sequence => SharedProjectionCapturedEventIdentity.Compute(owner, sequence * 2, sequence, [7])).ToArray(),
                    Enumerable.Range(first, count).Select(sequence => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes("message-" + sequence)))).ToArray());
            }
            references[owner] = await coordinator.CapturedIdentities.SealAsync(s_scope, "owners", reserved);
        }
        references["owner-a"].NamespaceHash.ShouldNotBe(references["owner-b"].NamespaceHash);
        (await coordinator.CanPromoteCapturedJournalOwnerIdentityAsync(s_scope, "owners", "owner-a", 65, references["owner-a"])).ShouldBeTrue();
        await Should.ThrowAsync<InvalidOperationException>(() => coordinator.CanPromoteCapturedJournalOwnerIdentityAsync(s_scope, "owners", "owner-a", 65, references["owner-b"]));
        await coordinator.StageAsync(s_scope, "owners", [ReadModelBatchOperation.Write("view", new JsonObject { ["count"] = 65 }, ReadModelBatchConcurrency.LastWrite)]);
        await coordinator.CommitAsync(s_scope, "owners", requireOwnerSequenceHandoff: true);
        foreach (string owner in new[] { "owner-a", "owner-b" })
            await coordinator.SeedCapturedOwnerIdentityAsync(s_scope, "owners", owner, 65, references[owner]);
        await coordinator.CompleteOwnerSequenceHandoffAsync(s_scope, "owners");
        (await coordinator.CatchUpAsync(s_scope, (_, _, _) => throw new InvalidOperationException("Covered original history must not fold twice."))).ShouldBe(1);
        (await coordinator.GetStatusAsync(s_scope)).PendingDeliveryCount.ShouldBe(0);
        foreach (string owner in new[] { "owner-a", "owner-b" })
        {
            (await coordinator.GetCheckpointAsync(s_scope, owner))!.CapturedIdentityReference.ShouldBe(references[owner]);
            var current = await coordinator.RefreshLeaseAsync(s_scope, "writer");
            (await coordinator.JournalAsync(s_scope, current, Delivery(1) with { SourceStream = owner }))
                .ShouldBe(owner == "owner-a" ? SharedProjectionJournalResult.AlreadyJournaled : SharedProjectionJournalResult.AlreadyCaptured);
        }
    }

    [Fact]
    public async Task ConcurrentEpochChangeCannotBeOverwrittenByAStaleCheckpointSeed()
    {
        var store = new InMemoryReadModelStore();
        var coordinator = await BeginAsync(store, "race-seed", 65);
        var reference = await CaptureAsync(coordinator, "race-seed", 65);
        await coordinator.StageAsync(s_scope, "race-seed", [ReadModelBatchOperation.Write("view", new JsonObject { ["count"] = 65 }, ReadModelBatchConcurrency.LastWrite)]);
        await coordinator.CommitAsync(s_scope, "race-seed", requireOwnerSequenceHandoff: true);
        byte[]? changedFence = null;
        store.BatchFaultHook = async (phase, ordinal, _) =>
        {
            if (phase == ReadModelBatchPhase.MarkerPrepared && ordinal == -1 && changedFence is null)
            {
                var current = (await store.GetAsync<SharedProjectionEpochState>(s_scope.StoreName, s_scope.StateKey)).Value!;
                store.SeedRaw(s_scope.StoreName, s_scope.StateKey, current with { OperationId = "concurrent-operation" });
                changedFence = store.SnapshotRaw(s_scope.StoreName, s_scope.StateKey);
            }
        };
        await Should.ThrowAsync<InvalidOperationException>(() => coordinator.SeedCapturedOwnerIdentityAsync(s_scope, "race-seed", "owner-a", 65, reference));
        changedFence.ShouldNotBeNull();
        store.SnapshotRaw(s_scope.StoreName, s_scope.StateKey).ShouldBe(changedFence);
        (await coordinator.GetCheckpointAsync(s_scope, "owner-a")).ShouldBeNull();
    }

    [Fact]
    public async Task OrdinaryCheckpointMigrationPreservesLegacyInlineEpochProof()
    {
        var store = new InMemoryReadModelStore();
        var coordinator = new SharedProjectionEpochCoordinator(store, store);
        var lease = await coordinator.RegisterWriterAsync(s_scope, "writer");
        var entry = await store.GetAsync<SharedProjectionEpochState>(s_scope.StoreName, s_scope.StateKey);
        var legacy = new SharedProjectionCheckpoint(2, JsonSerializer.SerializeToUtf8Bytes(2L), 1, Digest(1));
        store.SeedRaw(s_scope.StoreName, s_scope.StateKey, entry.Value! with
        {
            ConsumerCheckpoints = new Dictionary<string, SharedProjectionCheckpoint> { ["owner-a"] = legacy }
        });
        (await coordinator.JournalAsync(s_scope, lease, Delivery(2))).ShouldBe(SharedProjectionJournalResult.Journaled);
        var migrated = (await coordinator.GetCheckpointAsync(s_scope, "owner-a"))!;
        migrated.OwnerSequenceNumber.ShouldBe(2);
        migrated.CapturedEventDigests.ShouldBe(legacy.CapturedEventDigests);
    }

    [Fact]
    public async Task OlderReceiptReplayCannotDowngradeLegacyOwnerCheckpointBeforeGrowth()
    {
        var store = new InMemoryReadModelStore();
        var coordinator = new SharedProjectionEpochCoordinator(store, store);
        var lease = await coordinator.RegisterWriterAsync(s_scope, "writer");
        for (int sequence = 1; sequence <= 3; sequence++)
            (await coordinator.JournalAsync(s_scope, lease, Delivery(sequence))).ShouldBe(SharedProjectionJournalResult.Journaled);
        var legacy = (await coordinator.GetCheckpointAsync(s_scope, "owner-a"))! with
        { CapturedEventDigests = Enumerable.Range(1, 3).SelectMany(sequence => Digest(sequence)).ToArray() };
        var state = (await store.GetAsync<SharedProjectionEpochState>(s_scope.StoreName, s_scope.StateKey)).Value!;
        store.SeedRaw(s_scope.StoreName, s_scope.StateKey, state with
        { ConsumerCheckpoints = new Dictionary<string, SharedProjectionCheckpoint> { ["owner-a"] = legacy } });
        string key = s_scope.CheckpointKey("owner-a");
        var indexed = await store.GetAsync<SharedProjectionCheckpoint>(s_scope.StoreName, key);
        (await store.TryEraseAsync(s_scope.StoreName, key, indexed.ETag!)).ShouldBeTrue();
        (await coordinator.JournalAsync(s_scope, lease, Delivery(1))).ShouldBe(SharedProjectionJournalResult.AlreadyJournaled);
        (await store.GetAsync<SharedProjectionCheckpoint>(s_scope.StoreName, key)).Value.ShouldBeNull();
        (await coordinator.GetCheckpointAsync(s_scope, "owner-a"))!.OwnerSequenceNumber.ShouldBe(3);
        (await coordinator.JournalAsync(s_scope, lease, Delivery(4))).ShouldBe(SharedProjectionJournalResult.Journaled);
        var grown = (await store.GetAsync<SharedProjectionCheckpoint>(s_scope.StoreName, key)).Value!;
        grown.OwnerSequenceNumber.ShouldBe(4);
        grown.CapturedEventDigests.ShouldBe(legacy.CapturedEventDigests);
    }

    [Fact]
    public async Task LegacySeedRetryPreservesValidatedPagedReference()
    {
        var store = new InMemoryReadModelStore();
        var coordinator = await BeginAsync(store, "paged-retry", 65);
        var reference = await CaptureAsync(coordinator, "paged-retry", 65);
        await PromoteAsync(coordinator, "paged-retry", 65, reference);
        byte[] checkpoint = store.SnapshotRaw(s_scope.StoreName, s_scope.CheckpointKey("owner-a"))!;
        byte[] epoch = store.SnapshotRaw(s_scope.StoreName, s_scope.StateKey)!;
        await coordinator.SeedCapturedOwnerSequenceAsync(s_scope, "paged-retry", "owner-a", 65,
            capturedEventDigests: Enumerable.Range(1, 65).SelectMany(sequence => Digest(sequence)).ToArray());
        await coordinator.SeedCapturedOwnerSequenceAsync(s_scope, "paged-retry", "owner-a", 65);
        store.SnapshotRaw(s_scope.StoreName, s_scope.CheckpointKey("owner-a")).ShouldBe(checkpoint);
        store.SnapshotRaw(s_scope.StoreName, s_scope.StateKey).ShouldBe(epoch);
        (await coordinator.GetCheckpointAsync(s_scope, "owner-a"))!.CapturedIdentityReference.ShouldBe(reference);
        var leaf = await coordinator.CapturedIdentities.ReadPageAsync(s_scope, reference, 1);
        string node = SharedProjectionCapturedIdentityStore.NodeKey(reference,
            Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(leaf))));
        var entry = await store.GetAsync<SharedProjectionCapturedIdentityPage>(s_scope.StoreName, node);
        (await store.TryEraseAsync(s_scope.StoreName, node, entry.ETag!)).ShouldBeTrue();
        await Should.ThrowAsync<InvalidOperationException>(() => coordinator.SeedCapturedOwnerSequenceAsync(s_scope, "paged-retry", "owner-a", 65));
        store.SnapshotRaw(s_scope.StoreName, s_scope.CheckpointKey("owner-a")).ShouldBe(checkpoint);
        store.SnapshotRaw(s_scope.StoreName, s_scope.StateKey).ShouldBe(epoch);
    }

    [Theory]
    [InlineData(64)]
    [InlineData(65)]
    [InlineData(66)]
    public async Task LegacySeedCannotDowngradeOrExtendPagedEvidence(int count)
    {
        var store = new InMemoryReadModelStore();
        var coordinator = await BeginAsync(store, "paged-first", 65);
        var first = await CaptureAsync(coordinator, "paged-first", 65);
        await PromoteAsync(coordinator, "paged-first", 65, first);
        string operation = "paged-first";
        SharedProjectionCapturedIdentityReference? extension = null;
        if (count > 65)
        {
            operation = "paged-extended";
            _ = await coordinator.BeginAsync(s_scope, operation, "capture-extended", new Dictionary<string, long> { ["owner-a"] = 132 });
            extension = await CaptureAsync(coordinator, operation, count);
            await coordinator.StageAsync(s_scope, operation, [ReadModelBatchOperation.Write("view", new JsonObject { ["count"] = count }, ReadModelBatchConcurrency.LastWrite)]);
            await coordinator.CommitAsync(s_scope, operation, requireOwnerSequenceHandoff: true);
        }
        byte[] checkpoint = store.SnapshotRaw(s_scope.StoreName, s_scope.CheckpointKey("owner-a"))!;
        byte[] epoch = store.SnapshotRaw(s_scope.StoreName, s_scope.StateKey)!;
        byte[] inline = Enumerable.Range(1, count).SelectMany(sequence => Digest(sequence, count == 65 && sequence == 1)).ToArray();
        await Should.ThrowAsync<InvalidOperationException>(() => coordinator.SeedCapturedOwnerSequenceAsync(s_scope, operation, "owner-a", count, capturedEventDigests: inline));
        store.SnapshotRaw(s_scope.StoreName, s_scope.CheckpointKey("owner-a")).ShouldBe(checkpoint);
        store.SnapshotRaw(s_scope.StoreName, s_scope.StateKey).ShouldBe(epoch);
        if (extension is not null)
        {
            await coordinator.SeedCapturedOwnerIdentityAsync(s_scope, operation, "owner-a", count, extension);
            (await coordinator.GetCheckpointAsync(s_scope, "owner-a"))!.CapturedIdentityReference.ShouldBe(extension);
        }
    }

    [Fact]
    public async Task AbortReclaimsEveryLeafIndexNodeMessageAndPageInventoryWhileRetainingFence()
    {
        const int count = 8193;
        var store = new InMemoryReadModelStore();
        var coordinator = await BeginAsync(store, "reclaim-tree", count);
        var reference = await CaptureAsync(coordinator, "reclaim-tree", count);
        reference.Height.ShouldBe(2);
        string inventory = SharedProjectionCapturedIdentityStore.InventoryKey(reference);
        var keys = new HashSet<string>(StringComparer.Ordinal);
        long pages = (count + 63) / 64;
        for (int level = 0; ; level++)
        {
            for (long ordinal = 0; ordinal < pages; ordinal++)
            {
                string slot = inventory + ":inventory:" + level + ":" + ordinal;
                var page = (await store.GetAsync<SharedProjectionCapturedIdentityPage>(s_scope.StoreName, slot)).Value.ShouldNotBeNull();
                keys.Add(slot);
                keys.Add(SharedProjectionCapturedIdentityStore.NodeKey(reference, Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(page)))));
                foreach (string message in page.MessageHashes) keys.Add(inventory + ":message:" + message);
            }
            if (pages == 1) break;
            pages = (pages + 127) / 128;
        }
        keys.Count.ShouldBe(count + 2 * (129 + 2 + 1));
        foreach (string key in keys) store.SnapshotRaw(s_scope.StoreName, key).ShouldNotBeNull();
        await coordinator.AbortAsync(s_scope, "reclaim-tree", Fold, deferOpen: true);
        await coordinator.CapturedIdentities.RetireAsync(s_scope, reference);
        await coordinator.CompleteAbortAsync(s_scope, "reclaim-tree");
        for (int retry = 0; retry < 2; retry++)
        {
            await coordinator.CapturedIdentities.RetireAsync(s_scope, reference);
            foreach (string key in keys) store.SnapshotRaw(s_scope.StoreName, key).ShouldBeNull();
            (await store.GetAsync<SharedProjectionCapturedIdentityInventory>(s_scope.StoreName, inventory)).Value!.Retired.ShouldBeTrue();
        }
    }

    [Fact]
    public async Task LegacySeedRemainsCallableAfterDefaultCommitWithoutHandoffOptIn()
    {
        var store = new InMemoryReadModelStore();
        var coordinator = await BeginAsync(store, "legacy-default-commit", 1);
        await coordinator.StageAsync(s_scope, "legacy-default-commit", [ReadModelBatchOperation.Write("view", new JsonObject { ["count"] = 1 }, ReadModelBatchConcurrency.LastWrite)]);
        await coordinator.CommitAsync(s_scope, "legacy-default-commit");
        await coordinator.SeedCapturedOwnerSequenceAsync(s_scope, "legacy-default-commit", "owner-a", 1, capturedEventDigests: Digest(1));
        var checkpoint = (await coordinator.GetCheckpointAsync(s_scope, "owner-a"))!;
        checkpoint.OwnerSequenceNumber.ShouldBe(1);
        checkpoint.CapturedEventDigests.ShouldBe(Digest(1));
        (await coordinator.JournalAsync(s_scope, await coordinator.RefreshLeaseAsync(s_scope, "writer"), Delivery(1)))
            .ShouldBe(SharedProjectionJournalResult.AlreadyCaptured);
    }

    [Fact]
    public async Task InstallerPlannedBeforeAbortButFirstPreparedAfterRetirementCannotRecreateProof()
    {
        var store = new InMemoryReadModelStore();
        var batches = new DelayedCapturedIdentityBatchStore(store);
        var coordinator = new SharedProjectionEpochCoordinator(store, batches);
        _ = await coordinator.RegisterWriterAsync(s_scope, "writer");
        _ = await coordinator.BeginAsync(s_scope, "late-plan", "capture", new Dictionary<string, long> { ["owner-a"] = 128 });
        var reference = await coordinator.CapturedIdentities.BeginAsync(s_scope, "late-plan", "owner-a", 64);
        Task delayed = AppendAsync(coordinator, "late-plan", reference, 1, 64);
        await batches.Planned.Task.WaitAsync(TimeSpan.FromSeconds(10));
        batches.Batch!.Operations[0].Key.ShouldBe(s_scope.StateKey);
        coordinator = new SharedProjectionEpochCoordinator(store, batches);
        await coordinator.AbortAsync(s_scope, "late-plan", Fold, deferOpen: true);
        await coordinator.CapturedIdentities.RetireAsync(s_scope, reference);
        await coordinator.CompleteAbortAsync(s_scope, "late-plan");
        byte[] opened = store.SnapshotRaw(s_scope.StoreName, s_scope.StateKey)!;
        int installed = 0;
        store.BatchFaultHook = (phase, _, _) =>
        {
            if (phase == ReadModelBatchPhase.AfterInstallOperation) installed++;
            return Task.CompletedTask;
        };
        batches.Release.SetResult();
        await Should.ThrowAsync<InvalidOperationException>(() => delayed);
        installed.ShouldBe(0);
        foreach (var operation in batches.Batch.Operations.Where(item => item.Key.Contains(":node:", StringComparison.Ordinal)
            || item.Key.Contains(":message:", StringComparison.Ordinal) || item.Key.Contains(":inventory:", StringComparison.Ordinal)))
            store.SnapshotRaw(s_scope.StoreName, operation.Key).ShouldBeNull();
        store.SnapshotRaw(s_scope.StoreName, s_scope.StateKey).ShouldBe(opened);
        (await store.GetAsync<SharedProjectionCapturedIdentityInventory>(s_scope.StoreName, SharedProjectionCapturedIdentityStore.InventoryKey(reference))).Value!.Retired.ShouldBeTrue();
    }

    [Fact]
    public async Task CopyOnWriteInheritsSelectedValuesWithPagedProofAndOrdinaryCatchUp()
    {
        var store = new InMemoryReadModelStore();
        var scope = s_scope with { CopyOnWrite = true };
        var coordinator = new SharedProjectionEpochCoordinator(store, store);
        _ = await coordinator.RegisterWriterAsync(scope, "writer");
        _ = await coordinator.BeginAsync(scope, "cow-first", "capture-first", new Dictionary<string, long> { ["owner-a"] = 130 });
        var reserved = await coordinator.CapturedIdentities.BeginAsync(scope, "cow-first", "owner-a", 65);
        for (int first = 1; first <= 65; first += 64)
            await coordinator.CapturedIdentities.AppendAsync(scope, "cow-first", reserved, first,
                Enumerable.Range(first, Math.Min(64, 66 - first)).Select(sequence => sequence * 2L).ToArray(),
                Enumerable.Range(first, Math.Min(64, 66 - first)).SelectMany(sequence => Digest(sequence)).ToArray(),
                Enumerable.Repeat(string.Empty, Math.Min(64, 66 - first)).ToArray());
        var reference = await coordinator.CapturedIdentities.SealAsync(scope, "cow-first", reserved);
        await coordinator.StageStreamingAsync(scope, "cow-first", CowWrites(
            ReadModelBatchOperation.Write("alpha", new JsonObject { ["count"] = 65 }, ReadModelBatchConcurrency.LastWrite),
            ReadModelBatchOperation.Write("beta", new JsonObject { ["count"] = 1 }, ReadModelBatchConcurrency.LastWrite)));
        await coordinator.CommitAsync(scope, "cow-first", requireOwnerSequenceHandoff: true);
        await coordinator.SeedCapturedOwnerIdentityAsync(scope, "cow-first", "owner-a", 65, reference);
        await coordinator.CompleteOwnerSequenceHandoffAsync(scope, "cow-first");
        _ = await coordinator.CatchUpAsync(scope, Fold);
        _ = await coordinator.BeginAsync(scope, "cow-later", "capture-later", new Dictionary<string, long> { ["owner-a"] = 130 });
        await coordinator.StageStreamingAsync(scope, "cow-later", CowWrites(ReadModelBatchOperation.Write("beta", new JsonObject { ["count"] = 2 }, ReadModelBatchConcurrency.LastWrite)));
        await coordinator.CommitAsync(scope, "cow-later");
        long selected = (await coordinator.GetStatusAsync(scope)).ActiveGeneration;
        selected.ShouldBeGreaterThan(reference.Epoch);
        (await store.GetAsync<JsonObject>(scope.StoreName, scope.PhysicalKey(selected, "alpha"))).Value.ShouldBeNull();
        (await coordinator.ReadAsync<JsonObject>(scope, "alpha")).Value!["count"]!.GetValue<int>().ShouldBe(65);
        (await coordinator.GetCheckpointAsync(scope, "owner-a"))!.CapturedIdentityReference.ShouldBe(reference);
        await Should.ThrowAsync<InvalidOperationException>(() => coordinator.CapturedIdentities.RetireAsync(scope, reference));
        var lease = await coordinator.RefreshLeaseAsync(scope, "writer");
        (await coordinator.JournalAsync(scope, lease, Delivery(66))).ShouldBe(SharedProjectionJournalResult.Journaled);
        (await coordinator.CatchUpAsync(scope, (delivery, _, _) => Task.FromResult<IReadOnlyList<ReadModelBatchOperation>>([
            ReadModelBatchOperation.Write("alpha", new JsonObject { ["count"] = delivery.OwnerSequenceNumber }, ReadModelBatchConcurrency.LastWrite)]))).ShouldBe(1);
        (await coordinator.ReadAsync<JsonObject>(scope, "alpha")).Value!["count"]!.GetValue<long>().ShouldBe(66);
        (await coordinator.ReadAsync<JsonObject>(scope, "beta")).Value!["count"]!.GetValue<int>().ShouldBe(2);
        (await coordinator.JournalAsync(scope, lease, Delivery(1))).ShouldBe(SharedProjectionJournalResult.AlreadyCaptured);
        await coordinator.CapturedIdentities.ValidateCompleteAsync(scope, reference);
        (await coordinator.GetCheckpointAsync(scope, "owner-a"))!.CapturedIdentityReference.ShouldBe(reference);

        static async IAsyncEnumerable<ReadModelBatchOperation> CowWrites(params ReadModelBatchOperation[] operations)
        {
            foreach (var operation in operations) { yield return operation; await Task.Yield(); }
        }
    }

    [Fact]
    public async Task PagedSeedRejectsNullReferenceWithoutCheckpointMutation()
    {
        var store = new InMemoryReadModelStore();
        var coordinator = await BeginAsync(store, "null-proof", 1);
        await coordinator.StageAsync(s_scope, "null-proof", [ReadModelBatchOperation.Write("view", new JsonObject { ["count"] = 1 }, ReadModelBatchConcurrency.LastWrite)]);
        await coordinator.CommitAsync(s_scope, "null-proof", requireOwnerSequenceHandoff: true);
        byte[] before = store.SnapshotRaw(s_scope.StoreName, s_scope.StateKey)!;
        await Should.ThrowAsync<ArgumentNullException>(() => coordinator.SeedCapturedOwnerIdentityAsync(s_scope, "null-proof", "owner-a", 1, null!));
        (await coordinator.GetCheckpointAsync(s_scope, "owner-a")).ShouldBeNull();
        store.SnapshotRaw(s_scope.StoreName, s_scope.StateKey).ShouldBe(before);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public async Task CompleteValidationRejectsMalformedEmptyOrNegativeReferencesWithoutMutation(long count)
    {
        var store = new InMemoryReadModelStore();
        var coordinator = await BeginAsync(store, "invalid-count", 65);
        var reference = await CaptureAsync(coordinator, "invalid-count", 65);
        byte[] before = store.SnapshotRaw(s_scope.StoreName, s_scope.StateKey)!;
        int entries = store.Count;
        await Should.ThrowAsync<InvalidOperationException>(() => coordinator.CapturedIdentities.ValidateCompleteAsync(s_scope, reference with { Count = count }));
        store.Count.ShouldBe(entries);
        store.SnapshotRaw(s_scope.StoreName, s_scope.StateKey).ShouldBe(before);
        (await coordinator.GetCheckpointAsync(s_scope, "owner-a")).ShouldBeNull();
    }

    [Fact]
    public async Task OverflowingLeafSequenceRangeCannotPersistOutsideItsRetirementInventory()
    {
        const int count = 64;
        var store = new InMemoryReadModelStore();
        var coordinator = await BeginAsync(store, "overflowing-range", count);
        var reference = await coordinator.CapturedIdentities.BeginAsync(s_scope, "overflowing-range", "owner-a", count);
        string inventory = SharedProjectionCapturedIdentityStore.InventoryKey(reference);
        byte[] beforeInventory = store.SnapshotRaw(s_scope.StoreName, inventory)!;
        byte[] beforeEpoch = store.SnapshotRaw(s_scope.StoreName, s_scope.StateKey)!;
        int entries = store.Count;

        await Should.ThrowAsync<InvalidOperationException>(() => coordinator.CapturedIdentities.AppendAsync(
            s_scope, "overflowing-range", reference, long.MaxValue - 62,
            Enumerable.Range(1, count).Select(static position => (long)position).ToArray(),
            new byte[count * 32], Enumerable.Repeat(string.Empty, count).ToArray()));

        store.Count.ShouldBe(entries);
        store.SnapshotRaw(s_scope.StoreName, inventory).ShouldBe(beforeInventory);
        store.SnapshotRaw(s_scope.StoreName, s_scope.StateKey).ShouldBe(beforeEpoch);
        await coordinator.AbortAsync(s_scope, "overflowing-range", Fold);
        await coordinator.CapturedIdentities.RetireAsync(s_scope, reference);
        (await store.GetAsync<SharedProjectionCapturedIdentityInventory>(s_scope.StoreName, inventory)).Value!.Retired.ShouldBeTrue();
    }

    /// <summary>Refuses older-receipt acknowledgement beyond a retained prefix without changing selected state.</summary>
    /// <param name="inlineProof">Whether the retained prefix uses the legacy inline representation.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task DeliveryBeyondRetainedProofCannotUseAnOlderReceipt(bool inlineProof)
    {
        var store = new InMemoryReadModelStore();
        var coordinator = await BeginAsync(store, "prefix", 1);
        var reference = await CaptureAsync(coordinator, "prefix", 1);
        await PromoteAsync(coordinator, "prefix", 1, reference);
        if (inlineProof)
        {
            var checkpoint = (await coordinator.GetCheckpointAsync(s_scope, "owner-a"))!;
            store.SeedRaw(s_scope.StoreName, s_scope.CheckpointKey("owner-a"), checkpoint with
            { CapturedIdentityReference = null, CapturedEventDigests = Digest(1) });
        }
        var lease = await coordinator.RefreshLeaseAsync(s_scope, "writer");
        (await coordinator.JournalAsync(s_scope, lease, Delivery(2))).ShouldBe(SharedProjectionJournalResult.Journaled);
        _ = await coordinator.CatchUpAsync(s_scope, Fold);
        (await store.GetAsync<SharedProjectionDeliveryReceipt>(s_scope.StoreName,
            s_scope.ReceiptKey(reference.Epoch, "owner-a", 4))).Value.ShouldNotBeNull();
        _ = await coordinator.BeginAsync(s_scope, "legacy-rebuild", "legacy-inventory", new Dictionary<string, long> { ["owner-a"] = 4 });
        await coordinator.StageAsync(s_scope, "legacy-rebuild", [ReadModelBatchOperation.Write("view", new JsonObject { ["count"] = 2 }, ReadModelBatchConcurrency.LastWrite)]);
        await coordinator.CommitAsync(s_scope, "legacy-rebuild");
        _ = await coordinator.CatchUpAsync(s_scope, Fold);
        lease = await coordinator.RefreshLeaseAsync(s_scope, "writer");
        long selected = (await coordinator.GetStatusAsync(s_scope)).ActiveGeneration;
        byte[] beforeState = store.SnapshotRaw(s_scope.StoreName, s_scope.StateKey)!;
        byte[] beforeCheckpoint = store.SnapshotRaw(s_scope.StoreName, s_scope.CheckpointKey("owner-a"))!;
        byte[] beforeView = store.SnapshotRaw(s_scope.StoreName, s_scope.PhysicalKey(selected, "view"))!;
        int entries = store.Count;

        (await coordinator.JournalAsync(s_scope, lease, Delivery(2))).ShouldBe(SharedProjectionJournalResult.RebuildRequired);

        store.Count.ShouldBe(entries);
        store.SnapshotRaw(s_scope.StoreName, s_scope.StateKey).ShouldBe(beforeState);
        store.SnapshotRaw(s_scope.StoreName, s_scope.CheckpointKey("owner-a")).ShouldBe(beforeCheckpoint);
        store.SnapshotRaw(s_scope.StoreName, s_scope.PhysicalKey(selected, "view")).ShouldBe(beforeView);
        store.SnapshotRaw(s_scope.StoreName, s_scope.ReceiptKey(selected, "owner-a", 4)).ShouldBeNull();
    }

    /// <summary>Rejects out-of-range inline sequences before arithmetic can alias a retained digest.</summary>
    /// <param name="sequence">The sequence outside the persisted one-event prefix.</param>
    [Theory]
    [InlineData(long.MinValue)]
    [InlineData(-1L)]
    [InlineData(0L)]
    [InlineData(2L)]
    // The old unchecked offset multiplication wrapped this sequence back to digest 1.
    [InlineData((1L << 59) + 1)]
    [InlineData(long.MaxValue)]
    public async Task InlineDigestSequenceAdmissionPrecedesOffsetArithmetic(long sequence)
    {
        var store = new InMemoryReadModelStore();
        var coordinator = new SharedProjectionEpochCoordinator(store, store);
        string key = s_scope.CheckpointKey("owner-a");
        store.SeedRaw(s_scope.StoreName, key, new SharedProjectionCheckpoint(2, [1], 1, Digest(1)));
        var checkpoint = (await store.GetAsync<SharedProjectionCheckpoint>(s_scope.StoreName, key)).Value!;
        byte[] before = store.SnapshotRaw(s_scope.StoreName, key)!;

        (await coordinator.CapturedIdentities.ReadDigestAsync(s_scope, "owner-a", checkpoint, sequence, TestContext.Current.CancellationToken)).ShouldBeNull();

        store.SnapshotRaw(s_scope.StoreName, key).ShouldBe(before);
        (await coordinator.CapturedIdentities.ReadDigestAsync(s_scope, "owner-a", checkpoint, 1, TestContext.Current.CancellationToken)).ShouldBe(Digest(1));
    }

    /// <summary>Preserves selected checkpoints, identity evidence and the epoch when direct retirement is refused.</summary>
    [Fact]
    public async Task SelectedOwnerProofCannotBeRetiredBeforeAnotherEpoch()
    {
        var store = new InMemoryReadModelStore();
        var coordinator = await BeginAsync(store, "selected", 65);
        var reference = await CaptureAsync(coordinator, "selected", 65);
        await PromoteAsync(coordinator, "selected", 65, reference);
        string[] keys = [s_scope.StateKey, s_scope.CheckpointKey("owner-a"),
            SharedProjectionCapturedIdentityStore.InventoryKey(reference),
            SharedProjectionCapturedIdentityStore.NodeKey(reference, reference.RootDigest)];
        byte[][] before = keys.Select(key => store.SnapshotRaw(s_scope.StoreName, key)!).ToArray();
        int entries = store.Count;

        await Should.ThrowAsync<InvalidOperationException>(() => coordinator.CapturedIdentities.RetireAsync(s_scope, reference));

        store.Count.ShouldBe(entries);
        for (int index = 0; index < keys.Length; index++) store.SnapshotRaw(s_scope.StoreName, keys[index]).ShouldBe(before[index]);
        await coordinator.CapturedIdentities.ValidateCompleteAsync(s_scope, reference);
        (await coordinator.GetStatusAsync(s_scope)).ActiveGeneration.ShouldBe(reference.Epoch);
    }

    /// <summary>Refuses sealed evidence contradicting a pending delivery while retaining selected state.</summary>
    [Fact]
    public async Task ContradictoryPendingDeliveryCannotPromoteSealedOwnerEvidence()
    {
        var store = new InMemoryReadModelStore();
        var coordinator = await BeginAsync(store, "selected", 65);
        var first = await CaptureAsync(coordinator, "selected", 65);
        await PromoteAsync(coordinator, "selected", 65, first);
        var lease = await coordinator.RefreshLeaseAsync(s_scope, "writer");
        (await coordinator.JournalAsync(s_scope, lease, Delivery(66))).ShouldBe(SharedProjectionJournalResult.Journaled);
        _ = await coordinator.BeginAsync(s_scope, "pending", "pending-inventory", new Dictionary<string, long> { ["owner-a"] = 134 }, allowCoveredJournal: true);
        var candidate = await CaptureAsync(coordinator, "pending", 67, changed: 66);
        (await coordinator.CanPromoteCapturedOwnerIdentityAsync(s_scope, "pending", "owner-a", 67, candidate)).ShouldBeTrue();
        byte[] beforeState = store.SnapshotRaw(s_scope.StoreName, s_scope.StateKey)!;
        byte[] beforeCheckpoint = store.SnapshotRaw(s_scope.StoreName, s_scope.CheckpointKey("owner-a"))!;
        byte[] beforeView = store.SnapshotRaw(s_scope.StoreName, s_scope.PhysicalKey(first.Epoch, "view"))!;

        (await coordinator.CanPromoteCapturedJournalOwnerIdentityAsync(s_scope, "pending", "owner-a", 67, candidate)).ShouldBeFalse();

        store.SnapshotRaw(s_scope.StoreName, s_scope.StateKey).ShouldBe(beforeState);
        store.SnapshotRaw(s_scope.StoreName, s_scope.CheckpointKey("owner-a")).ShouldBe(beforeCheckpoint);
        store.SnapshotRaw(s_scope.StoreName, s_scope.PhysicalKey(first.Epoch, "view")).ShouldBe(beforeView);
        (await coordinator.GetStatusAsync(s_scope)).ActiveGeneration.ShouldBe(first.Epoch);
    }

    /// <summary>Refuses a changed ordinary-tail position even when every retained prefix identity matches.</summary>
    [Fact]
    public async Task ChangedOrdinaryTailPositionFailsDespiteMatchingRetainedPrefix()
    {
        var store = new InMemoryReadModelStore();
        var coordinator = await BeginAsync(store, "selected", 65);
        var first = await CaptureAsync(coordinator, "selected", 65);
        await PromoteAsync(coordinator, "selected", 65, first);
        var lease = await coordinator.RefreshLeaseAsync(s_scope, "writer");
        (await coordinator.JournalAsync(s_scope, lease, Delivery(66))).ShouldBe(SharedProjectionJournalResult.Journaled);
        _ = await coordinator.CatchUpAsync(s_scope, Fold);
        var checkpoint = (await coordinator.GetCheckpointAsync(s_scope, "owner-a"))!;
        _ = await coordinator.BeginAsync(s_scope, "changed-tail", "tail-inventory", new Dictionary<string, long> { ["owner-a"] = 134 });
        var reserved = await coordinator.CapturedIdentities.BeginAsync(s_scope, "changed-tail", "owner-a", 67);
        await AppendAsync(coordinator, "changed-tail", reserved, 1, 64);
        long[] positions = [130, 133, 134];
        await coordinator.CapturedIdentities.AppendAsync(s_scope, "changed-tail", reserved, 65, positions,
            positions.SelectMany((position, index) => SharedProjectionCapturedEventIdentity.Compute("owner-a", position, index + 65, [7])).ToArray(),
            Enumerable.Repeat(string.Empty, 3).ToArray());
        var candidate = await coordinator.CapturedIdentities.SealAsync(s_scope, "changed-tail", reserved);
        (await coordinator.CapturedIdentities.MatchesPrefixAsync(s_scope, candidate, checkpoint)).ShouldBeTrue();
        (await coordinator.CanPromoteCapturedOwnerAsync(s_scope, "changed-tail", "owner-a", 67)).ShouldBeTrue();
        byte[] beforeState = store.SnapshotRaw(s_scope.StoreName, s_scope.StateKey)!;
        byte[] beforeCheckpoint = store.SnapshotRaw(s_scope.StoreName, s_scope.CheckpointKey("owner-a"))!;
        byte[] beforeView = store.SnapshotRaw(s_scope.StoreName, s_scope.PhysicalKey(first.Epoch, "view"))!;

        (await coordinator.CanPromoteCapturedOwnerIdentityAsync(s_scope, "changed-tail", "owner-a", 67, candidate)).ShouldBeFalse();

        store.SnapshotRaw(s_scope.StoreName, s_scope.StateKey).ShouldBe(beforeState);
        store.SnapshotRaw(s_scope.StoreName, s_scope.CheckpointKey("owner-a")).ShouldBe(beforeCheckpoint);
        store.SnapshotRaw(s_scope.StoreName, s_scope.PhysicalKey(first.Epoch, "view")).ShouldBe(beforeView);
        (await coordinator.GetStatusAsync(s_scope)).ActiveGeneration.ShouldBe(first.Epoch);
    }

    /// <summary>Rejects an inline vector aliased by overflow through public legacy coordinator calls.</summary>
    /// <param name="sequence">The pending owner sequence admitted through ordinary delivery.</param>
    [Theory]
    [InlineData(1L)]
    [InlineData((1L << 59) + 1)]
    public async Task LegacyJournalPromotionCannotAliasOneDigestAtOverflowingOwnerCount(long sequence)
    {
        const long aliasingCount = (1L << 59) + 1;
        var store = new InMemoryReadModelStore();
        var coordinator = new SharedProjectionEpochCoordinator(store, store);
        _ = await coordinator.RegisterWriterAsync(s_scope, "writer");
        if (sequence > 1)
        {
            // The public legacy seed still admits a sequence watermark without inline proof.
            _ = await coordinator.BeginAsync(s_scope, "legacy-watermark", "legacy-inventory",
                new Dictionary<string, long> { ["owner-a"] = 2 });
            await coordinator.StageAsync(s_scope, "legacy-watermark",
                [ReadModelBatchOperation.Write("view", new JsonObject { ["count"] = sequence - 1 }, ReadModelBatchConcurrency.LastWrite)]);
            await coordinator.CommitAsync(s_scope, "legacy-watermark");
            await coordinator.SeedCapturedOwnerSequenceAsync(s_scope, "legacy-watermark", "owner-a", sequence - 1);
            _ = await coordinator.CatchUpAsync(s_scope, Fold);
        }
        var delivery = new SharedProjectionDelivery("owner-a", 4, [7], JsonSerializer.SerializeToUtf8Bytes(4L), OwnerSequenceNumber: sequence);
        (await coordinator.JournalAsync(s_scope, await coordinator.RefreshLeaseAsync(s_scope, "writer"), delivery))
            .ShouldBe(SharedProjectionJournalResult.Journaled);
        _ = await coordinator.BeginAsync(s_scope, "legacy-pending", "pending-inventory",
            new Dictionary<string, long> { ["owner-a"] = 4 }, allowCoveredJournal: true);
        byte[] digest = SharedProjectionCapturedEventIdentity.Compute("owner-a", 4, sequence, delivery.CanonicalPayload);
        byte[] before = store.SnapshotRaw(s_scope.StoreName, s_scope.StateKey)!;

        (await coordinator.CanPromoteCapturedJournalOwnerAsync(s_scope, "legacy-pending", "owner-a", aliasingCount, digest)).ShouldBeFalse();

        store.SnapshotRaw(s_scope.StoreName, s_scope.StateKey).ShouldBe(before);
        if (sequence == 1)
        {
            (await coordinator.CanPromoteCapturedJournalOwnerAsync(s_scope, "legacy-pending", "owner-a", 1, digest)).ShouldBeTrue();
            (await coordinator.CanPromoteCapturedJournalOwnerAsync(s_scope, "legacy-pending", "owner-a", 1, [.. digest, 0])).ShouldBeFalse();
        }
        // Owners without pending deliveries retain the legacy no-proof behavior.
        (await coordinator.CanPromoteCapturedJournalOwnerAsync(s_scope, "legacy-pending", "owner-b", 1, null)).ShouldBeTrue();
    }

    /// <summary>Rechecks the epoch fence when another writer invalidates the lease during a current-capture identity read.</summary>
    /// <param name="legacyInline">Whether the captured owner retains inline digests instead of paged identity proof.</param>
    /// <param name="interceptPoint">Which awaited read triggers the concurrent epoch transition.</param>
    [Theory]
    [InlineData(false, "checkpoint")]
    [InlineData(false, "identity-page")]
    [InlineData(true, "checkpoint")]
    public async Task EpochChangeDuringCurrentCaptureIdentityReadRechecksTheLeaseBeforeAcknowledging(
        bool legacyInline,
        string interceptPoint)
    {
        var store = new InMemoryReadModelStore();
        int count = legacyInline ? 1 : 65;
        var coordinator = await BeginAsync(store, "current-capture", count);
        if (legacyInline)
        {
            await coordinator.StageAsync(s_scope, "current-capture",
                [ReadModelBatchOperation.Write("view", new JsonObject { ["count"] = count }, ReadModelBatchConcurrency.LastWrite)]);
            await coordinator.CommitAsync(s_scope, "current-capture", requireOwnerSequenceHandoff: true);
            await coordinator.SeedCapturedOwnerSequenceAsync(s_scope, "current-capture", "owner-a", count,
                capturedEventDigests: Digest(1));
            await coordinator.CompleteOwnerSequenceHandoffAsync(s_scope, "current-capture");
            _ = await coordinator.CatchUpAsync(s_scope, Fold);
        }
        else
        {
            var reference = await CaptureAsync(coordinator, "current-capture", count);
            await PromoteAsync(coordinator, "current-capture", count, reference);
        }

        var lease = await coordinator.RefreshLeaseAsync(s_scope, "writer");
        (await coordinator.JournalAsync(s_scope, lease, Delivery(1))).ShouldBe(SharedProjectionJournalResult.AlreadyCaptured);

        bool changed = false;
        IReadModelStore intercepted = CreateDelegatingStore(store);
        if (interceptPoint == "checkpoint")
        {
            intercepted.GetAsync<SharedProjectionCheckpoint>(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
                .Returns(async call =>
                {
                    var entry = await store.GetAsync<SharedProjectionCheckpoint>(
                        call.ArgAt<string>(0), call.ArgAt<string>(1), call.ArgAt<CancellationToken>(2));
                    if (!changed)
                    {
                        changed = true;
                        _ = await coordinator.BeginAsync(s_scope, "racing", "inventory-racing", new Dictionary<string, long>());
                    }

                    return entry;
                });
        }
        else
        {
            intercepted.GetAsync<SharedProjectionCapturedIdentityPage>(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
                .Returns(async call =>
                {
                    var page = await store.GetAsync<SharedProjectionCapturedIdentityPage>(
                        call.ArgAt<string>(0), call.ArgAt<string>(1), call.ArgAt<CancellationToken>(2));
                    if (!changed)
                    {
                        changed = true;
                        _ = await coordinator.BeginAsync(s_scope, "racing", "inventory-racing", new Dictionary<string, long>());
                    }

                    return page;
                });
        }

        var reading = new SharedProjectionEpochCoordinator(intercepted, store);

        (await reading.JournalAsync(s_scope, lease, Delivery(1))).ShouldBe(SharedProjectionJournalResult.StaleLease);
        changed.ShouldBeTrue();
        var status = await coordinator.GetStatusAsync(s_scope);
        status.PendingDeliveryCount.ShouldBe(0);
        status.DeliveryConflicts.ShouldBeEmpty();
    }

    /// <summary>Rechecks the epoch fence when another writer invalidates the lease during the legacy previous-epoch receipt lookup.</summary>
    [Fact]
    public async Task EpochChangeDuringCurrentCapturePreviousEpochReceiptReadRechecksTheLeaseBeforeAcknowledging()
    {
        var store = new InMemoryReadModelStore();
        var coordinator = new SharedProjectionEpochCoordinator(store, store);
        var initialLease = await coordinator.RegisterWriterAsync(s_scope, "writer");
        (await coordinator.JournalAsync(s_scope, initialLease, Delivery(1))).ShouldBe(SharedProjectionJournalResult.Journaled);
        (await coordinator.CatchUpAsync(s_scope, Fold)).ShouldBe(1);

        _ = await coordinator.BeginAsync(s_scope, "legacy-rebuild", "inventory-legacy",
            new Dictionary<string, long> { ["owner-a"] = 2 });
        await coordinator.StageAsync(s_scope, "legacy-rebuild",
            [ReadModelBatchOperation.Write("view", new JsonObject { ["count"] = 1 }, ReadModelBatchConcurrency.LastWrite)]);
        await coordinator.CommitAsync(s_scope, "legacy-rebuild", requireOwnerSequenceHandoff: true);
        await coordinator.SeedCapturedOwnerSequenceAsync(s_scope, "legacy-rebuild", "owner-a", 1);
        await coordinator.CompleteOwnerSequenceHandoffAsync(s_scope, "legacy-rebuild");
        _ = await coordinator.CatchUpAsync(s_scope, Fold);

        var lease = await coordinator.RefreshLeaseAsync(s_scope, "writer");
        (await coordinator.JournalAsync(s_scope, lease, Delivery(1))).ShouldBe(SharedProjectionJournalResult.AlreadyCaptured);

        string previousReceiptKey = s_scope.ReceiptKey(0, "owner-a", 2);
        bool changed = false;
        IReadModelStore intercepted = CreateDelegatingStore(store);
        intercepted.GetAsync<SharedProjectionDeliveryReceipt>(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(async call =>
            {
                string key = call.ArgAt<string>(1);
                var receipt = await store.GetAsync<SharedProjectionDeliveryReceipt>(
                    call.ArgAt<string>(0), key, call.ArgAt<CancellationToken>(2));
                if (!changed && string.Equals(key, previousReceiptKey, StringComparison.Ordinal))
                {
                    changed = true;
                    _ = await coordinator.BeginAsync(s_scope, "racing", "inventory-racing", new Dictionary<string, long>());
                }

                return receipt;
            });
        var reading = new SharedProjectionEpochCoordinator(intercepted, store);

        (await reading.JournalAsync(s_scope, lease, Delivery(1))).ShouldBe(SharedProjectionJournalResult.StaleLease);
        changed.ShouldBeTrue();
        var status = await coordinator.GetStatusAsync(s_scope);
        status.PendingDeliveryCount.ShouldBe(0);
        status.DeliveryConflicts.ShouldBeEmpty();
    }

    /// <summary>Rechecks the epoch fence across benign concurrent journaling and offboarding during current-capture proof reads.</summary>
    [Fact]
    public async Task CurrentCaptureFenceRecheckHandlesBenignSameEpochMutationAndRejectsOffboard()
    {
        var store = new InMemoryReadModelStore();
        var coordinator = await BeginAsync(store, "same-epoch", 65);
        var reference = await CaptureAsync(coordinator, "same-epoch", 65);
        await PromoteAsync(coordinator, "same-epoch", 65, reference);
        var lease = await coordinator.RefreshLeaseAsync(s_scope, "writer");

        bool journaledOther = false;
        IReadModelStore benignIntercepted = CreateDelegatingStore(store);
        benignIntercepted.GetAsync<SharedProjectionCapturedIdentityPage>(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(async call =>
            {
                var page = await store.GetAsync<SharedProjectionCapturedIdentityPage>(
                    call.ArgAt<string>(0), call.ArgAt<string>(1), call.ArgAt<CancellationToken>(2));
                if (!journaledOther)
                {
                    journaledOther = true;
                    (await coordinator.JournalAsync(s_scope, lease, Delivery(66)))
                        .ShouldBe(SharedProjectionJournalResult.Journaled);
                }

                return page;
            });
        var benignReading = new SharedProjectionEpochCoordinator(benignIntercepted, store);

        (await benignReading.JournalAsync(s_scope, lease, Delivery(1))).ShouldBe(SharedProjectionJournalResult.AlreadyCaptured);
        journaledOther.ShouldBeTrue();
        (await coordinator.GetStatusAsync(s_scope)).PendingDeliveryCount.ShouldBe(1);
        (await coordinator.CatchUpAsync(s_scope, Fold)).ShouldBe(1);

        bool offboarded = false;
        IReadModelStore offboardIntercepted = CreateDelegatingStore(store);
        offboardIntercepted.GetAsync<SharedProjectionCapturedIdentityPage>(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(async call =>
            {
                var page = await store.GetAsync<SharedProjectionCapturedIdentityPage>(
                    call.ArgAt<string>(0), call.ArgAt<string>(1), call.ArgAt<CancellationToken>(2));
                if (!offboarded)
                {
                    offboarded = true;
                    await coordinator.OffboardTenantAsync(s_scope, "offboard-racing");
                }

                return page;
            });
        var offboardReading = new SharedProjectionEpochCoordinator(offboardIntercepted, store);

        _ = await Should.ThrowAsync<InvalidOperationException>(() => offboardReading.JournalAsync(s_scope, lease, Delivery(1)));
        offboarded.ShouldBeTrue();
    }

    /// <summary>Rechecks the epoch fence when another writer invalidates the lease before acknowledging an unsequenced current-capture duplicate.</summary>
    [Fact]
    public async Task EpochChangeDuringUnsequencedCurrentCaptureReadRechecksTheLeaseBeforeAcknowledging()
    {
        var store = new InMemoryReadModelStore();
        var coordinator = await BeginAsync(store, "unsequenced", 1);
        await coordinator.StageAsync(s_scope, "unsequenced",
            [ReadModelBatchOperation.Write("view", new JsonObject { ["count"] = 1 }, ReadModelBatchConcurrency.LastWrite)]);
        await coordinator.CommitAsync(s_scope, "unsequenced");
        _ = await coordinator.CatchUpAsync(s_scope, Fold);

        var lease = await coordinator.RefreshLeaseAsync(s_scope, "writer");
        SharedProjectionDelivery unsequenced = Delivery(1) with { OwnerSequenceNumber = 0 };
        (await coordinator.JournalAsync(s_scope, lease, unsequenced)).ShouldBe(SharedProjectionJournalResult.AlreadyCaptured);

        bool changed = false;
        IReadModelStore intercepted = CreateDelegatingStore(store);
        intercepted.GetAsync<SharedProjectionDeliveryReceipt>(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(async call =>
            {
                var receipt = await store.GetAsync<SharedProjectionDeliveryReceipt>(
                    call.ArgAt<string>(0), call.ArgAt<string>(1), call.ArgAt<CancellationToken>(2));
                if (!changed)
                {
                    changed = true;
                    _ = await coordinator.BeginAsync(s_scope, "racing", "inventory-racing", new Dictionary<string, long>());
                }

                return receipt;
            });
        var reading = new SharedProjectionEpochCoordinator(intercepted, store);

        (await reading.JournalAsync(s_scope, lease, unsequenced)).ShouldBe(SharedProjectionJournalResult.StaleLease);
        changed.ShouldBeTrue();
        (await coordinator.GetStatusAsync(s_scope)).PendingDeliveryCount.ShouldBe(0);
    }

    private static IReadModelStore CreateDelegatingStore(InMemoryReadModelStore store)
    {
        IReadModelStore intercepted = Substitute.For<IReadModelStore>();
        intercepted.GetAsync<SharedProjectionEpochState>(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(call => store.GetAsync<SharedProjectionEpochState>(call.ArgAt<string>(0), call.ArgAt<string>(1), call.ArgAt<CancellationToken>(2)));
        intercepted.GetAsync<SharedProjectionCheckpoint>(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(call => store.GetAsync<SharedProjectionCheckpoint>(call.ArgAt<string>(0), call.ArgAt<string>(1), call.ArgAt<CancellationToken>(2)));
        intercepted.GetAsync<SharedProjectionDeliveryReceipt>(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(call => store.GetAsync<SharedProjectionDeliveryReceipt>(call.ArgAt<string>(0), call.ArgAt<string>(1), call.ArgAt<CancellationToken>(2)));
        intercepted.GetAsync<SharedProjectionCapturedIdentityInventory>(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(call => store.GetAsync<SharedProjectionCapturedIdentityInventory>(call.ArgAt<string>(0), call.ArgAt<string>(1), call.ArgAt<CancellationToken>(2)));
        intercepted.GetAsync<SharedProjectionCapturedIdentityPage>(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(call => store.GetAsync<SharedProjectionCapturedIdentityPage>(call.ArgAt<string>(0), call.ArgAt<string>(1), call.ArgAt<CancellationToken>(2)));
        return intercepted;
    }

    private static async Task<SharedProjectionEpochCoordinator> BeginAsync(InMemoryReadModelStore store, string operation, int count)
    {
        var coordinator = new SharedProjectionEpochCoordinator(store, store);
        _ = await coordinator.RegisterWriterAsync(s_scope, "writer");
        _ = await coordinator.BeginAsync(s_scope, operation, "inventory-" + operation, new Dictionary<string, long> { ["owner-a"] = count * 2L });
        return coordinator;
    }

    private static async Task<SharedProjectionCapturedIdentityReference> CaptureAsync(SharedProjectionEpochCoordinator coordinator, string operation, int count, int changed = -1)
    {
        var reference = await coordinator.CapturedIdentities.BeginAsync(s_scope, operation, "owner-a", count);
        for (int first = 1; first <= count; first += SharedProjectionCapturedIdentityStore.EntriesPerPage)
            await AppendAsync(coordinator, operation, reference, first, Math.Min(SharedProjectionCapturedIdentityStore.EntriesPerPage, count - first + 1), changed);
        return await coordinator.CapturedIdentities.SealAsync(s_scope, operation, reference);
    }

    private static Task AppendAsync(SharedProjectionEpochCoordinator coordinator, string operation,
        SharedProjectionCapturedIdentityReference reference, int first, int count, int changed = -1, int repeatedMessage = -1)
        => coordinator.CapturedIdentities.AppendAsync(s_scope, operation, reference, first,
            Enumerable.Range(first, count).Select(sequence => sequence * 2L).ToArray(),
            Enumerable.Range(first, count).SelectMany(sequence => Digest(sequence, sequence == changed)).ToArray(),
            Enumerable.Range(first, count).Select(sequence => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(
                "message-" + (repeatedMessage > 0 && sequence == first ? repeatedMessage : sequence))))).ToArray());

    private static byte[] Digest(long sequence, bool changed = false)
        => SharedProjectionCapturedEventIdentity.Compute("owner-a", sequence * 2, sequence, changed ? [99] : [7]);
    private static SharedProjectionDelivery Delivery(long sequence) => new("owner-a", sequence * 2, [7], JsonSerializer.SerializeToUtf8Bytes(sequence * 2), OwnerSequenceNumber: sequence);
    private static Task<IReadOnlyList<ReadModelBatchOperation>> Fold(SharedProjectionDelivery delivery, long _, CancellationToken token)
        => Task.FromResult<IReadOnlyList<ReadModelBatchOperation>>([ReadModelBatchOperation.Write("view", new JsonObject { ["count"] = delivery.OwnerSequenceNumber }, ReadModelBatchConcurrency.LastWrite)]);
    private static async Task PromoteAsync(SharedProjectionEpochCoordinator coordinator, string operation, int count, SharedProjectionCapturedIdentityReference reference)
    {
        (await coordinator.CanPromoteCapturedOwnerIdentityAsync(s_scope, operation, "owner-a", count, reference)).ShouldBeTrue();
        await coordinator.StageAsync(s_scope, operation, [ReadModelBatchOperation.Write("view", new JsonObject { ["count"] = count }, ReadModelBatchConcurrency.LastWrite)]);
        await coordinator.CommitAsync(s_scope, operation, requireOwnerSequenceHandoff: true);
        await coordinator.SeedCapturedOwnerIdentityAsync(s_scope, operation, "owner-a", count, reference);
        await coordinator.CompleteOwnerSequenceHandoffAsync(s_scope, operation);
        _ = await coordinator.CatchUpAsync(s_scope, Fold);
    }
}
