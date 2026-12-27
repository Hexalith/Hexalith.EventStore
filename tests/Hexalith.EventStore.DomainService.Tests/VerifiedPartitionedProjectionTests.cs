using System.Security.Cryptography;
using System.Text.Json;

using Hexalith.EventStore.Client.Projections;
using Hexalith.EventStore.Client.Streams;
using Hexalith.EventStore.Contracts.Identity;
using Hexalith.EventStore.Contracts.Projections;
using Hexalith.EventStore.Contracts.Streams;
using Hexalith.EventStore.Testing.Fakes;

using Microsoft.Extensions.DependencyInjection;

using NSubstitute;

using Shouldly;

namespace Hexalith.EventStore.DomainService.Tests;

/// <summary>Exercises verified ordinary delivery across the partitioned rebuild handoff.</summary>
public sealed class VerifiedPartitionedProjectionTests : DomainPartitionedSharedProjectionRebuildTestBase
{
    /// <summary>Proves restart, applied receipt enforcement and convergence after crossing a captured page boundary.</summary>
    [Theory]
    [InlineData(false, false, false)]
    [InlineData(true, false, false)]
    [InlineData(true, true, false)]
    [InlineData(false, false, true)]
    [InlineData(true, false, true)]
    public async Task VerifiedGrowthAfterPartitionedRebuildFoldsOnlyNewEventsAndConvergesOnRetry(
        bool coexistence, bool inline, bool abortLaterRebuild)
    {
        var store = new InMemoryReadModelStore();
        var handler = NewPartitionedHandler(foldOrdinaryRows: true);
        handler.RequireVerifiedDispatch = true;
        var scope = handler.CreateScope("tenant-a");
        var identity = Identity("verified-rebuild");
        var coordinator = new SharedProjectionEpochCoordinator(store, store);
        _ = await coordinator.RegisterWriterAsync(scope, handler.OrdinaryWriterId);
        var reader = Substitute.For<IAuthoritativeEventStreamReader>();
        var services = new ServiceCollection().AddSingleton<IReadModelStore>(store).AddSingleton<IReadModelBatchStore>(store)
            .AddSingleton(coordinator).AddSingleton<IAsyncDomainProjectionHandler>(handler)
            .AddSingleton(new DomainProjectionNativeSourceReader(reader));
        var registry = new DomainProjectionCatalogRegistry();
        if (coexistence)
        {
            IDomainProjectionHandler legacy = Substitute.For<IDomainProjectionHandler>();
            legacy.Domain.Returns(handler.Domain);
            var capability = new ProjectionSourceGuardCapability(1, 1, 1, "shared-epoch-v1", "projection-owner-proof/v1",
                "source-sequence-position/v1", "shared-applied/v1");
            var registration = new DomainProjectionOwnerProofRegistration(handler.Domain, handler.ProjectionType,
                capability, new(StoreName, "row"))
            {
                LegacyCoexistence = new(handler.GetType(), legacy.GetType()),
            };
            var metadata = new AdminOperationalIndexMetadata.Response([
                new(handler.Domain, [], [], [], [], [handler.Domain], [])
                { NamedProjectionTypes = [handler.ProjectionType], OrdinaryProjectionTypes = [handler.ProjectionType] },
            ]) { AppId = "widget-service", ServiceVersion = "v1", CatalogFingerprint = identity.CatalogFingerprint };
            var bound = DomainProjectionOwnerProof.BindMetadata(metadata, [registration], [legacy], [handler]);
            bound.Domains.Single().SourceGuardCapabilities.ShouldNotBeNull()[handler.ProjectionType].ShouldBe(capability);
            bound.CatalogFingerprint.ShouldNotBe(identity.CatalogFingerprint);
            identity = identity with { CatalogFingerprint = bound.CatalogFingerprint! };
            registry.Register(identity.CatalogFingerprint,
                [new ProjectionDispatchRoute(handler.Domain, handler.ProjectionType) { SourceGuard = capability }]);
            services.AddSingleton(legacy).AddSingleton(registration);
        }

        ProjectionEventDto[] events = BoundedHistory(67);
        using (var original = services.BuildServiceProvider())
        {
            var accepted = await BoundedAccumulateAsync(original, identity, events[..65]);
            await BoundedFinishAsync(original, identity, accepted);
        }

        coordinator = new SharedProjectionEpochCoordinator(store, store);
        using var restarted = services.AddSingleton(coordinator).BuildServiceProvider();
        var seed = (await coordinator.GetCheckpointAsync(scope, "owner-a")).ShouldNotBeNull();
        var reference = seed.CapturedIdentityReference.ShouldNotBeNull();
        reference.Count.ShouldBe(65);
        if (inline)
        {
            // Previous releases stored the same digest vector on the owner checkpoint.
            var first = await coordinator.CapturedIdentities.ReadPageAsync(scope, reference, 1);
            var last = await coordinator.CapturedIdentities.ReadPageAsync(scope, reference, 65);
            seed = seed with { CapturedIdentityReference = null, CapturedEventDigests = [.. first.Digests, .. last.Digests] };
            await store.SaveAsync(StoreName, CheckpointKey(scope, "owner-a"), seed);
        }

        // A rebuild is not a terminal live fold receipt for the guarded route.
        var captured = VerifiedDispatch(reader, identity, events[..65]);
        var duplicate = await SendAsync(restarted, captured);
        duplicate.Status.ShouldBe(coexistence ? ProjectionDispatchStatus.Retryable : ProjectionDispatchStatus.AlreadyCompleted);
        if (coexistence)
        {
            var noReceipt = await ReconcileAsync(restarted, captured);
            noReceipt.Status.ShouldBe(ProjectionDispatchStatus.Retryable);
            noReceipt.ReasonCode.ShouldBe(ProjectionDispatchReasonCodes.DeliveryRebuildRequired);
            duplicate.ReasonCode.ShouldBe(ProjectionDispatchReasonCodes.DeliveryRebuildRequired);
            var published = await DomainProjectionDispatcher.DispatchAsync(restarted, captured,
                new ProjectionDispatchOptions(), registry, TestContext.Current.CancellationToken);
            published.Outcomes.Single().Status.ShouldBe(ProjectionDispatchStatus.Retryable);
            published.Outcomes.Single().ReasonCode.ShouldBe(ProjectionDispatchReasonCodes.DeliveryRebuildRequired);
        }
        if (abortLaterRebuild)
        {
            // Aborting a later rebuild clears its inventory but keeps this generation selected.
            var abandoned = identity with { OperationId = "abandoned" };
            (await BoundedAccumulateAsync(restarted, abandoned, events[..65])).Status.ShouldBe(ProjectionDispatchStatus.Completed);
            (await RebuildAsync(restarted, Lifecycle(abandoned, DomainSharedProjectionRebuildAction.Abort)))
                .Phase.ShouldBe(DomainSharedProjectionRebuildPhase.Aborted);
            (await SendAsync(restarted, captured)).Status.ShouldBe(duplicate.Status);
            (await coordinator.GetStatusAsync(scope)).IsDegraded.ShouldBeFalse();
        }
        handler.OrdinaryFoldCount.ShouldBe(0);

        var dispatch = VerifiedDispatch(reader, identity, events);
        var outcome = await SendAsync(restarted, dispatch);
        outcome.Status.ShouldBe(ProjectionDispatchStatus.Completed, outcome.ReasonCode);
        (await SendAsync(restarted, dispatch)).Status.ShouldBe(ProjectionDispatchStatus.AlreadyCompleted);
        if (coexistence)
            (await ReconcileAsync(restarted, dispatch)).Status.ShouldBe(ProjectionDispatchStatus.Completed);
        handler.OrdinaryFoldCount.ShouldBe(2);
        (await coordinator.ReadAsync<PayloadRow>(scope, "row:owner-a")).Value.ShouldNotBeNull().Value
            .ShouldBe(Convert.ToHexString(SHA256.HashData(events[^1].Payload)));
        var durable = (await coordinator.GetCheckpointAsync(scope, "owner-a")).ShouldNotBeNull();
        durable.CapturedIdentityReference.ShouldBe(seed.CapturedIdentityReference);
        durable.CapturedEventDigests.ShouldBe(seed.CapturedEventDigests);
        SharedProjectionDispatchCheckpoint.Parse(durable.Token).ShouldBe(new SharedProjectionDispatchCheckpoint(
            dispatch.DispatchId, dispatch.CatalogFingerprint, dispatch.Request.NativeSourceProof!, 67, 201));
    }

