using System.Diagnostics;
using System.Globalization;
using System.Net;
using System.Net.Sockets;
using System.Text;

using Dapr.Client;

using Hexalith.EventStore.Client.Projections;
using Hexalith.EventStore.DomainService.DurableTasks;

using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;

using NSubstitute;

using Shouldly;

namespace Hexalith.EventStore.Server.LiveSidecar.Tests.Integration;

/// <summary>
/// Live sidecar + retained PostgreSQL proof for Durable Task guarded expected-version admission,
/// authenticated worker-to-lease binding, fenced v+1 append with lost reply across a real PostgreSQL
/// container restart without reseeding, expired-before-takeover refusal, guarded step-2 receipt protection,
/// and oversize refusal.
/// </summary>
[Trait("Category", "LiveSidecar")]
[Trait("Tier", "3")]
public sealed class DurableTaskPostgresqlLiveSidecarTests(ITestOutputHelper output)
{
    private const string StoreName = "durable-task-pg-state";
    private const string StateTableName = "durable_task_state";
    private const string PostgresImage = "postgres@sha256:a02db8cac496f15b094798a38254f14d6e00741f709360e5e00bb6668ea31636";
    private const string PrivateSentinel = "PG-LIVE-PRIVATE-INTENT-SECRET-8821";
    private const string ProvenanceSentinel = "PG-LIVE-ATTESTED-PROVENANCE-9914";
    private static readonly string RequestHash = new('a', 64);
    private static readonly TimeSpan LeaseDuration = TimeSpan.FromSeconds(30);
    private static readonly DurableTaskWorkerIdentity WorkerA = DurableTaskWorkerIdentity.CreateVerified("worker-a");
    private static readonly DurableTaskWorkerIdentity WorkerB = DurableTaskWorkerIdentity.CreateVerified("worker-b");

