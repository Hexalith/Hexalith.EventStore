using System.Net;
using System.Text.Json;

using Hexalith.EventStore.Client.Projections;
using Hexalith.EventStore.DomainService.DurableTasks;
using Hexalith.EventStore.DomainService.Tests.Fixtures;
using Hexalith.EventStore.ServiceDefaults.Authentication;
using Hexalith.EventStore.Testing.Fakes;

using NSubstitute;

using Shouldly;

namespace Hexalith.EventStore.DomainService.Tests.DurableTasks;

/// <summary>Verifies private single-target verification through a trusted local host callback with zero private-intent disclosure.</summary>
public sealed class DurableTaskTargetVerificationTests
{
    private const string StoreName = "target-verify-store";
    private const string Operation = "sample.multi-target.v1";
    private const string PrivateSentinel = "PRIVATE-INTENT-SECRET-VALUE-991";
    private const string ProvenanceSentinel = "PROVENANCE-ATTESTATION-SECRET-442";
    private static readonly string RequestHash = new('a', 64);
    private static readonly string OtherHash = new('b', 64);
    private static readonly DurableTaskScope Scope = new("tenant-1", "actor-1", Operation, "verify-key-1");
    private static readonly DateTimeOffset StartedAt = new(2027, 1, 1, 10, 0, 0, TimeSpan.Zero);
    private static readonly TimeSpan LeaseDuration = TimeSpan.FromSeconds(30);
    private static readonly DurableTaskWorkerIdentity WorkerA = DurableTaskWorkerIdentity.CreateVerified("worker-a");
    private static readonly DurableTaskWorkerIdentity WorkerB = DurableTaskWorkerIdentity.CreateVerified("worker-b");

    private sealed record PrivateTargetSet(string SecretNote, string[] AllowedTargets, string SecondaryTarget);

