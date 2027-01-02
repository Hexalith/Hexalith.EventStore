using System.Text;

using Hexalith.EventStore.Client.Projections;
using Hexalith.EventStore.DomainService.DurableTasks;
using Hexalith.EventStore.DomainService.Tests.Fixtures;
using Hexalith.EventStore.Testing.Fakes;

using NSubstitute;

using Shouldly;

namespace Hexalith.EventStore.DomainService.Tests.DurableTasks;

/// <summary>Verifies strict TransactionQualified step commits, no private manifest leaks, rejection recovery, and guarded step-2 receipt protection.</summary>
public sealed class DurableTaskGuardedReceiptAndStrictCommitTests
{
    private const string StoreName = "strict-commit-store";
    private const string PrivateIntentSentinel = "STRICT-COMMIT-PRIVATE-SENTINEL-661";
    private const string ProvenanceSentinel = "STRICT-COMMIT-PROVENANCE-SENTINEL-662";
    private static readonly string RequestHash = new('d', 64);
    private static readonly DurableTaskScope Scope = new("tenant-1", "actor-1", "sample.strict.v1", "strict-key-1");
    private static readonly DurableTaskAggregateTarget Target = new("tenant-1", "sample-domain", "res-strict-1");
    private static readonly DateTimeOffset StartedAt = new(2027, 1, 1, 13, 0, 0, TimeSpan.Zero);
    private static readonly TimeSpan LeaseDuration = TimeSpan.FromSeconds(30);
    private static readonly DurableTaskWorkerIdentity WorkerA = DurableTaskWorkerIdentity.CreateVerified("worker-a");
    private static readonly DurableTaskWorkerIdentity WorkerB = DurableTaskWorkerIdentity.CreateVerified("worker-b");

