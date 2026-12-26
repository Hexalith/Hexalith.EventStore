using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

using Hexalith.EventStore.Client.Projections;
using Hexalith.EventStore.DomainService.DurableTasks;
using Hexalith.EventStore.DomainService.Tests.Fixtures;
using Hexalith.EventStore.Testing.Fakes;

using NSubstitute;

using Shouldly;

namespace Hexalith.EventStore.DomainService.Tests.DurableTasks;

/// <summary>Verifies atomic bounded private workflow intent persistence, preservation, confidentiality and trusted exposure.</summary>
public sealed class DurableTaskPrivateIntentTests
{
    private const string StoreName = "g1-private-intent";
    private const string SecretMarker = "sensitive-workflow-intent-secret-9981";
    private static readonly string RequestHash = new('a', 64);
    private static readonly string OtherRequestHash = new('b', 64);
    private static readonly string ConfirmationBinding = new('c', 64);
    private static readonly DurableTaskScope Scope = new("tenant-1", "original-actor", "sample.provision@1", "intent-key");
    private static readonly DateTimeOffset StartedAt = new(2026, 12, 1, 10, 0, 0, TimeSpan.Zero);
    private static readonly TimeSpan LeaseDuration = TimeSpan.FromSeconds(30);

    /// <summary>Invalid or oversized private intents fail before any store read/write or authorization call and never leak payload text.</summary>
    [Fact]
    public async Task OversizedOrInvalidPrivateIntentFailsBeforeStoreAccessWithoutLeakingPayload()
    {
        IReadModelStore store = Substitute.For<IReadModelStore>();
        IDurableTaskAdmissionAuthorizer authorizer = Substitute.For<IDurableTaskAdmissionAuthorizer>();
        var admission = new DurableTaskAdmission(store, StoreName, authorizer, new ManualTimeProvider(StartedAt));

        // UTF-8 multi-byte payload: 4 chars ("éééé") = 8 UTF-8 bytes > MaxBytes 6.
        var multiByteSecret = new DurableTaskPrivateIntent("éééé-" + SecretMarker, MaxBytes: 10);
        ArgumentException oversized = await Should.ThrowAsync<ArgumentException>(() =>
            admission.AdmitAsync(Scope, RequestHash, multiByteSecret));
        oversized.Message.ShouldNotContain(SecretMarker);
        oversized.Message.ShouldNotContain("éééé");
        oversized.Message.ShouldContain("10");

        ArgumentException blank = await Should.ThrowAsync<ArgumentException>(() =>
            admission.AdmitAsync(Scope, RequestHash, new DurableTaskPrivateIntent("   ", MaxBytes: 64)));
        blank.ParamName.ShouldBe("Payload");

        ArgumentOutOfRangeException nonPositive = await Should.ThrowAsync<ArgumentOutOfRangeException>(() =>
            admission.AdmitAsync(Scope, RequestHash, new DurableTaskPrivateIntent("ok", MaxBytes: 0)));
        nonPositive.ParamName.ShouldBe("MaxBytes");

        await Should.ThrowAsync<ArgumentNullException>(() =>
            admission.AdmitAsync(Scope, RequestHash, (DurableTaskPrivateIntent)null!));

        store.ReceivedCalls().ShouldBeEmpty();
        authorizer.ReceivedCalls().ShouldBeEmpty();
    }