    /// <summary>Refuses an unselected or inconsistent prefix before journaling the verified suffix.</summary>
    [Theory]
    [InlineData("discarded-owner")]
    [InlineData("discarded-before-copy-on-write")]
    [InlineData("changed-prefix")]
    [InlineData("wrong-position")]
    [InlineData("malformed-token")]
    [InlineData("no-evidence")]
    public async Task VerifiedGrowthRefusesUnprovenCaptureWithoutFolding(string fault)
    {
        var store = new InMemoryReadModelStore();
        var handler = NewPartitionedHandler(foldOrdinaryRows: true);
        handler.RequireVerifiedDispatch = true;
        var scope = handler.CreateScope("tenant-a");
        var identity = Identity("unproven-rebuild");
        var coordinator = new SharedProjectionEpochCoordinator(store, store);
        _ = await coordinator.RegisterWriterAsync(scope, handler.OrdinaryWriterId);
        ProjectionEventDto[] events = BoundedHistory(3);
        using (var original = Provider(store, store, coordinator, handler))
        {
            var accepted = await BoundedAccumulateAsync(original, identity, events[..2]);
            await BoundedFinishAsync(original, identity, accepted);
        }

        var seed = (await coordinator.GetCheckpointAsync(scope, "owner-a")).ShouldNotBeNull();
        bool discarded = fault is "discarded-owner" or "discarded-before-copy-on-write";
        if (discarded)
        {
            // A replacement discards the row but retains the previous owner's checkpoint.
            using var replacement = Provider(store, store, coordinator, handler);
            var other = Identity("replace-owner");
            var history = ("owner-b", Event([42]));
            (await BeginAsync(replacement, other, [history])).Status.ShouldBe(ProjectionDispatchStatus.Completed);
            var accepted = await AccumulateAsync(replacement, other, 0, history);
            (await FinishAsync(replacement, other, accepted)).Status.ShouldBe(ProjectionDispatchStatus.AlreadyCompleted);
            if (fault == "discarded-before-copy-on-write")
            {
                handler.CopyOnWrite = true;
                scope = handler.CreateScope("tenant-a");
                var migration = Identity("migrate");
                (await BeginAsync(replacement, migration, [history])).Status.ShouldBe(ProjectionDispatchStatus.Completed);
                var migrated = await AccumulateAsync(replacement, migration, 0, history);
                (await FinishAsync(replacement, migration, migrated)).Status.ShouldBe(ProjectionDispatchStatus.AlreadyCompleted);
            }
            (await coordinator.ReadAsync<PayloadRow>(scope, "row:owner-a")).Value.ShouldBeNull();
        }
        else if (fault == "changed-prefix")
            events[0] = events[0] with { Payload = [99] };
        else
        {
            long position = events[1].GlobalPosition;
            byte[] wrongPosition = JsonSerializer.SerializeToUtf8Bytes(position - 1);
            byte[] fractionalFormat = JsonSerializer.SerializeToUtf8Bytes(position + 0.0m);
            await store.SaveAsync(StoreName, CheckpointKey(scope, "owner-a"), fault switch
            {
                "wrong-position" => seed with { Token = wrongPosition },
                "malformed-token" => seed with { Token = fractionalFormat },
                _ => seed with { CapturedIdentityReference = null },
            });
        }

        var reader = Substitute.For<IAuthoritativeEventStreamReader>();
        using var provider = new ServiceCollection().AddSingleton(coordinator).AddSingleton<IAsyncDomainProjectionHandler>(handler)
            .AddSingleton(new DomainProjectionNativeSourceReader(reader)).BuildServiceProvider();
        var outcome = await SendAsync(provider, VerifiedDispatch(reader, identity, events));
        outcome.Status.ShouldBe(discarded ? ProjectionDispatchStatus.Retryable : ProjectionDispatchStatus.Failed);
        outcome.ReasonCode.ShouldBe(discarded ? ProjectionDispatchReasonCodes.DeliveryRebuildRequired
            : ProjectionDispatchReasonCodes.DeliveryIdentityConflict);
        handler.OrdinaryFoldCount.ShouldBe(0);
        (await coordinator.GetCheckpointAsync(scope, "owner-a")).ShouldNotBeNull().OwnerSequenceNumber.ShouldBe(2);
        (await coordinator.GetStatusAsync(scope)).PendingDeliveryCount.ShouldBe(0);
    }

