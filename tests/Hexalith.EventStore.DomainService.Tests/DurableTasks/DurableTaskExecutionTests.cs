using Hexalith.EventStore.Client.Projections;
using Hexalith.EventStore.DomainService.DurableTasks;
using Hexalith.EventStore.DomainService.Tests.Fixtures;
using Hexalith.EventStore.Testing.Fakes;

using NSubstitute;

using Shouldly;

namespace Hexalith.EventStore.DomainService.Tests.DurableTasks;

/// <summary>Exercises fenced execution and authoritative effect recovery against the conditional store contract.</summary>
public sealed class DurableTaskExecutionTests
{
    /// <summary>The shared execution fixture state-store component.</summary>
    internal const string Component = "g1-task-state";
    private const string LeaseKey = "g1-execution-fixture-lease";
    private const int FailureBudget = 3;
    private static readonly string RequestHash = new('a', 64);
    private static readonly DurableTaskScope Scope = new("tenant", "original-actor", "sample.provision@1", "execution-key");
    private static readonly DateTimeOffset StartedAt = new(2026, 11, 25, 12, 0, 0, TimeSpan.Zero);
    private static readonly TimeSpan Duration = TimeSpan.FromSeconds(30);

    /// <summary>A replacement worker resumes after a lost owner reply and writes the original receipt once.</summary>
    [Fact]
    public async Task TakeoverRecoversTheCommittedOwnerReceipt()
    {
        var store = new InMemoryReadModelStore();
        await CommitWithLostReplyAsync(store, store);
        await RecoverAfterLostReplyAsync(store, store);
    }

    /// <summary>Supplying live UTC start and recovery timestamps keeps leases unexpired against a TimeProvider.System lookup host.</summary>
    [Fact]
    public async Task CommitAndRecoverWithLiveClockStayActiveAgainstSystemClockHost()
    {
        var store = new InMemoryReadModelStore();
        DateTimeOffset liveNow = DateTimeOffset.UtcNow;
        (_, DurableTaskLease initialLease) = await CommitWithLostReplyAsync(store, store, startAt: liveNow);
        var systemAdmission = new DurableTaskAdmission(store, Component, Authority(), TimeProvider.System);
        DurableTaskStepBinding initialBinding = (await systemAdmission.ResolveStepAsync(
            initialLease.Task.TaskId,
            DurableTaskEffectStep.KeyFor(initialLease.Task.TaskId, 2))).ShouldNotBeNull();
        initialBinding.AcceptsExecution(initialLease.Fence).ShouldBeTrue();

        (_, DurableTaskLease recoveredLease, _) = await RecoverAfterLostReplyAsync(
            store,
            store,
            verifyPending: async (_, activeLease, _) =>
            {
                DurableTaskStepBinding pendingBinding = (await systemAdmission.ResolveStepAsync(
                    activeLease.Task.TaskId,
                    DurableTaskEffectStep.KeyFor(activeLease.Task.TaskId, 2))).ShouldNotBeNull();
                pendingBinding.AcceptsExecution(activeLease.Fence).ShouldBeTrue();
            },
            recoverAt: DateTimeOffset.UtcNow);
        recoveredLease.Fence.ShouldBe(initialLease.Fence + 1);
    }

