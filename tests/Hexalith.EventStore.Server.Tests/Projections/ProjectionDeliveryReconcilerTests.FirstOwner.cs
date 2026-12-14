using System.Text.Json;

using Hexalith.EventStore.Client.Projections;
using Hexalith.EventStore.Contracts.Projections;
using Hexalith.EventStore.DomainService;
using Hexalith.EventStore.Server.Actors;
using Hexalith.EventStore.Server.Configuration;
using Hexalith.EventStore.Server.Projections;

using Microsoft.Extensions.Options;

using Shouldly;

namespace Hexalith.EventStore.Server.Tests.Projections;

public partial class ProjectionDeliveryReconcilerTests
{
    [Fact]
    public async Task FirstOwner_PublishesOnlyTheAdmittedRouteAndRequiresIndependentActivation()
    {
        using var fixture = await CreateOrdinaryFixtureAsync();
        string route = fixture.Catalog.OrdinaryProjectionTypes[0], sibling = fixture.Catalog.OrdinaryProjectionTypes[1];
        var store = new DaprProjectionDeliveryStateStore(fixture.Backend, Options.Create(new ProjectionOptions()));
        var qualification = fixture.CreateQualification(store);
        var original = await store.ReadAsync(fixture.Identity, route);
        var siblingRow = await store.ReadAsync(fixture.Identity, sibling);
        string siblingKey = fixture.Identity.ActorId + ":" + sibling;
        var siblingModel = await fixture.Models.GetAsync<GuardedTailModel>("models", siblingKey);
        var siblingLifecycle = await fixture.Lifecycle.ReadSnapshotAsync(fixture.Identity, sibling);
        var head = fixture.Head;
        var maintenance = ValidMaintenance();

        (await qualification.QualifyAsync(fixture.Identity, route, 3, head.SourceIncarnation, maintenance, false)).Qualified.ShouldBeFalse();
        (await qualification.PublishFirstOwnerAsync(fixture.Identity, route, 3, head.SourceIncarnation, maintenance,
            CancellationToken.None)).ShouldBe(new(false, false, "owner_published", 3));
        fixture.Head.ShouldBe(head);
        AssertManifestReclaimed(fixture);
        (await store.ReadAsync(fixture.Identity, route)).Etag.ShouldBe(original.Etag);
        (await store.ReadAsync(fixture.Identity, route)).SourceGuard.ShouldBeNull();
        var proof = (await fixture.ReadOnFreshReplicaAsync("owner", route)).Proof.ShouldNotBeNull();
        proof.Selection.AppliedSequence.ShouldBe(3);
        proof.Selection.BatchId.ShouldBe(head.HeadMessageId);
        proof.Selection.OwnerGeneration.ShouldBe(head.SourceIncarnation);
        proof.Selection.ReceiptProjectionName.ShouldBe(ReadModelRebuildCompletion.ReceiptProjectionName);
        (await fixture.Probe.InspectSelectedCurrentAsync(fixture.Identity, route, CancellationToken.None)).AlreadyCurrent.ShouldBeFalse();
        (await qualification.QualifyAsync(fixture.Identity, route, 3, head.SourceIncarnation, maintenance, false)).Qualified.ShouldBeTrue();
        (await qualification.QualifyAsync(fixture.Identity, route, 3, head.SourceIncarnation, maintenance, true)).Activated.ShouldBeTrue();
        var current = await fixture.Probe.InspectSelectedCurrentAsync(fixture.Identity, route, CancellationToken.None);
        current.AlreadyCurrent.ShouldBeTrue();
        current.ProvenOwners[route].ShouldBe(proof);
        (await store.ReadAsync(fixture.Identity, sibling)).Etag.ShouldBe(siblingRow.Etag);
        (await store.ReadAsync(fixture.Identity, sibling)).SourceGuard.ShouldBeNull();
        (await fixture.Models.GetAsync<GuardedTailModel>("models", siblingKey)).ShouldBe(siblingModel);
        (await fixture.Lifecycle.ReadSnapshotAsync(fixture.Identity, sibling)).ShouldBe(siblingLifecycle);
        fixture.Handlers[1].RebuildCalls.ShouldBe(0);
        fixture.Handlers[0].RebuildCalls.ShouldBe(1);

        (await fixture.Lifecycle.BeginRebuildAsync(fixture.Identity, route, "another-operation")).ShouldBeTrue();
        (await fixture.Probe.InspectSelectedCurrentAsync(fixture.Identity, route, CancellationToken.None)).AlreadyCurrent.ShouldBeFalse();
        (await fixture.Lifecycle.CompleteRebuildAsync(fixture.Identity, route, "another-operation")).ShouldBeTrue();
        (await qualification.QualifyAsync(fixture.Identity, route, 3, head.SourceIncarnation, maintenance, true)).Activated.ShouldBeTrue();
        await fixture.AppendPersistedSourceEventAsync();
        (await fixture.Probe.InspectSelectedCurrentAsync(fixture.Identity, route, CancellationToken.None)).AlreadyCurrent.ShouldBeFalse();
        (await fixture.ReadOnFreshReplicaAsync("owner", route)).Proof.ShouldBe(proof);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public async Task FirstOwner_LostAcquisitionReplyReleasesOnlyTheCallersFence(bool promotion, bool cancel)
    {
        using var fixture = await CreateOrdinaryFixtureAsync();
        using var caller = new CancellationTokenSource();
        string route = fixture.Catalog.OrdinaryProjectionTypes[0];
        var store = new DaprProjectionDeliveryStateStore(fixture.Backend, Options.Create(new ProjectionOptions()));
        fixture.AfterRebuildAcquired = promoted =>
        {
            if (promoted != promotion) return;
            if (cancel) caller.Cancel();
            caller.Token.ThrowIfCancellationRequested();
            throw new IOException("Lost lifecycle reply.");
        };
        Task<ProjectionSourceGuardQualificationResult> PublishAsync() => fixture.CreateQualification(store)
            .PublishFirstOwnerAsync(fixture.Identity, route, 3, fixture.Head.SourceIncarnation, ValidMaintenance(), caller.Token);
        if (cancel) await Should.ThrowAsync<OperationCanceledException>(PublishAsync);
        else (await PublishAsync()).ReasonCode.ShouldBe("delivery_state_unavailable");
        (await fixture.Lifecycle.ReadSnapshotAsync(fixture.Identity, route)).Phase.ShouldBe(ProjectionLifecyclePhase.Idle);
        fixture.Http.ReplayPreparationKeys.ShouldBeEmpty();
    }

    [Theory]
    [InlineData(":-2")]
    [InlineData(":-3")]
    public async Task FirstOwner_ChangedCatalogCannotReplaceInterruptedPreparation(string ordinal)
    {
        using var fixture = await CreateOrdinaryFixtureAsync();
        string route = fixture.Catalog.OrdinaryProjectionTypes[0];
        var store = new DaprProjectionDeliveryStateStore(fixture.Backend, Options.Create(new ProjectionOptions()));
        fixture.Backend.BeforeTrySaveByteState = (key, bytes) =>
        {
            if (!key.EndsWith(ordinal, StringComparison.Ordinal)) return;
            fixture.Backend.SeedByteStore(key, bytes);
            throw new IOException("Lost preparation reply.");
        };
        Task<ProjectionSourceGuardQualificationResult> PublishAsync() => fixture.CreateQualification(store)
            .PublishFirstOwnerAsync(fixture.Identity, route, 3, fixture.Head.SourceIncarnation, ValidMaintenance(), CancellationToken.None);
        (await PublishAsync()).ReasonCode.ShouldNotBe("owner_published");
        fixture.Backend.BeforeTrySaveByteState = null!;
        var enabled = fixture.Catalog.OrdinaryProjectionTypes.Select(name => new ProjectionDispatchRoute(fixture.Identity.Domain, name));
        string changed = ProjectionRouteCatalogFingerprint.Compute("sample", "v2",
            enabled.Select(item => item with { SourceGuard = fixture.Catalog.SourceGuardCapabilities.GetValueOrDefault(item.ProjectionType) }), enabled);
        var conflict = await Should.ThrowAsync<ProjectionDispatchValidationException>(() => fixture.Http.RetryStageAsync(changed, "v2"));
        conflict.ReasonCode.ShouldBe(ProjectionDispatchReasonCodes.DeliveryIdentityConflict);
        (await PublishAsync()).ReasonCode.ShouldBe("owner_published");
        fixture.Handlers[0].RebuildCalls.ShouldBe(1);
        AssertManifestReclaimed(fixture);
    }

    [Theory]
    [InlineData("stage")]
    [InlineData("commit")]
    [InlineData("verify")]
    [InlineData("reclaim")]
    [InlineData("rejected-cleanup")]
    public async Task FirstOwner_LostResponseNeverPreparesAnotherManifest(string interrupted)
    {
        using var fixture = await CreateOrdinaryFixtureAsync();
        string route = fixture.Catalog.OrdinaryProjectionTypes[0];
        var store = new DaprProjectionDeliveryStateStore(fixture.Backend, Options.Create(new ProjectionOptions()));
        var original = await store.ReadAsync(fixture.Identity, route);
        fixture.Http.LoseReplayResponseAfterAction = interrupted;
        fixture.Http.RejectReplayCleanup = interrupted == "rejected-cleanup";
        async Task<ProjectionSourceGuardQualificationResult> PublishAsync() => await fixture.CreateQualification(store)
            .PublishFirstOwnerAsync(fixture.Identity, route, 3, fixture.Head.SourceIncarnation, ValidMaintenance(), CancellationToken.None);
        (await PublishAsync()).ReasonCode.ShouldNotBe("owner_published");
        fixture.Handlers[0].RebuildCalls.ShouldBe(1);
        fixture.Handlers[0].ReplayGenerationOverride = "must-not-prepare";
        if (interrupted == "reclaim") AssertManifestReclaimed(fixture);
        if (interrupted == "rejected-cleanup") fixture.Http.ReplayPreparationKeys.ShouldAllBe(key => fixture.Backend.ByteStoreContains(key));
        fixture.Http.RejectReplayCleanup = false;
        var retry = await PublishAsync();
        fixture.Handlers[0].RebuildCalls.ShouldBe(1);
        (await store.ReadAsync(fixture.Identity, route)).Etag.ShouldBe(original.Etag);
        (await store.ReadAsync(fixture.Identity, route)).SourceGuard.ShouldBeNull();
        (await fixture.Lifecycle.ReadSnapshotAsync(fixture.Identity, route)).Phase.ShouldBe(ProjectionLifecyclePhase.Idle);
        retry.ReasonCode.ShouldBe("owner_published");
        AssertManifestReclaimed(fixture);
        var delayed = await Should.ThrowAsync<ProjectionDispatchValidationException>(() =>
            fixture.Http.RetryStageAsync(fixture.Catalog.CatalogFingerprint, "v1"));
        delayed.ReasonCode.ShouldBe(ProjectionDispatchReasonCodes.DeliveryReconciliationRequired);
        fixture.Handlers[0].RebuildCalls.ShouldBe(1);
        var proof = (await fixture.ReadOnFreshReplicaAsync("owner", route)).Proof.ShouldNotBeNull();
        proof.Selection.OwnerGeneration.ShouldBe(fixture.Head.SourceIncarnation);
        proof.Selection.BatchId.ShouldBe(fixture.Head.HeadMessageId);
        fixture.Handlers[1].RebuildCalls.ShouldBe(0);
    }

    [Theory]
    [InlineData("lag")]
    [InlineData("incarnation")]
    [InlineData("writer")]
    [InlineData("authority")]
    [InlineData("unenrolled")]
    [InlineData("checkpoint")]
    [InlineData("trimmed")]
    [InlineData("race")]
    [InlineData("conflict")]
    [InlineData("wrong-generation")]
    [InlineData("unconditional")]
    [InlineData("missing-selection")]
    public async Task FirstOwner_RefusesBeforePromotionAndPreservesOrdinaryState(string fault)
    {
        using var fixture = await CreateOrdinaryFixtureAsync();
        string route = fixture.Catalog.OrdinaryProjectionTypes[0];
        var store = new DaprProjectionDeliveryStateStore(fixture.Backend, Options.Create(new ProjectionOptions()));
        var maintenance = ValidMaintenance();
        string incarnation = fixture.Head.SourceIncarnation;
        switch (fault)
        {
            case "lag": await fixture.AppendPersistedSourceEventAsync(); break;
            case "incarnation": incarnation = "incorrect"; break;
            case "writer": fixture.Backend.SeedByteStore(ProjectionDeliveryStateKeys.WriterProtocol, ReadOnlyMemory<byte>.Empty); break;
            case "authority": maintenance = maintenance with { TrafficStopped = false }; break;
            case "unenrolled": route = fixture.Catalog.OrdinaryProjectionTypes[1]; break;
            case "checkpoint":
                var damaged = fixture.Rows[route] with { CompletedMessageIdDigests = [.. fixture.Rows[route].CompletedMessageIdDigests!.Reverse()] };
                fixture.Backend.SeedByteStore(ProjectionDeliveryStateKeys.GetStateKey(fixture.Identity, route),
                    JsonSerializer.SerializeToUtf8Bytes(damaged, fixture.Backend.JsonSerializerOptions));
                break;
            case "trimmed": await fixture.AdvancePersistedRetainedFloorAsync(2); break;
            case "race": fixture.BeforeSourceInspection = (4, fixture.AppendPersistedSourceEventAsync); break;
            case "conflict": (await fixture.Lifecycle.BeginRebuildAsync(fixture.Identity, route, "competing")).ShouldBeTrue(); break;
            case "wrong-generation": fixture.Handlers[0].ReplayGenerationOverride = "unbound"; break;
            case "missing-selection": fixture.Handlers[0].OmitReplaySelection = true; break;
            case "unconditional": fixture.Handlers[0].UnconditionalReplay = true; break;
        }
        byte[] before = fixture.Backend.ByteStoreValue(ProjectionDeliveryStateKeys.GetStateKey(fixture.Identity, route)).ToArray();
        string modelKey = fixture.Identity.ActorId + ":" + route + "-index";
        var prior = await fixture.Models.GetAsync<GuardedTailModel>("models", modelKey);
        var result = await fixture.CreateQualification(store).PublishFirstOwnerAsync(fixture.Identity, route,
            fixture.Head.HeadSequence, incarnation, maintenance, CancellationToken.None);
        result.ReasonCode.ShouldNotBe("owner_published");
        result.Qualified.ShouldBeFalse();
        result.Activated.ShouldBeFalse();
        fixture.Backend.ByteStoreValue(ProjectionDeliveryStateKeys.GetStateKey(fixture.Identity, route)).ShouldBe(before);
        var restored = await fixture.Models.GetAsync<GuardedTailModel>("models", modelKey);
        restored.Value.ShouldBe(prior.Value);
        // Compensation restores original contents with a new ETag after Stage.
        restored.ETag.ShouldNotBeNullOrEmpty();
        if (fault != "race") restored.ETag.ShouldBe(prior.ETag);
        (await fixture.ReadOnFreshReplicaAsync("owner", route)).Proof.ShouldBeNull();
        fixture.Handlers[1].RebuildCalls.ShouldBe(0);
        if (fault is "missing-selection" or "unconditional" or "wrong-generation")
        {
            fixture.Handlers[0].RebuildCalls.ShouldBe(1);
            fixture.Http.ReplayPreparationKeys.ShouldNotBeEmpty();
        }
        if (fault == "race") fixture.Head.HeadSequence.ShouldBe(4);
        if (fault == "conflict") (await fixture.Lifecycle.CompleteRebuildAsync(fixture.Identity, route, "competing")).ShouldBeTrue();
    }

    private static void AssertManifestReclaimed(GuardedTailProductionHarness fixture)
    {
        fixture.Http.ReplayPreparationKeys.Count.ShouldBe(2);
        fixture.Http.ReplayPreparationKeys.ShouldAllBe(key =>
            fixture.Backend.ByteStoreContains(key) == key.EndsWith(":-3", StringComparison.Ordinal));
    }

    private static async Task<GuardedTailProductionHarness> CreateOrdinaryFixtureAsync()
    {
        var fixture = await GuardedTailProductionHarness.CreateAsync(3, 3, 2, "full-replay-v1",
            unguardedLastRoute: true, ordinaryFirstRoute: true);
        await fixture.UseProductionOwnersAsync(activateGuard: false);
        return fixture;
    }
}