    /// <summary>Strict commit store rejects non-atomic stores, enforces clock-skew margin and Running status, and writes zero recovery manifests containing private intent.</summary>
    [Fact]
    public async Task StrictCommitStore_RejectsNonAtomicStore_EnforcesSkewAndRunning_AndOmitsPrivateManifests()
    {
        var resumableStore = new InMemoryReadModelStore();
        var clock = new ManualTimerTimeProvider(StartedAt);
        var resumableAdmission = new DurableTaskAdmission(resumableStore, StoreName, AllowAll(), clock);

        Should.Throw<InvalidOperationException>(() => new DurableTaskStepCommitStore(
            resumableStore,
            StoreName,
            resumableAdmission,
            clock,
            new DurableTaskStepCommitOptions(RequireTransactionQualified: true)));

        IReadModelStore nonBatch = Substitute.For<IReadModelStore>();
        Should.Throw<InvalidOperationException>(() => new DurableTaskStepCommitStore(
            nonBatch,
            StoreName,
            new DurableTaskAdmission(nonBatch, StoreName, AllowAll(), clock),
            clock,
            new DurableTaskStepCommitOptions(RequireTransactionQualified: true)));

        var store = new InMemoryReadModelStore();
        store.BatchOptions.StoreProfiles[StoreName] = ReadModelBatchStoreProfile.TransactionQualified;
        var admission = new DurableTaskAdmission(store, StoreName, AllowAll(), clock);
        var execution = new DurableTaskExecution(admission, clock, LeaseDuration, dependencyFailureBudget: 3);
        var commitStore = new DurableTaskStepCommitStore(
            store,
            StoreName,
            admission,
            clock,
            new DurableTaskStepCommitOptions(
                RequireTransactionQualified: true,
                ClockSkewSafetyMargin: TimeSpan.FromSeconds(5),
                RequireRunningStatus: true));

        var admitOptions = new DurableTaskGuardedAdmissionOptions
        {
            PrivateIntent = new DurableTaskPrivateIntent(PrivateIntentSentinel, 1024),
            DelegationProvenance = new DurableTaskDelegationProvenance(ProvenanceSentinel, 1024),
            ExpectedStreamVersion = new DurableTaskExpectedStreamVersion(Target, 0),
        };
        CommittedDurableTaskAdmission task = (await admission.AdmitAsync(Scope, RequestHash, admitOptions)).Task.ShouldNotBeNull();
        DurableTaskLease lease = (await execution.TryAcquireAsync(task.TaskId, WorkerA)).ShouldNotBeNull();

        // Advance to 4s remaining (inside 5s ClockSkewSafetyMargin) -> SubmitStepAsync must fail closed even before ExpiresAt!
        IDurableTaskEffect skewProbe = Substitute.For<IDurableTaskEffect>();
        skewProbe.LookupAsync(Arg.Any<DurableTaskEffectStep>(), Arg.Any<CancellationToken>())
            .Returns(async call =>
            {
                DurableTaskEffectStep step = call.Arg<DurableTaskEffectStep>();
                clock.Advance(TimeSpan.FromSeconds(26));
                var ev = new DurableTaskStepEvent("Updated", Encoding.UTF8.GetBytes("{}"), clock.GetUtcNow());
                await Should.ThrowAsync<InvalidOperationException>(() => commitStore.SubmitStepAsync(
                    new DurableTaskStepCommitRequest(Target, step, lease.Owner, 0, [ev], "r1") { WorkerId = WorkerA.WorkerId }));
                return await Task.FromException<(DurableTaskEffectLookup, string?)>(new IOException("stop-after-skew-check"));
            });
        await Should.ThrowAsync<IOException>(() => execution.RunIrreversibleStepAsync(lease, 1, skewProbe));

        // Task is now WaitingForDependency -> direct SubmitStepAsync fails closed because RequireRunningStatus is true!
        var waitingStep = new DurableTaskEffectStep(task, 1, DurableTaskEffectStep.KeyFor(task.TaskId, 1), lease.Fence);
        clock.Advance(TimeSpan.FromSeconds(-20)); // plenty of time left, still WaitingForDependency
        await Should.ThrowAsync<InvalidOperationException>(() => commitStore.SubmitStepAsync(
            new DurableTaskStepCommitRequest(
                Target,
                waitingStep,
                lease.Owner,
                0,
                [new DurableTaskStepEvent("Updated", Encoding.UTF8.GetBytes("{}"), clock.GetUtcNow())],
                "r1")
            {
                WorkerId = WorkerA.WorkerId,
            }));

        // Remaining-lease cancellation deadline cancels in-flight TransactionQualified batch execution before expiry minus skew margin.
        bool observedLeaseDeadlineCancellation = false;
        store.BatchFaultHook = (phase, _, ct) =>
        {
            if (phase == ReadModelBatchPhase.BeforeCommit && !observedLeaseDeadlineCancellation)
            {
                ct.IsCancellationRequested.ShouldBeFalse();
                clock.Advance(TimeSpan.FromSeconds(25)); // 30s lease - 5s skew margin = 25s remaining
                observedLeaseDeadlineCancellation = ct.IsCancellationRequested;
                ct.ThrowIfCancellationRequested();
            }

            return Task.CompletedTask;
        };
        try
        {
            IDurableTaskEffect deadlineStep = Substitute.For<IDurableTaskEffect>();
            deadlineStep.LookupAsync(Arg.Any<DurableTaskEffectStep>(), Arg.Any<CancellationToken>())
                .Returns(Task.FromResult<(DurableTaskEffectLookup, string?)>((DurableTaskEffectLookup.Absent, null)));
            deadlineStep.ExecuteAsync(Arg.Any<DurableTaskEffectStep>(), Arg.Any<CancellationToken>())
                .Returns(async call =>
                {
                    DurableTaskStepCommitResult r = await commitStore.SubmitStepAsync(
                        new DurableTaskStepCommitRequest(
                            Target,
                            call.Arg<DurableTaskEffectStep>(),
                            lease.Owner,
                            0,
                            [new DurableTaskStepEvent("Updated", Encoding.UTF8.GetBytes("{}"), clock.GetUtcNow())],
                            "step1-deadline")
                        {
                            WorkerId = WorkerA.WorkerId,
                        });
                    return (r.Outcome, r.Receipt);
                });
            await Should.ThrowAsync<IOException>(() => execution.RunIrreversibleStepAsync(lease, 1, deadlineStep));
        }
        finally
        {
            store.BatchFaultHook = null;
        }

        observedLeaseDeadlineCancellation.ShouldBeTrue();
        clock.Advance(TimeSpan.FromSeconds(-25)); // restore clock so lease is live again for the commit below

        // Fresh Running attempt commits cleanly with zero events duplicated and zero manifest keys leaking private intent.
        IDurableTaskEffect commit = Substitute.For<IDurableTaskEffect>();
        commit.LookupAsync(Arg.Any<DurableTaskEffectStep>(), Arg.Any<CancellationToken>())
            .Returns(async call =>
            {
                DurableTaskStepCommitResult lookup = await commitStore.LookupStepAsync(Target, call.Arg<DurableTaskEffectStep>(), 0);
                return (lookup.Outcome, lookup.Receipt);
            });
        commit.ExecuteAsync(Arg.Any<DurableTaskEffectStep>(), Arg.Any<CancellationToken>())
            .Returns(async call =>
            {
                DurableTaskStepCommitResult res = await commitStore.SubmitStepAsync(
                    new DurableTaskStepCommitRequest(
                        Target,
                        call.Arg<DurableTaskEffectStep>(),
                        lease.Owner,
                        0,
                        [new DurableTaskStepEvent("Updated", Encoding.UTF8.GetBytes("""{"ok":true}"""), clock.GetUtcNow())],
                        "step1-committed:v1")
                    {
                        WorkerId = WorkerA.WorkerId,
                    });
                return (res.Outcome, res.Receipt);
            });

        (await execution.RunIrreversibleStepAsync(lease, 1, commit)).ShouldBe("step1-committed:v1");
        (await commitStore.ReadHeadAsync(Target)).Version.ShouldBe(1);

        // Verify zero recovery-manifest or non-admission keys contain private intent or provenance bytes.
        string admissionKey = DurableTaskAdmission.ValidateAndGetKey(Scope, RequestHash);
        IReadOnlyDictionary<string, byte[]> rawEntries = store.SnapshotRawEntries(StoreName);
        foreach ((string key, byte[] bytes) in rawEntries)
        {
            if (string.Equals(key, admissionKey, StringComparison.Ordinal))
            {
                continue;
            }

            string text = Encoding.UTF8.GetString(bytes);
            text.ShouldNotContain(PrivateIntentSentinel);
            text.ShouldNotContain(ProvenanceSentinel);
        }
    }