    /// <summary>Draining one journal window cannot certify the head of a larger verified dispatch.</summary>
    [Fact]
    public async Task PartiallyDrainedPrefixRemainsDegradedUntilHeadArrives()
    {
        var store = new InMemoryReadModelStore();
        var handler = NewPartitionedHandler(foldOrdinaryRows: true);
        handler.RequireVerifiedDispatch = true;
        var scope = handler.CreateScope("tenant-a");
        var identity = Identity("partial-prefix");
        var coordinator = new SharedProjectionEpochCoordinator(store, store);
        var reader = Substitute.For<IAuthoritativeEventStreamReader>();
        using var provider = new ServiceCollection().AddSingleton(coordinator).AddSingleton<IAsyncDomainProjectionHandler>(handler)
            .AddSingleton(new DomainProjectionNativeSourceReader(reader)).BuildServiceProvider();
        var events = BoundedHistory(10).Select(e => e with { Payload = new byte[6000] }).ToArray();
        var dispatch = VerifiedDispatch(reader, identity, events);
        (await SendAsync(provider, dispatch)).ReasonCode.ShouldBe(ProjectionDispatchReasonCodes.PartialRetry);
        var cold = new SharedProjectionEpochCoordinator(store, store);
        (await cold.GetStatusAsync(scope)).PendingDeliveryCount.ShouldBe(0);
        (await cold.ReadAsync<PayloadRow>(scope, "row:owner-a")).IsDegraded.ShouldBeTrue();
        handler.OrdinaryFoldCount.ShouldBeInRange(1, events.Length - 1);
        (await SendAsync(provider, dispatch)).Status.ShouldBe(ProjectionDispatchStatus.Completed);
        (await cold.GetStatusAsync(scope)).IsDegraded.ShouldBeFalse();
        handler.OrdinaryFoldCount.ShouldBe(events.Length);
    }

