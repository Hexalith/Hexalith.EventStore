using System.Runtime.Serialization;

using Dapr.Actors.Runtime;

using Hexalith.EventStore.Contracts.Commands;
using Hexalith.EventStore.Contracts.Identity;
using Hexalith.EventStore.Contracts.Results;
using Hexalith.EventStore.Contracts.Security;
using Hexalith.EventStore.DomainService.DurableTasks;
using Hexalith.EventStore.PayloadProtection.Tests;
using Hexalith.EventStore.Server.Actors;
using Hexalith.EventStore.Server.Configuration;
using Hexalith.EventStore.Server.DomainServices;
using Hexalith.EventStore.Server.Events;
using Hexalith.EventStore.Server.Projections;
using Hexalith.EventStore.Testing.Fakes;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;

using NSubstitute;

using Shouldly;

using static Hexalith.EventStore.Server.Tests.Actors.AggregateActorTestHelper;

namespace Hexalith.EventStore.Server.Tests.Actors;

/// <summary>Verifies Primitive 3 Layer B on <see cref="AggregateActor"/> and default <see cref="IAggregateActor"/> implementations.</summary>
public sealed class AggregateActorDurableTaskStepTests
{
    private const string StoreName = "g1-actor-fence";
    private const string TenantId = "test-tenant";
    private const string Domain = "test-domain";
    private const string AggregateId = "agg-001";
    private static readonly string RequestHash = new('a', 64);
    private static readonly string OtherRequestHash = new('b', 64);
    private static readonly DateTimeOffset StartedAt = new(2026, 12, 1, 15, 0, 0, TimeSpan.Zero);
    private static readonly TimeSpan LeaseDuration = TimeSpan.FromSeconds(30);

    /// <summary>Commits events and step receipt atomically, persists stream state and handles idempotent duplicate submission and mismatched lookups.</summary>
    [Fact]
    public async Task SubmitDurableTaskStepAsync_CommitsAtomicallyAndSupportsFourStateLookup()
    {
        var clock = new FakeTimeProvider(StartedAt);
        var harness = new DurableTaskFenceHarness(clock);
        (CommittedDurableTaskAdmission task, DurableTaskLease lease) = await harness.AdmitAndAcquireAsync("atomic-commit");
        await harness.MarkStepPendingAsync(lease, 1);

        var stateManager = new InMemoryStateManager();
        using ServiceProvider services = CreateServices(harness.Verifier);
        ActorTestContext ctx = CreateActor(stateManager: stateManager, timeProvider: clock, serviceProvider: services);
        ctx.Invoker.InvokeAsync(Arg.Any<CommandEnvelope>(), Arg.Any<object?>(), Arg.Any<CancellationToken>())
            .Returns(DomainResult.Success([new TestEvent()]));

        string step1Key = DurableTaskEffectStep.KeyFor(task.TaskId, 1);
        var lookup1 = new DurableTaskStepLookupQuery(TenantId, Domain, AggregateId, task.TaskId, 1, step1Key, 0, RequestHash);
        (await ctx.Actor.LookupDurableTaskStepAsync(lookup1)).Outcome.ShouldBe(DurableTaskEffectLookup.Absent);

        CommandEnvelope command1 = CreateTestEnvelope();
        var submit1 = new DurableTaskStepSubmissionRequest(
            command1,
            task.TaskId,
            1,
            step1Key,
            Fence: lease.Fence,
            LeaseExpiresAt: lease.ExpiresAt!.Value,
            ExpectedVersion: 0,
            RequestSha256: RequestHash);

        DurableTaskStepActorOutcome committed = await ctx.Actor.SubmitDurableTaskStepAsync(submit1);
        committed.Outcome.ShouldBe(DurableTaskEffectLookup.Committed);
        committed.CommittedVersion.ShouldBe(1);
        committed.EventCount.ShouldBe(1);
        committed.Receipt.ShouldBe("step-committed:v1");

        // Persisted stream state, O(1) receipt (including Fence) exist in actor state, and publication index is cleaned up after publish.
        (await ctx.Actor.GetCurrentSequenceAsync()).ShouldBe(1);
        EventEnvelope[] persisted = await ctx.Actor.GetEventsAsync(0);
        persisted.Length.ShouldBe(1);
        persisted[0].SequenceNumber.ShouldBe(1);
        persisted[0].CausationId.ShouldBe(command1.MessageId);
        (await ctx.Actor.LookupDurableTaskStepAsync(lookup1)).ShouldBe(committed);
        ConditionalValue<DurableTaskStepActorReceipt> storedReceipt = await stateManager
            .TryGetStateAsync<DurableTaskStepActorReceipt>($"durable-task-step:{step1Key}");
        storedReceipt.HasValue.ShouldBeTrue();
        storedReceipt.Value.Fence.ShouldBe(lease.Fence);
        ConditionalValue<UnpublishedPublicationIndex> postPublishIndex = await stateManager
            .TryGetStateAsync<UnpublishedPublicationIndex>(UnpublishedPublicationIndex.StateKey);
        postPublishIndex.HasValue.ShouldBeTrue();
        postPublishIndex.Value.Entries.ShouldBeEmpty();

        // Duplicate submission is idempotent without re-invoking the domain service.
        DurableTaskStepActorOutcome duplicate = await ctx.Actor.SubmitDurableTaskStepAsync(submit1);
        duplicate.ShouldBe(committed);
        await ctx.Invoker.Received(1).InvokeAsync(Arg.Any<CommandEnvelope>(), Arg.Any<object?>(), Arg.Any<CancellationToken>());
        (await ctx.Actor.GetCurrentSequenceAsync()).ShouldBe(1);

        // Mismatched lookup (wrong expectedVersion or digest) returns Unresolved.
        (await ctx.Actor.LookupDurableTaskStepAsync(lookup1 with { ExpectedVersion = 1 })).Outcome.ShouldBe(DurableTaskEffectLookup.Unresolved);
        (await ctx.Actor.LookupDurableTaskStepAsync(lookup1 with { RequestSha256 = OtherRequestHash })).Outcome.ShouldBe(DurableTaskEffectLookup.Unresolved);

        // Checkpoint step 1 and mark step 2 pending in DurableTaskExecution.
        await harness.CompleteStepAsync(lease, 1, committed.Receipt!);
        await harness.MarkStepPendingAsync(lease, 2);

        // Step 2 rehydrates event 1 and commits two events (v1 -> v3).
        ctx.Invoker.InvokeAsync(Arg.Any<CommandEnvelope>(), Arg.Any<object?>(), Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                DomainServiceCurrentState state = call.ArgAt<object?>(1).ShouldBeOfType<DomainServiceCurrentState>();
                state.CurrentSequence.ShouldBe(1);
                state.Events.Count.ShouldBe(1);
                return DomainResult.Success([new TestEvent(), new TestEvent()]);
            });