    /// <summary>Guarded step-2 receipt succeeds at exact head v+1 before a separate Succeeded transition, and withholds receipt -> NeedsAttention when head advances to v+2.</summary>
    [Fact]
    public async Task GuardedStep2Receipt_GuardsAgainstAdvancedHead_WithoutRejectingStep1()
    {
        var store = new InMemoryReadModelStore();
        store.BatchOptions.StoreProfiles[StoreName] = ReadModelBatchStoreProfile.TransactionQualified;
        var clock = new ManualTimeProvider(StartedAt);
        var admission = new DurableTaskAdmission(store, StoreName, AllowAll(), clock);
        var execution = new DurableTaskExecution(admission, clock, LeaseDuration, dependencyFailureBudget: 3);
        var commitStore = new DurableTaskStepCommitStore(
            store,
            StoreName,
            admission,
            clock,
            new DurableTaskStepCommitOptions(RequireTransactionQualified: true, RequireRunningStatus: true));

        CommittedDurableTaskAdmission task = (await admission.AdmitAsync(Scope, RequestHash)).Task.ShouldNotBeNull();
        DurableTaskLease leaseA = (await execution.TryAcquireAsync(task.TaskId, WorkerA)).ShouldNotBeNull();

        // Commit step 1: v0 -> v1.
        IDurableTaskEffect step1 = Substitute.For<IDurableTaskEffect>();
        step1.LookupAsync(Arg.Any<DurableTaskEffectStep>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<(DurableTaskEffectLookup, string?)>((DurableTaskEffectLookup.Absent, null)));
        step1.ExecuteAsync(Arg.Any<DurableTaskEffectStep>(), Arg.Any<CancellationToken>())
            .Returns(async call =>
            {
                DurableTaskStepCommitResult res = await commitStore.SubmitStepAsync(
                    new DurableTaskStepCommitRequest(
                        Target,
                        call.Arg<DurableTaskEffectStep>(),
                        leaseA.Owner,
                        0,
                        [new DurableTaskStepEvent("ResourceUpdated", Encoding.UTF8.GetBytes("""{"v":1}"""), StartedAt)],
                        "step1-committed:v1")
                    {
                        WorkerId = WorkerA.WorkerId,
                    });
                return (res.Outcome, res.Receipt);
            });
        (await execution.RunIrreversibleStepAsync(leaseA, 1, step1)).ShouldBe("step1-committed:v1");

        // Race: while step 2 is confirming v1, a competing writer appends v1 -> v2 right before the step-2 receipt commits!
        bool raced = false;
        store.BatchFaultHook = async (phase, _, ct) =>
        {
            if (phase == ReadModelBatchPhase.BeforeCommit && !raced)
            {
                raced = true;
                store.BatchFaultHook = null;
                (await commitStore.AppendNonTaskEventsAsync(
                    Target, 1, [new DurableTaskStepEvent("LaterUpdate", Encoding.UTF8.GetBytes("""{"v":2}"""), StartedAt)],
                    "actor-other", "corr-later", "msg-later", ct)).ShouldBe(2);
            }
        };

        IDurableTaskEffect step2 = Substitute.For<IDurableTaskEffect>();
        step2.LookupAsync(Arg.Any<DurableTaskEffectStep>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<(DurableTaskEffectLookup, string?)>((DurableTaskEffectLookup.Committed, $"step2-confirmed:v1:f{leaseA.Fence}")));

        string? receipt2 = await execution.RunStepAsync(
            leaseA,
            2,
            step2,
            new DurableTaskExpectedStreamVersion(Target, ExpectedVersion: 1));

        raced.ShouldBeTrue();
        receipt2.ShouldBeNull();

        // Step-1 event and receipt are preserved; no step-2 receipt written; status is NeedsAttention (never Rejected!).
        DurableTaskSnapshot status = (await admission.GetStatusAsync(task.TaskId)).ShouldNotBeNull();
        status.Progress.Status.ShouldBe(DurableTaskStatus.NeedsAttention);
        status.Progress.Checkpoint.ShouldBe(1);
        status.Progress.Receipts.ShouldBe(["step1-committed:v1"]);
        status.Progress.EffectPending.ShouldBeTrue();
        (await commitStore.ReadHeadAsync(Target)).Version.ShouldBe(2);
        (await commitStore.ReadEventAsync(Target, 1)).ShouldNotBeNull();
    }

