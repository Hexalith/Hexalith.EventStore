using System.Security.Claims;
using System.Text;

using Hexalith.EventStore.Client.Projections;
using Hexalith.EventStore.DomainService.DurableTasks;
using Hexalith.EventStore.DomainService.Tests.Fixtures;
using Hexalith.EventStore.ServiceDefaults.Authentication;
using Hexalith.EventStore.Testing.Fakes;

using NSubstitute;

using Shouldly;

namespace Hexalith.EventStore.DomainService.Tests.DurableTasks;

/// <summary>Verifies authenticated worker-to-lease binding, isolation between workers A and B, and release cleanup.</summary>
public sealed class DurableTaskWorkerBindingTests
{
    private const string StoreName = "worker-binding-store";
    private static readonly string RequestHash = new('c', 64);
    private static readonly DurableTaskScope Scope = new("tenant-1", "actor-1", "sample.worker-bound.v1", "wb-key-1");
    private static readonly DurableTaskAggregateTarget Target = new("tenant-1", "sample-domain", "res-wb-1");
    private static readonly DateTimeOffset StartedAt = new(2027, 1, 1, 11, 0, 0, TimeSpan.Zero);
    private static readonly TimeSpan LeaseDuration = TimeSpan.FromSeconds(30);

    /// <summary>Derives verified worker identities from authenticated workload principals and rejects unauthenticated or malformed claims.</summary>
    [Fact]
    public void WorkerIdentity_FromAuthenticatedPrincipal_ValidatesClaimsAndBounds()
    {
        var identityA = new ClaimsIdentity(
        [
            new Claim(EventStoreWorkloadAuthenticationDefaults.WorkloadClaimType, "worker-a"),
            new Claim("worker:instance", "pod-01"),
        ], "EventStoreWorkload");
        var principalA = new ClaimsPrincipal(identityA);

        DurableTaskWorkerIdentity.FromAuthenticatedPrincipal(principalA).WorkerId.ShouldBe("worker-a");
        DurableTaskWorkerIdentity.FromAuthenticatedPrincipal(principalA, "worker:instance").WorkerId.ShouldBe("worker-a:pod-01");

        // Unauthenticated principal fails closed.
        var unauthenticated = new ClaimsPrincipal(new ClaimsIdentity(
        [
            new Claim(EventStoreWorkloadAuthenticationDefaults.WorkloadClaimType, "worker-a"),
        ]));
        Should.Throw<InvalidOperationException>(() => DurableTaskWorkerIdentity.FromAuthenticatedPrincipal(unauthenticated));

        // Duplicate workload claim fails closed.
        var duplicate = new ClaimsPrincipal(new ClaimsIdentity(
        [
            new Claim(EventStoreWorkloadAuthenticationDefaults.WorkloadClaimType, "worker-a"),
            new Claim(EventStoreWorkloadAuthenticationDefaults.WorkloadClaimType, "worker-b"),
        ], "EventStoreWorkload"));
        Should.Throw<InvalidOperationException>(() => DurableTaskWorkerIdentity.FromAuthenticatedPrincipal(duplicate));

        // Missing instance claim fails closed.
        Should.Throw<InvalidOperationException>(() => DurableTaskWorkerIdentity.FromAuthenticatedPrincipal(principalA, "missing:claim"));

        // Untrimmed or oversized CreateVerified fails closed.
        Should.Throw<ArgumentException>(() => DurableTaskWorkerIdentity.CreateVerified(" worker-a"));
        Should.Throw<ArgumentException>(() => DurableTaskWorkerIdentity.CreateVerified(new string('x', 257)));
    }

    /// <summary>Binds EventStore-generated lease Owner to Worker A under CAS, refuses Worker B substitution, and transfers cleanly on takeover.</summary>
    [Fact]
    public async Task WorkerBoundLease_BlocksWorkerSubstitution_ClearsOnRelease_AndRebindsOnTakeover()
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

        DurableTaskWorkerIdentity workerA = DurableTaskWorkerIdentity.CreateVerified("worker-a");
        DurableTaskWorkerIdentity workerB = DurableTaskWorkerIdentity.CreateVerified("worker-b");

        CommittedDurableTaskAdmission task = (await admission.AdmitAsync(Scope, RequestHash)).Task.ShouldNotBeNull();
        DurableTaskLease leaseA = (await execution.TryAcquireAsync(task.TaskId, workerA)).ShouldNotBeNull();
        leaseA.WorkerId.ShouldBe("worker-a");
        leaseA.Owner.ShouldNotBe("worker-a");
        leaseA.Fence.ShouldBe(1);

