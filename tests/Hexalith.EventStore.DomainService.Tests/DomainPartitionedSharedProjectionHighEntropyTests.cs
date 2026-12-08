using System.Security.Cryptography;

using Hexalith.EventStore.Client.Projections;
using Hexalith.EventStore.Contracts.Projections;
using Hexalith.EventStore.Testing.Fakes;

using Microsoft.Extensions.DependencyInjection;

using Shouldly;

namespace Hexalith.EventStore.DomainService.Tests;

/// <summary>
/// Isolated parallel class for the 10,000-owner high-entropy partitioned rebuild verification.
/// </summary>
public sealed class DomainPartitionedSharedProjectionHighEntropyTests : DomainPartitionedSharedProjectionRebuildTestBase
{
    [Fact]
    public async Task HighEntropyPartitionsPromoteAndPruneWithoutTenantCandidateGrowth()
    {
        var store = new InMemoryReadModelStore();
        var fault = new ScratchFaultBatchStore(store);
        var coordinator = new SharedProjectionEpochCoordinator(store, store);
        var handler = NewPartitionedHandler();
        using ServiceProvider provider = Provider(store, fault, coordinator, handler);
        const int ownerCount = 10_000;
        (string Owner, ProjectionEventDto Event)[] histories = Enumerable.Range(0, ownerCount)
            .Select(index => ($"owner-{index:D4}", Event(RandomNumberGenerator.GetBytes(256))))
            .ToArray();

        DomainSharedProjectionRebuildIdentity first = Identity("partitioned-full");
        _ = await coordinator.RegisterWriterAsync(handler.CreateScope("tenant-a"), handler.OrdinaryWriterId);
        DomainSharedProjectionRebuildResponse current = await BeginAsync(provider, first, histories);
        for (int index = 0; index < histories.Length; index++)
        {
            current = await AccumulateAsync(provider, first, index, histories[index]);
            current.Status.ShouldBe(ProjectionDispatchStatus.Completed);
        }

        DomainSharedProjectionRebuildSessionState session = (await store.GetAsync<DomainSharedProjectionRebuildSessionState>(
            StoreName, DomainSharedProjectionRebuildSessionKey.Compute(first))).Value.ShouldNotBeNull();
        session.CandidateState.Length.ShouldBe(0);
        session.Receipts.Length.ShouldBe(0);
        session.Partitioned.ShouldBeTrue();
        current = await RebuildAsync(provider, Finalize(first, current));
        current.Status.ShouldBe(ProjectionDispatchStatus.Completed);
        current = await RebuildAsync(provider, Lifecycle(first, DomainSharedProjectionRebuildAction.Stage));
        current.Status.ShouldBe(ProjectionDispatchStatus.Completed);
        fault.FailNextScratch = true;
        (await RebuildAsync(provider, Lifecycle(first, DomainSharedProjectionRebuildAction.Commit)))
            .Status.ShouldBe(ProjectionDispatchStatus.Completed);
        SharedProjectionScope scope = handler.CreateScope("tenant-a");
        (await coordinator.ReadAsync<PayloadRow>(scope, "row:owner-0000")).Value.ShouldNotBeNull();
        (await coordinator.ReadAsync<PayloadRow>(scope, "row:owner-9999")).Value.ShouldNotBeNull();
        ProjectionEventDto next = Event([4]) with
        {
            SequenceNumber = 2, GlobalPosition = 2, MessageId = "capacity-live-after-handoff"
        };
        ProjectionDispatchResponse live = await DomainProjectionDispatcher.DispatchAsync(provider,
            new ProjectionDispatchRequest(new ProjectionRequest("tenant-a", "widget", "owner-0000", [next]),
                [handler.ProjectionType], "capacity-live-during-cleanup", first.CatalogFingerprint),
            new ProjectionDispatchOptions(),
            new DomainProjectionIdentityOptions { AppId = "widget-service", ServiceVersion = "v1" },
            CancellationToken.None);
        live.Outcomes.Single().Status.ShouldBe(ProjectionDispatchStatus.Completed);
        string firstSessionKey = DomainSharedProjectionRebuildSessionKey.Compute(first);
        (await store.GetAsync<DomainSharedProjectionStoredPartitionManifest>(StoreName,
            DomainSharedProjectionRebuildDispatcher.PartitionManifestKey(firstSessionKey, 0))).Value.ShouldNotBeNull();
        (await RebuildAsync(provider, Lifecycle(first, DomainSharedProjectionRebuildAction.Verify)))
            .Status.ShouldBe(ProjectionDispatchStatus.Indeterminate);
        await coordinator.BeginAsync(scope, "capacity-next-epoch", "inventory",
            new Dictionary<string, long>());
        (await RebuildAsync(provider, Lifecycle(first, DomainSharedProjectionRebuildAction.Commit)))
            .Status.ShouldBe(ProjectionDispatchStatus.AlreadyCompleted);
        (await store.GetAsync<DomainSharedProjectionStoredPartitionManifest>(StoreName,
            DomainSharedProjectionRebuildDispatcher.PartitionManifestKey(firstSessionKey, 0))).Value.ShouldBeNull();
        DomainSharedProjectionRebuildSessionState cleaned = (await store.GetAsync<DomainSharedProjectionRebuildSessionState>(
            StoreName, firstSessionKey)).Value.ShouldNotBeNull();
        cleaned.ScratchIndexesCleaned.ShouldBeTrue();
        cleaned.ScratchCleanedOwnerCount.ShouldBe(ownerCount);
        await coordinator.AbortAsync(scope, "capacity-next-epoch",
            static (_, _, _) => Task.FromResult<IReadOnlyList<ReadModelBatchOperation>>([]));

        // A new selected generation contains only its rebuilt inventory; old physical rows remain
        // available for recovery but cannot be reached through the selected-generation read seam.
        DomainSharedProjectionRebuildIdentity second = Identity("partitioned-prune");
        (string Owner, ProjectionEventDto Event)[] replacement = [histories[9999]];
        current = await BeginAsync(provider, second, replacement);
        current = await AccumulateAsync(provider, second, 0, replacement[0]);
        current = await FinishAsync(provider, second, current);
        current.Status.ShouldBeOneOf(ProjectionDispatchStatus.Completed, ProjectionDispatchStatus.AlreadyCompleted);
        (await coordinator.ReadAsync<PayloadRow>(scope, "row:owner-0000")).Value.ShouldBeNull();
        (await coordinator.ReadAsync<PayloadRow>(scope, "row:owner-9999")).Value.ShouldNotBeNull();
    }
}
