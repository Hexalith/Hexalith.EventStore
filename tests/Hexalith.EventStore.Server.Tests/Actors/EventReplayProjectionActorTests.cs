
using System.Text.Json;

using Dapr.Actors;
using Dapr.Actors.Runtime;

using Hexalith.EventStore.Client.Projections;
using Hexalith.EventStore.Contracts.Queries;
using Hexalith.EventStore.Server.Actors;
using Hexalith.EventStore.Server.Queries;
using Hexalith.EventStore.Server.Tests.TestUtilities;

using Microsoft.Extensions.Logging;

using NSubstitute;

using Shouldly;

namespace Hexalith.EventStore.Server.Tests.Actors;

public partial class EventReplayProjectionActorTests {
    private const string ActorIdString = "GetCounterValue:tenant-a:counter-1";
    private const string TestProjectionType = "counter-projection";
    private const string TestTenantId = "tenant-a";

    private static (EventReplayProjectionActor Actor, IActorStateManager StateManager, IProjectionChangeNotifier Notifier, IETagService ETagService) CreateActor() {
        IActorStateManager stateManager = Substitute.For<IActorStateManager>();
        ILogger<EventReplayProjectionActor> logger = Substitute.For<ILogger<EventReplayProjectionActor>>();
        _ = logger.IsEnabled(Arg.Any<LogLevel>()).Returns(true);
        IETagService eTagService = Substitute.For<IETagService>();
        IProjectionChangeNotifier notifier = Substitute.For<IProjectionChangeNotifier>();

        var host = ActorHost.CreateForTest<EventReplayProjectionActor>(
            new ActorTestOptions { ActorId = new ActorId(ActorIdString) });

        var actor = new EventReplayProjectionActor(host, eTagService, notifier, logger);

        ActorStateManagerTestHelper.SetStateManager(actor, stateManager);

        return (actor, stateManager, notifier, eTagService);
    }

    private static ProjectionState CreateTestState(string? projectionType = null, string? tenantId = null) {
        JsonElement stateJson = JsonDocument.Parse("{\"count\":42}").RootElement;
        return ProjectionState.FromJsonElement(
            projectionType ?? TestProjectionType,
            tenantId ?? TestTenantId,
            stateJson);
    }

    private static QueryEnvelope CreateTestEnvelope(QueryPagingOptions? paging = null) => new(
        tenantId: TestTenantId,
        domain: "counter",
        aggregateId: "counter-1",
        queryType: "GetCounterValue",
        payload: [1, 2, 3],
        correlationId: "corr-1",
        userId: "user-1",
        entityId: null,
        isGlobalAdmin: false,
        paging: paging);