    /// <summary>A held head survives restart and shorter retries without advancing the accepted checkpoint.</summary>
    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public async Task VerifiedHeadRemainsDegradedUntilCovered(bool abort, bool replace)
    {
        var store = new InMemoryReadModelStore();
        var handler = NewPartitionedHandler(foldOrdinaryRows: true);
        handler.RequireVerifiedDispatch = true;
        var scope = handler.CreateScope("tenant-a");
        var identity = Identity("deferred-head");
        var coordinator = new SharedProjectionEpochCoordinator(store, store);
        _ = await coordinator.RegisterWriterAsync(scope, handler.OrdinaryWriterId);
        var reader = Substitute.For<IAuthoritativeEventStreamReader>();
        var services = new ServiceCollection().AddSingleton<IReadModelStore>(store).AddSingleton<IReadModelBatchStore>(store)
            .AddSingleton(coordinator).AddSingleton<IAsyncDomainProjectionHandler>(handler)
            .AddSingleton(new DomainProjectionNativeSourceReader(reader));
        var events = BoundedHistory(3);
        using (var original = services.BuildServiceProvider())
        {
            var accepted = await BoundedAccumulateAsync(original, identity, events[..1]);
            foreach (int count in new[] { 3, 3, 2 })
                (await SendAsync(original, VerifiedDispatch(reader, identity, events[..count]))).Status
                    .ShouldBe(ProjectionDispatchStatus.Retryable);
            (await coordinator.GetCheckpointAsync(scope, "owner-a")).ShouldBeNull();
            if (abort)
                (await RebuildAsync(original, Lifecycle(identity, DomainSharedProjectionRebuildAction.Abort)))
                    .Phase.ShouldBe(DomainSharedProjectionRebuildPhase.Aborted);
            else
                await BoundedFinishAsync(original, identity, accepted);
        }

        coordinator = new SharedProjectionEpochCoordinator(store, store);
        using var restarted = services.AddSingleton(coordinator).BuildServiceProvider();
        (await coordinator.GetStatusAsync(scope)).IsDegraded.ShouldBeTrue();
        (await coordinator.ReadAsync<PayloadRow>(scope, "row:owner-a")).IsDegraded.ShouldBeTrue();
        if (replace)
        {
            var next = identity with { OperationId = "cover-deferred" };
            await BoundedFinishAsync(restarted, next, await BoundedAccumulateAsync(restarted, next, events));
        }
        else
        {
            (await SendAsync(restarted, VerifiedDispatch(reader, identity, events[..2]))).Status.ShouldBe(ProjectionDispatchStatus.Completed);
            (await coordinator.GetStatusAsync(scope)).IsDegraded.ShouldBeTrue();
            (await SendAsync(restarted, VerifiedDispatch(reader, identity, events))).Status.ShouldBe(ProjectionDispatchStatus.Completed);
        }
        (await coordinator.GetStatusAsync(scope)).IsDegraded.ShouldBeFalse();
        (await coordinator.GetCheckpointAsync(scope, "owner-a")).ShouldNotBeNull().OwnerSequenceNumber.ShouldBe(3);
    }

