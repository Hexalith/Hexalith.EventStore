using Dapr.Actors;
using Dapr.Actors.Client;
using Dapr.Actors.Runtime;

using Hexalith.EventStore.Contracts.Effects;
using Hexalith.EventStore.Contracts.Identity;
using Hexalith.EventStore.Server.Actors;
using Hexalith.EventStore.Server.Commands;
using Hexalith.EventStore.Server.Events;
using Hexalith.EventStore.Server.Projections;
using Hexalith.EventStore.Server.Tests.TestUtilities;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;

using NSubstitute;

using Shouldly;

using static Hexalith.EventStore.Server.Tests.Actors.AggregateActorTestHelper;

namespace Hexalith.EventStore.Server.Tests.Actors;

/// <summary>
/// Verifies that <see cref="AggregateActor.EraseTrustedEffectEvidenceAsync"/> settles the
/// shared-projection source write fence on every exit path after <c>BeginWriteAsync</c> without
/// recording false erasure tombstones or masking primary failures.
/// </summary>
public sealed class AggregateActorErasureWriteFenceTests
{
    private static readonly DateTimeOffset _now = new(2026, 12, 13, 12, 0, 0, TimeSpan.Zero);

    /// <summary>
    /// Verifies that every pre-erasure validation failure after <c>BeginWriteAsync</c> settles the
    /// erasure write intent using <see cref="CancellationToken.None"/>, records no erasure tombstone,
    /// preserves the original <see cref="InvalidOperationException"/> even when cleanup fails, and
    /// logs warning EventId 2034 if settlement throws.
    /// </summary>
    /// <param name="scenario">The pre-erasure validation failure scenario.</param>
    /// <param name="expectedMessage">The expected validation exception message.</param>
    /// <param name="completeThrows">Whether <c>CompleteWriteAsync</c> throws during cleanup.</param>
    [Theory]
    [InlineData("incomplete-receipt-inventory", "Trusted effect erasure inventory is incomplete.", false)]
    [InlineData("incomplete-receipt-inventory", "Trusted effect erasure inventory is incomplete.", true)]
    [InlineData("incomplete-collision-inventory", "Trusted effect erasure inventory is incomplete.", false)]
    [InlineData("incomplete-collision-inventory", "Trusted effect erasure inventory is incomplete.", true)]
    [InlineData("unindexed-receipt", "Trusted effect receipt is missing from its durable index.", false)]
    [InlineData("unindexed-receipt", "Trusted effect receipt is missing from its durable index.", true)]
    [InlineData("pending-publication", "Aggregate publication or command work remains pending.", false)]
    [InlineData("pending-publication", "Aggregate publication or command work remains pending.", true)]
    [InlineData("pending-commands", "Aggregate publication or command work remains pending.", false)]
    [InlineData("pending-commands", "Aggregate publication or command work remains pending.", true)]
    [InlineData("corrupt-negative-sequence", "Aggregate stream metadata is corrupt.", false)]
    [InlineData("corrupt-negative-sequence", "Aggregate stream metadata is corrupt.", true)]
    [InlineData("corrupt-negative-revision", "Aggregate stream metadata is corrupt.", false)]
    [InlineData("corrupt-negative-revision", "Aggregate stream metadata is corrupt.", true)]
    [InlineData("corrupt-max-revision", "Aggregate stream metadata is corrupt.", false)]
    [InlineData("corrupt-max-revision", "Aggregate stream metadata is corrupt.", true)]
    [InlineData("corrupt-regressed-sequence", "Aggregate stream metadata is corrupt.", false)]
    [InlineData("corrupt-regressed-sequence", "Aggregate stream metadata is corrupt.", true)]
    [InlineData("missing-final-event", "Aggregate erasure has no authoritative final event position.", false)]
    [InlineData("missing-final-event", "Aggregate erasure has no authoritative final event position.", true)]
    [InlineData("nonpositive-final-event-position", "Aggregate erasure has no authoritative final event position.", false)]
    [InlineData("nonpositive-final-event-position", "Aggregate erasure has no authoritative final event position.", true)]
    [InlineData("frozen-head-mismatch", "Aggregate erasure progress disagrees with the frozen stream head.", false)]
    [InlineData("frozen-head-mismatch", "Aggregate erasure progress disagrees with the frozen stream head.", true)]
    public async Task EraseTrustedEffectEvidenceAsync_WhenPreCommitValidationFails_SettlesIntentWithoutErasureTombstone(
        string scenario,
        string expectedMessage,
        bool completeThrows)
    {
        (EffectIdentity identity, AggregateIdentity target) = TargetIdentity();
        string effectId = EffectIdentityCodec.ComputeEffectId(identity);
        var state = new FaultInjectingActorStateManager();
        await SeedValidationFailureStateAsync(state, scenario, identity, target, effectId);

        string? begunIntentId = null;
        ISharedProjectionSourceWriteFence fence = Substitute.For<ISharedProjectionSourceWriteFence>();
        _ = fence.BeginWriteAsync(
                Arg.Any<AggregateIdentity>(),
                Arg.Any<string>(),
                Arg.Any<bool>(),
                Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                begunIntentId = call.ArgAt<string>(1);
                return Task.CompletedTask;
            });
        _ = fence.CompleteWriteAsync(
                Arg.Any<AggregateIdentity>(),
                Arg.Any<string>(),
                Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                call.ArgAt<AggregateIdentity>(0).ShouldBe(target);
                call.ArgAt<string>(1).ShouldBe(begunIntentId);
                call.ArgAt<CancellationToken>(2).ShouldBe(CancellationToken.None);
                return completeThrows
                    ? Task.FromException(new TimeoutException("Roster settlement timed out."))
                    : Task.CompletedTask;
            });

        using StaticIdempotencyDigestKeyProvider keys = CreateKeys();
        ITrustedEffectErasureAuthority authority = new TrustedEffectErasureCapability(keys, new FakeTimeProvider(_now));
        using ServiceProvider services = CreateServices(fence, target.Domain);
        ActorTestContext context = CreateActor(
            stateManager: state,
            trustedEffectErasureAuthority: authority,
            serviceProvider: services);

        TrustedEffectAggregateErasure request = await SignedErasureAsync(authority, identity);
        InvalidOperationException exception = await Should.ThrowAsync<InvalidOperationException>(
            () => context.Actor.EraseTrustedEffectEvidenceAsync(request));

        exception.Message.ShouldBe(expectedMessage);
        begunIntentId.ShouldNotBeNullOrWhiteSpace();
        await fence.Received(1).BeginWriteAsync(
            target,
            begunIntentId,
            true,
            Arg.Any<CancellationToken>());
        await fence.Received(1).CompleteWriteAsync(
            target,
            begunIntentId,
            CancellationToken.None);

        // No erasure commit or false erasure tombstone may exist.
        IReadOnlyDictionary<string, object> committed = state.CreateCommittedView();
        if (committed.TryGetValue(TrustedEffectErasureProgress.StateName, out object? progressObj))
        {
            progressObj.ShouldBeOfType<TrustedEffectErasureProgress>().Completed.ShouldBeFalse();
        }

        if (scenario is not ("corrupt-negative-sequence" or "corrupt-negative-revision"))
        {
            AggregateStreamMetadata streamMetadata = await context.Actor.GetStreamMetadataAsync();
            streamMetadata.Erased.ShouldBeFalse();
            streamMetadata.ErasedPosition.ShouldBe(0);
        }

        if (completeThrows)
        {
            context.Logger.Received(1).Log(
                LogLevel.Warning,
                Arg.Is<EventId>(id => id.Id == 2034),
                Arg.Any<object>(),
                Arg.Any<Exception?>(),
                Arg.Any<Func<object, Exception?, string>>());
        }
        else
        {
            context.Logger.DidNotReceive().Log(
                LogLevel.Warning,
                Arg.Is<EventId>(id => id.Id == 2034),
                Arg.Any<object>(),
                Arg.Any<Exception?>(),
                Arg.Any<Func<object, Exception?, string>>());
        }
    }

    /// <summary>
    /// Verifies that a successful fenced erasure settles <c>CompleteWriteAsync</c> exactly once,
    /// only after the erasure commit persists <c>Completed = true</c> and the authoritative global
    /// tombstone position.
    /// </summary>
    [Fact]
    public async Task EraseTrustedEffectEvidenceAsync_SuccessfulFencedErasure_SettlesIntentOnceAfterCommitWithAuthoritativeTombstone()
    {
        (EffectIdentity identity, AggregateIdentity target) = TargetIdentity();
        var state = new FaultInjectingActorStateManager();
        await state.SeedCommittedStateAsync(new Dictionary<string, object>
        {
            [target.MetadataKey] = new AggregateMetadata(1, _now, null),
            [target.EventStreamKeyPrefix + "1"] = CreateEvent(target, 1, 42),
        });

        var timeline = new List<string>();
        string? begunIntentId = null;
        int completeCalls = 0;

        ISharedProjectionSourceWriteFence fence = Substitute.For<ISharedProjectionSourceWriteFence>();
        _ = fence.BeginWriteAsync(
                Arg.Any<AggregateIdentity>(),
                Arg.Any<string>(),
                Arg.Any<bool>(),
                Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                begunIntentId = call.ArgAt<string>(1);
                timeline.Add("BeginWrite");
                return Task.CompletedTask;
            });
        _ = fence.CompleteWriteAsync(
                Arg.Any<AggregateIdentity>(),
                Arg.Any<string>(),
                Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                completeCalls++;
                call.ArgAt<AggregateIdentity>(0).ShouldBe(target);
                call.ArgAt<string>(1).ShouldBe(begunIntentId);
                call.ArgAt<CancellationToken>(2).ShouldBe(CancellationToken.None);
                TrustedEffectErasureProgress committedProgress = state.CreateCommittedView()[TrustedEffectErasureProgress.StateName]
                    .ShouldBeOfType<TrustedEffectErasureProgress>();
                committedProgress.Completed.ShouldBeTrue();
                committedProgress.LastGlobalPosition.ShouldBe(42);
                state.CreateCommittedView().Keys.ShouldNotContain(target.MetadataKey);
                timeline.Add("CompleteWrite");
                return Task.CompletedTask;
            });

        // SaveState calls: 1 = initial progress, 2 = SourceErasurePending, 3 = event batch removal, 4 = final Completed = true commit.
        state.ActBeforeCall("SaveState", 4, manager =>
        {
            completeCalls.ShouldBe(0);
            manager.CreateCommittedView()[TrustedEffectErasureProgress.StateName]
                .ShouldBeOfType<TrustedEffectErasureProgress>()
                .Completed.ShouldBeFalse();
            timeline.Add("BeforeFinalCommitSave");
            return Task.CompletedTask;
        });

        using StaticIdempotencyDigestKeyProvider keys = CreateKeys();
        ITrustedEffectErasureAuthority authority = new TrustedEffectErasureCapability(keys, new FakeTimeProvider(_now));
        using ServiceProvider services = CreateServices(fence, target.Domain);
        ActorTestContext context = CreateActor(
            stateManager: state,
            trustedEffectErasureAuthority: authority,
            serviceProvider: services);

        await context.Actor.EraseTrustedEffectEvidenceAsync(await SignedErasureAsync(authority, identity));

        timeline.ShouldBe(["BeginWrite", "BeforeFinalCommitSave", "CompleteWrite"]);
        completeCalls.ShouldBe(1);
        AggregateStreamMetadata metadata = await context.Actor.GetStreamMetadataAsync();
        metadata.Exists.ShouldBeFalse();
        metadata.Erased.ShouldBeTrue();
        metadata.ErasedPosition.ShouldBe(42);
        await fence.Received(1).BeginWriteAsync(target, begunIntentId!, true, Arg.Any<CancellationToken>());
        await fence.Received(1).CompleteWriteAsync(target, begunIntentId!, CancellationToken.None);
    }

    /// <summary>
    /// Verifies that if <c>CompleteWriteAsync</c> throws after erasure has already committed,
    /// the committed erasure and authoritative tombstone position are preserved, no double
    /// settlement is attempted, and warning EventId 2034 is logged.
    /// </summary>
    [Fact]
    public async Task EraseTrustedEffectEvidenceAsync_WhenCompleteWriteThrowsAfterCommit_PreservesCommittedErasureAndLogsWarning()
    {
        (EffectIdentity identity, AggregateIdentity target) = TargetIdentity();
        var state = new FaultInjectingActorStateManager();
        await state.SeedCommittedStateAsync(new Dictionary<string, object>
        {
            [target.MetadataKey] = new AggregateMetadata(1, _now, null),
            [target.EventStreamKeyPrefix + "1"] = CreateEvent(target, 1, 42),
        });

        ISharedProjectionSourceWriteFence fence = Substitute.For<ISharedProjectionSourceWriteFence>();
        _ = fence.CompleteWriteAsync(
                Arg.Any<AggregateIdentity>(),
                Arg.Any<string>(),
                Arg.Any<CancellationToken>())
            .Returns(Task.FromException(new InvalidOperationException("Transient roster settlement failure.")));

        using StaticIdempotencyDigestKeyProvider keys = CreateKeys();
        ITrustedEffectErasureAuthority authority = new TrustedEffectErasureCapability(keys, new FakeTimeProvider(_now));
        using ServiceProvider services = CreateServices(fence, target.Domain);
        ActorTestContext context = CreateActor(
            stateManager: state,
            trustedEffectErasureAuthority: authority,
            serviceProvider: services);

        await context.Actor.EraseTrustedEffectEvidenceAsync(await SignedErasureAsync(authority, identity));

        AggregateStreamMetadata metadata = await context.Actor.GetStreamMetadataAsync();
        metadata.Erased.ShouldBeTrue();
        metadata.ErasedPosition.ShouldBe(42);
        await fence.Received(1).CompleteWriteAsync(target, Arg.Any<string>(), CancellationToken.None);
        context.Logger.Received(1).Log(
            LogLevel.Warning,
            Arg.Is<EventId>(id => id.Id == 2034),
            Arg.Any<object>(),
            Arg.Any<Exception?>(),
            Arg.Any<Func<object, Exception?, string>>());
    }

    /// <summary>
    /// Verifies that if <c>BeginWriteAsync</c> rejects the erasure, <c>CompleteWriteAsync</c> is
    /// not called and actor state remains untouched.
    /// </summary>
    [Fact]
    public async Task EraseTrustedEffectEvidenceAsync_WhenBeginWriteThrows_DoesNotCallCompleteWrite()
    {
        (EffectIdentity identity, AggregateIdentity target) = TargetIdentity();
        var state = new FaultInjectingActorStateManager();
        await state.SeedCommittedStateAsync(new Dictionary<string, object>
        {
            [target.MetadataKey] = new AggregateMetadata(1, _now, null),
            [target.EventStreamKeyPrefix + "1"] = CreateEvent(target, 1, 42),
        });

        ISharedProjectionSourceWriteFence fence = Substitute.For<ISharedProjectionSourceWriteFence>();
        _ = fence.BeginWriteAsync(
                Arg.Any<AggregateIdentity>(),
                Arg.Any<string>(),
                Arg.Any<bool>(),
                Arg.Any<CancellationToken>())
            .Returns(Task.FromException(new InvalidOperationException("Shared projection source roster rejected this write.")));

        using StaticIdempotencyDigestKeyProvider keys = CreateKeys();
        ITrustedEffectErasureAuthority authority = new TrustedEffectErasureCapability(keys, new FakeTimeProvider(_now));
        using ServiceProvider services = CreateServices(fence, target.Domain);
        ActorTestContext context = CreateActor(
            stateManager: state,
            trustedEffectErasureAuthority: authority,
            serviceProvider: services);

        _ = await Should.ThrowAsync<InvalidOperationException>(
            async () => await context.Actor.EraseTrustedEffectEvidenceAsync(await SignedErasureAsync(authority, identity)));

        await fence.Received(1).BeginWriteAsync(target, Arg.Any<string>(), true, Arg.Any<CancellationToken>());
        await fence.DidNotReceiveWithAnyArgs().CompleteWriteAsync(default!, default!, default);
        state.CreateCommittedView().Keys.ShouldContain(target.MetadataKey);
        state.CreateCommittedView().Keys.ShouldNotContain(TrustedEffectErasureProgress.StateName);
    }

    /// <summary>
    /// Verifies that when a mid-erasure save fails (before or after <c>SourceErasurePending</c> is
    /// persisted), the failed attempt's write intent is settled with <see cref="CancellationToken.None"/>,
    /// the original <see cref="IOException"/> propagates, and a subsequent retry with a new nonce
    /// settles its own intent and completes with the authoritative tombstone position.
    /// </summary>
    /// <param name="faultSaveCall">The 1-based <c>SaveState</c> call index to fault (2 = pending mark, 3 = event batch deletion).</param>
    [Theory]
    [InlineData(2)]
    [InlineData(3)]
    public async Task EraseTrustedEffectEvidenceAsync_WhenMidErasureSaveFails_SettlesIntentAndAllowsCleanRetry(
        int faultSaveCall)
    {
        (EffectIdentity identity, AggregateIdentity target) = TargetIdentity();
        var state = new FaultInjectingActorStateManager();
        await state.SeedCommittedStateAsync(new Dictionary<string, object>
        {
            [target.MetadataKey] = new AggregateMetadata(1, _now, null),
            [target.EventStreamKeyPrefix + "1"] = CreateEvent(target, 1, 99),
        });
        state.FaultOnCall("SaveState", faultSaveCall, new IOException("simulated mid-erasure save failure"));

        var begunIntents = new List<string>();
        var completedIntents = new List<string>();
        ISharedProjectionSourceWriteFence fence = Substitute.For<ISharedProjectionSourceWriteFence>();
        _ = fence.BeginWriteAsync(
                Arg.Any<AggregateIdentity>(),
                Arg.Any<string>(),
                Arg.Any<bool>(),
                Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                begunIntents.Add(call.ArgAt<string>(1));
                return Task.CompletedTask;
            });
        _ = fence.CompleteWriteAsync(
                Arg.Any<AggregateIdentity>(),
                Arg.Any<string>(),
                Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                call.ArgAt<CancellationToken>(2).ShouldBe(CancellationToken.None);
                completedIntents.Add(call.ArgAt<string>(1));
                return Task.CompletedTask;
            });

        using StaticIdempotencyDigestKeyProvider keys = CreateKeys();
        ITrustedEffectErasureAuthority authority = new TrustedEffectErasureCapability(keys, new FakeTimeProvider(_now));
        using ServiceProvider services = CreateServices(fence, target.Domain);
        ActorTestContext context = CreateActor(
            stateManager: state,
            trustedEffectErasureAuthority: authority,
            serviceProvider: services);

        _ = await Should.ThrowAsync<IOException>(
            async () => await context.Actor.EraseTrustedEffectEvidenceAsync(await SignedErasureAsync(authority, identity)));

        begunIntents.Count.ShouldBe(1);
        completedIntents.ShouldBe([begunIntents[0]]);

        await context.Actor.EraseTrustedEffectEvidenceAsync(await SignedErasureAsync(authority, identity));

        begunIntents.Count.ShouldBe(2);
        begunIntents[1].ShouldNotBe(begunIntents[0]);
        completedIntents.ShouldBe(begunIntents);
        AggregateStreamMetadata metadata = await context.Actor.GetStreamMetadataAsync();
        metadata.Erased.ShouldBeTrue();
        metadata.ErasedPosition.ShouldBe(99);
    }

    /// <summary>
    /// End-to-end proof against a real <see cref="SharedProjectionSourceRosterActor"/> and
    /// <see cref="DaprSharedProjectionSourceWriteFence"/> that a pre-erasure validation failure
    /// leaves zero pending intents on the roster (unblocking capture immediately) and allows a
    /// retry with a new nonce to complete cleanly.
    /// </summary>
    [Fact]
    public async Task EraseTrustedEffectEvidenceAsync_WithRealRosterActor_ValidationFailureLeavesNoPendingIntentAndUnblocksCaptureAndRetry()
    {
        (EffectIdentity identity, AggregateIdentity target) = TargetIdentity();
        var scope = new SharedProjectionSourceScope(target.TenantId, target.Domain);

        IInstallationCoverageAuthority coverageAuthority = Substitute.For<IInstallationCoverageAuthority>();
        _ = coverageAuthority.AuthorizeInstallationAsync(Arg.Any<SharedProjectionSourceInstallation>()).Returns(true);
        _ = coverageAuthority.AuthorizeWriteAsync(scope, target, Arg.Any<string>()).Returns(true);
        _ = coverageAuthority.AuthorizeCaptureAsync(scope, Arg.Any<string>()).Returns(true);

        var rosterState = new FaultInjectingActorStateManager();
        var rosterActor = new SharedProjectionSourceRosterActor(
            ActorHost.CreateForTest<SharedProjectionSourceRosterActor>(
                new ActorTestOptions { ActorId = new ActorId(scope.ActorId) }),
            coverageAuthority);
        ActorStateManagerTestHelper.SetStateManager(rosterActor, rosterState);
        (await rosterActor.InstallAsync(new SharedProjectionSourceInstallation(
            scope,
            "coverage-receipt",
            "writer-enforcement-receipt",
            IsCleanInstall: false,
            [target]))).ShouldBeTrue();

        IActorProxyFactory proxies = Substitute.For<IActorProxyFactory>();
        _ = proxies.CreateActorProxy<ISharedProjectionSourceRosterActor>(
                Arg.Is<ActorId>(id => id.GetId() == scope.ActorId),
                SharedProjectionSourceRosterActor.ActorTypeName)
            .Returns(rosterActor);
        var fence = new DaprSharedProjectionSourceWriteFence(proxies);

        var actorState = new FaultInjectingActorStateManager();
        await actorState.SeedCommittedStateAsync(new Dictionary<string, object>
        {
            [target.MetadataKey] = new AggregateMetadata(1, _now, null),
            [target.EventStreamKeyPrefix + "1"] = CreateEvent(target, 1, 42),
            ["pending_command_count"] = 1,
        });

        using StaticIdempotencyDigestKeyProvider keys = CreateKeys();
        ITrustedEffectErasureAuthority authority = new TrustedEffectErasureCapability(keys, new FakeTimeProvider(_now));
        using ServiceProvider services = CreateServices(fence, target.Domain);
        ActorTestContext context = CreateActor(
            stateManager: actorState,
            trustedEffectErasureAuthority: authority,
            serviceProvider: services);

        // Attempt 1 fails validation because a command is still pending.
        InvalidOperationException validationError = await Should.ThrowAsync<InvalidOperationException>(
            async () => await context.Actor.EraseTrustedEffectEvidenceAsync(await SignedErasureAsync(authority, identity)));
        validationError.Message.ShouldBe("Aggregate publication or command work remains pending.");

        // The roster must have zero leaked pending intents, so a capture can begin immediately.
        IReadOnlyList<SharedProjectionSourcePendingWrite>? pendingAfterFailure =
            await rosterActor.ReadPendingWritesAsync(scope, "capture-after-validation-failure");
        pendingAfterFailure.ShouldNotBeNull();
        pendingAfterFailure.ShouldBeEmpty();
        long? captureRevision = await rosterActor.BeginCaptureAsync(scope, "capture-after-validation-failure");
        captureRevision.ShouldNotBeNull();
        (await rosterActor.AbortUnsealedCaptureAsync(scope, "capture-after-validation-failure")).ShouldBeTrue();

        // Once pending work clears, retry with a new nonce succeeds and leaves zero pending intents.
        await actorState.SeedCommittedStateAsync(new Dictionary<string, object>
        {
            ["pending_command_count"] = 0,
        });
        await context.Actor.EraseTrustedEffectEvidenceAsync(await SignedErasureAsync(authority, identity));

        IReadOnlyList<SharedProjectionSourcePendingWrite>? pendingAfterRetry =
            await rosterActor.ReadPendingWritesAsync(scope, "capture-after-retry");
        pendingAfterRetry.ShouldNotBeNull();
        pendingAfterRetry.ShouldBeEmpty();
        AggregateStreamMetadata metadata = await context.Actor.GetStreamMetadataAsync();
        metadata.Erased.ShouldBeTrue();
        metadata.ErasedPosition.ShouldBe(42);
    }

    private static async Task SeedValidationFailureStateAsync(
        FaultInjectingActorStateManager state,
        string scenario,
        EffectIdentity identity,
        AggregateIdentity target,
        string effectId)
    {
        var seed = new Dictionary<string, object>
        {
            [target.MetadataKey] = new AggregateMetadata(1, _now, null),
            [target.EventStreamKeyPrefix + "1"] = CreateEvent(target, 1, 42),
        };

        switch (scenario)
        {
            case "incomplete-receipt-inventory":
                seed[TrustedEffectEvidenceIndex.StateName] = new TrustedEffectEvidenceIndex(
                    ["effect_receipt_" + effectId, "effect_receipt_unlisted"],
                    []);
                break;

            case "incomplete-collision-inventory":
                seed[TrustedEffectEvidenceIndex.StateName] = new TrustedEffectEvidenceIndex(
                    [],
                    ["effect_collision_other-effect_digest"]);
                break;

            case "unindexed-receipt":
                seed["effect_receipt_" + effectId] = new EffectReceipt(
                    effectId,
                    identity,
                    "DIGEST",
                    TrustedEffectDisposition.Success,
                    "reactor",
                    "date-resume",
                    "source-cause",
                    null);
                break;

            case "pending-publication":
                seed[UnpublishedPublicationIndex.StateKey] = new UnpublishedPublicationIndex(
                    [new UnpublishedPublicationEntry("msg-1", "corr-1", _now)]);
                break;

            case "pending-commands":
                seed["pending_command_count"] = 1;
                break;

            case "corrupt-negative-sequence":
                seed[target.MetadataKey] = new AggregateMetadata(-1, _now, null);
                break;

            case "corrupt-negative-revision":
                seed[target.MetadataKey] = new AggregateMetadata(1, _now, null) { StateRevision = -1 };
                break;

            case "corrupt-max-revision":
                seed[target.MetadataKey] = new AggregateMetadata(1, _now, null) { StateRevision = long.MaxValue };
                break;

            case "corrupt-regressed-sequence":
                seed[target.MetadataKey] = new AggregateMetadata(1, _now, null);
                seed[TrustedEffectErasureProgress.StateName] = new TrustedEffectErasureProgress(
                    LastSequence: 5,
                    NextSequence: 1,
                    Completed: false,
                    CapabilityNonce: new string('A', 32));
                break;

            case "missing-final-event":
                _ = seed.Remove(target.EventStreamKeyPrefix + "1");
                break;

            case "nonpositive-final-event-position":
                seed[target.EventStreamKeyPrefix + "1"] = CreateEvent(target, 1, 0);
                break;

            case "frozen-head-mismatch":
                seed[target.MetadataKey] = new AggregateMetadata(3, _now, null) { SourceErasurePending = true };
                seed[TrustedEffectErasureProgress.StateName] = new TrustedEffectErasureProgress(
                    LastSequence: 2,
                    NextSequence: 1,
                    Completed: false,
                    CapabilityNonce: new string('B', 32));
                break;

            default:
                throw new ArgumentOutOfRangeException(nameof(scenario), scenario, "Unknown validation scenario.");
        }

        await state.SeedCommittedStateAsync(seed);
    }

    private static EventEnvelope CreateEvent(AggregateIdentity target, long sequence, long globalPosition)
        => new(
            "event-" + sequence,
            target.AggregateId,
            "work-item",
            target.TenantId,
            target.Domain,
            sequence,
            globalPosition,
            _now,
            "correlation-a",
            "cause-a",
            "operator-a",
            "v1",
            "Occurred",
            1,
            "json",
            [],
            null);

    private static (EffectIdentity Identity, AggregateIdentity Target) TargetIdentity()
    {
        var identity = new EffectIdentity(
            "test-tenant",
            "test-domain",
            "source-001",
            1,
            EffectKindCatalog.DateResume,
            "test-domain",
            "agg-001",
            0);
        return (identity, new AggregateIdentity(identity.Tenant, identity.TargetDomain, identity.TargetAggregate));
    }

    private static StaticIdempotencyDigestKeyProvider CreateKeys()
        => new(
            "test-v1",
            new Dictionary<string, byte[]>
            {
                ["test-v1"] = Enumerable.Repeat((byte)7, 32).ToArray(),
            },
            []);

    private static async Task<TrustedEffectAggregateErasure> SignedErasureAsync(
        ITrustedEffectErasureAuthority authority,
        EffectIdentity identity)
    {
        TrustedEffectAggregateErasure unsigned = TrustedEffectErasureInventory.Build(
                identity.Tenant,
                [identity],
                _now.AddDays(-401),
                _now)
            .Single(request => request.Aggregate == identity.TargetAggregate);
        return unsigned with { Capability = await authority.IssueAsync(unsigned) };
    }

    private static ServiceProvider CreateServices(ISharedProjectionSourceWriteFence fence, string enabledDomain)
        => new ServiceCollection()
            .AddSingleton(fence)
            .AddSingleton(Options.Create(new SharedProjectionSourceCaptureOptions
            {
                EnabledDomains = [enabledDomain],
            }))
            .BuildServiceProvider();
}