    /// <summary>Proves atomic guarded admission rollback, lost-reply recovery across real PostgreSQL restart without reseeding, expired-before-takeover refusal, guarded step-2 receipt protection, and oversize refusal.</summary>
    [Fact]
    public async Task RetainedPostgresql_ProvesGuardedAdmission_FencedAppendLostReplyRestart_ExpiryBeforeTakeover_GuardedStep2_AndOversizeRefusal()
    {
        await using var env = await RetainedPostgresDualSidecarEnvironment.StartAsync();
        var clock = new FakeTimeProvider(new DateTimeOffset(2027, 1, 2, 8, 0, 0, TimeSpan.Zero));
        string runId = Guid.NewGuid().ToString("N")[..10];
        var target = new DurableTaskAggregateTarget($"tenant-{runId}", "sample-domain", $"res-{runId}");
        var rollbackTarget = new DurableTaskAggregateTarget($"tenant-{runId}", "sample-domain", $"res-rb-{runId}");
        var strictOptions = new DurableTaskStepCommitOptions(
            RequireTransactionQualified: true,
            ClockSkewSafetyMargin: TimeSpan.FromSeconds(2),
            RequireRunningStatus: true);

        // Build Worker A services over real sidecar A (TransactionQualified) with an optional pre-transaction hook to race real PostgreSQL transactions.
        DaprReadModelStore rawStoreA = env.CreateStoreA(clock);
        var storeA = new InterceptingReadModelBatchStore(rawStoreA);
        var admissionA = new DurableTaskAdmission(storeA, StoreName, AllowAll(), clock);
        var executionA = new DurableTaskExecution(admissionA, clock, LeaseDuration, dependencyFailureBudget: 3);
        var commitStoreA = new DurableTaskStepCommitStore(storeA, StoreName, admissionA, clock, strictOptions);

        // Unhooked competing writer on the same real PostgreSQL instance (independent clock simulating split-brain host B) to inject real concurrent DB mutations.
        var competingClock = new FakeTimeProvider(clock.GetUtcNow());
        DaprReadModelStore rawCompetingStore = env.CreateStoreA(competingClock);
        var competingAdmission = new DurableTaskAdmission(rawCompetingStore, StoreName, AllowAll(), competingClock);
        var competingExecution = new DurableTaskExecution(competingAdmission, competingClock, LeaseDuration, dependencyFailureBudget: 3);
        var competingCommitStore = new DurableTaskStepCommitStore(rawCompetingStore, StoreName, competingAdmission, competingClock, strictOptions);

        // 1. Seed baseline stream at v = 1 via real PostgreSQL transaction.
        long v1 = await commitStoreA.AppendNonTaskEventsAsync(
            target,
            expectedVersion: 0,
            [new DurableTaskStepEvent("ResourceCreated", Encoding.UTF8.GetBytes("""{"v":1}"""), clock.GetUtcNow())],
            "actor-1",
            "corr-seed",
            $"msg-seed-{runId}");
        v1.ShouldBe(1);

        // 2. Oversize private intent + provenance refused BEFORE any PostgreSQL write.
        long rowsBeforeOversize = await env.CountStateRowsAsync();
        var oversizeScope = new DurableTaskScope(target.TenantId, "actor-1", "sample.workflow.v1", $"oversize-{runId}");
        await Should.ThrowAsync<ArgumentException>(() => admissionA.AdmitAsync(
            oversizeScope,
            RequestHash,
            new DurableTaskGuardedAdmissionOptions
            {
                PrivateIntent = new DurableTaskPrivateIntent(new string('p', 600), 1024),
                DelegationProvenance = new DurableTaskDelegationProvenance(new string('q', 600), 1024),
                ExpectedStreamVersion = new DurableTaskExpectedStreamVersion(target, 1),
                MaxCombinedPrivateBytes = 1024,
            }));
        (await env.CountStateRowsAsync()).ShouldBe(rowsBeforeOversize);

        // 3a-v0. Real PostgreSQL multi-key CreateOnly rollback on Version-0 stream head race:
        var virginTarget = new DurableTaskAggregateTarget($"tenant-{runId}", "sample-domain", $"res-v0-{runId}");
        long admissionRowsBeforeV0Race = await env.CountRowsMatchingKeyPrefixAsync("durable-task-admission-v1-");
        long indexRowsBeforeV0Race = await env.CountRowsMatchingKeyPrefixAsync("durable-task-id-v1-");
        bool v0TxRaced = false;
        storeA.BeforeExecuteBatchAsync = async (_, ct) =>
        {
            if (!v0TxRaced)
            {
                v0TxRaced = true;
                storeA.BeforeExecuteBatchAsync = null;
                (await competingCommitStore.AppendNonTaskEventsAsync(
                    virginTarget,
                    expectedVersion: 0,
                    [new DurableTaskStepEvent("CompetingV0Create", Encoding.UTF8.GetBytes("""{"v":1}"""), clock.GetUtcNow())],
                    "actor-other",
                    "corr-v0-race",
                    $"msg-v0-race-{runId}",
                    ct)).ShouldBe(1);
            }
        };
        var raceV0Scope = new DurableTaskScope(virginTarget.TenantId, "actor-1", "sample.workflow.v1", $"race-v0-{runId}");
        DurableTaskAdmissionResult racedV0Admission = await admissionA.AdmitAsync(
            raceV0Scope,
            RequestHash,
            new DurableTaskGuardedAdmissionOptions
            {
                PrivateIntent = new DurableTaskPrivateIntent("RACE-V0-PRIVATE-MUST-ROLLBACK", 4096),
                ExpectedStreamVersion = new DurableTaskExpectedStreamVersion(virginTarget, 0),
            });
        v0TxRaced.ShouldBeTrue();
        racedV0Admission.Outcome.ShouldBe(DurableTaskAdmissionOutcome.StaleStreamVersion);
        racedV0Admission.Task.ShouldBeNull();
        (await env.CountRowsMatchingKeyPrefixAsync("durable-task-admission-v1-")).ShouldBe(admissionRowsBeforeV0Race);
        (await env.CountRowsMatchingKeyPrefixAsync("durable-task-id-v1-")).ShouldBe(indexRowsBeforeV0Race);
        (await env.CountRowsContainingAsync("RACE-V0-PRIVATE-MUST-ROLLBACK")).ShouldBe(0);

        // 3a. Real PostgreSQL multi-key transaction rollback on stale head ETag during guarded admission:
        // Seed rollbackTarget at v1, then inject a real PostgreSQL append v1 -> v2 right BEFORE the 3-key admission transaction executes!
        (await competingCommitStore.AppendNonTaskEventsAsync(
            rollbackTarget,
            expectedVersion: 0,
            [new DurableTaskStepEvent("ResourceCreated", Encoding.UTF8.GetBytes("""{"v":1}"""), clock.GetUtcNow())],
            "actor-1",
            "corr-rb-seed",
            $"msg-rb-seed-{runId}")).ShouldBe(1);
        long admissionRowsBeforeRace = await env.CountRowsMatchingKeyPrefixAsync("durable-task-admission-v1-");
        long indexRowsBeforeRace = await env.CountRowsMatchingKeyPrefixAsync("durable-task-id-v1-");
        bool admissionTxRaced = false;
        storeA.BeforeExecuteBatchAsync = async (_, ct) =>
        {
            if (!admissionTxRaced)
            {
                admissionTxRaced = true;
                storeA.BeforeExecuteBatchAsync = null;
                (await competingCommitStore.AppendNonTaskEventsAsync(
                    rollbackTarget,
                    expectedVersion: 1,
                    [new DurableTaskStepEvent("CompetingAdvance", Encoding.UTF8.GetBytes("""{"v":2}"""), clock.GetUtcNow())],
                    "actor-other",
                    "corr-rb-race",
                    $"msg-rb-race-{runId}",
                    ct)).ShouldBe(2);
            }
        };
        var raceAdmitScope = new DurableTaskScope(rollbackTarget.TenantId, "actor-1", "sample.workflow.v1", $"race-admit-{runId}");
        DurableTaskAdmissionResult racedAdmission = await admissionA.AdmitAsync(
            raceAdmitScope,
            RequestHash,
            new DurableTaskGuardedAdmissionOptions
            {
                PrivateIntent = new DurableTaskPrivateIntent("RACE-PRIVATE-MUST-ROLLBACK", 4096),
                DelegationProvenance = new DurableTaskDelegationProvenance("RACE-PROVENANCE-MUST-ROLLBACK", 4096),
                ExpectedStreamVersion = new DurableTaskExpectedStreamVersion(rollbackTarget, 1),
                MaxCombinedPrivateBytes = 8192,
            });
        admissionTxRaced.ShouldBeTrue();
        racedAdmission.Outcome.ShouldBe(DurableTaskAdmissionOutcome.StaleStreamVersion);
        racedAdmission.Task.ShouldBeNull();
        // Direct PostgreSQL assertion: real DB transaction rolled back both admissionKey and IndexKey!
        (await env.CountRowsMatchingKeyPrefixAsync("durable-task-admission-v1-")).ShouldBe(admissionRowsBeforeRace);
        (await env.CountRowsMatchingKeyPrefixAsync("durable-task-id-v1-")).ShouldBe(indexRowsBeforeRace);
        (await env.CountRowsContainingAsync("RACE-PRIVATE-MUST-ROLLBACK")).ShouldBe(0);

        // 3b. Real PostgreSQL multi-key transaction rollback on stale fence ETag during fenced step-1 commit:
        var fenceRollbackScope = new DurableTaskScope(rollbackTarget.TenantId, "actor-1", "sample.workflow.v1", $"fence-rb-{runId}");
        CommittedDurableTaskAdmission fenceRollbackTask = (await admissionA.AdmitAsync(
            fenceRollbackScope,
            RequestHash,
            new DurableTaskGuardedAdmissionOptions
            {
                ExpectedStreamVersion = new DurableTaskExpectedStreamVersion(rollbackTarget, 2),
            })).Task.ShouldNotBeNull();
        DurableTaskLease fenceRbLeaseA = (await executionA.TryAcquireAsync(fenceRollbackTask.TaskId, WorkerA)).ShouldNotBeNull();
        long eventsBeforeFenceRollback = await env.CountRowsMatchingKeyPrefixAsync("durable-task-stream-event-v1-");
        long outcomesBeforeFenceRollback = await env.CountRowsMatchingKeyPrefixAsync("durable-task-step-outcome-v1-");
        bool fenceTxRaced = false;
        IDurableTaskEffect fenceRaceStep1 = Substitute.For<IDurableTaskEffect>();
        fenceRaceStep1.LookupAsync(Arg.Any<DurableTaskEffectStep>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<(DurableTaskEffectLookup, string?)>((DurableTaskEffectLookup.Absent, null)));
        fenceRaceStep1.ExecuteAsync(Arg.Any<DurableTaskEffectStep>(), Arg.Any<CancellationToken>())
            .Returns(async call =>
            {
                storeA.BeforeExecuteBatchAsync = async (_, ct) =>
                {
                    if (!fenceTxRaced)
                    {
                        fenceTxRaced = true;
                        storeA.BeforeExecuteBatchAsync = null;
                        // Host B's clock crosses lease expiry and Worker B takes over fence 2 in PostgreSQL while Host A's local clock still believes fence 1 is live,
                        // so Host A's real 4-key ExecuteStateTransaction actually reaches PostgreSQL and is rolled back on the stale admission-row ETag!
                        competingClock.Advance(LeaseDuration);
                        DurableTaskLease takeover = (await competingExecution.TryAcquireAsync(fenceRollbackTask.TaskId, WorkerB, ct)).ShouldNotBeNull();
                        takeover.Fence.ShouldBe(2);
                    }
                };
                try
                {
                    DurableTaskStepCommitResult r = await commitStoreA.SubmitStepAsync(
                        new DurableTaskStepCommitRequest(
                            rollbackTarget,
                            call.Arg<DurableTaskEffectStep>(),
                            fenceRbLeaseA.Owner,
                            ExpectedVersion: 2,
                            Events: [new DurableTaskStepEvent("StaleFenceWrite", Encoding.UTF8.GetBytes("""{"v":3}"""), clock.GetUtcNow())],
                            Receipt: "must-rollback:v3")
                        {
                            WorkerId = WorkerA.WorkerId,
                        });
                    return (r.Outcome, r.Receipt);
                }
                finally
                {
                    storeA.BeforeExecuteBatchAsync = null;
                }
            });
        await Should.ThrowAsync<InvalidOperationException>(() => executionA.RunIrreversibleStepAsync(fenceRbLeaseA, 1, fenceRaceStep1));
        fenceTxRaced.ShouldBeTrue();
        // Direct PostgreSQL assertion: real DB transaction rolled back event v3, step outcome, and head v3!
        (await env.CountRowsMatchingKeyPrefixAsync("durable-task-stream-event-v1-")).ShouldBe(eventsBeforeFenceRollback);
        (await env.CountRowsMatchingKeyPrefixAsync("durable-task-step-outcome-v1-")).ShouldBe(outcomesBeforeFenceRollback);
        (await competingCommitStore.ReadHeadAsync(rollbackTarget)).Version.ShouldBe(2);

        // 3c. Stale expected version pre-check at admission also leaves ZERO task or index rows in PostgreSQL.
        long rowsBeforePrecheckStale = await env.CountStateRowsAsync();
        var staleScope = new DurableTaskScope(target.TenantId, "actor-1", "sample.workflow.v1", $"stale-{runId}");
        DurableTaskAdmissionResult staleResult = await admissionA.AdmitAsync(
            staleScope,
            RequestHash,
            new DurableTaskGuardedAdmissionOptions
            {
                PrivateIntent = new DurableTaskPrivateIntent(PrivateSentinel, 4096),
                DelegationProvenance = new DurableTaskDelegationProvenance(ProvenanceSentinel, 4096),
                ExpectedStreamVersion = new DurableTaskExpectedStreamVersion(target, 0),
                MaxCombinedPrivateBytes = 8192,
            });
        staleResult.Outcome.ShouldBe(DurableTaskAdmissionOutcome.StaleStreamVersion);
        staleResult.Task.ShouldBeNull();
        (await env.CountStateRowsAsync()).ShouldBe(rowsBeforePrecheckStale);

        // 4. Atomic guarded admission at v = 1 persists task + index + private intent + provenance.
        var scope = new DurableTaskScope(target.TenantId, "actor-1", "sample.workflow.v1", $"main-{runId}");
        var admitOptions = new DurableTaskGuardedAdmissionOptions
        {
            PrivateIntent = new DurableTaskPrivateIntent(PrivateSentinel, 4096),
            DelegationProvenance = new DurableTaskDelegationProvenance(ProvenanceSentinel, 4096),
            ExpectedStreamVersion = new DurableTaskExpectedStreamVersion(target, 1),
            MaxCombinedPrivateBytes = 8192,
        };
        DurableTaskAdmissionResult admitted = await admissionA.AdmitAsync(scope, RequestHash, admitOptions);
        admitted.Outcome.ShouldBe(DurableTaskAdmissionOutcome.Admitted);
        CommittedDurableTaskAdmission task = admitted.Task.ShouldNotBeNull();

        // 5. Worker A acquires fence 1 (worker-bound), submits step 1 (v1 -> v2), and loses the reply BEFORE recording checkpoint 1!
        DurableTaskLease leaseA = (await executionA.TryAcquireAsync(task.TaskId, WorkerA)).ShouldNotBeNull();
        leaseA.Fence.ShouldBe(1);
        leaseA.WorkerId.ShouldBe("worker-a");

        int totalSubmitAttempts = 0;
        IDurableTaskEffect lostReplyStep1 = Substitute.For<IDurableTaskEffect>();
        lostReplyStep1.LookupAsync(Arg.Any<DurableTaskEffectStep>(), Arg.Any<CancellationToken>())
            .Returns(async call =>
            {
                DurableTaskStepCommitResult lookup = await commitStoreA.LookupStepAsync(target, call.Arg<DurableTaskEffectStep>(), 1);
                return (lookup.Outcome, lookup.Receipt);
            });
        lostReplyStep1.ExecuteAsync(Arg.Any<DurableTaskEffectStep>(), Arg.Any<CancellationToken>())
            .Returns(async call =>
            {
                Interlocked.Increment(ref totalSubmitAttempts);
                DurableTaskStepCommitResult res = await commitStoreA.SubmitStepAsync(
                    new DurableTaskStepCommitRequest(
                        target,
                        call.Arg<DurableTaskEffectStep>(),
                        leaseA.Owner,
                        ExpectedVersion: 1,
                        Events: [new DurableTaskStepEvent("ResourceUpdated", Encoding.UTF8.GetBytes("""{"v":2}"""), clock.GetUtcNow())],
                        Receipt: "step1-committed:v2")
                    {
                        WorkerId = WorkerA.WorkerId,
                    });
                res.Outcome.ShouldBe(DurableTaskEffectLookup.Committed);
                res.CommittedVersion.ShouldBe(2);
                // Simulate lost transport reply after PostgreSQL committed v2, before task row records step-1 receipt!
                return await Task.FromException<(DurableTaskEffectLookup, string?)>(
                    new IOException("simulated-lost-reply-after-pg-commit"));
            });

        await Should.ThrowAsync<IOException>(() => executionA.RunIrreversibleStepAsync(leaseA, 1, lostReplyStep1));
        totalSubmitAttempts.ShouldBe(1);

        // Direct PostgreSQL verification BEFORE restart: event v2 + step outcome Committed exist, task still pending step 1, and ONLY the admission row contains private secrets!
        string admissionKey = DurableTaskAdmission.ValidateAndGetKey(scope, RequestHash);
        (await env.CountRowsContainingAsync(PrivateSentinel)).ShouldBe(1);
        (await env.CountRowsContainingAsync(ProvenanceSentinel)).ShouldBe(1);
        (await env.RowContainsAsync(admissionKey, PrivateSentinel)).ShouldBeTrue();
        (await env.CountRowsMatchingKeyPrefixAsync("durable-task-stream-event-v1-")).ShouldBe(5); // 1 on virginTarget + 2 on rollbackTarget + 2 on target
        (await env.CountRowsMatchingKeyPrefixAsync("durable-task-step-outcome-v1-")).ShouldBe(1);

        DurableTaskSnapshot preRestartStatus = (await admissionA.GetStatusAsync(task.TaskId)).ShouldNotBeNull();
        preRestartStatus.Progress.Checkpoint.ShouldBe(0);
        preRestartStatus.Progress.EffectPending.ShouldBeTrue();
        preRestartStatus.Progress.Status.ShouldBe(DurableTaskStatus.WaitingForDependency);

        // 6. Stop sidecar A, restart the ACTUAL PostgreSQL container on the same retained Docker volume (NO reseeding!), and start sidecar B.
        await env.StopSidecarAAndRestartPostgresAndStartSidecarBAsync();

        DaprReadModelStore rawStoreB = env.CreateStoreB(clock);
        var storeB = new InterceptingReadModelBatchStore(rawStoreB);
        var admissionB = new DurableTaskAdmission(storeB, StoreName, AllowAll(), clock);
        var executionB = new DurableTaskExecution(admissionB, clock, LeaseDuration, dependencyFailureBudget: 3);
        var commitStoreB = new DurableTaskStepCommitStore(storeB, StoreName, admissionB, clock, strictOptions);
        var competingCommitStoreB = new DurableTaskStepCommitStore(rawStoreB, StoreName, new DurableTaskAdmission(rawStoreB, StoreName, AllowAll(), clock), clock, strictOptions);

        // Authorized retry of the committed key succeeds via sidecar B even after head advanced to v2, without overwriting provenance!
        DurableTaskAdmissionResult retryAfterRestart = await admissionB.AdmitAsync(scope, RequestHash, admitOptions);
        retryAfterRestart.Outcome.ShouldBe(DurableTaskAdmissionOutcome.Admitted);
        retryAfterRestart.Task.ShouldBe(task);
        DurableTaskWorkerSnapshot recoveredSnapshot = (await admissionB.ResolveWorkerSnapshotAsync(task.TaskId)).ShouldNotBeNull();
        recoveredSnapshot.PrivateIntent.ShouldBe(PrivateSentinel);
        recoveredSnapshot.DelegationProvenance.ShouldBe(ProvenanceSentinel);

        // Worker B cannot acquire while Worker A's lease is unexpired.
        (await commitStoreB.TakeOverWithBatchRecoveryAsync(executionB, task.TaskId, WorkerB)).ShouldBeNull();

        // Advance clock to exact expiry (BEFORE Worker B takes over!) -> Worker A's lease is refused immediately!
        clock.Advance(LeaseDuration);
        var expiredStep1 = new DurableTaskEffectStep(task, 1, DurableTaskEffectStep.KeyFor(task.TaskId, 1), leaseA.Fence);
        (await admissionB.IsStepExecutionActiveAsync(expiredStep1, leaseA.Owner, WorkerA.WorkerId, requireRunning: false)).ShouldBeFalse();
        (await admissionB.VerifyPendingStepTargetAsync(
            new DurableTaskTargetVerificationRequest(
                task.TaskId, expiredStep1.Key, scope.Operation, RequestHash, scope.TenantId, scope.ActorId,
                "alpha-domain", "target-A", leaseA.Fence, leaseA.Owner, WorkerA.WorkerId),
            (_, _) => ValueTask.FromResult(true))).Matched.ShouldBeFalse();

        // Worker B takes over on fence 2, runs lookup-first step 1 -> observes Committed from PostgreSQL with ZERO submit attempts!
        DurableTaskLease leaseB = (await commitStoreB.TakeOverWithBatchRecoveryAsync(executionB, task.TaskId, WorkerB)).ShouldNotBeNull();
        leaseB.Fence.ShouldBe(2);
        leaseB.WorkerId.ShouldBe("worker-b");
        leaseB.Owner.ShouldNotBe(leaseA.Owner);

        IDurableTaskEffect recoverStep1 = Substitute.For<IDurableTaskEffect>();
        recoverStep1.LookupAsync(Arg.Any<DurableTaskEffectStep>(), Arg.Any<CancellationToken>())
            .Returns(async call =>
            {
                DurableTaskStepCommitResult lookup = await commitStoreB.LookupStepAsync(target, call.Arg<DurableTaskEffectStep>(), 1);
                return (lookup.Outcome, lookup.Receipt);
            });
        recoverStep1.ExecuteAsync(Arg.Any<DurableTaskEffectStep>(), Arg.Any<CancellationToken>())
            .Returns(_ =>
            {
                Interlocked.Increment(ref totalSubmitAttempts);
                return Task.FromException<(DurableTaskEffectLookup, string?)>(
                    new InvalidOperationException("Worker B must never submit step 1 when PostgreSQL already holds Committed."));
            });

        string? recoveredReceipt = await executionB.RunIrreversibleStepAsync(leaseB, 1, recoverStep1);
        recoveredReceipt.ShouldBe("step1-committed:v2");
        totalSubmitAttempts.ShouldBe(1);
        await recoverStep1.DidNotReceiveWithAnyArgs().ExecuteAsync(default!, default);

        // Stale Worker A cannot advance or complete on fence 1.
        await Should.ThrowAsync<InvalidOperationException>(() => executionB.CompleteAsync(leaseA, DurableTaskStatus.Succeeded));

        // 7. Guarded step-2 receipt rollback on real live head advance race (v2 -> v3 right BEFORE the 2-key PostgreSQL receipt transaction executes!):
        bool step2TxRaced = false;
        storeB.BeforeExecuteBatchAsync = async (_, ct) =>
        {
            if (!step2TxRaced)
            {
                step2TxRaced = true;
                storeB.BeforeExecuteBatchAsync = null;
                long v3 = await competingCommitStoreB.AppendNonTaskEventsAsync(
                    target,
                    expectedVersion: 2,
                    [new DurableTaskStepEvent("ConcurrentLaterEvent", Encoding.UTF8.GetBytes("""{"v":3}"""), clock.GetUtcNow())],
                    "actor-2",
                    "corr-v3",
                    $"msg-v3-{runId}",
                    ct);
                v3.ShouldBe(3);
            }
        };

        IDurableTaskEffect laggingStep2 = Substitute.For<IDurableTaskEffect>();
        laggingStep2.LookupAsync(Arg.Any<DurableTaskEffectStep>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<(DurableTaskEffectLookup, string?)>((DurableTaskEffectLookup.Committed, $"step2-confirmed:v2:f{leaseB.Fence}")));
        string? blockedReceipt2 = await executionB.RunStepAsync(
            leaseB,
            2,
            laggingStep2,
            new DurableTaskExpectedStreamVersion(target, ExpectedVersion: 2));
        step2TxRaced.ShouldBeTrue();
        blockedReceipt2.ShouldBeNull();

        DurableTaskSnapshot postHeadAdvance = (await admissionB.GetStatusAsync(task.TaskId)).ShouldNotBeNull();
        postHeadAdvance.Progress.Status.ShouldBe(DurableTaskStatus.NeedsAttention);
        postHeadAdvance.Progress.Checkpoint.ShouldBe(1);
        postHeadAdvance.Progress.Receipts.ShouldBe(["step1-committed:v2"]);
        (await commitStoreB.ReadHeadAsync(target)).Version.ShouldBe(3);
        (await commitStoreB.ReadEventAsync(target, 2)).ShouldNotBeNull();
        (await env.RowContainsAsync(admissionKey, $"step2-confirmed:v2:f{leaseB.Fence}")).ShouldBeFalse();

        // 8. Positive guarded step-2 receipt + separate Succeeded CAS on a second task at exact v3 -> v4.
        var scope2 = new DurableTaskScope(target.TenantId, "actor-1", "sample.workflow.v1", $"complete-{runId}");
        CommittedDurableTaskAdmission task2 = (await admissionB.AdmitAsync(
            scope2,
            RequestHash,
            new DurableTaskGuardedAdmissionOptions
            {
                PrivateIntent = new DurableTaskPrivateIntent("""{"targets":["A","B"]}""", 4096),
                DelegationProvenance = new DurableTaskDelegationProvenance("attested-v1-non-bearer", 4096),
                ExpectedStreamVersion = new DurableTaskExpectedStreamVersion(target, 3),
                MaxCombinedPrivateBytes = 8192,
            })).Task.ShouldNotBeNull();

        DurableTaskLease lease2 = (await executionB.TryAcquireAsync(task2.TaskId, WorkerB)).ShouldNotBeNull();
        IDurableTaskEffect step1Task2 = Substitute.For<IDurableTaskEffect>();
        step1Task2.LookupAsync(Arg.Any<DurableTaskEffectStep>(), Arg.Any<CancellationToken>())
            .Returns(async call =>
            {
                DurableTaskStepCommitResult l = await commitStoreB.LookupStepAsync(target, call.Arg<DurableTaskEffectStep>(), 3);
                return (l.Outcome, l.Receipt);
            });
        step1Task2.ExecuteAsync(Arg.Any<DurableTaskEffectStep>(), Arg.Any<CancellationToken>())
            .Returns(async call =>
            {
                DurableTaskStepCommitResult r = await commitStoreB.SubmitStepAsync(
                    new DurableTaskStepCommitRequest(
                        target,
                        call.Arg<DurableTaskEffectStep>(),
                        lease2.Owner,
                        3,
                        [new DurableTaskStepEvent("ResourceUpdated", Encoding.UTF8.GetBytes("""{"v":4}"""), clock.GetUtcNow())],
                        "step1-committed:v4")
                    {
                        WorkerId = WorkerB.WorkerId,
                    });
                return (r.Outcome, r.Receipt);
            });
        (await executionB.RunIrreversibleStepAsync(lease2, 1, step1Task2)).ShouldBe("step1-committed:v4");

        IDurableTaskEffect step2Task2 = Substitute.For<IDurableTaskEffect>();
        step2Task2.LookupAsync(Arg.Any<DurableTaskEffectStep>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<(DurableTaskEffectLookup, string?)>((DurableTaskEffectLookup.Committed, $"step2-confirmed:v4:f{lease2.Fence}")));
        (await executionB.RunStepAsync(lease2, 2, step2Task2, new DurableTaskExpectedStreamVersion(target, 4)))
            .ShouldBe($"step2-confirmed:v4:f{lease2.Fence}");

        DurableTaskProgress succeeded = await executionB.CompleteAsync(lease2, DurableTaskStatus.Succeeded);
        succeeded.Status.ShouldBe(DurableTaskStatus.Succeeded);
        succeeded.Checkpoint.ShouldBe(2);
        (await commitStoreB.ReadHeadAsync(target)).Version.ShouldBe(4);

        output.WriteLine(
            $"pg-live-proof runId={runId} pgImage={PostgresImage} daprVersion={env.ObservedDaprdVersion.Trim()} " +
            $"task1Status={postHeadAdvance.Progress.Status} task2Status={succeeded.Status} totalStep1Submits={totalSubmitAttempts} finalHead=4");
    }