    private static async Task<ProjectionDispatchOutcome> ReconcileAsync(IServiceProvider provider, ProjectionDispatchRequest dispatch)
        => (await DomainProjectionDispatcher.ReconcileAsync(provider, dispatch, new ProjectionDispatchOptions(),
            new DomainProjectionIdentityOptions { AppId = "widget-service", ServiceVersion = "v1" },
            TestContext.Current.CancellationToken)).Outcomes.Single();

    private static async Task<ProjectionDispatchOutcome> SendAsync(IServiceProvider provider, ProjectionDispatchRequest dispatch)
        => (await DomainProjectionDispatcher.DispatchAsync(provider, dispatch, new ProjectionDispatchOptions(),
            new DomainProjectionIdentityOptions { AppId = "widget-service", ServiceVersion = "v1" },
            TestContext.Current.CancellationToken)).Outcomes.Single();

    private static ProjectionDispatchRequest VerifiedDispatch(IAuthoritativeEventStreamReader reader,
        DomainSharedProjectionRebuildIdentity identity, ProjectionEventDto[] events)
    {
        var owner = new AggregateIdentity(identity.TenantId, identity.Domain, "owner-a");
        var proof = NativeSourceProofCodec.CreateSeed(owner, "01ARZ3NDEKTSV4RRFFQ69G5FAV");
        List<StreamReadEvent> native = [];
        foreach (var item in events)
        {
            string digest = Convert.ToHexStringLower(SHA256.HashData(item.Payload));
            proof = NativeSourceProofCodec.ExtendDigest(proof, owner, item.SequenceNumber, item.MessageId!, digest);
            native.Add(new(item.SequenceNumber, item.EventTypeName, item.Payload, item.SerializationFormat, 1,
                item.MessageId!, item.CorrelationId, null, item.Timestamp, item.UserId)
            { NativeEventDigest = digest, GlobalPosition = item.GlobalPosition });
        }
        reader.ReadAsync(owner, Arg.Any<CancellationToken>()).Returns(new AuthoritativeStreamReadResult(
            new(owner, events.Length, DateTimeOffset.UnixEpoch, native, "observation") { NativeProof = proof }, null));
        return new(new(owner.TenantId, owner.Domain, owner.AggregateId, events) { NativeSourceProof = proof },
            [identity.ProjectionType], proof.HeadMessageId!, identity.CatalogFingerprint);
    }
}