    /// <summary>Replacement worker can finalize Succeeded from an already-stored checkpoint-2 receipt written under an earlier valid fence, even if head later advances.</summary>
    [Fact]
    public async Task GuardedStep2Receipt_ReplacementFinalizesFromStoredCheckpoint2_AndRefusesExpiredLease()
    {
        var store = new InMemoryReadModelStore();
        store.BatchOptions.StoreProfiles[StoreName] = ReadModelBatchStoreProfile.TransactionQualified;
        var clock = new ManualTimeProvider(StartedAt);
        var admission = new DurableTaskAdmission(store, StoreName, AllowAll(), clock);
        var execution = new DurableTaskExecution(admission, clock, LeaseDuration, dependencyFailureBudget: 3);
        var commitStore = new DurableTaskStepCommitStore(store, StoreName, admission, clock);

        (await commitStore.AppendNonTaskEventsAsync(
            Target, 0, [new DurableTaskStepEvent("ResourceUpdated", Encoding.UTF8.GetBytes("{}"), StartedAt)],
            "actor-1", "corr-1", "msg-1")).ShouldBe(1);

        CommittedDurableTaskAdmission task = (await admission.AdmitAsync(Scope with { IdempotencyKey = "finalize-key" }, RequestHash)).Task.ShouldNotBeNull();
        DurableTaskLease leaseA = (await execution.TryAcquireAsync(task.TaskId, WorkerA)).ShouldNotBeNull();

        // Step 1 receipt recorded.
        IDurableTaskEffect step1 = Substitute.For<IDurableTaskEffect>();
        step1.LookupAsync(Arg.Any<DurableTaskEffectStep>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<(DurableTaskEffectLookup, string?)>((DurableTaskEffectLookup.Committed, "step1-committed:v1")));
        (await execution.RunIrreversibleStepAsync(leaseA, 1, step1)).ShouldBe("step1-committed:v1");

        // Worker A persists guarded step-2 receipt at head == 1, then crashes BEFORE CompleteAsync(Succeeded).
        IDurableTaskEffect step2A = Substitute.For<IDurableTaskEffect>();
        step2A.LookupAsync(Arg.Any<DurableTaskEffectStep>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<(DurableTaskEffectLookup, string?)>((DurableTaskEffectLookup.Committed, "step2-confirmed:v1:f1")));
        string? receipt2 = await execution.RunStepAsync(leaseA, 2, step2A, new DurableTaskExpectedStreamVersion(Target, 1));
        receipt2.ShouldBe("step2-confirmed:v1:f1");

        // Verify checkpoint 2 is durable while status is still Running (separate from Succeeded!).
        DurableTaskSnapshot midStatus = (await admission.GetStatusAsync(task.TaskId)).ShouldNotBeNull();
        midStatus.Progress.Checkpoint.ShouldBe(2);
        midStatus.Progress.Status.ShouldBe(DurableTaskStatus.Running);
        midStatus.Progress.EffectPending.ShouldBeFalse();

        // Stream later advances to v2 and Worker A's lease expires before Worker A calls CompleteAsync.
        (await commitStore.AppendNonTaskEventsAsync(
            Target, 1, [new DurableTaskStepEvent("Later", Encoding.UTF8.GetBytes("{}"), StartedAt)],
            "actor-2", "corr-2", "msg-2")).ShouldBe(2);
        clock.Advance(LeaseDuration);
        await Should.ThrowAsync<InvalidOperationException>(() => execution.CompleteAsync(leaseA, DurableTaskStatus.Succeeded));

        // Replacement Worker B takes over on fence 2, recovers existing checkpoint-2 receipt without re-invoking step 2, and finalizes Succeeded.
        DurableTaskLease leaseB = (await execution.TryAcquireAsync(task.TaskId, WorkerB)).ShouldNotBeNull();
        leaseB.Fence.ShouldBe(2);
        IDurableTaskEffect mustNotRun = Substitute.For<IDurableTaskEffect>();
        string? recovered = await execution.RunStepAsync(leaseB, 2, mustNotRun, new DurableTaskExpectedStreamVersion(Target, 1));
        recovered.ShouldBe("step2-confirmed:v1:f1");
        await mustNotRun.DidNotReceiveWithAnyArgs().LookupAsync(default!, default);
        await mustNotRun.DidNotReceiveWithAnyArgs().ExecuteAsync(default!, default);

        DurableTaskProgress final = await execution.CompleteAsync(leaseB, DurableTaskStatus.Succeeded);
        final.Status.ShouldBe(DurableTaskStatus.Succeeded);
        final.Receipts.ShouldBe(["step1-committed:v1", "step2-confirmed:v1:f1"]);

        // Stale fence cannot create a new step-2 receipt: if Worker A loses its lease to Worker B during step-2 execution, RunStepAsync throws without mutating Worker B's lease.
        CommittedDurableTaskAdmission raceTask = (await admission.AdmitAsync(Scope with { IdempotencyKey = "stale-s2-race" }, RequestHash)).Task.ShouldNotBeNull();
        DurableTaskLease staleLeaseA = (await execution.TryAcquireAsync(raceTask.TaskId, WorkerA)).ShouldNotBeNull();
        (await execution.RunIrreversibleStepAsync(staleLeaseA, 1, step1)).ShouldBe("step1-committed:v1");
        DurableTaskLease? takenOverByB = null;
        IDurableTaskEffect staleStep2 = Substitute.For<IDurableTaskEffect>();
        staleStep2.LookupAsync(Arg.Any<DurableTaskEffectStep>(), Arg.Any<CancellationToken>())
            .Returns(async _ =>
            {
                clock.Advance(LeaseDuration);
                takenOverByB = (await execution.TryAcquireAsync(raceTask.TaskId, WorkerB)).ShouldNotBeNull();
                return (DurableTaskEffectLookup.Committed, (string?)"stale-step2-receipt:f1");
            });
        await Should.ThrowAsync<InvalidOperationException>(() => execution.RunStepAsync(
            staleLeaseA, 2, staleStep2, new DurableTaskExpectedStreamVersion(Target, 2)));
        takenOverByB.ShouldNotBeNull();
        DurableTaskAdmissionState postRaceState = (await admission.ResolveCommittedStateForVerificationAsync(raceTask.TaskId, CancellationToken.None)).ShouldNotBeNull();
        postRaceState.Execution!.Fence.ShouldBe(takenOverByB.Fence);
        postRaceState.Execution.WorkerId.ShouldBe(WorkerB.WorkerId);
        postRaceState.Execution.Progress.Status.ShouldBe(DurableTaskStatus.Running);
        postRaceState.Execution.Progress.Checkpoint.ShouldBe(1);
        postRaceState.Execution.Progress.Receipts.ShouldBe(["step1-committed:v1"]);

        // Unchanged-version headKey ETag contention during AppendNonTaskEventsAsync retries cleanly.
        bool injectedHeadTouch = false;
        store.BatchFaultHook = async (phase, _, ct) =>
        {
            if (phase == ReadModelBatchPhase.BeforeCommit && !injectedHeadTouch)
            {
                injectedHeadTouch = true;
                store.BatchFaultHook = null;
                DurableTaskAdmissionResult concurrentGuarded = await admission.AdmitAsync(
                    Scope with { IdempotencyKey = "touch-head-etag" },
                    RequestHash,
                    new DurableTaskGuardedAdmissionOptions
                    {
                        ExpectedStreamVersion = new DurableTaskExpectedStreamVersion(Target, 2),
                    },
                    ct);
                concurrentGuarded.Outcome.ShouldBe(DurableTaskAdmissionOutcome.Admitted);
            }
        };
        (await commitStore.AppendNonTaskEventsAsync(
            Target, 2, [new DurableTaskStepEvent("AfterHeadTouch", Encoding.UTF8.GetBytes("{}"), clock.GetUtcNow())],
            "actor-3", "corr-3", "msg-3")).ShouldBe(3);
        injectedHeadTouch.ShouldBeTrue();

        // Non-TransactionQualified store fails closed on guarded RunStepAsync.
        var resumableStore = new InMemoryReadModelStore();
        var resumableAdmission = new DurableTaskAdmission(resumableStore, StoreName, AllowAll(), clock);
        var resumableExecution = new DurableTaskExecution(resumableAdmission, clock, LeaseDuration, 3);
        CommittedDurableTaskAdmission t2 = (await resumableAdmission.AdmitAsync(Scope with { IdempotencyKey = "resumable-s2" }, RequestHash)).Task.ShouldNotBeNull();
        DurableTaskLease l2 = (await resumableExecution.TryAcquireAsync(t2.TaskId, WorkerA)).ShouldNotBeNull();
        await Should.ThrowAsync<InvalidOperationException>(() => resumableExecution.RunStepAsync(l2, 1, step1, new DurableTaskExpectedStreamVersion(Target, 0)));
    }