    [Fact]
    public async Task UpdateProjectionAsync_PersistsStateToActorState() {
        (EventReplayProjectionActor actor, IActorStateManager stateManager, _, _) = CreateActor();
        ProjectionState state = CreateTestState();

        await actor.UpdateProjectionAsync(state);

        await stateManager.Received(1).SetStateAsync(
            EventReplayProjectionActor.ProjectionStateKey,
            state,
            Arg.Any<CancellationToken>());
        await stateManager.Received(1).SaveStateAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task StageProjectionAsync_PersistsCandidateWithoutChangingLiveState() {
        (EventReplayProjectionActor actor, IActorStateManager stateManager, IProjectionChangeNotifier notifier, _) = CreateActor();
        ProjectionState state = CreateTestState();
        var candidate = new ProjectionRebuildCandidate("operation-1", state);
        _ = stateManager.TryGetStateAsync<ProjectionRebuildCandidate>(
                EventReplayProjectionActor.ProjectionRebuildCandidateKey,
                Arg.Any<CancellationToken>())
            .Returns(new ConditionalValue<ProjectionRebuildCandidate>(false, default!));

        await actor.StageProjectionAsync(candidate);

        await stateManager.Received(1).SetStateAsync(
            EventReplayProjectionActor.ProjectionRebuildCandidateKey,
            candidate,
            Arg.Any<CancellationToken>());
        await stateManager.DidNotReceive().SetStateAsync(
            EventReplayProjectionActor.ProjectionStateKey,
            Arg.Any<ProjectionState>(),
            Arg.Any<CancellationToken>());
        await notifier.DidNotReceiveWithAnyArgs().NotifyProjectionChangedAsync(default!, default!, default, default);
    }

    [Fact]
    public async Task PromoteProjectionAsync_MatchingCandidateSwapsLiveStateBeforeNotification() {
        (EventReplayProjectionActor actor, IActorStateManager stateManager, IProjectionChangeNotifier notifier, _) = CreateActor();
        ProjectionState state = CreateTestState();
        var candidate = new ProjectionRebuildCandidate("operation-1", state);
        _ = stateManager.TryGetStateAsync<ProjectionRebuildCandidate>(
                EventReplayProjectionActor.ProjectionRebuildCandidateKey,
                Arg.Any<CancellationToken>())
            .Returns(new ConditionalValue<ProjectionRebuildCandidate>(true, candidate));

        bool promoted = await actor.PromoteProjectionAsync(new ProjectionRebuildCandidateOperation("operation-1"));

        promoted.ShouldBeTrue();
        Received.InOrder(() => {
            _ = stateManager.SetStateAsync(
                EventReplayProjectionActor.ProjectionStateKey,
                state,
                Arg.Any<CancellationToken>());
            _ = stateManager.RemoveStateAsync(
                EventReplayProjectionActor.ProjectionRebuildCandidateKey,
                Arg.Any<CancellationToken>());
            _ = stateManager.SaveStateAsync(Arg.Any<CancellationToken>());
            _ = notifier.NotifyProjectionChangedAsync(
                TestProjectionType,
                TestTenantId,
                Arg.Any<string?>(),
                Arg.Any<CancellationToken>());
        });
    }

    [Fact]
    public async Task UpdateProjectionAsync_WithCancellationToken_PassesTokenToActorStateAndNotifier() {
        (EventReplayProjectionActor actor, IActorStateManager stateManager, IProjectionChangeNotifier notifier, _) = CreateActor();
        ProjectionState state = CreateTestState();
        using var cts = new CancellationTokenSource();

        await actor.UpdateProjectionAsync(state, cts.Token);

        await stateManager.Received(1).SetStateAsync(
            EventReplayProjectionActor.ProjectionStateKey,
            state,
            Arg.Is<CancellationToken>(token => token == cts.Token));
        await stateManager.Received(1).SaveStateAsync(Arg.Is<CancellationToken>(token => token == cts.Token));
        await notifier.Received(1).NotifyProjectionChangedAsync(
            TestProjectionType,
            TestTenantId,
            null,
            Arg.Is<CancellationToken>(token => token == cts.Token));
    }

    [Fact]
    public async Task UpdateProjectionAsync_TriggersNotification() {
        (EventReplayProjectionActor actor, _, IProjectionChangeNotifier notifier, _) = CreateActor();
        ProjectionState state = CreateTestState();

        await actor.UpdateProjectionAsync(state);

        await notifier.Received(1).NotifyProjectionChangedAsync(
            TestProjectionType,
            TestTenantId,
            Arg.Any<string?>(),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task UpdateProjectionAsync_SavesBeforeNotifying() {
        (EventReplayProjectionActor actor, IActorStateManager stateManager, IProjectionChangeNotifier notifier, _) = CreateActor();
        ProjectionState state = CreateTestState();
        var callOrder = new List<string>();

        _ = stateManager.SaveStateAsync(Arg.Any<CancellationToken>())
            .Returns(callInfo => {
                callOrder.Add("SaveState");
                return Task.CompletedTask;
            });

        _ = notifier.NotifyProjectionChangedAsync(
            Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string?>(), Arg.Any<CancellationToken>())
            .Returns(callInfo => {
                callOrder.Add("Notify");
                return Task.CompletedTask;
            });

        await actor.UpdateProjectionAsync(state);

        callOrder.Count.ShouldBe(2);
        callOrder[0].ShouldBe("SaveState");
        callOrder[1].ShouldBe("Notify");
    }

    [Fact]
    public async Task UpdateProjectionAsync_NullState_ThrowsArgumentNull() {
        (EventReplayProjectionActor actor, _, _, _) = CreateActor();

        _ = await Should.ThrowAsync<ArgumentNullException>(
            () => actor.UpdateProjectionAsync(null!));
    }

    [Fact]
    public async Task UpdateProjectionAsync_EmptyProjectionType_ThrowsArgumentException() {
        (EventReplayProjectionActor actor, _, _, _) = CreateActor();
        ProjectionState state = CreateTestState(projectionType: " ");

        _ = await Should.ThrowAsync<ArgumentException>(
            () => actor.UpdateProjectionAsync(state));
    }

    [Fact]
    public async Task UpdateProjectionAsync_EmptyTenantId_ThrowsArgumentException() {
        (EventReplayProjectionActor actor, _, _, _) = CreateActor();
        ProjectionState state = CreateTestState(tenantId: " ");

        _ = await Should.ThrowAsync<ArgumentException>(
            () => actor.UpdateProjectionAsync(state));
    }

    [Fact]
    public async Task UpdateProjectionAsync_NotificationFailure_DoesNotThrow() {
        (EventReplayProjectionActor actor, IActorStateManager stateManager, IProjectionChangeNotifier notifier, _) = CreateActor();
        ProjectionState state = CreateTestState();

        _ = notifier.NotifyProjectionChangedAsync(
                Arg.Any<string>(),
                Arg.Any<string>(),
                Arg.Any<string?>(),
                Arg.Any<CancellationToken>())
            .Returns(_ => throw new InvalidOperationException("test failure"));

        await actor.UpdateProjectionAsync(state);

        await stateManager.Received(1).SaveStateAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task UpdateProjectionAsync_NotifierThrowsOperationCanceled_RethrowsAndDoesNotLogFailOpen() {
        // AC9: when the notifier rethrows OperationCanceledException, the actor's
        // catch (OperationCanceledException) { throw; } block must propagate the cancellation
        // (not convert it into a ProjectionChangeNotificationFailed fail-open log entry).
        // If the catch block were removed, the generic catch (Exception) would swallow the OCE
        // and log it as a notifier-fail-open warning instead of rethrowing.
        IActorStateManager stateManager = Substitute.For<IActorStateManager>();
        ILogger<EventReplayProjectionActor> logger = Substitute.For<ILogger<EventReplayProjectionActor>>();
        _ = logger.IsEnabled(Arg.Any<LogLevel>()).Returns(true);
        IETagService eTagService = Substitute.For<IETagService>();
        IProjectionChangeNotifier notifier = Substitute.For<IProjectionChangeNotifier>();

        var host = ActorHost.CreateForTest<EventReplayProjectionActor>(
            new ActorTestOptions { ActorId = new ActorId(ActorIdString) });
        var actor = new EventReplayProjectionActor(host, eTagService, notifier, logger);
        ActorStateManagerTestHelper.SetStateManager(actor, stateManager);

        ProjectionState state = CreateTestState();
        _ = notifier.NotifyProjectionChangedAsync(
                Arg.Any<string>(),
                Arg.Any<string>(),
                Arg.Any<string?>(),
                Arg.Any<CancellationToken>())
            .Returns(_ => throw new OperationCanceledException("notifier cancelled"));

        OperationCanceledException exception = await Should.ThrowAsync<OperationCanceledException>(
            () => actor.UpdateProjectionAsync(state));

        // The exception is OCE-derived (runtime may surface TaskCanceledException after async
        // re-throw; both are acceptable for AC9 — the requirement is non-conversion to a
        // generic notifier-failed adapter log).
        _ = exception.ShouldBeAssignableTo<OperationCanceledException>();

        // State persistence completed before notifier was invoked (notifier failure happens
        // after state save, per actor implementation).
        await stateManager.Received(1).SaveStateAsync(Arg.Any<CancellationToken>());

        // ProjectionChangeNotificationFailed (EventId 1093) must NOT be emitted: OCE rethrow
        // is the documented behavior, not fail-open.
        logger.DidNotReceive().Log(
            Arg.Any<LogLevel>(),
            Arg.Is<EventId>(id => id.Id == 1093),
            Arg.Any<object?>(),
            Arg.Any<Exception?>(),
            Arg.Any<Func<object?, Exception?, string>>()!);
    }

    [Fact]
    public async Task ExecuteQueryAsync_NoPersistedState_ReturnsFailure() {
        (EventReplayProjectionActor actor, IActorStateManager stateManager, _, IETagService eTagService) = CreateActor();
        QueryEnvelope envelope = CreateTestEnvelope();

        // Return null ETag to avoid caching and force ExecuteQueryAsync call
        _ = eTagService.GetCurrentETagAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns((string?)null);

        _ = stateManager.TryGetStateAsync<ProjectionState>(
            EventReplayProjectionActor.ProjectionStateKey, Arg.Any<CancellationToken>())
            .Returns(new ConditionalValue<ProjectionState>(false, default!));

        QueryResult result = await actor.QueryAsync(envelope);

        result.Success.ShouldBeFalse();
        result.ErrorMessage.ShouldBe(QueryAdapterFailureReason.MissingProjectionState);
    }

    [Fact]
    public async Task ExecuteQueryAsync_CursorPaging_ReturnsInvalidCursorWithoutReadingState() {
        (EventReplayProjectionActor actor, IActorStateManager stateManager, _, IETagService eTagService) = CreateActor();
        QueryEnvelope envelope = CreateTestEnvelope(new QueryPagingOptions(Cursor: "opaque-cursor"));

        _ = eTagService.GetCurrentETagAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns((string?)null);

        QueryResult result = await actor.QueryAsync(envelope);

        result.Success.ShouldBeFalse();
        result.ErrorMessage.ShouldBe(QueryAdapterFailureReason.InvalidCursor);
        _ = await stateManager.DidNotReceive().TryGetStateAsync<ProjectionState>(
            Arg.Any<string>(),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ExecuteQueryAsync_WithPersistedState_ReturnsState() {
        (EventReplayProjectionActor actor, IActorStateManager stateManager, _, IETagService eTagService) = CreateActor();
        QueryEnvelope envelope = CreateTestEnvelope();
        ProjectionState state = CreateTestState();

        // Non-null ETag triggers cache miss on first call
        _ = eTagService.GetCurrentETagAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns("etag-abc123");

        _ = stateManager.TryGetStateAsync<ProjectionState>(
            EventReplayProjectionActor.ProjectionStateKey, Arg.Any<CancellationToken>())
            .Returns(new ConditionalValue<ProjectionState>(true, state));

        QueryResult result = await actor.QueryAsync(envelope);

        result.Success.ShouldBeTrue();
        result.GetPayload().GetProperty("count").GetInt32().ShouldBe(42);
        result.ProjectionType.ShouldBe(TestProjectionType);
    }

    [Fact]
    public async Task ExecuteQueryAsync_ValidatorIsDeterministicAndBoundToReadStateBytes() {
        (EventReplayProjectionActor actor, IActorStateManager stateManager, _, IETagService eTagService) = CreateActor();
        // Forces three state reads so the stable validator is verified independently of the actor cache.
        _ = eTagService.GetCurrentETagAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns((string?)null);
        var revisionOne = new ProjectionState(TestProjectionType, TestTenantId, """{ "count": 42 }"""u8.ToArray());
        ProjectionState revisionTwo = revisionOne with { StateBytes = """{"count":43}"""u8.ToArray() };
        _ = stateManager.TryGetStateAsync<ProjectionState>(
            EventReplayProjectionActor.ProjectionStateKey, Arg.Any<CancellationToken>())
            .Returns(new ConditionalValue<ProjectionState>(true, revisionOne),
                new ConditionalValue<ProjectionState>(true, revisionOne with { StateBytes = [.. revisionOne.StateBytes] }),
                new ConditionalValue<ProjectionState>(true, revisionTwo));

        QueryEnvelope envelope = CreateTestEnvelope();
        QueryResult first = await actor.QueryAsync(envelope, TestContext.Current.CancellationToken);
        QueryResult repeated = await actor.QueryAsync(envelope, TestContext.Current.CancellationToken);
        QueryResult changed = await actor.QueryAsync(envelope, TestContext.Current.CancellationToken);

        first.GetPayload().GetProperty("count").GetInt32().ShouldBe(42);
        changed.GetPayload().GetProperty("count").GetInt32().ShouldBe(43);
        string firstTag = first.Metadata.ShouldNotBeNull().ETag.ShouldNotBeNull();
        SelfRoutingETag.TryDecode(firstTag, out string? projectionType, out string? firstDigest).ShouldBeTrue();
        projectionType.ShouldBe(TestProjectionType);
        firstDigest.ShouldBe("-MgRMZaOot2T-_g3q-E4Tw");
        repeated.Metadata.ShouldNotBeNull().ETag.ShouldBe(firstTag);

        SelfRoutingETag.TryDecode(changed.Metadata.ShouldNotBeNull().ETag, out string? changedType, out string? changedDigest)
            .ShouldBeTrue();
        changedType.ShouldBe(TestProjectionType);
        changedDigest.ShouldBe("9y6teHqiNxIMi1FJ-jNkfA");
        _ = await stateManager.Received(3).TryGetStateAsync<ProjectionState>(
            EventReplayProjectionActor.ProjectionStateKey, Arg.Any<CancellationToken>());
    }

    public static TheoryData<string?, bool> ProjectionNameCases => new() {
        { "", false },
        { " ", false },
        { "counter:projection", false },
        { null, false },
        { new string('x', 101), false },
        { new string('x', 100), true },
    };

    [Theory]
    [MemberData(nameof(ProjectionNameCases))]
    public async Task ExecuteQueryAsync_ValidatorRequiresValidProjectionName(string? projectionType, bool expectValidator) {
        (EventReplayProjectionActor actor, IActorStateManager stateManager, _, _) = CreateActor();
        ProjectionState state = CreateTestState() with { ProjectionType = projectionType! };
        _ = stateManager.TryGetStateAsync<ProjectionState>(
            EventReplayProjectionActor.ProjectionStateKey, Arg.Any<CancellationToken>())
            .Returns(new ConditionalValue<ProjectionState>(true, state));

        QueryResult result = await actor.QueryAsync(CreateTestEnvelope(), TestContext.Current.CancellationToken);

        result.Success.ShouldBeTrue();
        result.GetPayload().GetProperty("count").GetInt32().ShouldBe(42);
        if (expectValidator) {
            string validator = result.Metadata.ShouldNotBeNull().ETag.ShouldNotBeNull();
            SelfRoutingETag.TryDecode(validator, out string? decodedType, out _).ShouldBeTrue();
            decodedType.ShouldBe(projectionType);
        }
        else {
            result.Metadata?.ETag.ShouldBeNull();
        }
    }

    [Fact]
    public async Task ExecuteQueryAsync_WithCancellationToken_PassesTokenToStateRead() {
        (EventReplayProjectionActor actor, IActorStateManager stateManager, _, IETagService eTagService) = CreateActor();
        QueryEnvelope envelope = CreateTestEnvelope();
        ProjectionState state = CreateTestState();
        using var cts = new CancellationTokenSource();

        _ = eTagService.GetCurrentETagAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns((string?)null);

        _ = stateManager.TryGetStateAsync<ProjectionState>(
            EventReplayProjectionActor.ProjectionStateKey,
            Arg.Is<CancellationToken>(token => token == cts.Token))
            .Returns(new ConditionalValue<ProjectionState>(true, state));

        QueryResult result = await actor.QueryAsync(envelope, cts.Token);

        result.Success.ShouldBeTrue();
        _ = await stateManager.Received(1).TryGetStateAsync<ProjectionState>(
            EventReplayProjectionActor.ProjectionStateKey,
            Arg.Is<CancellationToken>(token => token == cts.Token));
    }

    [Fact]
    public async Task UpdateThenQuery_ReturnsUpdatedState() {
        (EventReplayProjectionActor actor, IActorStateManager stateManager, _, IETagService eTagService) = CreateActor();
        ProjectionState state = CreateTestState();

        // Update projection
        await actor.UpdateProjectionAsync(state);

        // Configure state manager to return the state on subsequent read
        _ = stateManager.TryGetStateAsync<ProjectionState>(
            EventReplayProjectionActor.ProjectionStateKey, Arg.Any<CancellationToken>())
            .Returns(new ConditionalValue<ProjectionState>(true, state));

        // Non-null ETag triggers cache miss on first query
        _ = eTagService.GetCurrentETagAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns("etag-after-update");

        QueryEnvelope envelope = CreateTestEnvelope();
        QueryResult result = await actor.QueryAsync(envelope);

        result.Success.ShouldBeTrue();
        result.GetPayload().GetProperty("count").GetInt32().ShouldBe(42);
    }

    [Fact]
    public async Task QueryAsync_CacheHitKeepsValidator_ChangedCacheStampReadsNewState() {
        (EventReplayProjectionActor actor, IActorStateManager stateManager, _, IETagService eTagService) = CreateActor();

        // Use projection type matching the envelope domain to avoid projection type
        // discovery skip (CachingProjectionActor skips caching on first call when
        // ProjectionType differs from envelope.Domain).
        ProjectionState state = CreateTestState(projectionType: "counter");
        ProjectionState updatedState = state with { StateBytes = """{"count":43}"""u8.ToArray() };
        QueryEnvelope envelope = CreateTestEnvelope();

        // Two reads share an actor cache stamp. The third sees an invalidation.
        _ = eTagService.GetCurrentETagAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns("cache-stamp-1", "cache-stamp-1", "cache-stamp-2");

        _ = stateManager.TryGetStateAsync<ProjectionState>(
            EventReplayProjectionActor.ProjectionStateKey, Arg.Any<CancellationToken>())
            .Returns(new ConditionalValue<ProjectionState>(true, state), new ConditionalValue<ProjectionState>(true, updatedState));

        // First call: cache miss -> reads from state manager
        QueryResult result1 = await actor.QueryAsync(envelope);
        result1.Success.ShouldBeTrue();

        // Second call: cache hit -> should NOT read from state manager again
        QueryResult result2 = await actor.QueryAsync(envelope);
        result2.Success.ShouldBeTrue();
        result2.GetPayload().GetProperty("count").GetInt32().ShouldBe(42);
        string cachedValidator = result2.Metadata.ShouldNotBeNull().ETag.ShouldNotBeNull();
        cachedValidator.ShouldBe(result1.Metadata.ShouldNotBeNull().ETag);

        // TryGetStateAsync should only be called once (first cache miss)
        _ = await stateManager.Received(1).TryGetStateAsync<ProjectionState>(
            EventReplayProjectionActor.ProjectionStateKey, Arg.Any<CancellationToken>());

        QueryResult changed = await actor.QueryAsync(envelope);
        changed.Success.ShouldBeTrue();
        changed.GetPayload().GetProperty("count").GetInt32().ShouldBe(43);
        changed.Metadata.ShouldNotBeNull().ETag.ShouldNotBeNull().ShouldNotBe(cachedValidator);
        _ = await stateManager.Received(2).TryGetStateAsync<ProjectionState>(
            EventReplayProjectionActor.ProjectionStateKey, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task UpdateProjectionAsync_InvalidatesWarmActorCacheWhenCacheStampUnchanged() {
        (EventReplayProjectionActor actor, IActorStateManager stateManager, IProjectionChangeNotifier notifier, IETagService eTagService) = CreateActor();
        ProjectionState revisionOne = CreateTestState(projectionType: "counter");
        ProjectionState revisionTwo = revisionOne with { StateBytes = """{"count":43}"""u8.ToArray() };
        QueryEnvelope envelope = CreateTestEnvelope();

        // Simulate fail-open notification failure / async PubSub where ETagActor still returns the old cache stamp.
        _ = notifier.NotifyProjectionChangedAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string?>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromException(new InvalidOperationException("notifier unavailable")));
        _ = eTagService.GetCurrentETagAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns("unchanged-cache-stamp");
        _ = stateManager.TryGetStateAsync<ProjectionState>(
            EventReplayProjectionActor.ProjectionStateKey, Arg.Any<CancellationToken>())
            .Returns(
                new ConditionalValue<ProjectionState>(true, revisionOne),
                new ConditionalValue<ProjectionState>(true, revisionTwo));

        QueryResult before = await actor.QueryAsync(envelope, TestContext.Current.CancellationToken);
        before.Success.ShouldBeTrue();
        before.GetPayload().GetProperty("count").GetInt32().ShouldBe(42);
        string firstValidator = before.Metadata.ShouldNotBeNull().ETag.ShouldNotBeNull();

        await actor.UpdateProjectionAsync(revisionTwo, TestContext.Current.CancellationToken);

        QueryResult after = await actor.QueryAsync(envelope, TestContext.Current.CancellationToken);
        after.Success.ShouldBeTrue();
        after.GetPayload().GetProperty("count").GetInt32().ShouldBe(43);
        after.Metadata.ShouldNotBeNull().ETag.ShouldNotBeNull().ShouldNotBe(firstValidator);
        _ = await stateManager.Received(2).TryGetStateAsync<ProjectionState>(
            EventReplayProjectionActor.ProjectionStateKey, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task PromoteProjectionAsync_InvalidatesWarmActorCacheWhenCacheStampUnchanged() {
        (EventReplayProjectionActor actor, IActorStateManager stateManager, IProjectionChangeNotifier notifier, IETagService eTagService) = CreateActor();
        ProjectionState previous = CreateTestState(projectionType: "counter");
        ProjectionState promoted = previous with { StateBytes = """{"count":99}"""u8.ToArray() };
        var candidate = new ProjectionRebuildCandidate("op-promote", promoted);
        QueryEnvelope envelope = CreateTestEnvelope();
        ProjectionState? storedState = previous;
        ProjectionRebuildCandidate? storedCandidate = candidate;

        _ = notifier.NotifyProjectionChangedAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string?>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromException(new InvalidOperationException("notifier unavailable")));
        _ = eTagService.GetCurrentETagAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns("unchanged-cache-stamp");
        _ = stateManager.TryGetStateAsync<ProjectionState>(
            EventReplayProjectionActor.ProjectionStateKey, Arg.Any<CancellationToken>())
            .Returns(_ => storedState is null
                ? new ConditionalValue<ProjectionState>(false, default!)
                : new ConditionalValue<ProjectionState>(true, storedState));
        _ = stateManager.TryGetStateAsync<ProjectionRebuildPromotionReceipt>(
            EventReplayProjectionActor.ProjectionRebuildPromotionReceiptKey, Arg.Any<CancellationToken>())
            .Returns(new ConditionalValue<ProjectionRebuildPromotionReceipt>(false, default!));
        _ = stateManager.TryGetStateAsync<ProjectionRebuildCandidate>(
            EventReplayProjectionActor.ProjectionRebuildCandidateKey, Arg.Any<CancellationToken>())
            .Returns(_ => storedCandidate is null
                ? new ConditionalValue<ProjectionRebuildCandidate>(false, default!)
                : new ConditionalValue<ProjectionRebuildCandidate>(true, storedCandidate));
        _ = stateManager.SetStateAsync(
            EventReplayProjectionActor.ProjectionStateKey,
            Arg.Any<ProjectionState>(),
            Arg.Any<CancellationToken>())
            .Returns(call => {
                storedState = call.Arg<ProjectionState>();
                return Task.CompletedTask;
            });
        _ = stateManager.RemoveStateAsync(
            EventReplayProjectionActor.ProjectionRebuildCandidateKey,
            Arg.Any<CancellationToken>())
            .Returns(_ => {
                storedCandidate = null;
                return Task.CompletedTask;
            });

        QueryResult beforePromote = await actor.QueryAsync(envelope, TestContext.Current.CancellationToken);
        beforePromote.Success.ShouldBeTrue();
        beforePromote.GetPayload().GetProperty("count").GetInt32().ShouldBe(42);
        string previousValidator = beforePromote.Metadata.ShouldNotBeNull().ETag.ShouldNotBeNull();

        (await actor.PromoteProjectionAsync(new ProjectionRebuildCandidateOperation("op-promote"))).ShouldBeTrue();

        QueryResult afterPromote = await actor.QueryAsync(envelope, TestContext.Current.CancellationToken);
        afterPromote.Success.ShouldBeTrue();
        afterPromote.GetPayload().GetProperty("count").GetInt32().ShouldBe(99);
        afterPromote.Metadata.ShouldNotBeNull().ETag.ShouldNotBeNull().ShouldNotBe(previousValidator);
    }

    [Fact]
    public async Task RollbackProjectionAsync_InvalidatesWarmActorCache() {
        (EventReplayProjectionActor actor, IActorStateManager stateManager, _, IETagService eTagService) = CreateActor();
        ProjectionState previous = CreateTestState(projectionType: "counter") with { StateBytes = """{"count":1}"""u8.ToArray() };
        ProjectionState promoted = CreateTestState(projectionType: "counter") with { StateBytes = """{"count":2}"""u8.ToArray() };
        var receipt = new ProjectionRebuildPromotionReceipt("op-rollback", previous, promoted);
        QueryEnvelope envelope = CreateTestEnvelope();
        ProjectionState? storedState = promoted;
        ProjectionRebuildPromotionReceipt? storedReceipt = receipt;

        _ = eTagService.GetCurrentETagAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns("unchanged-cache-stamp");
        _ = stateManager.TryGetStateAsync<ProjectionState>(
            EventReplayProjectionActor.ProjectionStateKey, Arg.Any<CancellationToken>())
            .Returns(_ => storedState is null
                ? new ConditionalValue<ProjectionState>(false, default!)
                : new ConditionalValue<ProjectionState>(true, storedState));
        _ = stateManager.TryGetStateAsync<ProjectionRebuildPromotionReceipt>(
            EventReplayProjectionActor.ProjectionRebuildPromotionReceiptKey, Arg.Any<CancellationToken>())
            .Returns(_ => storedReceipt is null
                ? new ConditionalValue<ProjectionRebuildPromotionReceipt>(false, default!)
                : new ConditionalValue<ProjectionRebuildPromotionReceipt>(true, storedReceipt));
        _ = stateManager.SetStateAsync(
            EventReplayProjectionActor.ProjectionStateKey,
            Arg.Any<ProjectionState>(),
            Arg.Any<CancellationToken>())
            .Returns(call => {
                storedState = call.Arg<ProjectionState>();
                return Task.CompletedTask;
            });
        _ = stateManager.RemoveStateAsync(
            EventReplayProjectionActor.ProjectionRebuildPromotionReceiptKey,
            Arg.Any<CancellationToken>())
            .Returns(_ => {
                storedReceipt = null;
                return Task.CompletedTask;
            });

        QueryResult beforeRollback = await actor.QueryAsync(envelope, TestContext.Current.CancellationToken);
        beforeRollback.Success.ShouldBeTrue();
        beforeRollback.GetPayload().GetProperty("count").GetInt32().ShouldBe(2);
        string promotedValidator = beforeRollback.Metadata.ShouldNotBeNull().ETag.ShouldNotBeNull();

        (await actor.RollbackProjectionAsync(new ProjectionRebuildCandidateOperation("op-rollback"))).ShouldBeTrue();

        QueryResult afterRollback = await actor.QueryAsync(envelope, TestContext.Current.CancellationToken);
        afterRollback.Success.ShouldBeTrue();
        afterRollback.GetPayload().GetProperty("count").GetInt32().ShouldBe(1);
        afterRollback.Metadata.ShouldNotBeNull().ETag.ShouldNotBeNull().ShouldNotBe(promotedValidator);
    }

    [Fact]
    public async Task RollbackProjectionAsync_WithNullPreviousState_InvalidatesWarmActorCacheAndReturnsMissingState() {
        (EventReplayProjectionActor actor, IActorStateManager stateManager, _, IETagService eTagService) = CreateActor();
        ProjectionState promoted = CreateTestState(projectionType: "counter") with { StateBytes = """{"count":2}"""u8.ToArray() };
        var receipt = new ProjectionRebuildPromotionReceipt("op-rollback-null", null, promoted);
        QueryEnvelope envelope = CreateTestEnvelope();
        ProjectionState? storedState = promoted;
        ProjectionRebuildPromotionReceipt? storedReceipt = receipt;

        _ = eTagService.GetCurrentETagAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns("unchanged-cache-stamp");
        _ = stateManager.TryGetStateAsync<ProjectionState>(
            EventReplayProjectionActor.ProjectionStateKey, Arg.Any<CancellationToken>())
            .Returns(_ => storedState is null
                ? new ConditionalValue<ProjectionState>(false, default!)
                : new ConditionalValue<ProjectionState>(true, storedState));
        _ = stateManager.TryGetStateAsync<ProjectionRebuildPromotionReceipt>(
            EventReplayProjectionActor.ProjectionRebuildPromotionReceiptKey, Arg.Any<CancellationToken>())
            .Returns(_ => storedReceipt is null
                ? new ConditionalValue<ProjectionRebuildPromotionReceipt>(false, default!)
                : new ConditionalValue<ProjectionRebuildPromotionReceipt>(true, storedReceipt));
        _ = stateManager.RemoveStateAsync(
            EventReplayProjectionActor.ProjectionStateKey,
            Arg.Any<CancellationToken>())
            .Returns(_ => {
                storedState = null;
                return Task.CompletedTask;
            });
        _ = stateManager.RemoveStateAsync(
            EventReplayProjectionActor.ProjectionRebuildPromotionReceiptKey,
            Arg.Any<CancellationToken>())
            .Returns(_ => {
                storedReceipt = null;
                return Task.CompletedTask;
            });

        QueryResult beforeRollback = await actor.QueryAsync(envelope, TestContext.Current.CancellationToken);
        beforeRollback.Success.ShouldBeTrue();
        beforeRollback.GetPayload().GetProperty("count").GetInt32().ShouldBe(2);

        // Second query proves the warm cache is hit before rollback.
        QueryResult cachedBeforeRollback = await actor.QueryAsync(envelope, TestContext.Current.CancellationToken);
        cachedBeforeRollback.Success.ShouldBeTrue();
        _ = await stateManager.Received(1).TryGetStateAsync<ProjectionState>(
            EventReplayProjectionActor.ProjectionStateKey, Arg.Any<CancellationToken>());

        (await actor.RollbackProjectionAsync(new ProjectionRebuildCandidateOperation("op-rollback-null"))).ShouldBeTrue();

        QueryResult afterRollback = await actor.QueryAsync(envelope, TestContext.Current.CancellationToken);
        afterRollback.Success.ShouldBeFalse();
        afterRollback.ErrorMessage.ShouldBe(QueryAdapterFailureReason.MissingProjectionState);
        _ = await stateManager.Received(3).TryGetStateAsync<ProjectionState>(
            EventReplayProjectionActor.ProjectionStateKey, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task RollbackProjectionAsync_RestoringPreviousState_PersistsRollbackBeforeNotifying()
    {
        (EventReplayProjectionActor actor, IActorStateManager stateManager, IProjectionChangeNotifier notifier, _) = CreateActor();
        ProjectionState previous = CreateTestState(projectionType: "counter") with { StateBytes = """{"count":1}"""u8.ToArray() };
        ProjectionState promoted = CreateTestState(projectionType: "counter") with { StateBytes = """{"count":2}"""u8.ToArray() };
        var receipt = new ProjectionRebuildPromotionReceipt("op-rollback", previous, promoted);

        _ = stateManager.TryGetStateAsync<ProjectionRebuildPromotionReceipt>(
            EventReplayProjectionActor.ProjectionRebuildPromotionReceiptKey, Arg.Any<CancellationToken>())
            .Returns(new ConditionalValue<ProjectionRebuildPromotionReceipt>(true, receipt));
        _ = stateManager.TryGetStateAsync<ProjectionState>(
            EventReplayProjectionActor.ProjectionStateKey, Arg.Any<CancellationToken>())
            .Returns(new ConditionalValue<ProjectionState>(true, promoted));

        bool rolledBack = await actor.RollbackProjectionAsync(new ProjectionRebuildCandidateOperation("op-rollback"));

        rolledBack.ShouldBeTrue();
        Received.InOrder(() =>
        {
            _ = stateManager.SetStateAsync(
                EventReplayProjectionActor.ProjectionStateKey,
                previous,
                Arg.Any<CancellationToken>());
            _ = stateManager.RemoveStateAsync(
                EventReplayProjectionActor.ProjectionRebuildPromotionReceiptKey,
                Arg.Any<CancellationToken>());
            _ = stateManager.SaveStateAsync(Arg.Any<CancellationToken>());
            _ = notifier.NotifyProjectionChangedAsync(
                "counter",
                TestTenantId,
                null,
                Arg.Any<CancellationToken>());
        });
        await notifier.Received(1).NotifyProjectionChangedAsync(
            Arg.Any<string>(),
            Arg.Any<string>(),
            Arg.Any<string?>(),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task RollbackProjectionAsync_WithNullPreviousState_NotifiesUsingPromotedStateAfterSave()
    {
        (EventReplayProjectionActor actor, IActorStateManager stateManager, IProjectionChangeNotifier notifier, _) = CreateActor();
        ProjectionState promoted = CreateTestState(projectionType: "counter") with
        {
            StateBytes = """{"count":2}"""u8.ToArray(),
            NotificationGroupScope = "counter-status",
        };
        var receipt = new ProjectionRebuildPromotionReceipt("op-rollback-null", null, promoted);

        _ = stateManager.TryGetStateAsync<ProjectionRebuildPromotionReceipt>(
            EventReplayProjectionActor.ProjectionRebuildPromotionReceiptKey, Arg.Any<CancellationToken>())
            .Returns(new ConditionalValue<ProjectionRebuildPromotionReceipt>(true, receipt));
        _ = stateManager.TryGetStateAsync<ProjectionState>(
            EventReplayProjectionActor.ProjectionStateKey, Arg.Any<CancellationToken>())
            .Returns(new ConditionalValue<ProjectionState>(true, promoted));

        bool rolledBack = await actor.RollbackProjectionAsync(new ProjectionRebuildCandidateOperation("op-rollback-null"));

        rolledBack.ShouldBeTrue();
        Received.InOrder(() =>
        {
            _ = stateManager.RemoveStateAsync(
                EventReplayProjectionActor.ProjectionStateKey,
                Arg.Any<CancellationToken>());
            _ = stateManager.RemoveStateAsync(
                EventReplayProjectionActor.ProjectionRebuildPromotionReceiptKey,
                Arg.Any<CancellationToken>());
            _ = stateManager.SaveStateAsync(Arg.Any<CancellationToken>());
            _ = notifier.NotifyProjectionChangedAsync(
                "counter",
                TestTenantId,
                null,
                Arg.Any<CancellationToken>());
            _ = notifier.NotifyProjectionChangedAsync(
                Arg.Is<ProjectionChangedDetail>(detail =>
                    detail.ProjectionType == "counter"
                    && detail.TenantId == TestTenantId
                    && detail.GroupScope == "counter-status"),
                Arg.Any<CancellationToken>());
        });
    }

    [Fact]
    public async Task RollbackProjectionAsync_WithDistinctPreviousAndPromotedIdentity_NotifiesBothAfterSave()
    {
        (EventReplayProjectionActor actor, IActorStateManager stateManager, IProjectionChangeNotifier notifier, _) = CreateActor();
        ProjectionState previous = CreateTestState(projectionType: "counter-old", tenantId: "tenant-a") with { StateBytes = """{"count":1}"""u8.ToArray() };
        ProjectionState promoted = CreateTestState(projectionType: "counter-new", tenantId: "tenant-a") with { StateBytes = """{"count":2}"""u8.ToArray() };
        var receipt = new ProjectionRebuildPromotionReceipt("op-rollback-distinct", previous, promoted);

        _ = stateManager.TryGetStateAsync<ProjectionRebuildPromotionReceipt>(
            EventReplayProjectionActor.ProjectionRebuildPromotionReceiptKey, Arg.Any<CancellationToken>())
            .Returns(new ConditionalValue<ProjectionRebuildPromotionReceipt>(true, receipt));
        _ = stateManager.TryGetStateAsync<ProjectionState>(
            EventReplayProjectionActor.ProjectionStateKey, Arg.Any<CancellationToken>())
            .Returns(new ConditionalValue<ProjectionState>(true, promoted));

        bool rolledBack = await actor.RollbackProjectionAsync(new ProjectionRebuildCandidateOperation("op-rollback-distinct"));

        rolledBack.ShouldBeTrue();
        Received.InOrder(() =>
        {
            _ = stateManager.SaveStateAsync(Arg.Any<CancellationToken>());
            _ = notifier.NotifyProjectionChangedAsync("counter-old", "tenant-a", null, Arg.Any<CancellationToken>());
            _ = notifier.NotifyProjectionChangedAsync("counter-new", "tenant-a", null, Arg.Any<CancellationToken>());
        });
    }

    [Fact]
    public async Task RollbackProjectionAsync_NoReceipt_DoesNotNotify()
    {
        (EventReplayProjectionActor actor, IActorStateManager stateManager, IProjectionChangeNotifier notifier, _) = CreateActor();
        _ = stateManager.TryGetStateAsync<ProjectionRebuildPromotionReceipt>(
            EventReplayProjectionActor.ProjectionRebuildPromotionReceiptKey, Arg.Any<CancellationToken>())
            .Returns(new ConditionalValue<ProjectionRebuildPromotionReceipt>(false, default!));

        bool rolledBack = await actor.RollbackProjectionAsync(new ProjectionRebuildCandidateOperation("op-missing"));

        rolledBack.ShouldBeTrue();
        await stateManager.DidNotReceiveWithAnyArgs().SaveStateAsync(default);
        await notifier.DidNotReceiveWithAnyArgs().NotifyProjectionChangedAsync(default!, default!, default, default);
        await notifier.DidNotReceiveWithAnyArgs().NotifyProjectionChangedAsync(default(ProjectionChangedDetail)!, default(CancellationToken));
    }

    [Fact]
    public async Task RollbackProjectionAsync_MismatchedOperationId_DoesNotNotify()
    {
        (EventReplayProjectionActor actor, IActorStateManager stateManager, IProjectionChangeNotifier notifier, _) = CreateActor();
        ProjectionState promoted = CreateTestState(projectionType: "counter") with { StateBytes = """{"count":2}"""u8.ToArray() };
        var receipt = new ProjectionRebuildPromotionReceipt("op-other", null, promoted);

        _ = stateManager.TryGetStateAsync<ProjectionRebuildPromotionReceipt>(
            EventReplayProjectionActor.ProjectionRebuildPromotionReceiptKey, Arg.Any<CancellationToken>())
            .Returns(new ConditionalValue<ProjectionRebuildPromotionReceipt>(true, receipt));

        bool rolledBack = await actor.RollbackProjectionAsync(new ProjectionRebuildCandidateOperation("op-rollback"));

        rolledBack.ShouldBeFalse();
        await stateManager.DidNotReceiveWithAnyArgs().SaveStateAsync(default);
        await notifier.DidNotReceiveWithAnyArgs().NotifyProjectionChangedAsync(default!, default!, default, default);
        await notifier.DidNotReceiveWithAnyArgs().NotifyProjectionChangedAsync(default(ProjectionChangedDetail)!, default(CancellationToken));
    }

    [Fact]
    public async Task RollbackProjectionAsync_NotificationFailure_IsFailOpenAndKeepsPersistedRollback()
    {
        var state = new FaultInjectingActorStateManager();
        ILogger<EventReplayProjectionActor> logger = Substitute.For<ILogger<EventReplayProjectionActor>>();
        _ = logger.IsEnabled(Arg.Any<LogLevel>()).Returns(true);
        IETagService eTagService = Substitute.For<IETagService>();
        IProjectionChangeNotifier notifier = Substitute.For<IProjectionChangeNotifier>();
        _ = notifier.NotifyProjectionChangedAsync(
                Arg.Any<string>(),
                Arg.Any<string>(),
                Arg.Any<string?>(),
                Arg.Any<CancellationToken>())
            .Returns(_ => throw new InvalidOperationException("notifier unavailable"));

        var host = ActorHost.CreateForTest<EventReplayProjectionActor>(
            new ActorTestOptions { ActorId = new ActorId(ActorIdString) });
        var actor = new EventReplayProjectionActor(host, eTagService, notifier, logger);
        ActorStateManagerTestHelper.SetStateManager(actor, state);

        ProjectionState previous = CreateTestState(projectionType: "counter") with { StateBytes = """{"count":1}"""u8.ToArray() };
        ProjectionState promoted = CreateTestState(projectionType: "counter") with { StateBytes = """{"count":2}"""u8.ToArray() };
        await state.SeedCommittedStateAsync(new Dictionary<string, object>
        {
            [EventReplayProjectionActor.ProjectionStateKey] = promoted,
            [EventReplayProjectionActor.ProjectionRebuildPromotionReceiptKey] = new ProjectionRebuildPromotionReceipt("op-rollback-fail-open", previous, promoted),
        });

        bool rolledBack = await actor.RollbackProjectionAsync(new ProjectionRebuildCandidateOperation("op-rollback-fail-open"));

        rolledBack.ShouldBeTrue();
        ProjectionState persisted = state.CommittedState[EventReplayProjectionActor.ProjectionStateKey].ShouldBeOfType<ProjectionState>();
        persisted.StateBytes.ShouldBe(previous.StateBytes);
        state.CommittedState.ContainsKey(EventReplayProjectionActor.ProjectionRebuildPromotionReceiptKey).ShouldBeFalse();
        logger.Received(1).Log(
            LogLevel.Warning,
            Arg.Is<EventId>(id => id.Id == 1093),
            Arg.Any<object?>(),
            Arg.Any<Exception?>(),
            Arg.Any<Func<object?, Exception?, string>>()!);
    }

    [Fact]
    public async Task RollbackProjectionAsync_NotifierThrowsOperationCanceled_RethrowsAfterPersistingAndDoesNotLogFailOpen()
    {
        var state = new FaultInjectingActorStateManager();
        ILogger<EventReplayProjectionActor> logger = Substitute.For<ILogger<EventReplayProjectionActor>>();
        _ = logger.IsEnabled(Arg.Any<LogLevel>()).Returns(true);
        IETagService eTagService = Substitute.For<IETagService>();
        IProjectionChangeNotifier notifier = Substitute.For<IProjectionChangeNotifier>();
        _ = notifier.NotifyProjectionChangedAsync(
                Arg.Any<string>(),
                Arg.Any<string>(),
                Arg.Any<string?>(),
                Arg.Any<CancellationToken>())
            .Returns(_ => throw new OperationCanceledException("notifier cancelled"));

        var host = ActorHost.CreateForTest<EventReplayProjectionActor>(
            new ActorTestOptions { ActorId = new ActorId(ActorIdString) });
        var actor = new EventReplayProjectionActor(host, eTagService, notifier, logger);
        ActorStateManagerTestHelper.SetStateManager(actor, state);

        ProjectionState previous = CreateTestState(projectionType: "counter") with { StateBytes = """{"count":1}"""u8.ToArray() };
        ProjectionState promoted = CreateTestState(projectionType: "counter") with { StateBytes = """{"count":2}"""u8.ToArray() };
        await state.SeedCommittedStateAsync(new Dictionary<string, object>
        {
            [EventReplayProjectionActor.ProjectionStateKey] = promoted,
            [EventReplayProjectionActor.ProjectionRebuildPromotionReceiptKey] = new ProjectionRebuildPromotionReceipt("op-rollback-oce", previous, promoted),
        });

        OperationCanceledException exception = await Should.ThrowAsync<OperationCanceledException>(
            () => actor.RollbackProjectionAsync(new ProjectionRebuildCandidateOperation("op-rollback-oce")));

        _ = exception.ShouldBeAssignableTo<OperationCanceledException>();
        ProjectionState persisted = state.CommittedState[EventReplayProjectionActor.ProjectionStateKey].ShouldBeOfType<ProjectionState>();
        persisted.StateBytes.ShouldBe(previous.StateBytes);
        state.CommittedState.ContainsKey(EventReplayProjectionActor.ProjectionRebuildPromotionReceiptKey).ShouldBeFalse();
        logger.DidNotReceive().Log(
            Arg.Any<LogLevel>(),
            Arg.Is<EventId>(id => id.Id == 1093),
            Arg.Any<object?>(),
            Arg.Any<Exception?>(),
            Arg.Any<Func<object?, Exception?, string>>()!);
    }

    [Fact]
    public async Task UpdateProjectionAsync_LostCommittedSave_InvalidatesWarmActorCache() {
        var state = new FaultInjectingActorStateManager();
        IETagService eTagService = Substitute.For<IETagService>();
        _ = eTagService.GetCurrentETagAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns("unchanged-cache-stamp");
        IProjectionChangeNotifier notifier = Substitute.For<IProjectionChangeNotifier>();
        var actor = new EventReplayProjectionActor(
            ActorHost.CreateForTest<EventReplayProjectionActor>(new ActorTestOptions { ActorId = new ActorId(ActorIdString) }),
            eTagService,
            notifier,
            Substitute.For<ILogger<EventReplayProjectionActor>>());
        ActorStateManagerTestHelper.SetStateManager(actor, state);

        ProjectionState revisionOne = CreateTestState(projectionType: "counter");
        ProjectionState revisionTwo = revisionOne with { StateBytes = """{"count":43}"""u8.ToArray() };
        QueryEnvelope envelope = CreateTestEnvelope();

        await actor.UpdateProjectionAsync(revisionOne, TestContext.Current.CancellationToken);
        QueryResult before = await actor.QueryAsync(envelope, TestContext.Current.CancellationToken);
        before.Success.ShouldBeTrue();
        string firstValidator = before.Metadata.ShouldNotBeNull().ETag.ShouldNotBeNull();

        int saveCall = state.Trace.Count(static item => item == "SaveState") + 1;
        state.FaultAfterCall("SaveState", saveCall, new TimeoutException("lost committed response"));

        _ = await Should.ThrowAsync<TimeoutException>(() => actor.UpdateProjectionAsync(revisionTwo, TestContext.Current.CancellationToken));

        QueryResult after = await actor.QueryAsync(envelope, TestContext.Current.CancellationToken);
        after.Success.ShouldBeTrue();
        after.GetPayload().GetProperty("count").GetInt32().ShouldBe(43);
        after.Metadata.ShouldNotBeNull().ETag.ShouldNotBeNull().ShouldNotBe(firstValidator);
    }

    [Fact]
    public async Task PromoteAndRollback_LostCommittedSaveAndIdempotentRetry_InvalidateWarmActorCache() {
        var state = new FaultInjectingActorStateManager();
        IETagService eTagService = Substitute.For<IETagService>();
        _ = eTagService.GetCurrentETagAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns("unchanged-cache-stamp");
        IProjectionChangeNotifier notifier = Substitute.For<IProjectionChangeNotifier>();
        var actor = new EventReplayProjectionActor(
            ActorHost.CreateForTest<EventReplayProjectionActor>(new ActorTestOptions { ActorId = new ActorId(ActorIdString) }),
            eTagService,
            notifier,
            Substitute.For<ILogger<EventReplayProjectionActor>>());
        ActorStateManagerTestHelper.SetStateManager(actor, state);

        ProjectionState revisionOne = CreateTestState(projectionType: "counter");
        ProjectionState revisionTwo = revisionOne with { StateBytes = """{"count":99}"""u8.ToArray() };
        QueryEnvelope envelope = CreateTestEnvelope();

        await actor.UpdateProjectionAsync(revisionOne, TestContext.Current.CancellationToken);
        QueryResult initial = await actor.QueryAsync(envelope, TestContext.Current.CancellationToken);
        initial.GetPayload().GetProperty("count").GetInt32().ShouldBe(42);
        string initialValidator = initial.Metadata.ShouldNotBeNull().ETag.ShouldNotBeNull();

        await actor.StageProjectionAsync(new ProjectionRebuildCandidate("op-lost-save", revisionTwo));
        int promoteSaveCall = state.Trace.Count(static item => item == "SaveState") + 1;
        state.FaultAfterCall("SaveState", promoteSaveCall, new TimeoutException("lost promote response"));

        _ = await Should.ThrowAsync<TimeoutException>(() => actor.PromoteProjectionAsync(new ProjectionRebuildCandidateOperation("op-lost-save")));
        (await actor.PromoteProjectionAsync(new ProjectionRebuildCandidateOperation("op-lost-save"))).ShouldBeTrue();

        QueryResult afterPromote = await actor.QueryAsync(envelope, TestContext.Current.CancellationToken);
        afterPromote.Success.ShouldBeTrue();
        afterPromote.GetPayload().GetProperty("count").GetInt32().ShouldBe(99);
        string promotedValidator = afterPromote.Metadata.ShouldNotBeNull().ETag.ShouldNotBeNull();
        promotedValidator.ShouldNotBe(initialValidator);

        int rollbackSaveCall = state.Trace.Count(static item => item == "SaveState") + 1;
        state.FaultAfterCall("SaveState", rollbackSaveCall, new TimeoutException("lost rollback response"));

        _ = await Should.ThrowAsync<TimeoutException>(() => actor.RollbackProjectionAsync(new ProjectionRebuildCandidateOperation("op-lost-save")));
        (await actor.RollbackProjectionAsync(new ProjectionRebuildCandidateOperation("op-lost-save"))).ShouldBeTrue();

        QueryResult afterRollback = await actor.QueryAsync(envelope, TestContext.Current.CancellationToken);
        afterRollback.Success.ShouldBeTrue();
        afterRollback.GetPayload().GetProperty("count").GetInt32().ShouldBe(42);
        afterRollback.Metadata.ShouldNotBeNull().ETag.ShouldNotBeNull().ShouldBe(initialValidator);
    }

    [Fact]
    public async Task PromoteProjectionAsync_ExistingMatchingReceiptPromoted_NotifiesUsingSelectedState()
    {
        var state = new FaultInjectingActorStateManager();
        ILogger<EventReplayProjectionActor> logger = Substitute.For<ILogger<EventReplayProjectionActor>>();
        _ = logger.IsEnabled(Arg.Any<LogLevel>()).Returns(true);
        IETagService eTagService = Substitute.For<IETagService>();
        IProjectionChangeNotifier notifier = Substitute.For<IProjectionChangeNotifier>();
        var actor = new EventReplayProjectionActor(
            ActorHost.CreateForTest<EventReplayProjectionActor>(new ActorTestOptions { ActorId = new ActorId(ActorIdString) }),
            eTagService,
            notifier,
            logger);
        ActorStateManagerTestHelper.SetStateManager(actor, state);

        ProjectionState promoted = CreateTestState(projectionType: "counter") with
        {
            StateBytes = """{"count":99}"""u8.ToArray(),
            NotificationGroupScope = "counter-status",
        };
        await actor.StageProjectionAsync(new ProjectionRebuildCandidate("op-retry-notify", promoted));
        int saveCall = state.Trace.Count(static item => item == "SaveState") + 1;
        state.FaultAfterCall("SaveState", saveCall, new TimeoutException("lost promote response"));

        _ = await Should.ThrowAsync<TimeoutException>(() => actor.PromoteProjectionAsync(new ProjectionRebuildCandidateOperation("op-retry-notify")));
        notifier.ReceivedCalls().ShouldBeEmpty();

        bool retried = await actor.PromoteProjectionAsync(new ProjectionRebuildCandidateOperation("op-retry-notify"));

        retried.ShouldBeTrue();
        Received.InOrder(() =>
        {
            _ = notifier.NotifyProjectionChangedAsync("counter", TestTenantId, null, Arg.Any<CancellationToken>());
            _ = notifier.NotifyProjectionChangedAsync(
                Arg.Is<ProjectionChangedDetail>(detail =>
                    detail.ProjectionType == "counter"
                    && detail.TenantId == TestTenantId
                    && detail.GroupScope == "counter-status"),
                Arg.Any<CancellationToken>());
        });
    }

    [Fact]
    public async Task PromoteProjectionAsync_ExistingMatchingReceiptPromoted_NotificationFailureIsFailOpen()
    {
        var state = new FaultInjectingActorStateManager();
        ILogger<EventReplayProjectionActor> logger = Substitute.For<ILogger<EventReplayProjectionActor>>();
        _ = logger.IsEnabled(Arg.Any<LogLevel>()).Returns(true);
        IETagService eTagService = Substitute.For<IETagService>();
        IProjectionChangeNotifier notifier = Substitute.For<IProjectionChangeNotifier>();
        _ = notifier.NotifyProjectionChangedAsync(
                Arg.Any<string>(),
                Arg.Any<string>(),
                Arg.Any<string?>(),
                Arg.Any<CancellationToken>())
            .Returns(_ => throw new InvalidOperationException("notifier unavailable"));
        var actor = new EventReplayProjectionActor(
            ActorHost.CreateForTest<EventReplayProjectionActor>(new ActorTestOptions { ActorId = new ActorId(ActorIdString) }),
            eTagService,
            notifier,
            logger);
        ActorStateManagerTestHelper.SetStateManager(actor, state);

        ProjectionState promoted = CreateTestState(projectionType: "counter") with { StateBytes = """{"count":55}"""u8.ToArray() };
        await state.SeedCommittedStateAsync(new Dictionary<string, object>
        {
            [EventReplayProjectionActor.ProjectionStateKey] = promoted,
            [EventReplayProjectionActor.ProjectionRebuildPromotionReceiptKey] = new ProjectionRebuildPromotionReceipt("op-retry-fail-open", null, promoted),
        });

        bool result = await actor.PromoteProjectionAsync(new ProjectionRebuildCandidateOperation("op-retry-fail-open"));

        result.ShouldBeTrue();
        await notifier.Received(1).NotifyProjectionChangedAsync("counter", TestTenantId, null, Arg.Any<CancellationToken>());
        logger.Received(1).Log(
            LogLevel.Warning,
            Arg.Is<EventId>(id => id.Id == 1093),
            Arg.Any<object?>(),
            Arg.Any<Exception?>(),
            Arg.Any<Func<object?, Exception?, string>>()!);
    }

    [Fact]
    public async Task PromoteProjectionAsync_ExistingMatchingReceiptPromoted_NotifierThrowsOperationCanceled_RethrowsWithoutFailOpenLog()
    {
        var state = new FaultInjectingActorStateManager();
        ILogger<EventReplayProjectionActor> logger = Substitute.For<ILogger<EventReplayProjectionActor>>();
        _ = logger.IsEnabled(Arg.Any<LogLevel>()).Returns(true);
        IETagService eTagService = Substitute.For<IETagService>();
        IProjectionChangeNotifier notifier = Substitute.For<IProjectionChangeNotifier>();
        _ = notifier.NotifyProjectionChangedAsync(
                Arg.Any<string>(),
                Arg.Any<string>(),
                Arg.Any<string?>(),
                Arg.Any<CancellationToken>())
            .Returns(_ => throw new OperationCanceledException("notifier cancelled"));
        var actor = new EventReplayProjectionActor(
            ActorHost.CreateForTest<EventReplayProjectionActor>(new ActorTestOptions { ActorId = new ActorId(ActorIdString) }),
            eTagService,
            notifier,
            logger);
        ActorStateManagerTestHelper.SetStateManager(actor, state);

        ProjectionState promoted = CreateTestState(projectionType: "counter") with { StateBytes = """{"count":55}"""u8.ToArray() };
        await state.SeedCommittedStateAsync(new Dictionary<string, object>
        {
            [EventReplayProjectionActor.ProjectionStateKey] = promoted,
            [EventReplayProjectionActor.ProjectionRebuildPromotionReceiptKey] = new ProjectionRebuildPromotionReceipt("op-retry-oce", null, promoted),
        });

        OperationCanceledException exception = await Should.ThrowAsync<OperationCanceledException>(
            () => actor.PromoteProjectionAsync(new ProjectionRebuildCandidateOperation("op-retry-oce")));

        _ = exception.ShouldBeAssignableTo<OperationCanceledException>();
        logger.DidNotReceive().Log(
            Arg.Any<LogLevel>(),
            Arg.Is<EventId>(id => id.Id == 1093),
            Arg.Any<object?>(),
            Arg.Any<Exception?>(),
            Arg.Any<Func<object?, Exception?, string>>()!);
    }

    [Fact]
    public async Task PromoteProjectionAsync_ExistingMatchingReceiptWithConflictStatus_SkipsNotificationAndReturnsFalse()
    {
        var state = new FaultInjectingActorStateManager();
        IETagService eTagService = Substitute.For<IETagService>();
        IProjectionChangeNotifier notifier = Substitute.For<IProjectionChangeNotifier>();
        var actor = new EventReplayProjectionActor(
            ActorHost.CreateForTest<EventReplayProjectionActor>(new ActorTestOptions { ActorId = new ActorId(ActorIdString) }),
            eTagService,
            notifier,
            Substitute.For<ILogger<EventReplayProjectionActor>>());
        ActorStateManagerTestHelper.SetStateManager(actor, state);

        ProjectionState promoted = CreateTestState(projectionType: "counter") with { StateBytes = """{"count":55}"""u8.ToArray() };
        ProjectionState divergedLive = CreateTestState(projectionType: "counter") with { StateBytes = """{"count":77}"""u8.ToArray() };
        await state.SeedCommittedStateAsync(new Dictionary<string, object>
        {
            [EventReplayProjectionActor.ProjectionStateKey] = divergedLive,
            [EventReplayProjectionActor.ProjectionRebuildPromotionReceiptKey] = new ProjectionRebuildPromotionReceipt("op-retry-conflict", null, promoted),
        });

        bool result = await actor.PromoteProjectionAsync(new ProjectionRebuildCandidateOperation("op-retry-conflict"));

        result.ShouldBeFalse();
        notifier.ReceivedCalls().ShouldBeEmpty();
    }

    [Fact]
    public async Task QueryAsync_PageSizeVariants_ShareTheUnpagedCacheEntry() {
        (EventReplayProjectionActor actor, IActorStateManager stateManager, _, IETagService eTagService) = CreateActor();
        ProjectionState state = CreateTestState(projectionType: "counter");
        _ = eTagService.GetCurrentETagAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns("etag-stable");
        _ = stateManager.TryGetStateAsync<ProjectionState>(
            EventReplayProjectionActor.ProjectionStateKey, Arg.Any<CancellationToken>())
            .Returns(new ConditionalValue<ProjectionState>(true, state));

        QueryPagingOptions?[] variants = [
            null,
            new QueryPagingOptions(PageSize: 10),
            new QueryPagingOptions(PageSize: 25, Offset: 0),
            new QueryPagingOptions(),
        ];
        foreach (QueryPagingOptions? paging in variants) {
            QueryResult result = await actor.QueryAsync(CreateTestEnvelope(paging));
            result.Success.ShouldBeTrue();
            result.GetPayload().GetProperty("count").GetInt32().ShouldBe(42);
        }

        _ = await stateManager.Received(1).TryGetStateAsync<ProjectionState>(
            EventReplayProjectionActor.ProjectionStateKey, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task QueryAsync_CursorAfterCachedUnpagedResult_StillReturnsInvalidCursor() {
        (EventReplayProjectionActor actor, IActorStateManager stateManager, _, IETagService eTagService) = CreateActor();
        ProjectionState state = CreateTestState(projectionType: "counter");
        _ = eTagService.GetCurrentETagAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns("etag-stable");
        _ = stateManager.TryGetStateAsync<ProjectionState>(
            EventReplayProjectionActor.ProjectionStateKey, Arg.Any<CancellationToken>())
            .Returns(new ConditionalValue<ProjectionState>(true, state));

        (await actor.QueryAsync(CreateTestEnvelope())).Success.ShouldBeTrue();
        QueryResult cursorResult = await actor.QueryAsync(
            CreateTestEnvelope(new QueryPagingOptions(PageSize: 10, Cursor: "opaque-cursor")));

        cursorResult.Success.ShouldBeFalse();
        cursorResult.ErrorMessage.ShouldBe(QueryAdapterFailureReason.InvalidCursor);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(50)]
    public async Task QueryAsync_NonZeroOffsetAfterCachedUnpagedResult_ReturnsInvalidPage(int offset) {
        (EventReplayProjectionActor actor, IActorStateManager stateManager, _, IETagService eTagService) = CreateActor();
        ProjectionState state = CreateTestState(projectionType: "counter");
        _ = eTagService.GetCurrentETagAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns("etag-stable");
        _ = stateManager.TryGetStateAsync<ProjectionState>(
            EventReplayProjectionActor.ProjectionStateKey, Arg.Any<CancellationToken>())
            .Returns(new ConditionalValue<ProjectionState>(true, state));

        (await actor.QueryAsync(CreateTestEnvelope())).Success.ShouldBeTrue();
        QueryResult offsetResult = await actor.QueryAsync(
            CreateTestEnvelope(new QueryPagingOptions(PageSize: 10, Offset: offset)));

        offsetResult.Success.ShouldBeFalse();
        offsetResult.ErrorMessage.ShouldBe(QueryAdapterFailureReason.InvalidPage);
        _ = await stateManager.Received(1).TryGetStateAsync<ProjectionState>(
            EventReplayProjectionActor.ProjectionStateKey, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task QueryAsync_Subclass_KeepsPageSizeInTheCacheKey() {
        IActorStateManager stateManager = Substitute.For<IActorStateManager>();
        IETagService eTagService = Substitute.For<IETagService>();
        _ = eTagService.GetCurrentETagAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns("etag-stable");
        _ = stateManager.TryGetStateAsync<ProjectionState>(
            EventReplayProjectionActor.ProjectionStateKey, Arg.Any<CancellationToken>())
            .Returns(new ConditionalValue<ProjectionState>(true, CreateTestState(projectionType: "counter")));
        var host = ActorHost.CreateForTest<PagingReplayProjectionActor>(
            new ActorTestOptions { ActorId = new ActorId(ActorIdString) });
        var actor = new PagingReplayProjectionActor(host, eTagService);
        ActorStateManagerTestHelper.SetStateManager(actor, stateManager);

        (await actor.QueryAsync(CreateTestEnvelope(new QueryPagingOptions(PageSize: 10)))).Success.ShouldBeTrue();
        (await actor.QueryAsync(CreateTestEnvelope(new QueryPagingOptions(PageSize: 20)))).Success.ShouldBeTrue();

        _ = await stateManager.Received(2).TryGetStateAsync<ProjectionState>(
            EventReplayProjectionActor.ProjectionStateKey, Arg.Any<CancellationToken>());
    }

    private sealed class PagingReplayProjectionActor(ActorHost host, IETagService eTagService)
        : EventReplayProjectionActor(
            host,
            eTagService,
            Substitute.For<IProjectionChangeNotifier>(),
            Substitute.For<ILogger<EventReplayProjectionActor>>());
}