        // Worker B attempting to spoof Worker A's generated Owner + Fence is refused on every operation.
        DurableTaskLease spoofedByB = leaseA with { WorkerId = workerB.WorkerId };
        DurableTaskLease strippedWorker = leaseA with { WorkerId = null };
        IDurableTaskEffect noop = Substitute.For<IDurableTaskEffect>();
        await Should.ThrowAsync<InvalidOperationException>(() => execution.RunStepAsync(spoofedByB, 1, noop));
        await Should.ThrowAsync<InvalidOperationException>(() => execution.RunStepAsync(strippedWorker, 1, noop));
        await Should.ThrowAsync<InvalidOperationException>(() => execution.CompleteAsync(spoofedByB, DurableTaskStatus.Succeeded));
        await Should.ThrowAsync<InvalidOperationException>(() => execution.CompleteAsync(strippedWorker, DurableTaskStatus.Succeeded));

        // Legacy DurableTaskRecovery fails closed when presented with a persisted worker-bound lease.
        var legacyRecovery = new DurableTaskRecovery(store, StoreName, clock, LeaseDuration);
        IDurableTaskStepOwner legacyOwner = Substitute.For<IDurableTaskStepOwner>();
        (await legacyRecovery.RunStepAsync(task, leaseA, "step-one", legacyOwner)).ShouldBeFalse();
        (await legacyRecovery.RunStepAsync(task, strippedWorker, "step-one", legacyOwner)).ShouldBeFalse();
        await legacyOwner.DidNotReceiveWithAnyArgs().LookupAsync(default!, default);

        // Legacy v8.0.0 IDurableTaskStepCommitStore default interface method fails closed on worker-bound RecordRejectionAsync.
        IDurableTaskStepCommitStore legacyCommitStore = new LegacyStepCommitStoreStub();
        var probeStep = new DurableTaskEffectStep(task, 1, DurableTaskEffectStep.KeyFor(task.TaskId, 1), leaseA.Fence);
        await Should.ThrowAsync<NotSupportedException>(() => legacyCommitStore.RecordRejectionAsync(
            Target, probeStep, leaseA.Owner, workerA.WorkerId, 0, "denied"));

        // Inside an active step held by Worker A, commitStore rejects Worker B and missing WorkerId, while accepting Worker A.
        string step1Key = DurableTaskEffectStep.KeyFor(task.TaskId, 1);
        IDurableTaskEffect step1 = Substitute.For<IDurableTaskEffect>();
        step1.LookupAsync(Arg.Any<DurableTaskEffectStep>(), Arg.Any<CancellationToken>())
            .Returns(async call =>
            {
                DurableTaskEffectStep step = call.Arg<DurableTaskEffectStep>();
                (await admission.IsStepExecutionActiveAsync(step, leaseA.Owner, workerA.WorkerId)).ShouldBeTrue();
                (await admission.IsStepExecutionActiveAsync(step, leaseA.Owner, workerB.WorkerId)).ShouldBeFalse();
                // Legacy overload omitting WorkerId fails closed against a worker-bound lease!
                (await admission.IsStepExecutionActiveAsync(step, leaseA.Owner)).ShouldBeFalse();

                var ev = new DurableTaskStepEvent("SampleUpdated", Encoding.UTF8.GetBytes("{}"), StartedAt);
                await Should.ThrowAsync<InvalidOperationException>(() => commitStore.SubmitStepAsync(
                    new DurableTaskStepCommitRequest(Target, step, leaseA.Owner, 0, [ev], "r1") { WorkerId = workerB.WorkerId }));
                await Should.ThrowAsync<InvalidOperationException>(() => commitStore.SubmitStepAsync(
                    new DurableTaskStepCommitRequest(Target, step, leaseA.Owner, 0, [ev], "r1")));
                await Should.ThrowAsync<InvalidOperationException>(() => commitStore.RecordRejectionAsync(
                    Target, step, leaseA.Owner, workerB.WorkerId, 0, "denied"));

                // Leave step pending so Worker B can take over after expiry.
                return await Task.FromException<(DurableTaskEffectLookup, string?)>(new IOException("simulate-worker-a-crash"));
            });

        await Should.ThrowAsync<IOException>(() => execution.RunIrreversibleStepAsync(leaseA, 1, step1));

        // Worker B cannot take over while Worker A's lease is live.
        (await commitStore.TakeOverWithBatchRecoveryAsync(execution, task.TaskId, workerB)).ShouldBeNull();

        // Advance past expiry -> Worker B takes over on fence 2 with its own Owner and WorkerId.
        clock.Advance(LeaseDuration);
        DurableTaskLease leaseB = (await commitStore.TakeOverWithBatchRecoveryAsync(execution, task.TaskId, workerB)).ShouldNotBeNull();
        leaseB.Fence.ShouldBe(2);
        leaseB.WorkerId.ShouldBe("worker-b");
        leaseB.Owner.ShouldNotBe(leaseA.Owner);

        // Worker A is permanently fenced; Worker B commits step 1 and completes.
        await Should.ThrowAsync<InvalidOperationException>(() => execution.RunStepAsync(leaseA, 1, noop));