    private static IDurableTaskAdmissionAuthorizer AllowAll()
    {
        IDurableTaskAdmissionAuthorizer authorizer = Substitute.For<IDurableTaskAdmissionAuthorizer>();
        authorizer.AuthorizeAsync(Arg.Any<DurableTaskScope>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(new ValueTask<DurableTaskAdmissionAuthority>(new DurableTaskAdmissionAuthority(true, false, null)));
        return authorizer;
    }

    private sealed class RetainedPostgresDualSidecarEnvironment : IAsyncDisposable
    {
        private readonly string _runId = Guid.NewGuid().ToString("N")[..12];
        private readonly string _password = $"dtpg-{Guid.NewGuid():N}";
        private readonly string _volumeName;
        private readonly string _componentsDir;
        private readonly int _postgresHostPort;
        private string? _containerId;
        private Process? _sidecarA;
        private Process? _sidecarB;
        private DaprClient? _clientA;
        private DaprClient? _clientB;
        private int _grpcPortA;
        private int _grpcPortB;

        private RetainedPostgresDualSidecarEnvironment(string volumeName, string componentsDir, int postgresHostPort, string observedDaprdVersion)
        {
            _volumeName = volumeName;
            _componentsDir = componentsDir;
            _postgresHostPort = postgresHostPort;
            ObservedDaprdVersion = observedDaprdVersion;
        }

        public string ObservedDaprdVersion { get; }

        public static async Task<RetainedPostgresDualSidecarEnvironment> StartAsync()
        {
            string daprdPath = ResolveDaprdPath();
            string daprVersion = await RunProcessAsync(daprdPath, ["--version"]).ConfigureAwait(false);
            string runId = Guid.NewGuid().ToString("N")[..12];
            string volumeName = $"hexalith-dtpg-vol-{runId}";
            string componentsDir = Path.Combine(Path.GetTempPath(), $"hexalith-dtpg-comp-{runId}");
            _ = Directory.CreateDirectory(componentsDir);
            int pgHostPort = ReserveFreeTcpPort();

            var env = new RetainedPostgresDualSidecarEnvironment(volumeName, componentsDir, pgHostPort, daprVersion);
            try
            {
                _ = await RunProcessAsync("docker", ["volume", "create", volumeName]).ConfigureAwait(false);
                await env.StartPostgresContainerAsync().ConfigureAwait(false);
                env.WriteComponentFile();
                (env._sidecarA, env._grpcPortA) = await env.StartSidecarAsync("worker-a", daprdPath).ConfigureAwait(false);
                env._clientA = new DaprClientBuilder().UseGrpcEndpoint($"http://127.0.0.1:{env._grpcPortA}").Build();
                return env;
            }
            catch
            {
                await env.DisposeAsync().ConfigureAwait(false);
                throw;
            }
        }

        public DaprReadModelStore CreateStoreA(TimeProvider clock)
            => CreateQualifiedStore(_clientA ?? throw new InvalidOperationException("Sidecar A is not running."), clock);

        public DaprReadModelStore CreateStoreB(TimeProvider clock)
            => CreateQualifiedStore(_clientB ?? throw new InvalidOperationException("Sidecar B is not running."), clock);

        public async Task StopSidecarAAndRestartPostgresAndStartSidecarBAsync()
        {
            _clientA?.Dispose();
            _clientA = null;
            StopProcess(ref _sidecarA);

            // Destroy and recreate the PostgreSQL container against the exact same retained Docker volume (no reseeding!).
            await StopPostgresContainerAsync().ConfigureAwait(false);
            await StartPostgresContainerAsync().ConfigureAwait(false);

            string daprdPath = ResolveDaprdPath();
            (_sidecarB, _grpcPortB) = await StartSidecarAsync("worker-b", daprdPath).ConfigureAwait(false);
            _clientB = new DaprClientBuilder().UseGrpcEndpoint($"http://127.0.0.1:{_grpcPortB}").Build();
        }

        public async Task<long> CountStateRowsAsync()
        {
            string result = await ExecuteSqlAsync($"SELECT COUNT(*) FROM {StateTableName};").ConfigureAwait(false);
            return long.Parse(result.Trim(), CultureInfo.InvariantCulture);
        }

        public async Task<long> CountRowsContainingAsync(string needle)
        {
            string escaped = needle.Replace("'", "''", StringComparison.Ordinal);
            string expr = "CASE WHEN isbinary THEN convert_from(decode(value #>> '{}', 'base64'), 'UTF8') ELSE value::text END";
            string result = await ExecuteSqlAsync($"SELECT COUNT(*) FROM {StateTableName} WHERE ({expr}) LIKE '%{escaped}%';").ConfigureAwait(false);
            return long.Parse(result.Trim(), CultureInfo.InvariantCulture);
        }

        public async Task<bool> RowContainsAsync(string key, string needle)
        {
            string escapedKey = key.Replace("'", "''", StringComparison.Ordinal);
            string escapedNeedle = needle.Replace("'", "''", StringComparison.Ordinal);
            string expr = "CASE WHEN isbinary THEN convert_from(decode(value #>> '{}', 'base64'), 'UTF8') ELSE value::text END";
            string result = await ExecuteSqlAsync($"SELECT COUNT(*) FROM {StateTableName} WHERE key = '{escapedKey}' AND ({expr}) LIKE '%{escapedNeedle}%';").ConfigureAwait(false);
            return long.Parse(result.Trim(), CultureInfo.InvariantCulture) == 1;
        }

        public async Task<long> CountRowsMatchingKeyPrefixAsync(string prefix)
        {
            string escaped = prefix.Replace("'", "''", StringComparison.Ordinal);
            string result = await ExecuteSqlAsync($"SELECT COUNT(*) FROM {StateTableName} WHERE key LIKE '{escaped}%';").ConfigureAwait(false);
            return long.Parse(result.Trim(), CultureInfo.InvariantCulture);
        }

        public async ValueTask DisposeAsync()
        {
            _clientA?.Dispose();
            _clientB?.Dispose();
            StopProcess(ref _sidecarA);
            StopProcess(ref _sidecarB);
            await StopPostgresContainerAsync().ConfigureAwait(false);
            try
            {
                _ = await RunProcessAsync("docker", ["volume", "rm", "-f", _volumeName]).ConfigureAwait(false);
            }
            catch
            {
                // Best-effort cleanup of test volume.
            }

            try
            {
                if (Directory.Exists(_componentsDir))
                {
                    Directory.Delete(_componentsDir, recursive: true);
                }
            }
            catch
            {
                // Best-effort cleanup of temp directory.
            }
        }

        private static DaprReadModelStore CreateQualifiedStore(DaprClient client, TimeProvider clock)
        {
            var options = new ReadModelBatchOptions { TimeProvider = clock };
            options.StoreProfiles[StoreName] = ReadModelBatchStoreProfile.TransactionQualified;
            return new DaprReadModelStore(client, Options.Create(options));
        }

        private void WriteComponentFile()
        {
            string connectionString = $"host=127.0.0.1 port={_postgresHostPort} user=postgres password={_password} dbname=eventstore sslmode=disable connect_timeout=10";
            string yaml = $$"""
                apiVersion: dapr.io/v1alpha1
                kind: Component
                metadata:
                  name: {{StoreName}}
                spec:
                  type: state.postgresql
                  version: v1
                  metadata:
                    - name: connectionString
                      value: "{{connectionString}}"
                    - name: tableName
                      value: "{{StateTableName}}"
                    - name: metadataTableName
                      value: "{{StateTableName}}_metadata"
                    - name: keyPrefix
                      value: "none"
                scopes:
                  - worker-a
                  - worker-b
                """;
            File.WriteAllText(Path.Combine(_componentsDir, "durable-task-pg-state.yaml"), yaml);
        }

        private async Task StartPostgresContainerAsync()
        {
            string containerName = $"hexalith-dtpg-{_runId}-{Guid.NewGuid().ToString("N")[..6]}";
            string id = await RunProcessAsync(
                "docker",
                [
                    "run", "--rm", "-d",
                    "--name", containerName,
                    "-e", $"POSTGRES_PASSWORD={_password}",
                    "-e", "POSTGRES_DB=eventstore",
                    "-v", $"{_volumeName}:/var/lib/postgresql",
                    "-p", $"127.0.0.1:{_postgresHostPort}:5432",
                    PostgresImage,
                ]).ConfigureAwait(false);
            _containerId = id.Trim();

            Exception? lastError = null;
            for (int attempt = 0; attempt < 60; attempt++)
            {
                try
                {
                    _ = await RunProcessAsync(
                        "docker",
                        ["exec", _containerId, "pg_isready", "-h", "127.0.0.1", "-p", "5432", "-U", "postgres", "-d", "eventstore"])
                        .ConfigureAwait(false);
                    return;
                }
                catch (Exception ex)
                {
                    lastError = ex;
                    await Task.Delay(500).ConfigureAwait(false);
                }
            }

            throw new InvalidOperationException("Disposable PostgreSQL container did not become ready.", lastError);
        }

        private async Task StopPostgresContainerAsync()
        {
            if (string.IsNullOrWhiteSpace(_containerId))
            {
                return;
            }

            string id = _containerId;
            _containerId = null;
            try
            {
                _ = await RunProcessAsync("docker", ["rm", "--force", id]).ConfigureAwait(false);
            }
            catch
            {
                // Best-effort cleanup of disposable container.
            }
        }

        private async Task<(Process Process, int GrpcPort)> StartSidecarAsync(string appId, string daprdPath)
        {
            int httpPort = ReserveFreeTcpPort();
            int grpcPort = ReserveFreeTcpPort();
            int internalGrpcPort = ReserveFreeTcpPort();
            int metricsPort = ReserveFreeTcpPort();

            var startInfo = new ProcessStartInfo(daprdPath)
            {
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                CreateNoWindow = true,
            };
            foreach (string arg in new[]
            {
                "--app-id", appId,
                "--dapr-http-port", httpPort.ToString(CultureInfo.InvariantCulture),
                "--dapr-grpc-port", grpcPort.ToString(CultureInfo.InvariantCulture),
                "--dapr-internal-grpc-port", internalGrpcPort.ToString(CultureInfo.InvariantCulture),
                "--metrics-port", metricsPort.ToString(CultureInfo.InvariantCulture),
                "--resources-path", _componentsDir,
                "--log-level", "warn",
            })
            {
                startInfo.ArgumentList.Add(arg);
            }

            var process = new Process { StartInfo = startInfo };
            var stderr = new StringBuilder();
            process.ErrorDataReceived += (_, e) =>
            {
                if (e.Data is not null)
                {
                    lock (stderr)
                    {
                        _ = stderr.AppendLine(e.Data);
                    }
                }
            };
            process.OutputDataReceived += (_, _) => { };
            _ = process.Start();
            process.BeginOutputReadLine();
            process.BeginErrorReadLine();

            using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(2) };
            var sw = Stopwatch.StartNew();
            while (sw.Elapsed < TimeSpan.FromSeconds(30))
            {
                if (process.HasExited)
                {
                    throw new InvalidOperationException($"daprd ({appId}) exited early with code {process.ExitCode}.\n{stderr}");
                }

                try
                {
                    using HttpResponseMessage response = await http.GetAsync($"http://127.0.0.1:{httpPort}/v1.0/healthz").ConfigureAwait(false);
                    if (response.StatusCode == HttpStatusCode.NoContent || response.IsSuccessStatusCode)
                    {
                        return (process, grpcPort);
                    }
                }
                catch
                {
                    // Wait for sidecar readiness.
                }

                await Task.Delay(250).ConfigureAwait(false);
            }

            StopProcess(ref process!);
            throw new InvalidOperationException($"daprd ({appId}) did not become ready within 30s.\n{stderr}");
        }

        private async Task<string> ExecuteSqlAsync(string sql)
        {
            if (string.IsNullOrWhiteSpace(_containerId))
            {
                throw new InvalidOperationException("PostgreSQL container is not running.");
            }

            return await RunProcessAsync(
                "docker",
                ["exec", _containerId, "psql", "-U", "postgres", "-d", "eventstore", "-v", "ON_ERROR_STOP=1", "-t", "-A", "-c", sql])
                .ConfigureAwait(false);
        }

        private static void StopProcess(ref Process? process)
        {
            if (process is null)
            {
                return;
            }

            Process target = process;
            process = null;
            try
            {
                if (!target.HasExited)
                {
                    target.Kill(entireProcessTree: true);
                    _ = target.WaitForExit(5000);
                }
            }
            catch
            {
                // Best-effort process cleanup.
            }
            finally
            {
                target.Dispose();
            }
        }

        private static int ReserveFreeTcpPort()
        {
            using var listener = new TcpListener(IPAddress.Loopback, 0);
            listener.Start();
            int port = ((IPEndPoint)listener.LocalEndpoint).Port;
            listener.Stop();
            return port;
        }

        private static string ResolveDaprdPath()
        {
            string homeDapr = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".dapr", "bin", "daprd");
            if (File.Exists(homeDapr))
            {
                return homeDapr;
            }

            return "daprd";
        }

        private static async Task<string> RunProcessAsync(string fileName, IReadOnlyList<string> args)
        {
            var startInfo = new ProcessStartInfo(fileName)
            {
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                CreateNoWindow = true,
            };
            foreach (string arg in args)
            {
                startInfo.ArgumentList.Add(arg);
            }

            using var process = new Process { StartInfo = startInfo };
            _ = process.Start();
            Task<string> stdout = process.StandardOutput.ReadToEndAsync();
            Task<string> stderr = process.StandardError.ReadToEndAsync();
            using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(30));
            await process.WaitForExitAsync(cts.Token).ConfigureAwait(false);
            string outText = await stdout.ConfigureAwait(false);
            string errText = await stderr.ConfigureAwait(false);
            if (process.ExitCode != 0)
            {
                throw new InvalidOperationException($"{fileName} {string.Join(' ', args)} failed ({process.ExitCode}): {errText}");
            }

            return outText;
        }
    }
}