    /// <summary>Allows two independent targets A and B from private intent, refuses foreign target C, and never serializes private intent or provenance.</summary>
    [Fact]
    public async Task VerifyTarget_AllowsTargetsAAndB_RefusesForeignC_AndNeverDisclosesPrivateData()
    {
        // Structural guarantee: result contract omits private intent, delegation provenance, lease owner, digest, and receipts.
        string[] resultProperties = typeof(DurableTaskTargetVerificationResult)
            .GetProperties()
            .Select(static p => p.Name)
            .ToArray();
        resultProperties.ShouldNotContain("PrivateIntent");
        resultProperties.ShouldNotContain("DelegationProvenance");
        resultProperties.ShouldNotContain("LeaseOwner");
        resultProperties.ShouldNotContain("RequestSha256");
        resultProperties.ShouldNotContain("Receipts");

        var store = new InMemoryReadModelStore();
        store.BatchOptions.StoreProfiles[StoreName] = ReadModelBatchStoreProfile.TransactionQualified;
        var clock = new ManualTimeProvider(StartedAt);
        var admission = new DurableTaskAdmission(store, StoreName, AllowAll(), clock);
        var execution = new DurableTaskExecution(admission, clock, LeaseDuration, dependencyFailureBudget: 3);

        string privateJson = JsonSerializer.Serialize(
            new PrivateTargetSet(PrivateSentinel, ["target-A", "target-B"], "secondary-target-1"),
            JsonSerializerOptions.Web);
        var options = new DurableTaskGuardedAdmissionOptions
        {
            PrivateIntent = new DurableTaskPrivateIntent(privateJson, 4096),
            DelegationProvenance = new DurableTaskDelegationProvenance(ProvenanceSentinel, 4096),
        };

        CommittedDurableTaskAdmission task = (await admission.AdmitAsync(Scope, RequestHash, options)).Task.ShouldNotBeNull();
        DurableTaskLease lease = (await execution.TryAcquireAsync(task.TaskId, WorkerA)).ShouldNotBeNull();

        int callbackCount = 0;
        DurableTaskTargetVerificationGrant primaryGrant = new(
            DurableTaskTargetVerificationFixture.VerifierWorkload,
            Operation,
            StepNumber: 1,
            DurableTaskTargetVerificationFixture.TargetDomain,
            (ctx, _) =>
            {
                Interlocked.Increment(ref callbackCount);
                ctx.DelegationProvenance.ShouldBe(ProvenanceSentinel);
                ctx.Progress.Checkpoint.ShouldBe(0);
                ctx.Progress.Receipts.IsEmpty.ShouldBeTrue();
                PrivateTargetSet? parsed = JsonSerializer.Deserialize<PrivateTargetSet>(ctx.PrivateIntent!, JsonSerializerOptions.Web);
                bool member = parsed is not null
                    && parsed.AllowedTargets.Contains(ctx.TargetId, StringComparer.Ordinal)
                    && ctx.Action == "read_native"
                    && ctx.Phase == "step1-precommit";
                return ValueTask.FromResult(member);
            })
        {
            ClockSkewSafetyMargin = TimeSpan.FromSeconds(2),
        };

        DurableTaskTargetVerificationGrant secondaryGrant = new(
            DurableTaskTargetVerificationFixture.VerifierWorkload,
            Operation,
            StepNumber: 1,
            DurableTaskTargetVerificationFixture.SecondaryDomain,
            (ctx, _) =>
            {
                PrivateTargetSet? parsed = JsonSerializer.Deserialize<PrivateTargetSet>(ctx.PrivateIntent!, JsonSerializerOptions.Web);
                bool member = parsed is not null
                    && string.Equals(parsed.SecondaryTarget, ctx.TargetId, StringComparison.Ordinal)
                    && ctx.Action == "manage_access";
                return ValueTask.FromResult(member);
            });

        await using var fixture = await DurableTaskTargetVerificationFixture.StartAsync(admission, primaryGrant, secondaryGrant);

        string step1Key = DurableTaskEffectStep.KeyFor(task.TaskId, 1);
        DurableTaskTargetVerificationRequest MakeRequest(string targetId, string domain = DurableTaskTargetVerificationFixture.TargetDomain, string action = "read_native") =>
            new(task.TaskId, step1Key, Operation, RequestHash, Scope.TenantId, Scope.ActorId, domain, targetId, lease.Fence, lease.Owner, WorkerA.WorkerId, action, "step1-precommit");

        // Enter pending step 1 (Status == Running, EffectPending == true) and verify inside the running attempt.
        IDurableTaskEffect step1 = Substitute.For<IDurableTaskEffect>();
        step1.LookupAsync(Arg.Any<DurableTaskEffectStep>(), Arg.Any<CancellationToken>())
            .Returns(async _ =>
            {
                // Target A succeeds with narrow JSON response omitting all private fields.
                using HttpResponseMessage responseA = await fixture.SendAsync(MakeRequest("target-A"), Scope.TenantId);
                responseA.StatusCode.ShouldBe(HttpStatusCode.OK);
                responseA.Headers.CacheControl.ShouldNotBeNull().NoStore.ShouldBeTrue();
                string rawA = await responseA.Content.ReadAsStringAsync();
                rawA.ShouldNotContain(PrivateSentinel);
                rawA.ShouldNotContain(ProvenanceSentinel);
                rawA.ShouldNotContain(lease.Owner);
                rawA.ShouldNotContain(RequestHash);
                rawA.ShouldNotContain("privateIntent", Case.Insensitive);
                rawA.ShouldNotContain("delegationProvenance", Case.Insensitive);
                rawA.ShouldNotContain("receipts", Case.Insensitive);

                DurableTaskTargetVerificationResult? resultA = JsonSerializer.Deserialize<DurableTaskTargetVerificationResult>(rawA, JsonSerializerOptions.Web);
                resultA.ShouldNotBeNull();
                resultA.Matched.ShouldBeTrue();
                resultA.TenantId.ShouldBe(Scope.TenantId);
                resultA.OriginalActorId.ShouldBe(Scope.ActorId);
                resultA.TaskId.ShouldBe(task.TaskId);
                resultA.StepNumber.ShouldBe(1);
                resultA.StepKey.ShouldBe(step1Key);
                resultA.Fence.ShouldBe(lease.Fence);
                resultA.LeaseExpiresAt.ShouldBe(lease.ExpiresAt);
                resultA.TargetId.ShouldBe("target-A");
                resultA.Action.ShouldBe("read_native");
                resultA.Phase.ShouldBe("step1-precommit");

                // Target B independently succeeds on the same active step.
                using HttpResponseMessage responseB = await fixture.SendAsync(MakeRequest("target-B"), Scope.TenantId);
                responseB.StatusCode.ShouldBe(HttpStatusCode.OK);
                string rawB = await responseB.Content.ReadAsStringAsync();
                rawB.ShouldNotContain(PrivateSentinel);
                rawB.ShouldNotContain(ProvenanceSentinel);
                DurableTaskTargetVerificationResult? resultB = JsonSerializer.Deserialize<DurableTaskTargetVerificationResult>(rawB, JsonSerializerOptions.Web);
                resultB.ShouldNotBeNull();
                resultB.Matched.ShouldBeTrue();
                resultB.TargetId.ShouldBe("target-B");

                // Secondary domain target succeeds under its own grant; wrong target fails.
                using HttpResponseMessage secondaryOk = await fixture.SendAsync(
                    MakeRequest("secondary-target-1", DurableTaskTargetVerificationFixture.SecondaryDomain, "manage_access"),
                    Scope.TenantId);
                secondaryOk.StatusCode.ShouldBe(HttpStatusCode.OK);
                await fixture.ExpectRefusalAsync(
                    MakeRequest("secondary-target-other", DurableTaskTargetVerificationFixture.SecondaryDomain, "manage_access"),
                    Scope.TenantId);

                // Malformed JSON and non-JSON content fail closed with empty 404 and Cache-Control: no-store.
                using HttpResponseMessage malformed = await fixture.SendRawAsync("{not-json", "application/json", Scope.TenantId);
                malformed.StatusCode.ShouldBe(HttpStatusCode.NotFound);
                (await malformed.Content.ReadAsStringAsync()).ShouldBeEmpty();
                malformed.Headers.CacheControl.ShouldNotBeNull().NoStore.ShouldBeTrue();

                using HttpResponseMessage wrongContentType = await fixture.SendRawAsync("{}", "text/plain", Scope.TenantId);
                wrongContentType.StatusCode.ShouldBe(HttpStatusCode.NotFound);
                (await wrongContentType.Content.ReadAsStringAsync()).ShouldBeEmpty();
                wrongContentType.Headers.CacheControl.ShouldNotBeNull().NoStore.ShouldBeTrue();

                // Foreign target C on the exact same valid step is refused with empty 404.
                await fixture.ExpectRefusalAsync(MakeRequest("target-C"), Scope.TenantId);

                // Wrong action is refused by callback with empty 404.
                await fixture.ExpectRefusalAsync(MakeRequest("target-A", action: "write_anything"), Scope.TenantId);

                // All EventStore guard mismatches refuse with empty 404 BEFORE invoking the callback.
                int beforeGuardFailures = callbackCount;
                await fixture.ExpectRefusalAsync(MakeRequest("target-A") with { TenantId = "tenant-other" }, "tenant-other");
                await fixture.ExpectRefusalAsync(MakeRequest("target-A"), "tenant-other");
                await fixture.ExpectRefusalAsync(MakeRequest("target-A") with { OriginalActorId = "actor-other" }, Scope.TenantId);
                await fixture.ExpectRefusalAsync(MakeRequest("target-A") with { RequestSha256 = OtherHash }, Scope.TenantId);
                await fixture.ExpectRefusalAsync(MakeRequest("target-A") with { StepKey = $"{task.TaskId}/step/01" }, Scope.TenantId);
                await fixture.ExpectRefusalAsync(MakeRequest("target-A") with { Fence = lease.Fence + 1 }, Scope.TenantId);
                await fixture.ExpectRefusalAsync(MakeRequest("target-A") with { LeaseOwner = "wrong-owner" }, Scope.TenantId);
                await fixture.ExpectRefusalAsync(MakeRequest("target-A") with { WorkerId = WorkerB.WorkerId }, Scope.TenantId);
                await fixture.ExpectRefusalAsync(MakeRequest("target-A"), Scope.TenantId, workload: DurableTaskTargetVerificationFixture.UnregisteredWorkload);
                await fixture.ExpectRefusalAsync(MakeRequest("target-A"), Scope.TenantId, HttpStatusCode.Unauthorized, includeChannel: false);
                await fixture.ExpectRefusalAsync(MakeRequest("target-A"), Scope.TenantId, HttpStatusCode.Unauthorized, includeAssertion: false);
                await fixture.ExpectRefusalAsync(MakeRequest("target-A"), Scope.TenantId, HttpStatusCode.Forbidden, operation: EventStoreWorkloadOperations.DurableTaskStepLookup);
                callbackCount.ShouldBe(beforeGuardFailures);

                // Redacted ToString never discloses lease owner or digest.
                string reqString = MakeRequest("target-A").ToString();
                reqString.ShouldNotContain(lease.Owner);
                reqString.ShouldNotContain(RequestHash);

                return (DurableTaskEffectLookup.Committed, (string?)"step1-receipt:v2");
            });

        (await execution.RunIrreversibleStepAsync(lease, 1, step1)).ShouldBe("step1-receipt:v2");

        // Once step 1 has a committed receipt, step 1 verification is refused.
        await fixture.ExpectRefusalAsync(MakeRequest("target-A"), Scope.TenantId);
    }