    /// <summary>An in-flight reply under an expired lease cannot checkpoint after takeover.</summary>
    [Fact]
    public async Task LateOwnerReplyCannotAdvanceTheStaleWorker()
    {
        var store = new InMemoryReadModelStore();
        var clock = new ManualTimeProvider(StartedAt);
        var admission = new DurableTaskAdmission(store, Component, Authority(), clock);
        var first = new DurableTaskExecution(admission, clock, Duration, FailureBudget);
        var second = new DurableTaskExecution(admission, clock, Duration, FailureBudget);
        CommittedDurableTaskAdmission task = (await admission.AdmitAsync(Scope, RequestHash)).Task.ShouldNotBeNull();
        DurableTaskLease stale = (await first.TryAcquireAsync(task)).ShouldNotBeNull();
        IDurableTaskEffect owner = Substitute.For<IDurableTaskEffect>();
        owner.LookupAsync(Arg.Any<DurableTaskEffectStep>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<(DurableTaskEffectLookup, string?)>((DurableTaskEffectLookup.Absent, null)));
        var requestStarted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var reply = new TaskCompletionSource<(DurableTaskEffectLookup, string?)>(TaskCreationOptions.RunContinuationsAsynchronously);
        owner.ExecuteAsync(Arg.Any<DurableTaskEffectStep>(), Arg.Any<CancellationToken>()).Returns(_ =>
        {
            requestStarted.SetResult();
            return reply.Task;
        });

        Task<string?> running = first.RunStepAsync(stale, 1, owner);
        await requestStarted.Task.WaitAsync(TimeSpan.FromSeconds(5));
        clock.Advance(Duration);
        DurableTaskLease lease = (await second.TryAcquireAsync(task)).ShouldNotBeNull();
        reply.SetResult((DurableTaskEffectLookup.Committed, "committed"));

        await Should.ThrowAsync<InvalidOperationException>(async () => await running);
        (await admission.GetProgressAsync(Scope, RequestHash)).ShouldNotBeNull().Checkpoint.ShouldBe(0);
        owner.LookupAsync(Arg.Is<DurableTaskEffectStep>(step => step.Fence == lease.Fence), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<(DurableTaskEffectLookup, string?)>((DurableTaskEffectLookup.Committed, "committed")));
        (await second.RunStepAsync(lease, 1, owner)).ShouldBe("committed");
        await owner.Received(1).ExecuteAsync(Arg.Any<DurableTaskEffectStep>(), Arg.Any<CancellationToken>());
    }

    /// <summary>An unresolved partial effect blocks automatic takeover and unauthorized reads hide progress.</summary>
    [Fact]
    public async Task UnresolvedEffectRequiresAttentionAndReauthorizesStatus()
    {
        var store = new InMemoryReadModelStore();
        var clock = new ManualTimeProvider(StartedAt);
        IDurableTaskAdmissionAuthorizer authorizer = Authority();
        var admission = new DurableTaskAdmission(store, Component, authorizer, clock);
        var execution = new DurableTaskExecution(admission, clock, Duration, FailureBudget);
        CommittedDurableTaskAdmission task = (await admission.AdmitAsync(Scope, RequestHash)).Task.ShouldNotBeNull();
        DurableTaskProgress initial = (await admission.GetProgressAsync(Scope, RequestHash)).ShouldNotBeNull();
        initial.Checkpoint.ShouldBe(0);
        initial.EffectPending.ShouldBeFalse();
        DurableTaskLease lease = (await execution.TryAcquireAsync(task)).ShouldNotBeNull();
        IDurableTaskEffect owner = Substitute.For<IDurableTaskEffect>();
        owner.LookupAsync(Arg.Any<DurableTaskEffectStep>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<(DurableTaskEffectLookup, string?)>((DurableTaskEffectLookup.Unresolved, null)));

        (await execution.RunStepAsync(lease, 1, owner)).ShouldBeNull();
        DurableTaskProgress progress = (await admission.GetProgressAsync(Scope, RequestHash)).ShouldNotBeNull();
        progress.NeedsAttention.ShouldBeTrue();
        progress.Status.ShouldBe(DurableTaskStatus.NeedsAttention);
        progress.EffectPending.ShouldBeTrue();
        progress.Checkpoint.ShouldBe(0);
        clock.Advance(Duration);
        (await execution.TryAcquireAsync(task)).ShouldBeNull();
        await owner.DidNotReceive().ExecuteAsync(Arg.Any<DurableTaskEffectStep>(), Arg.Any<CancellationToken>());

        authorizer.AuthorizeAsync(Scope, RequestHash, Arg.Any<CancellationToken>())
            .Returns(new DurableTaskAdmissionAuthority(false, false, null));
        (await admission.GetProgressAsync(Scope, RequestHash)).ShouldBeNull();
    }

