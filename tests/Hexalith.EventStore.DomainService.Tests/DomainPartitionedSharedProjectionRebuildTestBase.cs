using System.Security.Cryptography;
using System.Text.Json;

using Hexalith.EventStore.Client.Events;
using Hexalith.EventStore.Client.Projections;
using Hexalith.EventStore.Contracts.Projections;
using Hexalith.EventStore.Testing.Fakes;

using Microsoft.Extensions.DependencyInjection;

using Shouldly;

namespace Hexalith.EventStore.DomainService.Tests;

/// <summary>
/// Shared helpers and test doubles for partitioned shared-projection rebuild test classes,
/// enabling independent xUnit class-level parallelization across suites.
/// </summary>
public abstract partial class DomainPartitionedSharedProjectionRebuildTestBase
{
    private protected const string StoreName = "statestore";

    private protected static async Task<DomainSharedProjectionRebuildResponse> BeginAsync(
        IServiceProvider provider,
        DomainSharedProjectionRebuildIdentity identity,
        IReadOnlyList<(string Owner, ProjectionEventDto Event)> histories)
    {
        string fingerprint = DomainSharedProjectionRebuildFingerprint.EmptyInventory;
        for (int index = 0; index < histories.Count; index++)
        {
            fingerprint = DomainSharedProjectionRebuildFingerprint.AppendInventory(
                fingerprint, index,
                DomainSharedProjectionRebuildFingerprint.ComputeHistory(histories[index].Owner, false, [histories[index].Event]));
        }

        var highWatermarks = histories.ToDictionary(static item => item.Owner, static _ => 1L, StringComparer.Ordinal);
        return await RebuildAsync(provider, new DomainSharedProjectionRebuildRequest(
            DomainSharedProjectionRebuildProtocol.Version,
            DomainSharedProjectionRebuildAction.Begin,
            identity,
            CaptureInventoryFingerprint: fingerprint,
            SourceHighWatermarks: highWatermarks));
    }

    private protected static Task<DomainSharedProjectionRebuildResponse> AccumulateAsync(
        IServiceProvider provider,
        DomainSharedProjectionRebuildIdentity identity,
        long ordinal,
        (string Owner, ProjectionEventDto Event) history)
        => RebuildAsync(provider, new DomainSharedProjectionRebuildRequest(
            DomainSharedProjectionRebuildProtocol.Version,
            DomainSharedProjectionRebuildAction.Accumulate,
            identity,
            AggregateOrdinal: ordinal,
            AggregateId: history.Owner,
            Events: [history.Event]));

    private protected static async Task<DomainSharedProjectionRebuildResponse> FinishAsync(
        IServiceProvider provider,
        DomainSharedProjectionRebuildIdentity identity,
        DomainSharedProjectionRebuildResponse current)
    {
        current = await RebuildAsync(provider, Finalize(identity, current));
        current.Status.ShouldBe(ProjectionDispatchStatus.Completed);
        current = await RebuildAsync(provider, Lifecycle(identity, DomainSharedProjectionRebuildAction.Stage));
        current.Status.ShouldBe(ProjectionDispatchStatus.Completed);
        current = await RebuildAsync(provider, Lifecycle(identity, DomainSharedProjectionRebuildAction.Commit));
        current.Status.ShouldBe(ProjectionDispatchStatus.Completed);
        return await RebuildAsync(provider, Lifecycle(identity, DomainSharedProjectionRebuildAction.Verify));
    }

    private protected static DomainSharedProjectionRebuildRequest Finalize(
        DomainSharedProjectionRebuildIdentity identity,
        DomainSharedProjectionRebuildResponse current)
        => new(
            DomainSharedProjectionRebuildProtocol.Version,
            DomainSharedProjectionRebuildAction.Finalize,
            identity,
            ExpectedAggregateCount: current.AcceptedAggregateCount,
            ExpectedInventoryFingerprint: current.InventoryFingerprint);

    private protected static DomainSharedProjectionRebuildRequest Lifecycle(
        DomainSharedProjectionRebuildIdentity identity,
        DomainSharedProjectionRebuildAction action)
        => new(DomainSharedProjectionRebuildProtocol.Version, action, identity);