    /// <summary>RecoverExpiredBatchAsync retires stalled rejection batches as well as stalled commit batches in Resumable mode.</summary>
    [Fact]
    public async Task RecoverExpiredBatchAsync_RetiresStalledRejectionBatchScope()
    {
        var store = new InMemoryReadModelStore(); // Resumable mode
        var clock = new ManualTimeProvider(StartedAt);
        var admission = new DurableTaskAdmission(store, StoreName, AllowAll(), clock);
        var execution = new DurableTaskExecution(admission, clock, LeaseDuration, dependencyFailureBudget: 3);
        var commitStore = new DurableTaskStepCommitStore(store, StoreName, admission, clock);

        CommittedDurableTaskAdmission task = (await admission.AdmitAsync(Scope with { IdempotencyKey = "reject-recovery-key" }, RequestHash)).Task.ShouldNotBeNull();
        DurableTaskLease leaseA = (await execution.TryAcquireAsync(task.TaskId, WorkerA)).ShouldNotBeNull();

        IDurableTaskEffect interruptRejection = Substitute.For<IDurableTaskEffect>();
        interruptRejection.LookupAsync(Arg.Any<DurableTaskEffectStep>(), Arg.Any<CancellationToken>())
            .Returns(async call =>
            {
                store.BatchFaultHook = (phase, _, _) =>
                    phase == ReadModelBatchPhase.AfterInstallOperation
                        ? Task.FromException(new IOException("stalled-after-install-reject"))
                        : Task.CompletedTask;
                try
                {
                    _ = await commitStore.RecordRejectionAsync(Target, call.Arg<DurableTaskEffectStep>(), leaseA.Owner, WorkerA.WorkerId, 0, "denied");
                }
                finally
                {
                    store.BatchFaultHook = null;
                }

                return (DurableTaskEffectLookup.Rejected, null);
            });

        await Should.ThrowAsync<IOException>(() => execution.RunIrreversibleStepAsync(leaseA, 1, interruptRejection));
        clock.Advance(LeaseDuration);

        bool recovered = await commitStore.RecoverExpiredBatchAsync(task.TaskId);
        recovered.ShouldBeTrue();
    }

    private static IDurableTaskAdmissionAuthorizer AllowAll()
    {
        IDurableTaskAdmissionAuthorizer authorizer = Substitute.For<IDurableTaskAdmissionAuthorizer>();
        authorizer.AuthorizeAsync(Arg.Any<DurableTaskScope>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(new ValueTask<DurableTaskAdmissionAuthority>(new DurableTaskAdmissionAuthority(true, false, null)));
        return authorizer;
    }
}