        IDurableTaskEffect commitByB = Substitute.For<IDurableTaskEffect>();
        commitByB.LookupAsync(Arg.Any<DurableTaskEffectStep>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<(DurableTaskEffectLookup, string?)>((DurableTaskEffectLookup.Absent, null)));
        commitByB.ExecuteAsync(Arg.Any<DurableTaskEffectStep>(), Arg.Any<CancellationToken>())
            .Returns(async call =>
            {
                DurableTaskEffectStep step = call.Arg<DurableTaskEffectStep>();
                var ev = new DurableTaskStepEvent("SampleUpdated", Encoding.UTF8.GetBytes("""{"v":1}"""), clock.GetUtcNow());
                DurableTaskStepCommitResult result = await commitStore.SubmitStepAsync(
                    new DurableTaskStepCommitRequest(Target, step, leaseB.Owner, 0, [ev], "committed:v1") { WorkerId = workerB.WorkerId });
                return (result.Outcome, result.Receipt);
            });
        (await execution.RunIrreversibleStepAsync(leaseB, 1, commitByB)).ShouldBe("committed:v1");
        DurableTaskProgress done = await execution.CompleteAsync(leaseB, DurableTaskStatus.Succeeded);
        done.Status.ShouldBe(DurableTaskStatus.Succeeded);

        // Persisted state clears Owner, WorkerId, and ExpiresAt upon completion.
        DurableTaskAdmissionState persisted = (await admission.ResolveCommittedStateForVerificationAsync(task.TaskId, CancellationToken.None)).ShouldNotBeNull();
        persisted.Execution.ShouldNotBeNull();
        persisted.Execution.Owner.ShouldBeNull();
        persisted.Execution.WorkerId.ShouldBeNull();
        persisted.Execution.ExpiresAt.ShouldBeNull();

        // Cancellation, NeedsAttention, and Rejected also clear WorkerId on lease release.
        CommittedDurableTaskAdmission cancelledTask = (await admission.AdmitAsync(Scope with { IdempotencyKey = "wb-cancel" }, RequestHash)).Task.ShouldNotBeNull();
        _ = (await execution.TryAcquireAsync(cancelledTask.TaskId, workerA)).ShouldNotBeNull();
        (await admission.CancelAsync(cancelledTask.TaskId)).Outcome.ShouldBe(DurableTaskCancellationOutcome.Cancelled);
        DurableTaskAdmissionState cancelledState = (await admission.ResolveCommittedStateForVerificationAsync(cancelledTask.TaskId, CancellationToken.None)).ShouldNotBeNull();
        cancelledState.Execution!.Owner.ShouldBeNull();
        cancelledState.Execution.WorkerId.ShouldBeNull();

        CommittedDurableTaskAdmission attentionTask = (await admission.AdmitAsync(Scope with { IdempotencyKey = "wb-attention" }, RequestHash)).Task.ShouldNotBeNull();
        DurableTaskLease attentionLease = (await execution.TryAcquireAsync(attentionTask.TaskId, workerA)).ShouldNotBeNull();
        IDurableTaskEffect unresolved = Substitute.For<IDurableTaskEffect>();
        unresolved.LookupAsync(Arg.Any<DurableTaskEffectStep>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<(DurableTaskEffectLookup, string?)>((DurableTaskEffectLookup.Unresolved, null)));
        (await execution.RunStepAsync(attentionLease, 1, unresolved)).ShouldBeNull();
        DurableTaskAdmissionState attentionState = (await admission.ResolveCommittedStateForVerificationAsync(attentionTask.TaskId, CancellationToken.None)).ShouldNotBeNull();
        attentionState.Execution!.Owner.ShouldBeNull();
        attentionState.Execution.WorkerId.ShouldBeNull();

        CommittedDurableTaskAdmission rejectedTask = (await admission.AdmitAsync(Scope with { IdempotencyKey = "wb-reject" }, RequestHash)).Task.ShouldNotBeNull();
        DurableTaskLease rejectedLease = (await execution.TryAcquireAsync(rejectedTask.TaskId, workerA)).ShouldNotBeNull();
        IDurableTaskEffect rejected = Substitute.For<IDurableTaskEffect>();
        rejected.LookupAsync(Arg.Any<DurableTaskEffectStep>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<(DurableTaskEffectLookup, string?)>((DurableTaskEffectLookup.Rejected, null)));
        (await execution.RunStepAsync(rejectedLease, 1, rejected)).ShouldBeNull();
        DurableTaskAdmissionState rejectedState = (await admission.ResolveCommittedStateForVerificationAsync(rejectedTask.TaskId, CancellationToken.None)).ShouldNotBeNull();
        rejectedState.Execution!.Owner.ShouldBeNull();
        rejectedState.Execution.WorkerId.ShouldBeNull();
    }

    private static IDurableTaskAdmissionAuthorizer AllowAll()
    {
        IDurableTaskAdmissionAuthorizer authorizer = Substitute.For<IDurableTaskAdmissionAuthorizer>();
        authorizer.AuthorizeAsync(Arg.Any<DurableTaskScope>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(new ValueTask<DurableTaskAdmissionAuthority>(new DurableTaskAdmissionAuthority(true, false, null)));
        return authorizer;
    }
}