    /// <summary>Private intent persists atomically in the same CAS write as admission and optional confirmation consumption.</summary>
    /// <param name="commitBeforeLoss">Whether the conditional admission write commits before a simulated lost reply.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task PrivateIntentAndConfirmationShareOneAtomicCasWrite(bool commitBeforeLoss)
    {
        var retained = new InMemoryReadModelStore();
        var scope = Scope with { IdempotencyKey = $"atomic-confirm-{commitBeforeLoss}" };
        IDurableTaskAdmissionAuthorizer authority = Authorizer(new(true, true, ConfirmationBinding));
        var clock = new ManualTimeProvider(StartedAt);
        var initial = new DurableTaskAdmission(retained, StoreName, authority, clock);
        string token = (await initial.IssueConfirmationAsync(scope, RequestHash)).ShouldNotBeNull();

        // Before admission commits, worker snapshot by scope returns null.
        (await initial.ResolveWorkerSnapshotByScopeAsync(scope)).ShouldBeNull();

        IReadModelStore fault = Substitute.For<IReadModelStore>();
        fault.GetAsync<DurableTaskAdmissionState>(StoreName, Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(call => retained.GetAsync<DurableTaskAdmissionState>(StoreName, call.ArgAt<string>(1), call.Arg<CancellationToken>()));
        fault.TrySaveAsync(StoreName, Arg.Any<string>(), Arg.Any<DurableTaskIndexState>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(call => retained.TrySaveAsync(StoreName, call.ArgAt<string>(1), call.Arg<DurableTaskIndexState>(), call.ArgAt<string>(3), call.Arg<CancellationToken>()));
        fault.TrySaveAsync(StoreName, Arg.Any<string>(), Arg.Any<DurableTaskAdmissionState>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(async Task<bool> (call) =>
            {
                if (commitBeforeLoss)
                {
                    bool saved = await retained.TrySaveAsync(
                        StoreName,
                        call.ArgAt<string>(1),
                        call.Arg<DurableTaskAdmissionState>(),
                        call.ArgAt<string>(3),
                        call.Arg<CancellationToken>());
                    saved.ShouldBeTrue();
                }

                throw new IOException("Simulated lost reply.");
            });

        string payload = $$$"""{"secret":"{{{SecretMarker}}}","expectedVersion":7}""";
        var intent = new DurableTaskPrivateIntent(payload, Encoding.UTF8.GetByteCount(payload));
        var failing = new DurableTaskAdmission(fault, StoreName, authority, clock);

        await Should.ThrowAsync<IOException>(() => failing.AdmitAsync(scope, RequestHash, intent, token));

        DurableTaskWorkerSnapshot? afterFault = await initial.ResolveWorkerSnapshotByScopeAsync(scope);
        if (commitBeforeLoss)
        {
            afterFault.ShouldNotBeNull();
            afterFault.PrivateIntent.ShouldBe(payload);
        }
        else
        {
            afterFault.ShouldBeNull();
        }

        // Retry with same scope & digest recovers or commits cleanly with the private intent intact.
        if (commitBeforeLoss)
        {
            authority.AuthorizeAsync(Arg.Any<DurableTaskScope>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
                .Returns(new DurableTaskAdmissionAuthority(true, true, null));
        }

        DurableTaskAdmissionResult retry = await initial.AdmitAsync(scope, RequestHash, intent, token);
        retry.Outcome.ShouldBe(DurableTaskAdmissionOutcome.Admitted);
        CommittedDurableTaskAdmission task = retry.Task.ShouldNotBeNull();

        DurableTaskWorkerSnapshot byId = (await initial.ResolveWorkerSnapshotAsync(task.TaskId)).ShouldNotBeNull();
        byId.Task.ShouldBe(task);
        byId.PrivateIntent.ShouldBe(payload);
        DurableTaskWorkerSnapshot byScope = (await initial.ResolveWorkerSnapshotByScopeAsync(scope)).ShouldNotBeNull();
        byScope.ShouldBe(byId);
    }

    /// <summary>Private intent is preserved untouched across lease, step, takeover, cancellation and terminal transitions.</summary>
    [Fact]
    public async Task PrivateIntentSurvivesAllExecutionAndRecoveryTransitions()
    {
        var store = new InMemoryReadModelStore();
        var clock = new ManualTimeProvider(StartedAt);
        var admission = new DurableTaskAdmission(store, StoreName, Authorizer(new(true, false, null)), clock);
        var worker = new DurableTaskExecution(admission, clock, LeaseDuration, dependencyFailureBudget: 3);
        string payload = $$$"""{"workflow":"setup","token":"{{{SecretMarker}}}"}""";
        var intent = new DurableTaskPrivateIntent(payload, 512);

        CommittedDurableTaskAdmission task = (await admission.AdmitAsync(Scope, RequestHash, intent)).Task.ShouldNotBeNull();
        DurableTaskLease first = (await worker.TryAcquireAsync(task.TaskId)).ShouldNotBeNull();
        (await admission.ResolveWorkerSnapshotAsync(task.TaskId)).ShouldNotBeNull().PrivateIntent.ShouldBe(payload);

        // WaitingForDependency + lease takeover preserves PrivateIntent.
        IDurableTaskEffect unavailable = Substitute.For<IDurableTaskEffect>();
        unavailable.LookupAsync(Arg.Any<DurableTaskEffectStep>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromException<(DurableTaskEffectLookup, string?)>(new IOException("Transient error")));
        await Should.ThrowAsync<IOException>(() => worker.RunStepAsync(first, 1, unavailable));
        (await admission.ResolveWorkerSnapshotAsync(task.TaskId)).ShouldNotBeNull().PrivateIntent.ShouldBe(payload);

        clock.Advance(LeaseDuration);
        DurableTaskLease second = (await worker.TryAcquireAsync(task.TaskId)).ShouldNotBeNull();
        IDurableTaskEffect committing = Substitute.For<IDurableTaskEffect>();
        committing.LookupAsync(Arg.Any<DurableTaskEffectStep>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<(DurableTaskEffectLookup, string?)>((DurableTaskEffectLookup.Absent, null)));
        committing.ExecuteAsync(Arg.Any<DurableTaskEffectStep>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<(DurableTaskEffectLookup, string?)>((DurableTaskEffectLookup.Committed, "receipt-1")));
        (await worker.RunStepAsync(second, 1, committing)).ShouldBe("receipt-1");
        (await admission.ResolveWorkerSnapshotAsync(task.TaskId)).ShouldNotBeNull().PrivateIntent.ShouldBe(payload);

        // Terminal Succeeded preserves PrivateIntent.
        (await worker.CompleteAsync(second, DurableTaskStatus.Succeeded)).Status.ShouldBe(DurableTaskStatus.Succeeded);
        DurableTaskWorkerSnapshot completed = (await admission.ResolveWorkerSnapshotAsync(task.TaskId)).ShouldNotBeNull();
        completed.Progress.Status.ShouldBe(DurableTaskStatus.Succeeded);
        completed.PrivateIntent.ShouldBe(payload);

        // Cancelled task preserves PrivateIntent.
        DurableTaskScope cancelScope = Scope with { IdempotencyKey = "intent-cancel" };
        CommittedDurableTaskAdmission cancelTask = (await admission.AdmitAsync(cancelScope, RequestHash, intent)).Task.ShouldNotBeNull();
        (await admission.CancelAsync(cancelTask.TaskId)).Outcome.ShouldBe(DurableTaskCancellationOutcome.Cancelled);
        DurableTaskWorkerSnapshot cancelled = (await admission.ResolveWorkerSnapshotByScopeAsync(cancelScope)).ShouldNotBeNull();
        cancelled.Progress.Status.ShouldBe(DurableTaskStatus.Cancelled);
        cancelled.PrivateIntent.ShouldBe(payload);

        // DurableTaskRecovery preserves PrivateIntent.
        DurableTaskScope recoveryScope = Scope with { IdempotencyKey = "intent-recovery" };
        CommittedDurableTaskAdmission recoveryTask = (await admission.AdmitAsync(recoveryScope, RequestHash, intent)).Task.ShouldNotBeNull();
        var recovery = new DurableTaskRecovery(store, StoreName, clock, LeaseDuration);
        DurableTaskLease claimed = (await recovery.TryClaimAsync(recoveryTask, "worker-r")).ShouldNotBeNull();
        IDurableTaskStepOwner stepOwner = Substitute.For<IDurableTaskStepOwner>();
        stepOwner.LookupAsync(Arg.Any<DurableTaskStep>(), Arg.Any<CancellationToken>()).Returns((DurableTaskOwnerReceipt?)null);
        stepOwner.CommitAsync(Arg.Any<DurableTaskStep>(), Arg.Any<CancellationToken>())
            .Returns(call => new DurableTaskOwnerReceipt(call.Arg<DurableTaskStep>(), new string('f', 64)));
        (await recovery.RunStepAsync(recoveryTask, claimed, "named-step", stepOwner)).ShouldBeTrue();
        (await admission.ResolveWorkerSnapshotByScopeAsync(recoveryScope)).ShouldNotBeNull().PrivateIntent.ShouldBe(payload);
    }

    /// <summary>Private intent is strictly excluded from public status, progress, cancellation, conflict and ToString outputs, while exposed only to trusted workers and authenticated step lookup.</summary>
    [Fact]
    public async Task PrivateIntentIsConfidentialOnPublicSurfacesAndExposedOnlyOnTrustedSurfaces()
    {
        var store = new InMemoryReadModelStore();
        var clock = new ManualTimeProvider(StartedAt);
        var admission = new DurableTaskAdmission(store, StoreName, Authorizer(new(true, false, null)), clock);
        var worker = new DurableTaskExecution(admission, clock, LeaseDuration, dependencyFailureBudget: 3);
        string payload = $$$"""{"private":"{{{SecretMarker}}}"}""";
        var intent = new DurableTaskPrivateIntent(payload, 512);

        DurableTaskAdmissionResult admitted = await admission.AdmitAsync(Scope, RequestHash, intent);
        CommittedDurableTaskAdmission task = admitted.Task.ShouldNotBeNull();
        DurableTaskAdmissionResult conflict = await admission.AdmitAsync(Scope, OtherRequestHash);
        conflict.Outcome.ShouldBe(DurableTaskAdmissionOutcome.Conflict);

        DurableTaskSnapshot status = (await admission.GetStatusAsync(task.TaskId)).ShouldNotBeNull();
        DurableTaskProgress progress = (await admission.GetProgressAsync(Scope, RequestHash)).ShouldNotBeNull();

        // Advance to step 2 pending so the step lookup fixture (which grants step 2) can resolve it.
        DurableTaskLease lease = (await worker.TryAcquireAsync(task.TaskId)).ShouldNotBeNull();
        IDurableTaskEffect step1 = Substitute.For<IDurableTaskEffect>();
        step1.LookupAsync(Arg.Any<DurableTaskEffectStep>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<(DurableTaskEffectLookup, string?)>((DurableTaskEffectLookup.Committed, "receipt-1")));
        (await worker.RunStepAsync(lease, 1, step1)).ShouldBe("receipt-1");

        IDurableTaskEffect step2Unavailable = Substitute.For<IDurableTaskEffect>();
        step2Unavailable.LookupAsync(Arg.Any<DurableTaskEffectStep>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromException<(DurableTaskEffectLookup, string?)>(new IOException("waiting")));
        await Should.ThrowAsync<IOException>(() => worker.RunStepAsync(lease, 2, step2Unavailable));

        DurableTaskCancellationResult cancelConflict = await admission.CancelAsync(task.TaskId);
        cancelConflict.Outcome.ShouldBe(DurableTaskCancellationOutcome.Conflict);

        // Public responses and their serialized JSON must NEVER contain the private intent.
        JsonSerializer.Serialize(admitted).ShouldNotContain(SecretMarker);
        JsonSerializer.Serialize(conflict).ShouldNotContain(SecretMarker);
        JsonSerializer.Serialize(status).ShouldNotContain(SecretMarker);
        JsonSerializer.Serialize(progress).ShouldNotContain(SecretMarker);
        JsonSerializer.Serialize(cancelConflict).ShouldNotContain(SecretMarker);

        // Trusted ResolveStepAsync and authenticated HTTP step lookup DO return PrivateIntent.
        string step2Key = DurableTaskEffectStep.KeyFor(task.TaskId, 2);
        DurableTaskStepBinding binding = (await admission.ResolveStepAsync(task.TaskId, step2Key)).ShouldNotBeNull();
        binding.PrivateIntent.ShouldBe(payload);

        await using DurableTaskStepLookupFixture fixture = await DurableTaskStepLookupFixture.StartAsync(admission, Scope.Operation);
        DurableTaskStepLookupResult lookupResult = await fixture.ExpectBindingAsync(
            lease,
            DurableTaskStatus.WaitingForDependency,
            receipt: null,
            acceptsExecution: true,
            number: 2,
            privateIntent: payload);
        lookupResult.PrivateIntent.ShouldBe(payload);

        // ToString redacts PrivateIntent / Payload across all records.
        DurableTaskWorkerSnapshot workerSnapshot = (await admission.ResolveWorkerSnapshotAsync(task.TaskId)).ShouldNotBeNull();
        intent.ToString().ShouldNotContain(SecretMarker);
        workerSnapshot.ToString().ShouldNotContain(SecretMarker);
        binding.ToString().ShouldNotContain(SecretMarker);
        lookupResult.ToString().ShouldNotContain(SecretMarker);
    }

    /// <summary>Admission without private intent omits privateIntent from persisted JSON, and inconsistent persisted private intent fails closed.</summary>
    [Fact]
    public async Task OmittedPrivateIntentPreservesLegacyJsonAndCorruptedPrivateIntentFailsClosed()
    {
        var store = new InMemoryReadModelStore();
        var clock = new ManualTimeProvider(StartedAt);
        var admission = new DurableTaskAdmission(store, StoreName, Authorizer(new(true, false, null)), clock);
        CommittedDurableTaskAdmission task = (await admission.AdmitAsync(Scope, RequestHash)).Task.ShouldNotBeNull();

        string rowKey = store.SnapshotRawEntries(StoreName).Keys
            .Single(k => k.StartsWith("durable-task-admission-v1-", StringComparison.Ordinal));
        JsonObject raw = JsonNode.Parse(store.SnapshotRaw(StoreName, rowKey).ShouldNotBeNull())!.AsObject();
        raw.ContainsKey("privateIntent").ShouldBeFalse();

        // Seed blank privateIntent -> fails closed.
        DurableTaskAdmissionState validState = (await store.GetAsync<DurableTaskAdmissionState>(StoreName, rowKey)).Value.ShouldNotBeNull();
        store.SeedRaw(StoreName, rowKey, validState with { PrivateIntent = "   " });
        await Should.ThrowAsync<InvalidOperationException>(() => admission.ResolveWorkerSnapshotAsync(task.TaskId));
        await Should.ThrowAsync<InvalidOperationException>(() => admission.ResolveWorkerSnapshotByScopeAsync(Scope));

        // Seed privateIntent without committed Task -> fails closed.
        store.SeedRaw(StoreName, rowKey, validState with { Task = null, PrivateIntent = """{"x":1}""" });
        await Should.ThrowAsync<InvalidOperationException>(() => admission.ResolveWorkerSnapshotByScopeAsync(Scope));
    }

    private static IDurableTaskAdmissionAuthorizer Authorizer(DurableTaskAdmissionAuthority decision)
    {
        IDurableTaskAdmissionAuthorizer authorizer = Substitute.For<IDurableTaskAdmissionAuthorizer>();
        authorizer.AuthorizeAsync(Arg.Any<DurableTaskScope>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(decision);
        return authorizer;
    }
}