        string step2Key = DurableTaskEffectStep.KeyFor(task.TaskId, 2);
        var submit2 = new DurableTaskStepSubmissionRequest(
            CreateTestEnvelope(),
            task.TaskId,
            2,
            step2Key,
            Fence: lease.Fence,
            LeaseExpiresAt: lease.ExpiresAt!.Value,
            ExpectedVersion: 1,
            RequestSha256: RequestHash);
        DurableTaskStepActorOutcome committed2 = await ctx.Actor.SubmitDurableTaskStepAsync(submit2);
        committed2.Outcome.ShouldBe(DurableTaskEffectLookup.Committed);
        committed2.CommittedVersion.ShouldBe(3);
        committed2.EventCount.ShouldBe(2);
        committed2.Receipt.ShouldBe("step-committed:v3");
        (await ctx.Actor.GetCurrentSequenceAsync()).ShouldBe(3);
    }

    /// <summary>Commits events, metadata, publication index entry and step receipt atomically in one StateManager.SaveStateAsync call before publishing.</summary>
    [Fact]
    public async Task SubmitDurableTaskStepAsync_CommitsEventsMetadataAndReceiptInOneSaveStateCall()
    {
        var clock = new FakeTimeProvider(StartedAt);
        var harness = new DurableTaskFenceHarness(clock);
        (CommittedDurableTaskAdmission task, DurableTaskLease lease) = await harness.AdmitAndAcquireAsync("one-save");
        await harness.MarkStepPendingAsync(lease, 1);

        var stateManager = new FaultInjectingActorStateManager();
        int saveCallsBeforePublish = 0;
        bool publicationIndexPresentAtPublish = false;
        bool receiptPresentAtPublish = false;
        CommandEnvelope command = CreateTestEnvelope();
        string stepKey = DurableTaskEffectStep.KeyFor(task.TaskId, 1);

        IEventPublisher publisher = Substitute.For<IEventPublisher>();
        publisher.PublishEventsAsync(
                Arg.Any<AggregateIdentity>(),
                Arg.Any<IReadOnlyList<EventEnvelope>>(),
                Arg.Any<string>(),
                Arg.Any<CancellationToken>(),
                Arg.Any<bool>())
            .Returns(call =>
            {
                saveCallsBeforePublish = stateManager.CommittedSnapshots.Count;
                IReadOnlyDictionary<string, object> committed = stateManager.CommittedState;
                publicationIndexPresentAtPublish = committed.TryGetValue(UnpublishedPublicationIndex.StateKey, out object? idxObj)
                    && idxObj is UnpublishedPublicationIndex idx
                    && idx.Entries.Any(e => e.MessageId == command.MessageId);
                receiptPresentAtPublish = committed.ContainsKey($"durable-task-step:{stepKey}");
                return new EventPublishResult(true, call.ArgAt<IReadOnlyList<EventEnvelope>>(1).Count, null);
            });

        using ServiceProvider services = CreateServices(harness.Verifier);
        ActorTestContext ctx = CreateActor(
            stateManager: stateManager,
            timeProvider: clock,
            eventPublisher: publisher,
            serviceProvider: services);
        ctx.Invoker.InvokeAsync(Arg.Any<CommandEnvelope>(), Arg.Any<object?>(), Arg.Any<CancellationToken>())
            .Returns(DomainResult.Success([new TestEvent()]));

        var request = new DurableTaskStepSubmissionRequest(
            command,
            task.TaskId,
            1,
            stepKey,
            Fence: lease.Fence,
            LeaseExpiresAt: lease.ExpiresAt!.Value,
            ExpectedVersion: 0,
            RequestSha256: RequestHash);

        DurableTaskStepActorOutcome outcome = await ctx.Actor.SubmitDurableTaskStepAsync(request);
        outcome.Outcome.ShouldBe(DurableTaskEffectLookup.Committed);
        saveCallsBeforePublish.ShouldBe(1);
        publicationIndexPresentAtPublish.ShouldBeTrue();
        receiptPresentAtPublish.ShouldBeTrue();
        stateManager.CommittedState[UnpublishedPublicationIndex.StateKey]
            .ShouldBeOfType<UnpublishedPublicationIndex>()
            .Entries.ShouldBeEmpty();
    }

    /// <summary>Expired leases throw without recording Rejected so a replacement worker with a fresh lease can commit.</summary>
    [Fact]
    public async Task SubmitDurableTaskStepAsync_ExpiredLeaseThrowsWithoutRecordingRejected()
    {
        var clock = new FakeTimeProvider(StartedAt);
        var harness = new DurableTaskFenceHarness(clock);
        (CommittedDurableTaskAdmission task, DurableTaskLease lease1) = await harness.AdmitAndAcquireAsync("expired-lease");
        await harness.MarkStepPendingAsync(lease1, 1);

        var stateManager = new InMemoryStateManager();
        using ServiceProvider services = CreateServices(harness.Verifier);
        ActorTestContext ctx = CreateActor(stateManager: stateManager, timeProvider: clock, serviceProvider: services);
        ctx.Invoker.InvokeAsync(Arg.Any<CommandEnvelope>(), Arg.Any<object?>(), Arg.Any<CancellationToken>())
            .Returns(DomainResult.Success([new TestEvent()]));

        string stepKey = DurableTaskEffectStep.KeyFor(task.TaskId, 1);
        var expired = new DurableTaskStepSubmissionRequest(
            CreateTestEnvelope(),
            task.TaskId,
            1,
            stepKey,
            Fence: lease1.Fence,
            LeaseExpiresAt: StartedAt, // ExpiresAt == now -> expired!
            ExpectedVersion: 0,
            RequestSha256: RequestHash);

        await Should.ThrowAsync<InvalidOperationException>(() => ctx.Actor.SubmitDurableTaskStepAsync(expired));
        await ctx.Invoker.DidNotReceive().InvokeAsync(Arg.Any<CommandEnvelope>(), Arg.Any<object?>(), Arg.Any<CancellationToken>());
        (await ctx.Actor.GetCurrentSequenceAsync()).ShouldBe(0);

        var lookup = new DurableTaskStepLookupQuery(TenantId, Domain, AggregateId, task.TaskId, 1, stepKey, 0, RequestHash);
        (await ctx.Actor.LookupDurableTaskStepAsync(lookup)).Outcome.ShouldBe(DurableTaskEffectLookup.Absent);

        // Also test expiry occurring DURING domain invocation: zero events committed, receipt stays Absent.
        ctx.Invoker.InvokeAsync(Arg.Any<CommandEnvelope>(), Arg.Any<object?>(), Arg.Any<CancellationToken>()).Returns(_ =>
        {
            clock.Advance(LeaseDuration);
            return DomainResult.Success([new TestEvent()]);
        });
        await Should.ThrowAsync<InvalidOperationException>(() => ctx.Actor.SubmitDurableTaskStepAsync(
            expired with { Fence = lease1.Fence, LeaseExpiresAt = lease1.ExpiresAt!.Value }));
        (await ctx.Actor.GetCurrentSequenceAsync()).ShouldBe(0);
        (await ctx.Actor.LookupDurableTaskStepAsync(lookup)).Outcome.ShouldBe(DurableTaskEffectLookup.Absent);

        // Fresh replacement lease (Fence 2) succeeds.
        DurableTaskLease lease2 = (await harness.Execution.TryAcquireAsync(task.TaskId)).ShouldNotBeNull();
        lease2.Fence.ShouldBe(2);
        ctx.Invoker.InvokeAsync(Arg.Any<CommandEnvelope>(), Arg.Any<object?>(), Arg.Any<CancellationToken>())
            .Returns(DomainResult.Success([new TestEvent()]));
        DurableTaskStepActorOutcome committed = await ctx.Actor.SubmitDurableTaskStepAsync(
            expired with { Fence = lease2.Fence, LeaseExpiresAt = lease2.ExpiresAt!.Value });
        committed.Outcome.ShouldBe(DurableTaskEffectLookup.Committed);
        committed.CommittedVersion.ShouldBe(1);
    }

    /// <summary>Cancelled task or superseded fence with a future caller-supplied LeaseExpiresAt is refused without appending events or recording Rejected.</summary>
    [Fact]
    public async Task SubmitDurableTaskStepAsync_CancelledTaskOrSupersededFenceWithFutureCallerLeaseIsRefusedWithoutRejected()
    {
        var clock = new FakeTimeProvider(StartedAt);
        var harness = new DurableTaskFenceHarness(clock, dependencyFailureBudget: 1);

        // Case 1: Cancelled task (pending step reached NeedsAttention then Cancelled) with future caller-supplied LeaseExpiresAt.
        (CommittedDurableTaskAdmission cancelledTask, DurableTaskLease cancelledLease) = await harness.AdmitAndAcquireAsync("cancelled-future");
        await harness.MarkStepPendingAsync(cancelledLease, 1);
        (await harness.Admission.CancelAsync(cancelledTask.TaskId)).Outcome.ShouldBe(DurableTaskCancellationOutcome.Cancelled);

        var stateManager = new InMemoryStateManager();
        using ServiceProvider services = CreateServices(harness.Verifier);
        ActorTestContext ctx = CreateActor(stateManager: stateManager, timeProvider: clock, serviceProvider: services);
        ctx.Invoker.InvokeAsync(Arg.Any<CommandEnvelope>(), Arg.Any<object?>(), Arg.Any<CancellationToken>())
            .Returns(DomainResult.Success([new TestEvent()]));

        string cancelledStepKey = DurableTaskEffectStep.KeyFor(cancelledTask.TaskId, 1);
        var cancelledRequest = new DurableTaskStepSubmissionRequest(
            CreateTestEnvelope(),
            cancelledTask.TaskId,
            1,
            cancelledStepKey,
            Fence: cancelledLease.Fence,
            LeaseExpiresAt: clock.GetUtcNow() + TimeSpan.FromHours(1), // Caller claims far-future lease!
            ExpectedVersion: 0,
            RequestSha256: RequestHash);

        await Should.ThrowAsync<InvalidOperationException>(() => ctx.Actor.SubmitDurableTaskStepAsync(cancelledRequest));
        await ctx.Invoker.DidNotReceive().InvokeAsync(Arg.Any<CommandEnvelope>(), Arg.Any<object?>(), Arg.Any<CancellationToken>());
        (await ctx.Actor.GetCurrentSequenceAsync()).ShouldBe(0);
        (await ctx.Actor.LookupDurableTaskStepAsync(new DurableTaskStepLookupQuery(
            TenantId, Domain, AggregateId, cancelledTask.TaskId, 1, cancelledStepKey, 0, RequestHash))).Outcome.ShouldBe(DurableTaskEffectLookup.Absent);

        // Case 2: Superseded fence with future caller-supplied LeaseExpiresAt.
        var multiAttemptHarness = new DurableTaskFenceHarness(clock, dependencyFailureBudget: 5);
        (CommittedDurableTaskAdmission supersededTask, DurableTaskLease staleLease) = await multiAttemptHarness.AdmitAndAcquireAsync("superseded-future");
        await multiAttemptHarness.MarkStepPendingAsync(staleLease, 1);
        clock.Advance(LeaseDuration);
        DurableTaskLease replacementLease = (await multiAttemptHarness.Execution.TryAcquireAsync(supersededTask.TaskId)).ShouldNotBeNull();
        replacementLease.Fence.ShouldBe(2);

        using ServiceProvider multiServices = CreateServices(multiAttemptHarness.Verifier);
        ActorTestContext multiCtx = CreateActor(stateManager: stateManager, timeProvider: clock, serviceProvider: multiServices);
        multiCtx.Invoker.InvokeAsync(Arg.Any<CommandEnvelope>(), Arg.Any<object?>(), Arg.Any<CancellationToken>())
            .Returns(DomainResult.Success([new TestEvent()]));

        string supersededStepKey = DurableTaskEffectStep.KeyFor(supersededTask.TaskId, 1);
        var staleRequest = new DurableTaskStepSubmissionRequest(
            CreateTestEnvelope(),
            supersededTask.TaskId,
            1,
            supersededStepKey,
            Fence: staleLease.Fence,
            LeaseExpiresAt: clock.GetUtcNow() + TimeSpan.FromHours(1), // Stale worker lies with future LeaseExpiresAt!
            ExpectedVersion: 0,
            RequestSha256: RequestHash);

        await Should.ThrowAsync<InvalidOperationException>(() => multiCtx.Actor.SubmitDurableTaskStepAsync(staleRequest));
        await multiCtx.Invoker.DidNotReceive().InvokeAsync(Arg.Any<CommandEnvelope>(), Arg.Any<object?>(), Arg.Any<CancellationToken>());
        (await multiCtx.Actor.GetCurrentSequenceAsync()).ShouldBe(0);
        (await multiCtx.Actor.LookupDurableTaskStepAsync(new DurableTaskStepLookupQuery(
            TenantId, Domain, AggregateId, supersededTask.TaskId, 1, supersededStepKey, 0, RequestHash))).Outcome.ShouldBe(DurableTaskEffectLookup.Absent);

        // Case 3: Mid-flight takeover during domain invocation before SaveStateAsync -> discards staged state and refuses!
        (CommittedDurableTaskAdmission midTakeoverTask, DurableTaskLease midLease1) = await multiAttemptHarness.AdmitAndAcquireAsync("mid-flight-takeover");
        await multiAttemptHarness.MarkStepPendingAsync(midLease1, 1);
        multiCtx.Invoker.InvokeAsync(Arg.Any<CommandEnvelope>(), Arg.Any<object?>(), Arg.Any<CancellationToken>()).Returns(async _ =>
        {
            clock.Advance(LeaseDuration);
            DurableTaskLease takenOver = (await multiAttemptHarness.Execution.TryAcquireAsync(midTakeoverTask.TaskId)).ShouldNotBeNull();
            takenOver.Fence.ShouldBe(2);
            return DomainResult.Success([new TestEvent()]);
        });

        string midKey = DurableTaskEffectStep.KeyFor(midTakeoverTask.TaskId, 1);
        await Should.ThrowAsync<InvalidOperationException>(() => multiCtx.Actor.SubmitDurableTaskStepAsync(
            new DurableTaskStepSubmissionRequest(
                CreateTestEnvelope(),
                midTakeoverTask.TaskId,
                1,
                midKey,
                Fence: midLease1.Fence,
                LeaseExpiresAt: clock.GetUtcNow() + TimeSpan.FromHours(1),
                ExpectedVersion: 0,
                RequestSha256: RequestHash)));
        (await multiCtx.Actor.GetCurrentSequenceAsync()).ShouldBe(0);
        (await multiCtx.Actor.LookupDurableTaskStepAsync(new DurableTaskStepLookupQuery(
            TenantId, Domain, AggregateId, midTakeoverTask.TaskId, 1, midKey, 0, RequestHash))).Outcome.ShouldBe(DurableTaskEffectLookup.Absent);

        // Replacement fence 2 on supersededTask still commits cleanly!
        multiCtx.Invoker.InvokeAsync(Arg.Any<CommandEnvelope>(), Arg.Any<object?>(), Arg.Any<CancellationToken>())
            .Returns(DomainResult.Success([new TestEvent()]));
        DurableTaskLease activeReplacement = (await multiAttemptHarness.Execution.TryAcquireAsync(supersededTask.TaskId)) ?? replacementLease;
        DurableTaskStepActorOutcome committed = await multiCtx.Actor.SubmitDurableTaskStepAsync(
            staleRequest with { Fence = activeReplacement.Fence, LeaseExpiresAt = activeReplacement.ExpiresAt!.Value });
        committed.Outcome.ShouldBe(DurableTaskEffectLookup.Committed);
        committed.CommittedVersion.ShouldBe(1);
    }

    /// <summary>Missing IDurableTaskStepFenceVerifier fails closed without invoking domain services or writing state.</summary>
    [Fact]
    public async Task SubmitDurableTaskStepAsync_MissingFenceVerifierFailsClosed()
    {
        var clock = new FakeTimeProvider(StartedAt);
        var stateManager = new InMemoryStateManager();
        ActorTestContext ctx = CreateActor(stateManager: stateManager, timeProvider: clock, serviceProvider: null);
        ctx.Invoker.InvokeAsync(Arg.Any<CommandEnvelope>(), Arg.Any<object?>(), Arg.Any<CancellationToken>())
            .Returns(DomainResult.Success([new TestEvent()]));

        const string taskId = "01KAZZZZZZZZZZZZZZZZZZZZZ1";
        string stepKey = DurableTaskEffectStep.KeyFor(taskId, 1);
        var request = new DurableTaskStepSubmissionRequest(
            CreateTestEnvelope(),
            taskId,
            1,
            stepKey,
            Fence: 1,
            LeaseExpiresAt: StartedAt + LeaseDuration,
            ExpectedVersion: 0,
            RequestSha256: RequestHash);

        InvalidOperationException ex = await Should.ThrowAsync<InvalidOperationException>(
            () => ctx.Actor.SubmitDurableTaskStepAsync(request));
        ex.Message.ShouldBe("Durable task step fence verifier is unavailable.");
        await ctx.Invoker.DidNotReceive().InvokeAsync(Arg.Any<CommandEnvelope>(), Arg.Any<object?>(), Arg.Any<CancellationToken>());
        (await ctx.Actor.GetCurrentSequenceAsync()).ShouldBe(0);
    }

    /// <summary>Expected-version mismatch, domain rejection, safe denial and NoOp persist Rejected with zero events and block late commits.</summary>
    [Fact]
    public async Task SubmitDurableTaskStepAsync_VersionMismatchAndDomainRefusalsPersistRejectedWithZeroEvents()
    {
        var clock = new FakeTimeProvider(StartedAt);
        var harness = new DurableTaskFenceHarness(clock);
        var stateManager = new InMemoryStateManager();
        using ServiceProvider services = CreateServices(harness.Verifier);
        ActorTestContext ctx = CreateActor(stateManager: stateManager, timeProvider: clock, serviceProvider: services);

        // 1. Expected-version mismatch (stream is v0, request expects v1).
        (CommittedDurableTaskAdmission task1, DurableTaskLease lease1) = await harness.AdmitAndAcquireAsync("reject-mismatch");
        await harness.MarkStepPendingAsync(lease1, 1);
        string mismatchKey = DurableTaskEffectStep.KeyFor(task1.TaskId, 1);
        DurableTaskStepActorOutcome mismatch = await ctx.Actor.SubmitDurableTaskStepAsync(new DurableTaskStepSubmissionRequest(
            CreateTestEnvelope(), task1.TaskId, 1, mismatchKey, lease1.Fence, lease1.ExpiresAt!.Value, ExpectedVersion: 1, RequestHash));
        mismatch.Outcome.ShouldBe(DurableTaskEffectLookup.Rejected);
        mismatch.FailureReason.ShouldBe("expected_version_mismatch");
        (await ctx.Actor.GetCurrentSequenceAsync()).ShouldBe(0);
        (await ctx.Actor.LookupDurableTaskStepAsync(new DurableTaskStepLookupQuery(
            TenantId, Domain, AggregateId, task1.TaskId, 1, mismatchKey, 1, RequestHash))).ShouldBe(mismatch);

        // 2. Domain rejection persists Rejected with zero events and blocks late retries.
        (CommittedDurableTaskAdmission task2, DurableTaskLease lease2) = await harness.AdmitAndAcquireAsync("reject-domain");
        await harness.MarkStepPendingAsync(lease2, 1);
        ctx.Invoker.InvokeAsync(Arg.Any<CommandEnvelope>(), Arg.Any<object?>(), Arg.Any<CancellationToken>())
            .Returns(DomainResult.Rejection([new TestRejectionEvent()]));
        string rejectKey = DurableTaskEffectStep.KeyFor(task2.TaskId, 1);
        var rejectReq = new DurableTaskStepSubmissionRequest(
            CreateTestEnvelope(), task2.TaskId, 1, rejectKey, lease2.Fence, lease2.ExpiresAt!.Value, ExpectedVersion: 0, RequestHash);
        DurableTaskStepActorOutcome rejected = await ctx.Actor.SubmitDurableTaskStepAsync(rejectReq);
        rejected.Outcome.ShouldBe(DurableTaskEffectLookup.Rejected);
        rejected.FailureReason.ShouldNotBeNull().ShouldStartWith("domain_rejection:");
        (await ctx.Actor.GetCurrentSequenceAsync()).ShouldBe(0);

        // Switching invoker to success cannot commit under the already-rejected step key.
        ctx.Invoker.InvokeAsync(Arg.Any<CommandEnvelope>(), Arg.Any<object?>(), Arg.Any<CancellationToken>())
            .Returns(DomainResult.Success([new TestEvent()]));
        (await ctx.Actor.SubmitDurableTaskStepAsync(rejectReq with { Fence = lease2.Fence + 1 })).Outcome.ShouldBe(DurableTaskEffectLookup.Rejected);
        (await ctx.Actor.GetCurrentSequenceAsync()).ShouldBe(0);

        // 3. DomainServiceSafeDenialException persists Rejected with zero events.
        (CommittedDurableTaskAdmission task3, DurableTaskLease lease3) = await harness.AdmitAndAcquireAsync("reject-denial");
        await harness.MarkStepPendingAsync(lease3, 1);
        ctx.Invoker.InvokeAsync(Arg.Any<CommandEnvelope>(), Arg.Any<object?>(), Arg.Any<CancellationToken>())
            .Returns<Task<DomainResult>>(_ => Task.FromException<DomainResult>(new DomainServiceSafeDenialException(403)));
        string denialKey = DurableTaskEffectStep.KeyFor(task3.TaskId, 1);
        DurableTaskStepActorOutcome denied = await ctx.Actor.SubmitDurableTaskStepAsync(new DurableTaskStepSubmissionRequest(
            CreateTestEnvelope(), task3.TaskId, 1, denialKey, lease3.Fence, lease3.ExpiresAt!.Value, ExpectedVersion: 0, RequestHash));
        denied.Outcome.ShouldBe(DurableTaskEffectLookup.Rejected);
        (await ctx.Actor.GetCurrentSequenceAsync()).ShouldBe(0);

        // 4. NoOp (zero events) persists Rejected with zero events.
        (CommittedDurableTaskAdmission task4, DurableTaskLease lease4) = await harness.AdmitAndAcquireAsync("reject-noop");
        await harness.MarkStepPendingAsync(lease4, 1);
        ctx.Invoker.InvokeAsync(Arg.Any<CommandEnvelope>(), Arg.Any<object?>(), Arg.Any<CancellationToken>())
            .Returns(DomainResult.NoOp());
        string noopKey = DurableTaskEffectStep.KeyFor(task4.TaskId, 1);
        DurableTaskStepActorOutcome noop = await ctx.Actor.SubmitDurableTaskStepAsync(new DurableTaskStepSubmissionRequest(
            CreateTestEnvelope(), task4.TaskId, 1, noopKey, lease4.Fence, lease4.ExpiresAt!.Value, ExpectedVersion: 0, RequestHash));
        noop.Outcome.ShouldBe(DurableTaskEffectLookup.Rejected);
        noop.FailureReason.ShouldBe("no_events_produced");
        (await ctx.Actor.GetCurrentSequenceAsync()).ShouldBe(0);
    }

    /// <summary>Actor identity mismatches and default IAggregateActor implementations fail closed.</summary>
    [Fact]
    public async Task SubmitAndLookupValidateIdentityAndDefaultInterfaceThrowsNotSupported()
    {
        const string taskId = "01KAZZZZZZZZZZZZZZZZZZZZZ1";
        ActorTestContext ctx = CreateActor();
        string stepKey = DurableTaskEffectStep.KeyFor(taskId, 1);

        await Should.ThrowAsync<ArgumentException>(() => ctx.Actor.SubmitDurableTaskStepAsync(new DurableTaskStepSubmissionRequest(
            CreateTestEnvelope(tenantId: "wrong-tenant"), taskId, 1, stepKey, 1, StartedAt + LeaseDuration, 0, RequestHash)));

        await Should.ThrowAsync<ArgumentException>(() => ctx.Actor.LookupDurableTaskStepAsync(new DurableTaskStepLookupQuery(
            "wrong-tenant", Domain, AggregateId, taskId, 1, stepKey, 0, RequestHash)));

        IAggregateActor legacy = Substitute.ForPartsOf<LegacyMinimalAggregateActor>();
        await Should.ThrowAsync<NotSupportedException>(() => legacy.SubmitDurableTaskStepAsync(new DurableTaskStepSubmissionRequest(
            CreateTestEnvelope(), taskId, 1, stepKey, 1, StartedAt + LeaseDuration, 0, RequestHash)));
        await Should.ThrowAsync<NotSupportedException>(() => legacy.LookupDurableTaskStepAsync(new DurableTaskStepLookupQuery(
            TenantId, Domain, AggregateId, taskId, 1, stepKey, 0, RequestHash)));
    }

    /// <summary>An erased aggregate partition cannot be resurrected at ExpectedVersion 0 by a Durable Task step.</summary>
    [Fact]
    public async Task SubmitDurableTaskStepAsync_ErasedPartitionRefusedAtExpectedVersionZero()
    {
        var clock = new FakeTimeProvider(StartedAt);
        var harness = new DurableTaskFenceHarness(clock);
        (CommittedDurableTaskAdmission task, DurableTaskLease lease) = await harness.AdmitAndAcquireAsync("erased-partition");
        await harness.MarkStepPendingAsync(lease, 1);

        var stateManager = new InMemoryStateManager();
        await stateManager.SetStateAsync(
            TrustedEffectErasureProgress.StateName,
            new TrustedEffectErasureProgress(1, 2, Completed: true, "erase-nonce"));
        await stateManager.SaveStateAsync();

        using ServiceProvider services = CreateServices(harness.Verifier);
        ActorTestContext ctx = CreateActor(stateManager: stateManager, timeProvider: clock, serviceProvider: services);
        ctx.Invoker.InvokeAsync(Arg.Any<CommandEnvelope>(), Arg.Any<object?>(), Arg.Any<CancellationToken>())
            .Returns(DomainResult.Success([new TestEvent()]));

        string stepKey = DurableTaskEffectStep.KeyFor(task.TaskId, 1);
        var request = new DurableTaskStepSubmissionRequest(
            CreateTestEnvelope(),
            task.TaskId,
            1,
            stepKey,
            Fence: lease.Fence,
            LeaseExpiresAt: lease.ExpiresAt!.Value,
            ExpectedVersion: 0,
            RequestSha256: RequestHash);

        InvalidOperationException ex = await Should.ThrowAsync<InvalidOperationException>(
            () => ctx.Actor.SubmitDurableTaskStepAsync(request));
        ex.Message.ShouldContain("tenant deletion");
        (await ctx.Actor.GetCurrentSequenceAsync()).ShouldBe(0);
    }

    /// <summary>Publication failure (result failure or thrown exception) persists UnpublishedEventsRecord, arms drain reminder, and normalizes whitespace CausationId.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task SubmitDurableTaskStepAsync_PublishFailurePersistsDrainRecordAndArmsReminder(bool throwOnPublish)
    {
        var clock = new FakeTimeProvider(StartedAt);
        var harness = new DurableTaskFenceHarness(clock);
        (CommittedDurableTaskAdmission task, DurableTaskLease lease) = await harness.AdmitAndAcquireAsync(
            throwOnPublish ? "publish-throw" : "publish-false");
        await harness.MarkStepPendingAsync(lease, 1);

        var stateManager = new InMemoryStateManager();
        ActorTimerManager timerManager = Substitute.For<ActorTimerManager>();
        IEventPublisher failingPublisher = Substitute.For<IEventPublisher>();
        if (throwOnPublish)
        {
            failingPublisher.PublishEventsAsync(
                    Arg.Any<AggregateIdentity>(),
                    Arg.Any<IReadOnlyList<EventEnvelope>>(),
                    Arg.Any<string>(),
                    Arg.Any<CancellationToken>(),
                    Arg.Any<bool>())
                .Returns<Task<EventPublishResult>>(_ => Task.FromException<EventPublishResult>(new IOException("broker unreachable")));
        }
        else
        {
            failingPublisher.PublishEventsAsync(
                    Arg.Any<AggregateIdentity>(),
                    Arg.Any<IReadOnlyList<EventEnvelope>>(),
                    Arg.Any<string>(),
                    Arg.Any<CancellationToken>(),
                    Arg.Any<bool>())
                .Returns(new EventPublishResult(false, 0, "pubsub_unavailable"));
        }

        using ServiceProvider services = CreateServices(harness.Verifier);
        ActorTestContext ctx = CreateActor(
            stateManager: stateManager,
            timeProvider: clock,
            eventPublisher: failingPublisher,
            timerManager: timerManager,
            serviceProvider: services);
        ctx.Invoker.InvokeAsync(Arg.Any<CommandEnvelope>(), Arg.Any<object?>(), Arg.Any<CancellationToken>())
            .Returns(DomainResult.Success([new TestEvent()]));

        CommandEnvelope command = CreateTestEnvelope(causationId: "   ");
        string stepKey = DurableTaskEffectStep.KeyFor(task.TaskId, 1);
        var request = new DurableTaskStepSubmissionRequest(
            command,
            task.TaskId,
            1,
            stepKey,
            Fence: lease.Fence,
            LeaseExpiresAt: lease.ExpiresAt!.Value,
            ExpectedVersion: 0,
            RequestSha256: RequestHash);

        DurableTaskStepActorOutcome outcome = await ctx.Actor.SubmitDurableTaskStepAsync(request);
        outcome.Outcome.ShouldBe(DurableTaskEffectLookup.Committed);

        // Whitespace CausationId fell back to MessageId on the persisted event.
        EventEnvelope[] persisted = await ctx.Actor.GetEventsAsync(0);
        persisted.Length.ShouldBe(1);
        persisted[0].CausationId.ShouldBe(command.MessageId);

        // Drain record persisted and drain reminder armed.
        ConditionalValue<UnpublishedEventsRecord> drain = await stateManager
            .TryGetStateAsync<UnpublishedEventsRecord>(UnpublishedEventsRecord.GetStateKey(command.MessageId));
        drain.HasValue.ShouldBeTrue();
        drain.Value.StartSequence.ShouldBe(1);
        drain.Value.EndSequence.ShouldBe(1);
        drain.Value.EventCount.ShouldBe(1);
        drain.Value.CausationId.ShouldBe(command.MessageId);
        drain.Value.ReminderArmedAt.ShouldNotBeNull();
        await timerManager.Received(1).RegisterReminderAsync(
            Arg.Is<ActorReminder>(r => r.Name == UnpublishedEventsRecord.GetReminderName(command.MessageId)));
    }

    /// <summary>Enrolled shared-projection domains wrap Durable Task step persistence with ISharedProjectionSourceWriteFence.</summary>
    [Fact]
    public async Task SubmitDurableTaskStepAsync_EnrolledDomainWrapsPersistenceWithSharedProjectionSourceWriteFence()
    {
        var clock = new FakeTimeProvider(StartedAt);
        var harness = new DurableTaskFenceHarness(clock);
        (CommittedDurableTaskAdmission task, DurableTaskLease lease) = await harness.AdmitAndAcquireAsync("source-fence");
        await harness.MarkStepPendingAsync(lease, 1);

        var timeline = new List<string>();
        string? intentId = null;
        ISharedProjectionSourceWriteFence sourceFence = Substitute.For<ISharedProjectionSourceWriteFence>();
        sourceFence.BeginWriteAsync(
                Arg.Any<AggregateIdentity>(),
                Arg.Any<string>(),
                Arg.Any<bool>(),
                Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                intentId = call.ArgAt<string>(1);
                timeline.Add("BeginWrite");
                return Task.CompletedTask;
            });
        sourceFence.CompleteWriteAsync(
                Arg.Any<AggregateIdentity>(),
                Arg.Any<string>(),
                Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                call.ArgAt<string>(1).ShouldBe(intentId);
                call.ArgAt<CancellationToken>(2).ShouldBe(CancellationToken.None);
                timeline.Add("CompleteWrite");
                return Task.CompletedTask;
            });

        var stateManager = new FaultInjectingActorStateManager();
        stateManager.ActBeforeCall("SaveState", 1, _ =>
        {
            timeline.Add("BeforeSaveState");
            return Task.CompletedTask;
        });

        using ServiceProvider services = CreateServices(harness.Verifier, sourceFence, Domain);
        ActorTestContext ctx = CreateActor(stateManager: stateManager, timeProvider: clock, serviceProvider: services);
        ctx.Invoker.InvokeAsync(Arg.Any<CommandEnvelope>(), Arg.Any<object?>(), Arg.Any<CancellationToken>())
            .Returns(DomainResult.Success([new TestEvent()]));

        string stepKey = DurableTaskEffectStep.KeyFor(task.TaskId, 1);
        DurableTaskStepActorOutcome outcome = await ctx.Actor.SubmitDurableTaskStepAsync(new DurableTaskStepSubmissionRequest(
            CreateTestEnvelope(), task.TaskId, 1, stepKey, lease.Fence, lease.ExpiresAt!.Value, 0, RequestHash));

        outcome.Outcome.ShouldBe(DurableTaskEffectLookup.Committed);
        timeline.ShouldBe(["BeginWrite", "BeforeSaveState", "CompleteWrite"]);
    }

    /// <summary>Payload protection v2 completions are notified Persisted on commit and NotPersisted if the fence fails before SaveStateAsync.</summary>
    [Fact]
    public async Task SubmitDurableTaskStepAsync_ExecutesPayloadProtectionV2CompletionProtocol()
    {
        var clock = new FakeTimeProvider(StartedAt);
        var protectionFixture = new InteractionPayloadProtectionHookFixture();
        AggregateIdentity owner = protectionFixture.Binding.Identity.Owner;
        var harness = new DurableTaskFenceHarness(clock, owner.TenantId);
        (CommittedDurableTaskAdmission task, DurableTaskLease lease) = await harness.AdmitAndAcquireAsync("pdenc-v2");
        await harness.MarkStepPendingAsync(lease, 1);

        var protectedEvent = new SerializedDomainEventPayload(
            protectionFixture.Binding.Identity.PayloadTypeId,
            InteractionPayloadProtectionHookFixture.Payload(),
            "json",
            null,
            null,
            null);

        // Case 1: Fence refuses right before SaveStateAsync -> staged state discarded and protection completed NotPersisted.
        int verifyCalls = 0;
        IDurableTaskStepFenceVerifier flakyVerifier = Substitute.For<IDurableTaskStepFenceVerifier>();
        flakyVerifier.VerifyAsync(
                Arg.Any<string>(),
                Arg.Any<string>(),
                Arg.Any<string>(),
                Arg.Any<string>(),
                Arg.Any<int>(),
                Arg.Any<string>(),
                Arg.Any<long>(),
                Arg.Any<string>(),
                Arg.Any<DateTimeOffset>(),
                Arg.Any<CancellationToken>())
            .Returns(_ =>
            {
                verifyCalls++;
                return verifyCalls == 1
                    ? Task.FromResult(new DurableTaskStepFenceVerificationResult(true, lease.ExpiresAt))
                    : Task.FromResult(new DurableTaskStepFenceVerificationResult(false, RefusalReason: "cancelled_before_save"));
            });

        var stateManager = new InMemoryStateManager();
        using ServiceProvider refusingServices = CreateServices(flakyVerifier);
        ActorTestContext refusingCtx = CreateActor(
            payloadProtectionService: protectionFixture.Service,
            stateManager: stateManager,
            timeProvider: clock,
            serviceProvider: refusingServices,
            actorId: owner.ActorId);
        refusingCtx.Invoker.InvokeAsync(Arg.Any<CommandEnvelope>(), Arg.Any<object?>(), Arg.Any<CancellationToken>())
            .Returns(DomainResult.Success([protectedEvent]));

        var command = new CommandEnvelope(
            MessageId: Guid.NewGuid().ToString(),
            TenantId: owner.TenantId,
            Domain: owner.Domain,
            AggregateId: owner.AggregateId,
            CommandType: "CreateInteraction",
            Payload: [1, 2, 3],
            CorrelationId: Guid.NewGuid().ToString(),
            CausationId: null,
            UserId: "system",
            Extensions: null);
        string stepKey = DurableTaskEffectStep.KeyFor(task.TaskId, 1);
        var request = new DurableTaskStepSubmissionRequest(
            command, task.TaskId, 1, stepKey, lease.Fence, lease.ExpiresAt!.Value, 0, RequestHash);

        await Should.ThrowAsync<InvalidOperationException>(() => refusingCtx.Actor.SubmitDurableTaskStepAsync(request));
        stateManager.CommittedState.ShouldBeEmpty();
        await protectionFixture.Occurrences.Registry.Received(1).CompleteWriterAsync(
            Arg.Any<InteractionOccurrenceIdentity>(),
            Arg.Any<string>(),
            Arg.Any<string>(),
            persisted: false,
            Arg.Any<CancellationToken>());

        // Case 2: Happy commit with fresh fixture activates the protected occurrence (Persisted).
        var commitFixture = new InteractionPayloadProtectionHookFixture();
        AggregateIdentity commitOwner = commitFixture.Binding.Identity.Owner;
        var commitHarness = new DurableTaskFenceHarness(clock, commitOwner.TenantId);
        (CommittedDurableTaskAdmission commitTask, DurableTaskLease commitLease) = await commitHarness.AdmitAndAcquireAsync("pdenc-v2-commit");
        await commitHarness.MarkStepPendingAsync(commitLease, 1);

        var commitState = new InMemoryStateManager();
        using ServiceProvider commitServices = CreateServices(commitHarness.Verifier);
        ActorTestContext commitCtx = CreateActor(
            payloadProtectionService: commitFixture.Service,
            stateManager: commitState,
            timeProvider: clock,
            serviceProvider: commitServices,
            actorId: commitOwner.ActorId);
        commitCtx.Invoker.InvokeAsync(Arg.Any<CommandEnvelope>(), Arg.Any<object?>(), Arg.Any<CancellationToken>())
            .Returns(DomainResult.Success([new SerializedDomainEventPayload(
                commitFixture.Binding.Identity.PayloadTypeId,
                InteractionPayloadProtectionHookFixture.Payload(),
                "json",
                null,
                null,
                null)]));

        var commitCommand = command with
        {
            MessageId = Guid.NewGuid().ToString(),
            TenantId = commitOwner.TenantId,
            Domain = commitOwner.Domain,
            AggregateId = commitOwner.AggregateId,
        };
        string commitStepKey = DurableTaskEffectStep.KeyFor(commitTask.TaskId, 1);
        DurableTaskStepActorOutcome committed = await commitCtx.Actor.SubmitDurableTaskStepAsync(
            new DurableTaskStepSubmissionRequest(
                commitCommand, commitTask.TaskId, 1, commitStepKey, commitLease.Fence, commitLease.ExpiresAt!.Value, 0, RequestHash));
        committed.Outcome.ShouldBe(DurableTaskEffectLookup.Committed);
        commitFixture.Occurrences.Record.ShouldNotBeNull().WriterState
            .ShouldBe(InteractionOccurrenceWriterState.Active);
    }

    /// <summary>Dapr actor remoting DTOs round-trip cleanly through DataContractSerializer.</summary>
    [Fact]
    public void DurableTaskStepActorContracts_RoundTripThroughDataContractSerializer()
    {
        const string taskId = "01KAZZZZZZZZZZZZZZZZZZZZZ5";
        string stepKey = DurableTaskEffectStep.KeyFor(taskId, 1);

        var submission = new DurableTaskStepSubmissionRequest(
            CreateTestEnvelope(causationId: "cause-1"),
            taskId,
            1,
            stepKey,
            Fence: 3,
            LeaseExpiresAt: StartedAt + LeaseDuration,
            ExpectedVersion: 2,
            RequestSha256: RequestHash);
        DurableTaskStepSubmissionRequest roundTrippedSubmission = RoundTripDataContract(submission);
        roundTrippedSubmission.TaskId.ShouldBe(submission.TaskId);
        roundTrippedSubmission.StepNumber.ShouldBe(submission.StepNumber);
        roundTrippedSubmission.StepKey.ShouldBe(submission.StepKey);
        roundTrippedSubmission.Fence.ShouldBe(submission.Fence);
        roundTrippedSubmission.LeaseExpiresAt.ShouldBe(submission.LeaseExpiresAt);
        roundTrippedSubmission.ExpectedVersion.ShouldBe(submission.ExpectedVersion);
        roundTrippedSubmission.RequestSha256.ShouldBe(submission.RequestSha256);
        roundTrippedSubmission.Command.MessageId.ShouldBe(submission.Command.MessageId);
        roundTrippedSubmission.Command.CausationId.ShouldBe("cause-1");
        roundTrippedSubmission.Command.Payload.ShouldBe(submission.Command.Payload);

        var query = new DurableTaskStepLookupQuery(
            TenantId, Domain, AggregateId, taskId, 1, stepKey, 2, RequestHash);
        RoundTripDataContract(query).ShouldBe(query);

        var committed = new DurableTaskStepActorOutcome(
            DurableTaskEffectLookup.Committed,
            CommittedVersion: 4,
            EventCount: 2,
            Receipt: "step-committed:v4");
        RoundTripDataContract(committed).ShouldBe(committed);

        var rejected = new DurableTaskStepActorOutcome(
            DurableTaskEffectLookup.Rejected,
            FailureReason: "expected_version_mismatch");
        RoundTripDataContract(rejected).ShouldBe(rejected);
    }

    /// <summary>AddDurableTaskStepFenceVerifier registers DurableTaskAdmissionStepFenceVerifier in DI and enforces LeaseOwner, WorkerId, and strict Running status on AggregateActor.</summary>
    [Fact]
    public async Task AddDurableTaskStepFenceVerifier_RegistersInDiAndEnforcesWorkerBoundLeaseOnAggregateActor()
    {
        var clock = new FakeTimeProvider(StartedAt);
        var harness = new DurableTaskFenceHarness(clock);
        DurableTaskWorkerIdentity workerA = DurableTaskWorkerIdentity.CreateVerified("worker-a");
        DurableTaskWorkerIdentity workerB = DurableTaskWorkerIdentity.CreateVerified("worker-b");

        var scope = new DurableTaskScope(TenantId, "actor-1", "sample.resource.update@1", "di-worker-bound");
        CommittedDurableTaskAdmission task = (await harness.Admission.AdmitAsync(scope, RequestHash)).Task.ShouldNotBeNull();
        DurableTaskLease leaseA = (await harness.Execution.TryAcquireAsync(task.TaskId, workerA)).ShouldNotBeNull();

        var serviceCollection = new ServiceCollection();
        serviceCollection.AddSingleton(harness.Admission);
        serviceCollection.AddDurableTaskStepFenceVerifier();
        using ServiceProvider services = serviceCollection.BuildServiceProvider();
        services.GetRequiredService<IDurableTaskStepFenceVerifier>().ShouldBeOfType<DurableTaskAdmissionStepFenceVerifier>();

        var stateManager = new InMemoryStateManager();
        ActorTestContext ctx = CreateActor(stateManager: stateManager, timeProvider: clock, serviceProvider: services);
        ctx.Invoker.InvokeAsync(Arg.Any<CommandEnvelope>(), Arg.Any<object?>(), Arg.Any<CancellationToken>())
            .Returns(DomainResult.Success([new TestEvent()]));

        string step1Key = DurableTaskEffectStep.KeyFor(task.TaskId, 1);

        // First put step 1 in WaitingForDependency -> worker-bound verifier must reject non-Running status!
        await harness.MarkStepPendingAsync(leaseA, 1);
        var waitingSubmit = new DurableTaskStepSubmissionRequest(
            CreateTestEnvelope(),
            task.TaskId,
            1,
            step1Key,
            leaseA.Fence,
            leaseA.ExpiresAt!.Value,
            0,
            RequestHash)
        {
            LeaseOwner = leaseA.Owner,
            WorkerId = workerA.WorkerId,
        };
        DurableTaskStepSubmissionRequest roundTripped = RoundTripDataContract(waitingSubmit);
        roundTripped.TaskId.ShouldBe(waitingSubmit.TaskId);
        roundTripped.StepNumber.ShouldBe(waitingSubmit.StepNumber);
        roundTripped.StepKey.ShouldBe(waitingSubmit.StepKey);
        roundTripped.Fence.ShouldBe(waitingSubmit.Fence);
        roundTripped.LeaseExpiresAt.ShouldBe(waitingSubmit.LeaseExpiresAt);
        roundTripped.ExpectedVersion.ShouldBe(waitingSubmit.ExpectedVersion);
        roundTripped.RequestSha256.ShouldBe(waitingSubmit.RequestSha256);
        roundTripped.LeaseOwner.ShouldBe(waitingSubmit.LeaseOwner);
        roundTripped.WorkerId.ShouldBe(waitingSubmit.WorkerId);
        await Should.ThrowAsync<InvalidOperationException>(() => ctx.Actor.SubmitDurableTaskStepAsync(waitingSubmit));

        // Now run inside a Running step attempt and test wrong WorkerId, missing WorkerId, wrong/missing LeaseOwner, and matching WorkerA.
        DurableTaskStepActorOutcome? committed = null;
        IDurableTaskEffect runningEffect = Substitute.For<IDurableTaskEffect>();
        runningEffect.LookupAsync(Arg.Any<DurableTaskEffectStep>(), Arg.Any<CancellationToken>())
            .Returns(async _ =>
            {
                // Wrong WorkerId fails closed without invoking domain service.
                await Should.ThrowAsync<InvalidOperationException>(() => ctx.Actor.SubmitDurableTaskStepAsync(
                    waitingSubmit with { WorkerId = workerB.WorkerId }));

                // Missing WorkerId against worker-bound lease fails closed.
                await Should.ThrowAsync<InvalidOperationException>(() => ctx.Actor.SubmitDurableTaskStepAsync(
                    waitingSubmit with { WorkerId = null }));

                // Wrong LeaseOwner fails closed.
                await Should.ThrowAsync<InvalidOperationException>(() => ctx.Actor.SubmitDurableTaskStepAsync(
                    waitingSubmit with { LeaseOwner = "wrong-owner" }));

                // Missing LeaseOwner against worker-bound lease fails closed.
                await Should.ThrowAsync<InvalidOperationException>(() => ctx.Actor.SubmitDurableTaskStepAsync(
                    waitingSubmit with { LeaseOwner = null }));

                await ctx.Invoker.DidNotReceiveWithAnyArgs().InvokeAsync(default!, default, default);

                // Exact LeaseOwner + WorkerId succeeds while Running.
                committed = await ctx.Actor.SubmitDurableTaskStepAsync(waitingSubmit);
                return (committed.Outcome, committed.Receipt);
            });

        string? receipt = await harness.Execution.RunIrreversibleStepAsync(leaseA, 1, runningEffect);
        receipt.ShouldBe("step-committed:v1");
        committed.ShouldNotBeNull();
        committed.Outcome.ShouldBe(DurableTaskEffectLookup.Committed);
        committed.CommittedVersion.ShouldBe(1);
        (await ctx.Actor.GetCurrentSequenceAsync()).ShouldBe(1);

        // Legacy 10-parameter-only custom verifier fails closed when LeaseOwner or WorkerId is presented, while still supporting unbound v8.0.0 requests.
        var legacyServices = new ServiceCollection();
        legacyServices.AddDurableTaskStepFenceVerifier<LegacyTenParamStepFenceVerifier>();
        using ServiceProvider legacyProvider = legacyServices.BuildServiceProvider();
        LegacyTenParamStepFenceVerifier legacyVerifier = legacyProvider.GetRequiredService<IDurableTaskStepFenceVerifier>()
            .ShouldBeOfType<LegacyTenParamStepFenceVerifier>();
        ActorTestContext legacyCtx = CreateActor(stateManager: new InMemoryStateManager(), timeProvider: clock, serviceProvider: legacyProvider);
        legacyCtx.Invoker.InvokeAsync(Arg.Any<CommandEnvelope>(), Arg.Any<object?>(), Arg.Any<CancellationToken>())
            .Returns(DomainResult.Success([new TestEvent()]));
        await Should.ThrowAsync<InvalidOperationException>(() => legacyCtx.Actor.SubmitDurableTaskStepAsync(waitingSubmit));
        await Should.ThrowAsync<InvalidOperationException>(() => legacyCtx.Actor.SubmitDurableTaskStepAsync(waitingSubmit with { WorkerId = null }));
        await Should.ThrowAsync<InvalidOperationException>(() => legacyCtx.Actor.SubmitDurableTaskStepAsync(waitingSubmit with { LeaseOwner = null }));
        legacyVerifier.LegacyCallCount.ShouldBe(0);
        DurableTaskStepActorOutcome legacyUnbound = await legacyCtx.Actor.SubmitDurableTaskStepAsync(
            waitingSubmit with { LeaseOwner = null, WorkerId = null });
        legacyUnbound.Outcome.ShouldBe(DurableTaskEffectLookup.Committed);
        legacyVerifier.LegacyCallCount.ShouldBeGreaterThan(0);

        // Custom 12-parameter verifier registered via AddDurableTaskStepFenceVerifier<T> receives (null, null) instead of being bypassed via the 10-parameter overload.
        var customServices = new ServiceCollection();
        customServices.AddDurableTaskStepFenceVerifier<WorkerAwareCustomStepFenceVerifier>();
        using ServiceProvider customProvider = customServices.BuildServiceProvider();
        WorkerAwareCustomStepFenceVerifier customVerifier = customProvider.GetRequiredService<IDurableTaskStepFenceVerifier>()
            .ShouldBeOfType<WorkerAwareCustomStepFenceVerifier>();
        ActorTestContext customCtx = CreateActor(stateManager: new InMemoryStateManager(), timeProvider: clock, serviceProvider: customProvider);
        await Should.ThrowAsync<InvalidOperationException>(() => customCtx.Actor.SubmitDurableTaskStepAsync(
            waitingSubmit with { LeaseOwner = null, WorkerId = null }));
        customVerifier.TwelveParamCallCount.ShouldBe(1);
        customVerifier.TenParamCallCount.ShouldBe(0);
    }

    private static T RoundTripDataContract<T>(T value)
    {
        var serializer = new DataContractSerializer(typeof(T));
        using var stream = new MemoryStream();
        serializer.WriteObject(stream, value);
        stream.Position = 0;
        return (T)serializer.ReadObject(stream).ShouldNotBeNull();
    }

    private static ServiceProvider CreateServices(
        IDurableTaskStepFenceVerifier verifier,
        ISharedProjectionSourceWriteFence? sourceFence = null,
        string? enrolledDomain = null)
    {
        var services = new ServiceCollection();
        services.AddSingleton(verifier);
        if (sourceFence is not null && enrolledDomain is not null)
        {
            services.AddSingleton(sourceFence);
            services.AddSingleton(Options.Create(new SharedProjectionSourceCaptureOptions
            {
                EnabledDomains = [enrolledDomain],
            }));
        }

        return services.BuildServiceProvider();
    }

    private sealed class DurableTaskFenceHarness
    {
        private readonly string _tenantId;

        public DurableTaskFenceHarness(TimeProvider clock, string tenantId = TenantId, int dependencyFailureBudget = 5)
        {
            _tenantId = tenantId;
            var store = new InMemoryReadModelStore();
            IDurableTaskAdmissionAuthorizer authorizer = Substitute.For<IDurableTaskAdmissionAuthorizer>();
            authorizer.AuthorizeAsync(Arg.Any<DurableTaskScope>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
                .Returns(new DurableTaskAdmissionAuthority(true, false, null));
            Admission = new DurableTaskAdmission(store, StoreName, authorizer, clock);
            Execution = new DurableTaskExecution(Admission, clock, LeaseDuration, dependencyFailureBudget: dependencyFailureBudget);
            Verifier = new DurableTaskAdmissionStepFenceVerifier(Admission);
        }

        public DurableTaskAdmission Admission { get; }

        public DurableTaskExecution Execution { get; }

        public DurableTaskAdmissionStepFenceVerifier Verifier { get; }

        public async Task<(CommittedDurableTaskAdmission Task, DurableTaskLease Lease)> AdmitAndAcquireAsync(string idempotencyKey)
        {
            var scope = new DurableTaskScope(_tenantId, "actor-1", "projects.update-setup@1", idempotencyKey);
            CommittedDurableTaskAdmission task = (await Admission.AdmitAsync(scope, RequestHash)).Task.ShouldNotBeNull();
            DurableTaskLease lease = (await Execution.TryAcquireAsync(task.TaskId)).ShouldNotBeNull();
            return (task, lease);
        }

        public async Task MarkStepPendingAsync(DurableTaskLease lease, int stepNumber)
        {
            IDurableTaskEffect pending = Substitute.For<IDurableTaskEffect>();
            pending.LookupAsync(Arg.Any<DurableTaskEffectStep>(), Arg.Any<CancellationToken>())
                .Returns(Task.FromException<(DurableTaskEffectLookup, string?)>(new IOException("pending")));
            await Should.ThrowAsync<IOException>(() => Execution.RunStepAsync(lease, stepNumber, pending));
        }

        public async Task CompleteStepAsync(DurableTaskLease lease, int stepNumber, string receipt)
        {
            IDurableTaskEffect completed = Substitute.For<IDurableTaskEffect>();
            completed.LookupAsync(Arg.Any<DurableTaskEffectStep>(), Arg.Any<CancellationToken>())
                .Returns(Task.FromResult<(DurableTaskEffectLookup, string?)>((DurableTaskEffectLookup.Committed, receipt)));
            (await Execution.RunStepAsync(lease, stepNumber, completed)).ShouldBe(receipt);
        }
    }
}