    /// <summary>A receipt that differs from the committed checkpoint fences the task in NeedsAttention.</summary>
    [Fact]
    public async Task MismatchedOwnerReceiptRequiresAttention()
    {
        var clock = new ManualTimeProvider(StartedAt);
        var admission = new DurableTaskAdmission(new InMemoryReadModelStore(), Component, Authority(), clock);
        var execution = new DurableTaskExecution(admission, clock, Duration, FailureBudget);
        CommittedDurableTaskAdmission task = (await admission.AdmitAsync(Scope, RequestHash)).Task.ShouldNotBeNull();
        DurableTaskLease lease = (await execution.TryAcquireAsync(task)).ShouldNotBeNull();
        IDurableTaskEffect owner = Substitute.For<IDurableTaskEffect>();
        owner.LookupAsync(Arg.Any<DurableTaskEffectStep>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<(DurableTaskEffectLookup, string?)>((DurableTaskEffectLookup.Absent, null)));
        TaskCompletionSource[] started = [new(TaskCreationOptions.RunContinuationsAsynchronously), new(TaskCreationOptions.RunContinuationsAsynchronously)];
        TaskCompletionSource<(DurableTaskEffectLookup, string?)>[] replies = [new(TaskCreationOptions.RunContinuationsAsynchronously), new(TaskCreationOptions.RunContinuationsAsynchronously)];
        int calls = -1;
        owner.ExecuteAsync(Arg.Any<DurableTaskEffectStep>(), Arg.Any<CancellationToken>()).Returns(_ =>
        {
            int call = Interlocked.Increment(ref calls);
            started[call].SetResult();
            return replies[call].Task;
        });

        Task<string?> first = execution.RunStepAsync(lease, 1, owner);
        await started[0].Task.WaitAsync(TimeSpan.FromSeconds(5));
        Task<string?> second = execution.RunStepAsync(lease, 1, owner);
        await started[1].Task.WaitAsync(TimeSpan.FromSeconds(5));
        replies[0].SetResult((DurableTaskEffectLookup.Committed, "receipt-1"));
        (await first).ShouldBe("receipt-1");
        replies[1].SetResult((DurableTaskEffectLookup.Committed, "receipt-other"));

        (await Should.ThrowAsync<InvalidOperationException>(async () => await second)).Message.ShouldContain("differs");
        DurableTaskProgress progress = (await admission.GetProgressAsync(Scope, RequestHash)).ShouldNotBeNull();
        progress.Status.ShouldBe(DurableTaskStatus.NeedsAttention);
        progress.Receipts.ShouldBe(["receipt-1"]);
        clock.Advance(Duration);
        (await execution.TryAcquireAsync(task)).ShouldBeNull();
    }

    /// <summary>Persists a checkpoint followed by an owner commit whose reply is lost.</summary>
    internal static async Task<(DurableTaskAdmission Admission, DurableTaskLease Lease)> CommitWithLostReplyAsync(
        IReadModelStore primary,
        IReadModelStore replica,
        Func<DurableTaskAdmission, DurableTaskLease, Task>? verifyOwnerBinding = null,
        DateTimeOffset? startAt = null)
    {
        var clock = new ManualTimeProvider(startAt ?? StartedAt);
        var first = new DurableTaskAdmission(primary, Component, Authority(), clock);
        var second = new DurableTaskAdmission(replica, Component, Authority(), clock);
        var worker = new DurableTaskExecution(first, clock, Duration, FailureBudget);
        CommittedDurableTaskAdmission task = (await first.AdmitAsync(Scope, RequestHash)).Task.ShouldNotBeNull();
        DurableTaskLease lease = (await worker.TryAcquireAsync(task)).ShouldNotBeNull();
        (await new DurableTaskExecution(second, clock, Duration, FailureBudget).TryAcquireAsync(task)).ShouldBeNull();
        (await primary.TrySaveAsync(Component, LeaseKey, lease, string.Empty)).ShouldBeTrue();

        IDurableTaskEffect owner = PersistedOwner(primary, loseSecondReply: true,
            verifyOwnerBinding is null ? null : () => verifyOwnerBinding(second, lease));
        (await worker.RunStepAsync(lease, 1, owner)).ShouldBe("receipt-1");
        await Should.ThrowAsync<IOException>(() => worker.RunStepAsync(lease, 2, owner));

        DurableTaskProgress pending = (await second.GetProgressAsync(Scope, RequestHash)).ShouldNotBeNull();
        pending.Receipts.ShouldBe(["receipt-1"]);
        pending.EffectPending.ShouldBeTrue();
        pending.NeedsAttention.ShouldBeFalse();
        pending.Status.ShouldBe(DurableTaskStatus.WaitingForDependency);
        (await replica.GetAsync<string>(Component, OwnerKey(task, 2))).Value.ShouldBe("receipt-2");
        return (second, lease);
    }