    /// <summary>Rejects WaitingForDependency, expired-before-takeover, clock-skew margin expiry, callback-time expiry, and unbound leases.</summary>
    [Fact]
    public async Task VerifyTarget_RejectsWaitingForDependency_ExpiredBeforeTakeover_ClockSkew_AndUnboundLease()
    {
        var store = new InMemoryReadModelStore();
        var clock = new ManualTimeProvider(StartedAt);
        var admission = new DurableTaskAdmission(store, StoreName, AllowAll(), clock);
        var execution = new DurableTaskExecution(admission, clock, LeaseDuration, dependencyFailureBudget: 3);

        CommittedDurableTaskAdmission task = (await admission.AdmitAsync(Scope, RequestHash)).Task.ShouldNotBeNull();
        DurableTaskLease lease = (await execution.TryAcquireAsync(task.TaskId, WorkerA)).ShouldNotBeNull();
        string step1Key = DurableTaskEffectStep.KeyFor(task.TaskId, 1);
        DurableTaskTargetVerificationRequest request = new(
            task.TaskId, step1Key, Operation, RequestHash, Scope.TenantId, Scope.ActorId,
            "alpha-domain", "target-A", lease.Fence, lease.Owner, WorkerA.WorkerId);

        // Move task to WaitingForDependency (still leased, EffectPending == true, NOT Running).
        IDurableTaskEffect transientFailure = Substitute.For<IDurableTaskEffect>();
        transientFailure.LookupAsync(Arg.Any<DurableTaskEffectStep>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromException<(DurableTaskEffectLookup, string?)>(new IOException("unavailable")));
        await Should.ThrowAsync<IOException>(() => execution.RunStepAsync(lease, 1, transientFailure));

        bool callbackInvoked = false;
        DurableTaskTargetVerificationResult waitingResult = await admission.VerifyPendingStepTargetAsync(
            request,
            (_, _) =>
            {
                callbackInvoked = true;
                return ValueTask.FromResult(true);
            });
        waitingResult.Matched.ShouldBeFalse();
        callbackInvoked.ShouldBeFalse();

        // Re-enter Running state and verify clock-skew safety margin and expiry-before-takeover.
        IDurableTaskEffect runningProbe = Substitute.For<IDurableTaskEffect>();
        runningProbe.LookupAsync(Arg.Any<DurableTaskEffectStep>(), Arg.Any<CancellationToken>())
            .Returns(async _ =>
            {
                // Advance to 1s before expiry; with 2s clock-skew margin -> refused before takeover!
                clock.Advance(TimeSpan.FromSeconds(29));
                DurableTaskTargetVerificationResult withinSkew = await admission.VerifyPendingStepTargetAsync(
                    request,
                    (_, _) => ValueTask.FromResult(true),
                    clockSkewSafetyMargin: TimeSpan.FromSeconds(2));
                withinSkew.Matched.ShouldBeFalse();

                // Without skew margin, 1s left -> allowed; if clock advances past expiry DURING callback -> refused!
                DurableTaskTargetVerificationResult okBeforeExpiry = await admission.VerifyPendingStepTargetAsync(
                    request,
                    (_, _) => ValueTask.FromResult(true));
                okBeforeExpiry.Matched.ShouldBeTrue();

                DurableTaskTargetVerificationResult expiredDuringCallback = await admission.VerifyPendingStepTargetAsync(
                    request,
                    (_, _) =>
                    {
                        clock.Advance(TimeSpan.FromSeconds(1));
                        return ValueTask.FromResult(true);
                    });
                expiredDuringCallback.Matched.ShouldBeFalse();

                // Strictly past expiry before any replacement acquires -> refused!
                DurableTaskTargetVerificationResult expiredBeforeTakeover = await admission.VerifyPendingStepTargetAsync(
                    request,
                    (_, _) => ValueTask.FromResult(true));
                expiredBeforeTakeover.Matched.ShouldBeFalse();

                return await Task.FromException<(DurableTaskEffectLookup, string?)>(new IOException("stop-attempt"));
            });
        await Should.ThrowAsync<IOException>(() => execution.RunStepAsync(lease, 1, runningProbe));

        // Legacy unbound lease (acquired without DurableTaskWorkerIdentity) is also rejected fail-closed.
        CommittedDurableTaskAdmission unboundTask = (await admission.AdmitAsync(Scope with { IdempotencyKey = "unbound-key" }, RequestHash)).Task.ShouldNotBeNull();
        DurableTaskLease unboundLease = (await execution.TryAcquireAsync(unboundTask.TaskId)).ShouldNotBeNull();
        IDurableTaskEffect unboundProbe = Substitute.For<IDurableTaskEffect>();
        unboundProbe.LookupAsync(Arg.Any<DurableTaskEffectStep>(), Arg.Any<CancellationToken>())
            .Returns(async _ =>
            {
                var unboundReq = new DurableTaskTargetVerificationRequest(
                    unboundTask.TaskId,
                    DurableTaskEffectStep.KeyFor(unboundTask.TaskId, 1),
                    Operation,
                    RequestHash,
                    Scope.TenantId,
                    Scope.ActorId,
                    "alpha-domain",
                    "target-A",
                    unboundLease.Fence,
                    unboundLease.Owner,
                    WorkerA.WorkerId);
                (await admission.VerifyPendingStepTargetAsync(unboundReq, (_, _) => ValueTask.FromResult(true))).Matched.ShouldBeFalse();
                return (DurableTaskEffectLookup.Committed, (string?)"ok");
            });
        (await execution.RunStepAsync(unboundLease, 1, unboundProbe)).ShouldBe("ok");

        // Future step (StepNumber > Checkpoint + 1), NeedsAttention, and legacy PreparedStep rows all fail closed.
        DurableTaskScope edgeScope = Scope with { IdempotencyKey = "edge-states-key" };
        CommittedDurableTaskAdmission edgeTask = (await admission.AdmitAsync(edgeScope, RequestHash)).Task.ShouldNotBeNull();
        DurableTaskLease edgeLease = (await execution.TryAcquireAsync(edgeTask.TaskId, WorkerA)).ShouldNotBeNull();
        IDurableTaskEffect futureAndAttention = Substitute.For<IDurableTaskEffect>();
        futureAndAttention.LookupAsync(Arg.Any<DurableTaskEffectStep>(), Arg.Any<CancellationToken>())
            .Returns(async _ =>
            {
                var futureReq = new DurableTaskTargetVerificationRequest(
                    edgeTask.TaskId,
                    DurableTaskEffectStep.KeyFor(edgeTask.TaskId, 2),
                    Operation,
                    RequestHash,
                    Scope.TenantId,
                    Scope.ActorId,
                    "alpha-domain",
                    "target-A",
                    edgeLease.Fence,
                    edgeLease.Owner,
                    WorkerA.WorkerId);
                (await admission.VerifyPendingStepTargetAsync(futureReq, (_, _) => ValueTask.FromResult(true))).Matched.ShouldBeFalse();
                return (DurableTaskEffectLookup.Unresolved, (string?)null);
            });
        (await execution.RunStepAsync(edgeLease, 1, futureAndAttention)).ShouldBeNull();
        var attentionReq = new DurableTaskTargetVerificationRequest(
            edgeTask.TaskId,
            DurableTaskEffectStep.KeyFor(edgeTask.TaskId, 1),
            Operation,
            RequestHash,
            Scope.TenantId,
            Scope.ActorId,
            "alpha-domain",
            "target-A",
            edgeLease.Fence,
            edgeLease.Owner,
            WorkerA.WorkerId);
        (await admission.VerifyPendingStepTargetAsync(attentionReq, (_, _) => ValueTask.FromResult(true))).Matched.ShouldBeFalse();

        // Legacy DurableTaskRecovery row with PreparedStep != null fails closed.
        DurableTaskScope legacyScope = Scope with { IdempotencyKey = "legacy-prepared-key" };
        CommittedDurableTaskAdmission legacyTask = (await admission.AdmitAsync(legacyScope, RequestHash)).Task.ShouldNotBeNull();
        var recovery = new DurableTaskRecovery(store, StoreName, clock, LeaseDuration);
        DurableTaskLease legacyLease = (await recovery.TryClaimAsync(legacyTask, WorkerA.WorkerId)).ShouldNotBeNull();
        IDurableTaskStepOwner legacyOwner = Substitute.For<IDurableTaskStepOwner>();
        legacyOwner.LookupAsync(Arg.Any<DurableTaskStep>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromException<DurableTaskOwnerReceipt?>(new IOException("leave-prepared")));
        await Should.ThrowAsync<IOException>(() => recovery.RunStepAsync(legacyTask, legacyLease, "step-one", legacyOwner));
        var legacyReq = new DurableTaskTargetVerificationRequest(
            legacyTask.TaskId,
            DurableTaskEffectStep.KeyFor(legacyTask.TaskId, 1),
            Operation,
            RequestHash,
            Scope.TenantId,
            Scope.ActorId,
            "alpha-domain",
            "target-A",
            legacyLease.Fence,
            legacyLease.Owner,
            WorkerA.WorkerId);
        (await admission.VerifyPendingStepTargetAsync(legacyReq, (_, _) => ValueTask.FromResult(true))).Matched.ShouldBeFalse();
    }

    private static IDurableTaskAdmissionAuthorizer AllowAll()
    {
        IDurableTaskAdmissionAuthorizer authorizer = Substitute.For<IDurableTaskAdmissionAuthorizer>();
        authorizer.AuthorizeAsync(Arg.Any<DurableTaskScope>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(new ValueTask<DurableTaskAdmissionAuthority>(new DurableTaskAdmissionAuthority(true, false, null)));
        return authorizer;
    }
}