    private protected static Task<DomainSharedProjectionRebuildResponse> RebuildAsync(
        IServiceProvider provider,
        DomainSharedProjectionRebuildRequest request)
        => DomainSharedProjectionRebuildDispatcher.DispatchAsync(
            provider, request, new ProjectionDispatchOptions(),
            new DomainProjectionIdentityOptions { AppId = "widget-service", ServiceVersion = "v1" },
            CancellationToken.None);

    private protected static DomainSharedProjectionRebuildIdentity Identity(string operation)
        => new(
            "tenant-a", "widget", "partitioned-widget", operation,
            ProjectionRouteCatalogFingerprint.Compute("widget-service", "v1",
                [new ProjectionDispatchRoute("widget", "partitioned-widget")]));

    private protected static string CheckpointKey(SharedProjectionScope scope, string owner)
        => "shared-checkpoint:" + scope.ComputeHash() + ":"
            + Convert.ToHexString(SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(owner)));

    private protected static ProjectionEventDto Event(byte[] payload)
        => new("widget-changed", payload, "json", 1, DateTimeOffset.UnixEpoch, "correlation-1", "message-1", "user-1", 1);

    private protected static ServiceProvider Provider(
        IReadModelStore sessionStore,
        IReadModelBatchStore batchStore,
        SharedProjectionEpochCoordinator coordinator,
        PartitionedHandler handler,
        EventPayloadEvolutionRegistry? evolution = null)
    {
        var services = new ServiceCollection();
        _ = services.AddSingleton(sessionStore);
        _ = services.AddSingleton(batchStore);
        _ = services.AddSingleton(coordinator);
        _ = services.AddScoped<IAsyncDomainProjectionHandler>(_ => handler);
        if (evolution is not null) _ = services.AddSingleton(evolution);
        return services.BuildServiceProvider();
    }

    private protected static ProjectionEventDto[] BoundedHistory(int count)
        => Enumerable.Range(1, count).Select(sequence => Event(BitConverter.GetBytes(sequence)) with
        {
            SequenceNumber = sequence, GlobalPosition = sequence * 3L, MessageId = "original-message-" + sequence,
            Timestamp = DateTimeOffset.UnixEpoch.AddSeconds(sequence)
        }).ToArray();

    private protected static Task<DomainSharedProjectionRebuildResponse> BoundedRebuildAsync(IServiceProvider provider, DomainSharedProjectionRebuildRequest request)
        => DomainSharedProjectionRebuildDispatcher.DispatchAsync(provider, request,
            new ProjectionDispatchOptions { MaxRebuildEventCount = 40_000 },
            new DomainProjectionIdentityOptions { AppId = "widget-service", ServiceVersion = "v1" }, TestContext.Current.CancellationToken);

    private protected static async Task<DomainSharedProjectionRebuildResponse> BoundedAccumulateAsync(IServiceProvider provider,
        DomainSharedProjectionRebuildIdentity identity, ProjectionEventDto[] events, bool requireSuccess = true)
    {
        string history = DomainSharedProjectionRebuildFingerprint.ComputeHistory("owner-a", false, events);
        string inventory = DomainSharedProjectionRebuildFingerprint.AppendInventory(DomainSharedProjectionRebuildFingerprint.EmptyInventory, 0, history);
        (await BoundedRebuildAsync(provider, new(DomainSharedProjectionRebuildProtocol.Version, DomainSharedProjectionRebuildAction.Begin,
            identity, CaptureInventoryFingerprint: inventory, SourceHighWatermarks: new Dictionary<string, long> { ["owner-a"] = events[^1].GlobalPosition }))).Status.ShouldBe(ProjectionDispatchStatus.Completed);
        int part = 0;
        for (int first = 0; first < events.Length; first += 256)
            (await BoundedRebuildAsync(provider, new(DomainSharedProjectionRebuildProtocol.Version, DomainSharedProjectionRebuildAction.AccumulatePart,
                identity, AggregateOrdinal: 0, AggregateId: "owner-a", Events: events.AsSpan(first, Math.Min(256, events.Length - first)).ToArray(), PartOrdinal: part++))).Status.ShouldBe(ProjectionDispatchStatus.Completed);
        var result = await BoundedRebuildAsync(provider, new(DomainSharedProjectionRebuildProtocol.Version, DomainSharedProjectionRebuildAction.AccumulateComplete,
            identity, AggregateOrdinal: 0, AggregateId: "owner-a", PartCount: part, ExpectedHistoryFingerprint: history));
        if (requireSuccess) result.Status.ShouldBe(ProjectionDispatchStatus.Completed);
        return result;
    }

    private protected static async Task BoundedFinishAsync(IServiceProvider provider, DomainSharedProjectionRebuildIdentity identity,
        DomainSharedProjectionRebuildResponse accepted)
    {
        (await BoundedRebuildAsync(provider, Finalize(identity, accepted))).Status.ShouldBe(ProjectionDispatchStatus.Completed);
        (await BoundedRebuildAsync(provider, Lifecycle(identity, DomainSharedProjectionRebuildAction.Stage))).Status.ShouldBe(ProjectionDispatchStatus.Completed);
        (await BoundedRebuildAsync(provider, Lifecycle(identity, DomainSharedProjectionRebuildAction.Commit))).Status.ShouldBe(ProjectionDispatchStatus.Completed);
        (await BoundedRebuildAsync(provider, Lifecycle(identity, DomainSharedProjectionRebuildAction.Verify))).Status.ShouldBe(ProjectionDispatchStatus.AlreadyCompleted);
    }

    private protected static async Task<ProjectionDispatchStatus> BoundedOrdinaryAsync(IServiceProvider provider, PartitionedHandler handler,
        DomainSharedProjectionRebuildIdentity identity, ProjectionEventDto item)
    {
        var result = await DomainProjectionDispatcher.DispatchAsync(provider, new ProjectionDispatchRequest(
            new ProjectionRequest(identity.TenantId, identity.Domain, "owner-a", [item]), [handler.ProjectionType], item.MessageId,
            identity.CatalogFingerprint), new ProjectionDispatchOptions { MaxRebuildEventCount = 40_000 },
            new DomainProjectionIdentityOptions { AppId = "widget-service", ServiceVersion = "v1" }, TestContext.Current.CancellationToken);
        return result.Outcomes.Single().Status;
    }

    private protected static async Task AssertProductionDispatcherRebuildsGrowsAndRebuildsCompleteOriginalOwnerAsync(int count, bool bufferedOwner)
    {
        var store = new InMemoryReadModelStore();
        PartitionedHandler handler = bufferedOwner ? NewOutputOnlyPartitionedHandler() : NewStreamedPartitionedHandler();
        handler.FoldOrdinaryRows = true;
        handler.FailBufferedOwnerFold = !bufferedOwner;
        var coordinator = new SharedProjectionEpochCoordinator(store, store);
        using var provider = Provider(store, store, coordinator, handler);
        var scope = handler.CreateScope("tenant-a");
        _ = await coordinator.RegisterWriterAsync(scope, handler.OrdinaryWriterId);
        ProjectionEventDto[] events = BoundedHistory(count);
        var first = Identity("bounded-original-" + count);
        var accepted = await BoundedAccumulateAsync(provider, first, events);
        accepted.AcceptedAggregateCount.ShouldBe(1);
        string manifestKey = DomainSharedProjectionRebuildDispatcher.PartitionManifestKey(DomainSharedProjectionRebuildSessionKey.Compute(first), 0);
        var manifest = (await store.GetAsync<DomainSharedProjectionStoredPartitionManifest>(StoreName, manifestKey)).Value!;
        manifest.CapturedEventDigests.ShouldBeNull();
        manifest.CapturedIdentityReference!.Count.ShouldBe(count);
        JsonSerializer.SerializeToUtf8Bytes(manifest).Length.ShouldBeLessThan(2048);
        await BoundedFinishAsync(provider, first, accepted);
        var checkpoint = (await coordinator.GetCheckpointAsync(scope, "owner-a"))!;
        checkpoint.OwnerSequenceNumber.ShouldBe(count);
        checkpoint.CapturedEventDigests.ShouldBeNull();
        checkpoint.CapturedIdentityReference.ShouldBe(manifest.CapturedIdentityReference);
        JsonSerializer.SerializeToUtf8Bytes(checkpoint).Length.ShouldBeLessThan(2048);
        (await store.GetAsync<DomainSharedProjectionStoredPartitionManifest>(StoreName, manifestKey)).Value.ShouldBeNull();
        (await coordinator.ReadAsync<PayloadRow>(scope, "row:owner-a")).Value!.Value.ShouldBe(Convert.ToHexString(SHA256.HashData(events[^1].Payload)));
        foreach (int index in new[] { 0, count / 2, count - 1 })
            (await BoundedOrdinaryAsync(provider, handler, first, events[index])).ShouldBe(ProjectionDispatchStatus.AlreadyCompleted);
        ProjectionEventDto growth = BoundedHistory(count + 1)[^1];
        (await BoundedOrdinaryAsync(provider, handler, first, growth)).ShouldBe(ProjectionDispatchStatus.Completed);
        (await coordinator.GetCheckpointAsync(scope, "owner-a"))!.CapturedIdentityReference.ShouldBe(checkpoint.CapturedIdentityReference);
        coordinator = new SharedProjectionEpochCoordinator(store, store);
        using var replacement = Provider(store, store, coordinator, handler);
        var second = Identity("bounded-grown-" + count);
        var grown = BoundedHistory(count + 1);
        accepted = await BoundedAccumulateAsync(replacement, second, grown);
        await BoundedFinishAsync(replacement, second, accepted);
        checkpoint = (await coordinator.GetCheckpointAsync(scope, "owner-a"))!;
        checkpoint.OwnerSequenceNumber.ShouldBe(count + 1);
        checkpoint.CapturedIdentityReference!.Count.ShouldBe(count + 1);
        foreach (int index in new[] { 0, count / 2, count })
            (await BoundedOrdinaryAsync(replacement, handler, second, grown[index])).ShouldBe(ProjectionDispatchStatus.AlreadyCompleted);
        (await BoundedOrdinaryAsync(replacement, handler, second, grown[0] with { Payload = [99] })).ShouldBe(ProjectionDispatchStatus.Failed);
        (await coordinator.GetStatusAsync(scope)).DeliveryConflicts.ShouldNotBeEmpty();
        checkpoint.OwnerSequenceNumber.ShouldBe(count + 1);
        (await coordinator.ReadAsync<PayloadRow>(scope, "row:owner-a")).Value!.Value.ShouldBe(Convert.ToHexString(SHA256.HashData(growth.Payload)));
    }

    private protected sealed record PayloadRow(string Value);

    private protected static PartitionedHandler NewPartitionedHandler(bool foldOrdinaryRows = false)
        => new ConcretePartitionedHandler { FoldOrdinaryRows = foldOrdinaryRows };

    private protected static PartitionedHandler NewStreamedPartitionedHandler(
        bool foldOrdinaryRows = false,
        bool failBufferedOwnerFold = false,
        bool emitOneChunkPerEvent = false)
        => new StreamedPartitionedHandler
        {
            FoldOrdinaryRows = foldOrdinaryRows,
            FailBufferedOwnerFold = failBufferedOwnerFold,
            EmitOneChunkPerEvent = emitOneChunkPerEvent,
        };

    private protected static PartitionedHandler NewGlobalPartitionedHandler() => new GlobalPartitionedHandler();

    private protected static PartitionedHandler NewOutputOnlyPartitionedHandler() => new OutputOnlyPartitionedHandler();

    private sealed class ConcretePartitionedHandler : PartitionedHandler, IAsyncDomainProjectionReconciliationHandler
    {
        public Task<DomainProjectionHandlerResult> ReconcileAsync(
            ProjectionRequest request, string dispatchId, CancellationToken cancellationToken)
            => RequireVerifiedDispatch
                ? Task.FromResult(DomainProjectionHandlerResult.Completed())
                : throw new NotSupportedException();
    }

    private sealed class StreamedPartitionedHandler : PartitionedHandler,
        IAsyncDomainSharedProjectionStreamedOwnerHandler
    {
    }

    private sealed class GlobalPartitionedHandler : PartitionedHandler
    {
        public override bool GlobalEpochScope => true;

        public override SharedProjectionScope CreateScope(string tenantId)
            => new(StoreName, "global-index", Domain, ProjectionType, [OrdinaryWriterId]);
    }

    private protected abstract class PartitionedHandler : IAsyncDomainSharedProjectionPartitionedRebuildHandler
    {
        public bool EpochEnabled => true;
        public bool RequireVerifiedDispatch { get; set; }
        public virtual bool GlobalEpochScope => false;
        public string OrdinaryWriterId => "ordinary-dispatch";
        public string Domain => "widget";
        public string ProjectionType => "partitioned-widget";
        public string RebuildStoreName => StoreName;
        public bool FoldOrdinaryRows { get; set; }
        public bool CopyOnWrite { get; set; }
        public bool FailFinalize { get; set; }
        public bool FailBufferedOwnerFold { get; set; }
        public bool EmitOneChunkPerEvent { get; set; }
        public int StreamedEventCount { get; private set; }
        public int OrdinaryFoldCount { get; private set; }

        public virtual SharedProjectionScope CreateScope(string tenantId)
            => new(StoreName, tenantId, Domain, ProjectionType, [OrdinaryWriterId]) { CopyOnWrite = CopyOnWrite };

        public Task<ReadOnlyMemory<byte>> PreparePartitionAsync(
            DomainSharedProjectionRebuildIdentity identity,
            ProjectionRequest aggregateHistory,
            CancellationToken cancellationToken)
            => Task.FromResult((ReadOnlyMemory<byte>)aggregateHistory.Events.Last().Payload.ToArray());

        public Task<IReadOnlyList<ReadOnlyMemory<byte>>> PreparePartitionChunksAsync(
            DomainSharedProjectionRebuildIdentity identity,
            ProjectionRequest aggregateHistory,
            CancellationToken cancellationToken)
        {
            if (FailBufferedOwnerFold) throw new InvalidOperationException("Buffered owner fold must not run.");
            byte[] payload = aggregateHistory.Events.Last().Payload;
            return Task.FromResult<IReadOnlyList<ReadOnlyMemory<byte>>>(Enumerable.Range(0,
                (payload.Length + 255_999) / 256_000)
                .Select(index => (ReadOnlyMemory<byte>)payload.AsMemory(index * 256_000,
                    Math.Min(256_000, payload.Length - index * 256_000)))
                .ToArray());
        }

        public async IAsyncEnumerable<ReadOnlyMemory<byte>> StreamPartitionChunksAsync(
            DomainSharedProjectionRebuildIdentity identity,
            string aggregateId,
            IAsyncEnumerable<ProjectionEventDto> events,
            [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken cancellationToken)
        {
            byte[]? lastPayload = null;
            await foreach (ProjectionEventDto item in events.WithCancellation(cancellationToken))
            {
                lastPayload = item.Payload;
                StreamedEventCount++;
                if (EmitOneChunkPerEvent) yield return item.Payload;
            }
            if (EmitOneChunkPerEvent) yield break;
            if (lastPayload is null) throw new InvalidOperationException("The owner history is empty.");
            for (int offset = 0; offset < lastPayload.Length; offset += 256_000)
                yield return lastPayload.AsMemory(offset, Math.Min(256_000, lastPayload.Length - offset));
        }

        public async IAsyncEnumerable<ReadModelBatchOperation> StreamFinalizedOperationsAsync(
            DomainSharedProjectionRebuildIdentity identity,
            IDomainSharedProjectionPartitionCursor partitions,
            [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken cancellationToken)
        {
            if (FailFinalize) throw new InvalidOperationException("Injected fold failure.");
            using IncrementalHash hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
            string? owner = null;
            await foreach (DomainSharedProjectionRebuildPartition chunk in partitions.ReadAllAsync(cancellationToken))
            {
                if (owner is not null && owner != chunk.AggregateId)
                {
                    yield return ReadModelBatchOperation.Write("row:" + owner,
                        new PayloadRow(Convert.ToHexString(hash.GetHashAndReset())),
                        ReadModelBatchConcurrency.LastWrite);
                }
                owner = chunk.AggregateId;
                hash.AppendData(chunk.State.Span);
            }
            if (owner is not null)
                yield return ReadModelBatchOperation.Write("row:" + owner,
                    new PayloadRow(Convert.ToHexString(hash.GetHashAndReset())),
                    ReadModelBatchConcurrency.LastWrite);
        }

        public Task<DomainProjectionRebuildPlan> FinalizePartitionsAsync(
            DomainSharedProjectionRebuildIdentity identity,
            IReadOnlyList<DomainSharedProjectionRebuildPartition> partitions,
            CancellationToken cancellationToken)
        {
            if (FailFinalize) throw new InvalidOperationException("Injected fold failure.");
            ReadModelBatchOperation[] operations = partitions
                .GroupBy(static partition => partition.AggregateId, StringComparer.Ordinal)
                .Select(group => ReadModelBatchOperation.Write(
                    "row:" + group.Key,
                    new PayloadRow(Convert.ToHexString(SHA256.HashData(
                        group.OrderBy(static partition => partition.ChunkOrdinal)
                            .SelectMany(static partition => partition.State.ToArray()).ToArray()))),
                    ReadModelBatchConcurrency.LastWrite))
                .ToArray();
            return Task.FromResult(new DomainProjectionRebuildPlan(StoreName, operations));
        }

        public Task<IReadOnlyList<ReadModelBatchOperation>> FoldCatchUpAsync(
            SharedProjectionDelivery delivery,
            long generation,
            SharedProjectionEpochCoordinator coordinator,
            CancellationToken cancellationToken)
        {
            if (!FoldOrdinaryRows) return Task.FromResult<IReadOnlyList<ReadModelBatchOperation>>([]);
            if (RequireVerifiedDispatch) _ = SharedProjectionDispatchCheckpoint.Read(delivery);
            OrdinaryFoldCount++;
            ProjectionRequest request = JsonSerializer.Deserialize<ProjectionRequest>(delivery.CanonicalPayload, JsonSerializerOptions.Web)!;
            return Task.FromResult<IReadOnlyList<ReadModelBatchOperation>>([
                ReadModelBatchOperation.Write("row:" + request.AggregateId,
                    new PayloadRow(Convert.ToHexString(SHA256.HashData(request.Events.Last().Payload))), ReadModelBatchConcurrency.LastWrite)]);
        }

        public Task<DomainProjectionHandlerResult> ProjectAsync(
            ProjectionRequest request,
            string dispatchId,
            CancellationToken cancellationToken)
            => Task.FromResult(DomainProjectionHandlerResult.AlreadyCompleted());

        public Task<DomainSharedProjectionRebuildCandidate> CreateEmptyCandidateAsync(
            DomainSharedProjectionRebuildIdentity identity,
            CancellationToken cancellationToken)
            => Task.FromResult(new DomainSharedProjectionRebuildCandidate([]));

        public Task<DomainSharedProjectionRebuildCandidate> AccumulateAsync(
            DomainSharedProjectionRebuildIdentity identity,
            DomainSharedProjectionRebuildCandidate candidate,
            ProjectionRequest aggregateHistory,
            CancellationToken cancellationToken)
            => throw new NotSupportedException("Partitioned accumulation must be dispatched by the SDK.");

        public Task<DomainProjectionRebuildPlan> FinalizeAsync(
            DomainSharedProjectionRebuildIdentity identity,
            DomainSharedProjectionRebuildCandidate candidate,
            CancellationToken cancellationToken)
            => throw new NotSupportedException("Partitioned finalization must be dispatched by the SDK.");
    }

    private protected sealed class ReceiptFaultStore(InMemoryReadModelStore inner) : IReadModelStore
    {
        public bool FailNextReceipt { get; set; }

        public bool FailNextAbortCloseout { get; set; }

        public Task<ReadModelEntry<TValue>> GetAsync<TValue>(string storeName, string key, CancellationToken cancellationToken = default)
            where TValue : class
            => inner.GetAsync<TValue>(storeName, key, cancellationToken);

        public Task SaveAsync<TValue>(string storeName, string key, TValue value, CancellationToken cancellationToken = default)
            where TValue : class
            => inner.SaveAsync(storeName, key, value, cancellationToken);

        public Task<bool> TrySaveAsync<TValue>(string storeName, string key, TValue value, string etag, CancellationToken cancellationToken = default)
            where TValue : class
        {
            if (FailNextAbortCloseout && value is DomainSharedProjectionRebuildSessionState
                { Phase: DomainSharedProjectionRebuildPhase.Aborted })
            {
                FailNextAbortCloseout = false;
                throw new IOException("Injected abort closeout outage.");
            }

            if (FailNextReceipt && value is DomainSharedProjectionRebuildSessionState { AcceptedAggregateCount: 1 })
            {
                FailNextReceipt = false;
                throw new HttpRequestException("Injected receipt outage.");
            }

            return inner.TrySaveAsync(storeName, key, value, etag, cancellationToken);
        }
    }

    private protected sealed class PausingCheckpointStore(InMemoryReadModelStore inner) : IReadModelStore
    {
        public bool PauseNextCheckpointRead { get; set; }

        public TaskCompletionSource ReadPaused { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public TaskCompletionSource ReleaseRead { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public async Task<ReadModelEntry<TValue>> GetAsync<TValue>(string storeName, string key,
            CancellationToken cancellationToken = default) where TValue : class
        {
            if (PauseNextCheckpointRead && key.StartsWith("shared-checkpoint:", StringComparison.Ordinal))
            {
                PauseNextCheckpointRead = false;
                ReadPaused.TrySetResult();
                await ReleaseRead.Task.WaitAsync(cancellationToken);
            }

            return await inner.GetAsync<TValue>(storeName, key, cancellationToken);
        }

        public Task SaveAsync<TValue>(string storeName, string key, TValue value,
            CancellationToken cancellationToken = default) where TValue : class
            => inner.SaveAsync(storeName, key, value, cancellationToken);

        public Task<bool> TrySaveAsync<TValue>(string storeName, string key, TValue value, string etag,
            CancellationToken cancellationToken = default) where TValue : class
            => inner.TrySaveAsync(storeName, key, value, etag, cancellationToken);
    }

    private protected sealed class ScratchFaultBatchStore(InMemoryReadModelStore inner) : IReadModelBatchStore
    {
        public bool FailNextScratch { get; set; }

        public Task<ReadModelBatchResult> ExecuteAsync(ReadModelBatch batch, CancellationToken cancellationToken = default)
        {
            if (FailNextScratch && batch.Scope.BatchId.StartsWith("scratch-cleanup:", StringComparison.Ordinal))
            {
                FailNextScratch = false;
                throw new IOException("Injected scratch cleanup outage.");
            }

            return inner.ExecuteAsync(batch, cancellationToken);
        }
    }

    private protected sealed class FailOnceOwnerScratchBatchStore(InMemoryReadModelStore inner) : IReadModelBatchStore
    {
        public bool FailNextOwnerScratch { get; set; }
        public int FailureCount { get; private set; }

        public Task<ReadModelBatchResult> ExecuteAsync(ReadModelBatch batch,
            CancellationToken cancellationToken = default)
        {
            if (FailNextOwnerScratch && batch.Scope.BatchId.StartsWith("owner-scratch:",
                StringComparison.Ordinal))
            {
                FailNextOwnerScratch = false;
                FailureCount++;
                throw new IOException("Injected owner chunk write failure.");
            }

            return inner.ExecuteAsync(batch, cancellationToken);
        }
    }

    private protected sealed class PausingOwnerScratchBatchStore(InMemoryReadModelStore inner) : IReadModelBatchStore
    {
        public TaskCompletionSource WritePaused { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public TaskCompletionSource ReleaseWrite { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public async Task<ReadModelBatchResult> ExecuteAsync(ReadModelBatch batch,
            CancellationToken cancellationToken = default)
        {
            if (batch.Scope.BatchId.StartsWith("owner-scratch:", StringComparison.Ordinal))
            {
                WritePaused.TrySetResult();
                await ReleaseWrite.Task.WaitAsync(cancellationToken);
            }

            return await inner.ExecuteAsync(batch, cancellationToken);
        }
    }

    private protected sealed class PausingTransportScratchBatchStore(InMemoryReadModelStore inner) : IReadModelBatchStore
    {
        public TaskCompletionSource WritePaused { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public TaskCompletionSource ReleaseWrite { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public async Task<ReadModelBatchResult> ExecuteAsync(ReadModelBatch batch,
            CancellationToken cancellationToken = default)
        {
            if (batch.Scope.BatchId.StartsWith("transport-scratch:", StringComparison.Ordinal)
                && batch.Scope.BatchId.Contains(":fragment:", StringComparison.Ordinal))
            {
                WritePaused.TrySetResult();
                await ReleaseWrite.Task.WaitAsync(cancellationToken);
            }

            return await inner.ExecuteAsync(batch, cancellationToken);
        }
    }
}