    /// <summary>Recovers the owner commit from the retained provider after replacing the worker and both sidecars.</summary>
    internal static async Task<(DurableTaskAdmission Admission, DurableTaskLease Lease, long StaleFence)> RecoverAfterLostReplyAsync(
        IReadModelStore primary,
        IReadModelStore replica,
        Func<DurableTaskAdmission, DurableTaskLease, long, Task>? verifyPending = null,
        DateTimeOffset? recoverAt = null)
    {
        DurableTaskLease stale = (await primary.GetAsync<DurableTaskLease>(Component, LeaseKey)).Value.ShouldNotBeNull();
        DateTimeOffset staleStart = stale.ExpiresAt is { } staleExpiry ? staleExpiry - Duration : StartedAt;
        DateTimeOffset effectiveRecoverAt = recoverAt is { } requested && stale.ExpiresAt is { } exp
            ? (requested > exp ? requested : exp)
            : (recoverAt ?? stale.ExpiresAt ?? StartedAt + Duration);
        var clock = new ManualTimeProvider(effectiveRecoverAt);
        var first = new DurableTaskAdmission(primary, Component, Authority(), clock);
        var second = new DurableTaskAdmission(replica, Component, Authority(), clock);
        var worker = new DurableTaskExecution(second, clock, Duration, FailureBudget);
        CommittedDurableTaskAdmission task = (await second.GetCommittedAsync(Scope, RequestHash)).ShouldNotBeNull();
        task.ShouldBe(stale.Task);
        string ownerKey = OwnerKey(task, 2);
        ReadModelEntry<string> ownerBefore = await replica.GetAsync<string>(Component, ownerKey);
        ownerBefore.Value.ShouldBe("receipt-2");
        ownerBefore.ETag.ShouldNotBeNullOrEmpty();
        DurableTaskLease lease = (await worker.TryAcquireAsync(task)).ShouldNotBeNull();
        lease.Fence.ShouldBe(stale.Fence + 1);
        lease.Owner.ShouldNotBe(stale.Owner);
        IDurableTaskEffect unavailableOwner = Substitute.For<IDurableTaskEffect>();
        unavailableOwner.LookupAsync(Arg.Any<DurableTaskEffectStep>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromException<(DurableTaskEffectLookup, string?)>(new IOException("Owner is unavailable.")));

        var staleWorker = new DurableTaskExecution(first, new ManualTimeProvider(staleStart), Duration, FailureBudget);
        await Should.ThrowAsync<InvalidOperationException>(() => staleWorker.RunStepAsync(stale, 2, unavailableOwner));
        await unavailableOwner.DidNotReceive().LookupAsync(Arg.Any<DurableTaskEffectStep>(), Arg.Any<CancellationToken>());
        await Should.ThrowAsync<IOException>(() => worker.RunStepAsync(lease, 2, unavailableOwner));
        await unavailableOwner.DidNotReceive().ExecuteAsync(Arg.Any<DurableTaskEffectStep>(), Arg.Any<CancellationToken>());
        DurableTaskProgress pending = (await first.GetProgressAsync(Scope, RequestHash)).ShouldNotBeNull();
        pending.Receipts.ShouldBe(["receipt-1"]);
        pending.EffectPending.ShouldBeTrue();
        pending.Status.ShouldBe(DurableTaskStatus.WaitingForDependency);
        if (verifyPending is not null)
        {
            await verifyPending(second, lease, stale.Fence);
        }

        IDurableTaskEffect owner = PersistedOwner(replica, loseSecondReply: false);
        (await worker.RunStepAsync(lease, 2, owner)).ShouldBe("receipt-2");
        (await worker.RunStepAsync(lease, 2, owner)).ShouldBe("receipt-2");
        await owner.Received(1).LookupAsync(new DurableTaskEffectStep(task, 2, $"{task.TaskId}/step/2", lease.Fence), Arg.Any<CancellationToken>());
        await owner.DidNotReceive().ExecuteAsync(Arg.Any<DurableTaskEffectStep>(), Arg.Any<CancellationToken>());
        DurableTaskProgress completed = (await first.GetProgressAsync(Scope, RequestHash)).ShouldNotBeNull();
        completed.Receipts.ShouldBe(["receipt-1", "receipt-2"]);
        completed.EffectPending.ShouldBeFalse();
        completed.Attempts.ShouldBe(0);
        completed.NeedsAttention.ShouldBeFalse();
        completed.Status.ShouldBe(DurableTaskStatus.Running);
        DurableTaskProgress byId = (await second.GetStatusAsync(task.TaskId)).ShouldNotBeNull().Progress;
        byId.Receipts.ShouldBe(completed.Receipts);
        byId.Status.ShouldBe(DurableTaskStatus.Running);
        (await first.AdmitAsync(Scope, RequestHash)).Task.ShouldBe(task);
        (await replica.GetAsync<string>(Component, ownerKey)).ShouldBe(ownerBefore);
        (await primary.GetAsync<string>(Component, ownerKey)).ShouldBe(ownerBefore);
        return (second, lease, stale.Fence);
    }

    private static IDurableTaskAdmissionAuthorizer Authority()
    {
        IDurableTaskAdmissionAuthorizer authorizer = Substitute.For<IDurableTaskAdmissionAuthorizer>();
        authorizer.AuthorizeAsync(Scope, RequestHash, Arg.Any<CancellationToken>())
            .Returns(new DurableTaskAdmissionAuthority(true, false, null));
        return authorizer;
    }

    private static IDurableTaskEffect PersistedOwner(IReadModelStore store, bool loseSecondReply, Func<Task>? verifySecondStepBinding = null)
    {
        IDurableTaskEffect owner = Substitute.For<IDurableTaskEffect>();
        owner.LookupAsync(Arg.Any<DurableTaskEffectStep>(), Arg.Any<CancellationToken>())
            .Returns(call => LookupAsync(call.Arg<DurableTaskEffectStep>(), call.Arg<CancellationToken>()));
        owner.ExecuteAsync(Arg.Any<DurableTaskEffectStep>(), Arg.Any<CancellationToken>())
            .Returns(call => ExecuteAsync(call.Arg<DurableTaskEffectStep>(), call.Arg<CancellationToken>()));
        return owner;

        async Task<(DurableTaskEffectLookup, string?)> LookupAsync(DurableTaskEffectStep step, CancellationToken cancellationToken)
        {
            string? receipt = (await store.GetAsync<string>(Component, "owner-" + step.Key, cancellationToken)).Value;
            return receipt is null ? (DurableTaskEffectLookup.Absent, null) : (DurableTaskEffectLookup.Committed, receipt);
        }

        async Task<(DurableTaskEffectLookup, string?)> ExecuteAsync(DurableTaskEffectStep step, CancellationToken cancellationToken)
        {
            if (step.Number == 2 && verifySecondStepBinding is not null)
            {
                await verifySecondStepBinding();
            }

            string receipt = $"receipt-{step.Number}";
            (await store.TrySaveAsync(Component, "owner-" + step.Key, receipt, string.Empty, cancellationToken)).ShouldBeTrue();
            return loseSecondReply && step.Number == 2 ? throw new IOException("Lost owner reply after commit.") : (DurableTaskEffectLookup.Committed, receipt);
        }
    }

    /// <summary>Returns the owner row key for the numbered fixture step.</summary>
    internal static string OwnerKey(CommittedDurableTaskAdmission task, int number) => $"owner-{task.TaskId}/step/{number}";
}
