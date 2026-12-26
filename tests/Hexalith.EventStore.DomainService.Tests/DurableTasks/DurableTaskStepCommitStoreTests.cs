using System.Text;

using Hexalith.EventStore.Client.Projections;
using Hexalith.EventStore.DomainService.DurableTasks;
using Hexalith.EventStore.DomainService.Tests.Fixtures;
using Hexalith.EventStore.Testing.Fakes;

using NSubstitute;

using Shouldly;

namespace Hexalith.EventStore.DomainService.Tests.DurableTasks;

/// <summary>Verifies bounded O(1) step-keyed expected-version commits, four-state lookup, rejection fencing and recovery in <see cref="DurableTaskStepCommitStore"/>.</summary>
public sealed class DurableTaskStepCommitStoreTests
{
    private const string StoreName = "g1-step-commit";
    private static readonly string RequestHash = new('a', 64);
    private static readonly string DifferentHash = new('b', 64);
    private static readonly DurableTaskScope Scope = new("tenant-1", "original-actor", "projects.update-setup@1", "commit-key");
    private static readonly DurableTaskAggregateTarget Target = new("tenant-1", "projects", "proj-001");
    private static readonly DateTimeOffset StartedAt = new(2026, 12, 1, 14, 0, 0, TimeSpan.Zero);
    private static readonly TimeSpan LeaseDuration = TimeSpan.FromSeconds(30);

    /// <summary>Public canonical step key formatting and parsing handle valid and invalid inputs.</summary>
    [Fact]
    public void PublicStepKeyFormattingAndParsingRoundTrips()
    {
        string key = DurableTaskEffectStep.KeyFor("task-123", 2);
        key.ShouldBe("task-123/step/2");
        DurableTaskEffectStep.TryParseKey("task-123", key, out int parsed).ShouldBeTrue();
        parsed.ShouldBe(2);

        DurableTaskEffectStep.TryParseKey("task-123", "task-123/step/02", out _).ShouldBeFalse();
        DurableTaskEffectStep.TryParseKey("task-123", "other/step/2", out _).ShouldBeFalse();
        DurableTaskEffectStep.TryParseKey(string.Empty, key, out _).ShouldBeFalse();
        DurableTaskEffectStep.TryParseKey("task-123", string.Empty, out _).ShouldBeFalse();
        Should.Throw<ArgumentException>(() => DurableTaskEffectStep.KeyFor(" ", 1));
        Should.Throw<ArgumentOutOfRangeException>(() => DurableTaskEffectStep.KeyFor("task-123", 0));
    }

    /// <summary>Submits step events atomically, supports idempotent duplicate submit and exposes all four lookup outcomes.</summary>
    [Fact]
    public async Task SubmitAndLookupCoverAbsentCommittedUnresolvedAndDuplicateIdempotency()
    {
        var store = new InMemoryReadModelStore();
        var clock = new ManualTimeProvider(StartedAt);
        var admission = new DurableTaskAdmission(store, StoreName, Authority(), clock);
        var execution = new DurableTaskExecution(admission, clock, LeaseDuration, dependencyFailureBudget: 3);
        var commitStore = new DurableTaskStepCommitStore(store, StoreName, admission, clock);

        var intent = new DurableTaskPrivateIntent("""{"setup":"v1"}""", 256);
        CommittedDurableTaskAdmission task = (await admission.AdmitAsync(Scope, RequestHash, intent)).Task.ShouldNotBeNull();
        DurableTaskLease lease = (await execution.TryAcquireAsync(task.TaskId)).ShouldNotBeNull();

        DurableTaskStepCommitResult? firstSubmit = null;
        DurableTaskStepCommitResult? duplicateSubmit = null;
        DurableTaskEffectStep? observedStep = null;

        IDurableTaskEffect effect = Substitute.For<IDurableTaskEffect>();
        effect.LookupAsync(Arg.Any<DurableTaskEffectStep>(), Arg.Any<CancellationToken>()).Returns(async call =>
        {
            DurableTaskEffectStep step = call.Arg<DurableTaskEffectStep>();
            DurableTaskStepCommitResult lookup = await commitStore.LookupStepAsync(Target, step, expectedVersion: 0);
            return (lookup.Outcome, lookup.Receipt);
        });
        effect.ExecuteAsync(Arg.Any<DurableTaskEffectStep>(), Arg.Any<CancellationToken>()).Returns(async call =>
        {
            DurableTaskEffectStep step = call.Arg<DurableTaskEffectStep>();
            observedStep = step;
            var req = new DurableTaskStepCommitRequest(
                Target,
                step,
                lease.Owner,
                ExpectedVersion: 0,
                Events: [new DurableTaskStepEvent("ProjectSetupUpdated", Encoding.UTF8.GetBytes("""{"v":1}"""), StartedAt)],
                Receipt: "setup-commit:v1");
            firstSubmit = await commitStore.SubmitStepAsync(req);
            // Simulate lost reply / duplicate submit with identical request.
            duplicateSubmit = await commitStore.SubmitStepAsync(req);
            return (firstSubmit.Outcome, firstSubmit.Receipt);
        });

        string? receipt = await execution.RunIrreversibleStepAsync(lease, 1, effect);
        receipt.ShouldBe("setup-commit:v1");
        firstSubmit.ShouldNotBeNull();
        firstSubmit.Outcome.ShouldBe(DurableTaskEffectLookup.Committed);
        firstSubmit.CommittedVersion.ShouldBe(1);
        firstSubmit.EventCount.ShouldBe(1);
        firstSubmit.Receipt.ShouldBe("setup-commit:v1");
        duplicateSubmit.ShouldBe(firstSubmit);

        // Stream head & event stored cleanly, PrivateIntent preserved untouched.
        DurableTaskStreamHead head = await commitStore.ReadHeadAsync(Target);
        head.Version.ShouldBe(1);
        head.LastGlobalPosition.ShouldBe(1);
        head.LastStepKey.ShouldBe(observedStep!.Key);
        IReadOnlyList<DurableTaskStoredEvent> events = await commitStore.ReadEventsAsync(Target);
        events.Count.ShouldBe(1);
        events[0].SequenceNumber.ShouldBe(1);
        events[0].TaskId.ShouldBe(task.TaskId);
        events[0].StepKey.ShouldBe(observedStep.Key);
        events[0].EventTypeName.ShouldBe("ProjectSetupUpdated");
        (await admission.ResolveWorkerSnapshotAsync(task.TaskId)).ShouldNotBeNull().PrivateIntent.ShouldBe("""{"setup":"v1"}""");

        // Authoritative lookup returns Committed for exact match, Unresolved for mismatched expectedVersion or digest.
        DurableTaskStepCommitResult exactLookup = await commitStore.LookupStepAsync(Target, observedStep, expectedVersion: 0);
        exactLookup.ShouldBe(firstSubmit);

        DurableTaskStepCommitResult versionMismatchLookup = await commitStore.LookupStepAsync(Target, observedStep, expectedVersion: 1);
        versionMismatchLookup.Outcome.ShouldBe(DurableTaskEffectLookup.Unresolved);

        DurableTaskEffectStep digestMismatchStep = observedStep with { Task = task with { RequestSha256 = DifferentHash } };
        DurableTaskStepCommitResult digestMismatchLookup = await commitStore.LookupStepAsync(Target, digestMismatchStep, expectedVersion: 0);
        digestMismatchLookup.Outcome.ShouldBe(DurableTaskEffectLookup.Unresolved);
    }

    /// <summary>Expected-version mismatch and explicit RecordRejectionAsync persist immutable Rejected outcomes that block late commits.</summary>
    [Fact]
    public async Task ExpectedVersionMismatchAndExplicitRejectionPreventLateCommitsWithZeroEvents()
    {
        var store = new InMemoryReadModelStore();
        var clock = new ManualTimeProvider(StartedAt);
        var admission = new DurableTaskAdmission(store, StoreName, Authority(), clock);
        var execution = new DurableTaskExecution(admission, clock, LeaseDuration, dependencyFailureBudget: 3);
        var commitStore = new DurableTaskStepCommitStore(store, StoreName, admission, clock);

        // Competing non-task event advances the stream from v0 to v1.
        long v1 = await commitStore.AppendNonTaskEventsAsync(
            Target,
            expectedVersion: 0,
            [new DurableTaskStepEvent("ProjectCreated", Encoding.UTF8.GetBytes("{}"), StartedAt)],
            actorId: "other-actor",
            correlationId: "corr-1",
            messageId: "msg-1");
        v1.ShouldBe(1);

        // Case 1: Expected-version mismatch records Rejected with zero new events.
        CommittedDurableTaskAdmission task1 = (await admission.AdmitAsync(Scope with { IdempotencyKey = "mismatch" }, RequestHash)).Task.ShouldNotBeNull();
        DurableTaskLease lease1 = (await execution.TryAcquireAsync(task1.TaskId)).ShouldNotBeNull();
        DurableTaskStepCommitResult? mismatchResult = null;
        IDurableTaskEffect mismatchEffect = Substitute.For<IDurableTaskEffect>();
        mismatchEffect.LookupAsync(Arg.Any<DurableTaskEffectStep>(), Arg.Any<CancellationToken>())
            .Returns(call => commitStore.LookupStepAsync(Target, call.Arg<DurableTaskEffectStep>(), 0).ContinueWith(t => (t.Result.Outcome, t.Result.Receipt)));
        mismatchEffect.ExecuteAsync(Arg.Any<DurableTaskEffectStep>(), Arg.Any<CancellationToken>()).Returns(async call =>
        {
            DurableTaskEffectStep step = call.Arg<DurableTaskEffectStep>();
            mismatchResult = await commitStore.SubmitStepAsync(new DurableTaskStepCommitRequest(
                Target,
                step,
                lease1.Owner,
                ExpectedVersion: 0,
                Events: [new DurableTaskStepEvent("ProjectSetupUpdated", Encoding.UTF8.GetBytes("{}"), StartedAt)],
                Receipt: "setup:v1"));
            return (mismatchResult.Outcome, mismatchResult.Receipt);
        });

        (await execution.RunIrreversibleStepAsync(lease1, 1, mismatchEffect)).ShouldBeNull();
        mismatchResult.ShouldNotBeNull().Outcome.ShouldBe(DurableTaskEffectLookup.Rejected);
        mismatchResult.FailureReason.ShouldBe("expected_version_mismatch");
        (await commitStore.ReadHeadAsync(Target)).Version.ShouldBe(1);
        (await admission.GetStatusAsync(task1.TaskId)).ShouldNotBeNull().Progress.Status.ShouldBe(DurableTaskStatus.Rejected);

        // Case 2: Explicit RecordRejectionAsync prevents any subsequent SubmitStepAsync from committing.
        CommittedDurableTaskAdmission task2 = (await admission.AdmitAsync(Scope with { IdempotencyKey = "explicit-reject" }, RequestHash)).Task.ShouldNotBeNull();
        DurableTaskLease lease2 = (await execution.TryAcquireAsync(task2.TaskId)).ShouldNotBeNull();
        DurableTaskStepCommitResult? lateSubmit = null;
        IDurableTaskEffect rejectingEffect = Substitute.For<IDurableTaskEffect>();
        rejectingEffect.LookupAsync(Arg.Any<DurableTaskEffectStep>(), Arg.Any<CancellationToken>())
            .Returns(call => commitStore.LookupStepAsync(Target, call.Arg<DurableTaskEffectStep>(), 1).ContinueWith(t => (t.Result.Outcome, t.Result.Receipt)));
        rejectingEffect.ExecuteAsync(Arg.Any<DurableTaskEffectStep>(), Arg.Any<CancellationToken>()).Returns(async call =>
        {
            DurableTaskEffectStep step = call.Arg<DurableTaskEffectStep>();
            DurableTaskStepCommitResult rejected = await commitStore.RecordRejectionAsync(
                Target, step, lease2.Owner, expectedVersion: 1, failureReason: "sibling_acl_denied");
            rejected.Outcome.ShouldBe(DurableTaskEffectLookup.Rejected);
            rejected.FailureReason.ShouldBe("sibling_acl_denied");

            // Late submit attempt for the same step key sees Rejected and writes zero events.
            lateSubmit = await commitStore.SubmitStepAsync(new DurableTaskStepCommitRequest(
                Target,
                step,
                lease2.Owner,
                ExpectedVersion: 1,
                Events: [new DurableTaskStepEvent("ProjectSetupUpdated", Encoding.UTF8.GetBytes("{}"), StartedAt)],
                Receipt: "late:v2"));
            return (rejected.Outcome, rejected.Receipt);
        });

        (await execution.RunIrreversibleStepAsync(lease2, 1, rejectingEffect)).ShouldBeNull();
        lateSubmit.ShouldNotBeNull().Outcome.ShouldBe(DurableTaskEffectLookup.Rejected);
        (await commitStore.ReadHeadAsync(Target)).Version.ShouldBe(1);
        (await admission.GetStatusAsync(task2.TaskId)).ShouldNotBeNull().Progress.Status.ShouldBe(DurableTaskStatus.Rejected);
    }

    /// <summary>Expired worker leases throw without recording Rejected so a replacement worker takes over and commits cleanly.</summary>
    [Fact]
    public async Task ExpiredLeaseThrowsWithoutRecordingRejectedAllowingReplacementTakeover()
    {
        var store = new InMemoryReadModelStore();
        var clock = new ManualTimeProvider(StartedAt);
        var admission = new DurableTaskAdmission(store, StoreName, Authority(), clock);
        var execution = new DurableTaskExecution(admission, clock, LeaseDuration, dependencyFailureBudget: 3);
        var commitStore = new DurableTaskStepCommitStore(store, StoreName, admission, clock);

        CommittedDurableTaskAdmission task = (await admission.AdmitAsync(Scope, RequestHash)).Task.ShouldNotBeNull();
        DurableTaskLease stale = (await execution.TryAcquireAsync(task.TaskId)).ShouldNotBeNull();

        // Start step 1 pending, then advance clock past expiry BEFORE calling SubmitStepAsync / RecordRejectionAsync.
        IDurableTaskEffect stall = Substitute.For<IDurableTaskEffect>();
        stall.LookupAsync(Arg.Any<DurableTaskEffectStep>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<(DurableTaskEffectLookup, string?)>((DurableTaskEffectLookup.Absent, null)));
        stall.ExecuteAsync(Arg.Any<DurableTaskEffectStep>(), Arg.Any<CancellationToken>()).Returns(async Task<(DurableTaskEffectLookup, string?)> (call) =>
        {
            DurableTaskEffectStep step = call.Arg<DurableTaskEffectStep>();
            clock.Advance(LeaseDuration);
            await Should.ThrowAsync<InvalidOperationException>(() => commitStore.SubmitStepAsync(
                new DurableTaskStepCommitRequest(
                    Target,
                    step,
                    stale.Owner,
                    ExpectedVersion: 0,
                    Events: [new DurableTaskStepEvent("ProjectSetupUpdated", Encoding.UTF8.GetBytes("{}"), StartedAt)],
                    Receipt: "stale:v1")));
            await Should.ThrowAsync<InvalidOperationException>(() => commitStore.RecordRejectionAsync(
                Target,
                step,
                stale.Owner,
                expectedVersion: 0,
                failureReason: "should_not_record"));
            throw new IOException("Stale attempt aborted after expiry.");
        });

        await Should.ThrowAsync<IOException>(() => execution.RunIrreversibleStepAsync(stale, 1, stall));

        // Step outcome must STILL be Absent and stream head still v0!
        var staleStep = new DurableTaskEffectStep(task, 1, DurableTaskEffectStep.KeyFor(task.TaskId, 1), stale.Fence);
        (await commitStore.LookupStepAsync(Target, staleStep, expectedVersion: 0)).Outcome.ShouldBe(DurableTaskEffectLookup.Absent);
        (await commitStore.ReadHeadAsync(Target)).Version.ShouldBe(0);

        // Replacement worker acquires fence 2 and commits cleanly!
        DurableTaskLease replacement = (await execution.TryAcquireAsync(task.TaskId)).ShouldNotBeNull();
        replacement.Fence.ShouldBe(2);
        IDurableTaskEffect successor = Substitute.For<IDurableTaskEffect>();
        successor.LookupAsync(Arg.Any<DurableTaskEffectStep>(), Arg.Any<CancellationToken>())
            .Returns(call => commitStore.LookupStepAsync(Target, call.Arg<DurableTaskEffectStep>(), 0).ContinueWith(t => (t.Result.Outcome, t.Result.Receipt)));
        successor.ExecuteAsync(Arg.Any<DurableTaskEffectStep>(), Arg.Any<CancellationToken>()).Returns(async call =>
        {
            DurableTaskStepCommitResult committed = await commitStore.SubmitStepAsync(new DurableTaskStepCommitRequest(
                Target,
                call.Arg<DurableTaskEffectStep>(),
                replacement.Owner,
                ExpectedVersion: 0,
                Events: [new DurableTaskStepEvent("ProjectSetupUpdated", Encoding.UTF8.GetBytes("{}"), clock.GetUtcNow())],
                Receipt: "replacement:v1"));
            return (committed.Outcome, committed.Receipt);
        });

        (await execution.RunIrreversibleStepAsync(replacement, 1, successor)).ShouldBe("replacement:v1");
        (await commitStore.ReadHeadAsync(Target)).Version.ShouldBe(1);
    }

    /// <summary>Appending event N+1 uses O(1) per-sequence storage and never rewrites events 1..N.</summary>
    [Fact]
    public async Task AppendingStepEventNeverRewritesPreviousEventKeys()
    {
        var store = new InMemoryReadModelStore();
        var clock = new ManualTimeProvider(StartedAt);
        var admission = new DurableTaskAdmission(store, StoreName, Authority(), clock);
        var execution = new DurableTaskExecution(admission, clock, LeaseDuration, dependencyFailureBudget: 3);
        var commitStore = new DurableTaskStepCommitStore(store, StoreName, admission, clock);

        // Seed 4 events via non-task appends.
        for (long v = 0; v < 4; v++)
        {
            long next = await commitStore.AppendNonTaskEventsAsync(
                Target,
                expectedVersion: v,
                [new DurableTaskStepEvent($"SeedEvent{v + 1}", Encoding.UTF8.GetBytes($"{{\"seq\":{v + 1}}}"), StartedAt)],
                "actor",
                $"corr-{v}",
                $"msg-{v}");
            next.ShouldBe(v + 1);
        }

        // Snapshot exact physical bytes and ETags of events 1..4 before appending event 5.
        IReadOnlyDictionary<string, byte[]> rawBefore = store.SnapshotRawEntries(StoreName);
        string[] eventKeysBefore = rawBefore.Keys
            .Where(k => k.StartsWith("durable-task-stream-event-v1-", StringComparison.Ordinal))
            .OrderBy(k => k, StringComparer.Ordinal)
            .ToArray();
        eventKeysBefore.Length.ShouldBe(4);
        var etagsBefore = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (string key in eventKeysBefore)
        {
            (bool present, string etag) = await store.TryReadEtagAsync(StoreName, key);
            present.ShouldBeTrue();
            etagsBefore[key] = etag;
        }

        // Append event 5 via DurableTaskStepCommitStore.
        CommittedDurableTaskAdmission task = (await admission.AdmitAsync(Scope with { IdempotencyKey = "o1-step" }, RequestHash)).Task.ShouldNotBeNull();
        DurableTaskLease lease = (await execution.TryAcquireAsync(task.TaskId)).ShouldNotBeNull();
        IDurableTaskEffect effect = Substitute.For<IDurableTaskEffect>();
        effect.LookupAsync(Arg.Any<DurableTaskEffectStep>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<(DurableTaskEffectLookup, string?)>((DurableTaskEffectLookup.Absent, null)));
        effect.ExecuteAsync(Arg.Any<DurableTaskEffectStep>(), Arg.Any<CancellationToken>()).Returns(async call =>
        {
            DurableTaskStepCommitResult result = await commitStore.SubmitStepAsync(new DurableTaskStepCommitRequest(
                Target,
                call.Arg<DurableTaskEffectStep>(),
                lease.Owner,
                ExpectedVersion: 4,
                Events: [new DurableTaskStepEvent("StepFiveEvent", Encoding.UTF8.GetBytes("""{"seq":5}"""), StartedAt)],
                Receipt: "step:v5"));
            return (result.Outcome, result.Receipt);
        });

        (await execution.RunIrreversibleStepAsync(lease, 1, effect)).ShouldBe("step:v5");

        // Verify events 1..4 have IDENTICAL raw bytes AND IDENTICAL ETags (never rewritten!).
        foreach (string key in eventKeysBefore)
        {
            store.SnapshotRaw(StoreName, key).ShouldBe(rawBefore[key]);
            (bool present, string etag) = await store.TryReadEtagAsync(StoreName, key);
            present.ShouldBeTrue();
            etag.ShouldBe(etagsBefore[key]);
        }

        (await commitStore.ReadEventsAsync(Target)).Count.ShouldBe(5);
        (await commitStore.ReadEventAsync(Target, 5)).ShouldNotBeNull().EventTypeName.ShouldBe("StepFiveEvent");
    }

    /// <summary>Crashed resumable batch staging on the admission row is retired cleanly before replacement takeover.</summary>
    [Fact]
    public async Task TakeOverWithBatchRecoveryRetiresStalledBatchAndCommitsReplacement()
    {
        var store = new InMemoryReadModelStore();
        var clock = new ManualTimeProvider(StartedAt);
        var admission = new DurableTaskAdmission(store, StoreName, Authority(), clock);
        var execution = new DurableTaskExecution(admission, clock, LeaseDuration, dependencyFailureBudget: 3);
        var commitStore = new DurableTaskStepCommitStore(store, StoreName, admission, clock);

        CommittedDurableTaskAdmission task = (await admission.AdmitAsync(Scope with { IdempotencyKey = "crash-recovery" }, RequestHash)).Task.ShouldNotBeNull();
        DurableTaskLease stale = (await execution.TryAcquireAsync(task.TaskId)).ShouldNotBeNull();

        // Force crash after installing pending envelope on participant 0 (the admission row) so the admission row carries a pending envelope!
        store.BatchFaultHook = (phase, ordinal, _) =>
        {
            if (phase == ReadModelBatchPhase.AfterInstallOperation && ordinal == 0)
            {
                return Task.FromException(new IOException("Simulated worker crash mid-batch."));
            }

            return Task.CompletedTask;
        };

        IDurableTaskEffect crashingEffect = Substitute.For<IDurableTaskEffect>();
        crashingEffect.LookupAsync(Arg.Any<DurableTaskEffectStep>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<(DurableTaskEffectLookup, string?)>((DurableTaskEffectLookup.Absent, null)));
        crashingEffect.ExecuteAsync(Arg.Any<DurableTaskEffectStep>(), Arg.Any<CancellationToken>()).Returns(async call =>
        {
            DurableTaskStepCommitResult result = await commitStore.SubmitStepAsync(new DurableTaskStepCommitRequest(
                Target,
                call.Arg<DurableTaskEffectStep>(),
                stale.Owner,
                ExpectedVersion: 0,
                Events: [new DurableTaskStepEvent("ProjectSetupUpdated", Encoding.UTF8.GetBytes("{}"), StartedAt)],
                Receipt: "setup:v1"));
            return (result.Outcome, result.Receipt);
        });

        await Should.ThrowAsync<IOException>(() => execution.RunIrreversibleStepAsync(stale, 1, crashingEffect));
        store.BatchFaultHook = null;

        // Advance past lease expiry and run TakeOverWithBatchRecoveryAsync.
        clock.Advance(LeaseDuration);
        DurableTaskLease replacement = (await commitStore.TakeOverWithBatchRecoveryAsync(execution, task.TaskId)).ShouldNotBeNull();
        replacement.Fence.ShouldBe(2);

        IDurableTaskEffect recoveringEffect = Substitute.For<IDurableTaskEffect>();
        recoveringEffect.LookupAsync(Arg.Any<DurableTaskEffectStep>(), Arg.Any<CancellationToken>())
            .Returns(call => commitStore.LookupStepAsync(Target, call.Arg<DurableTaskEffectStep>(), 0).ContinueWith(t => (t.Result.Outcome, t.Result.Receipt)));
        recoveringEffect.ExecuteAsync(Arg.Any<DurableTaskEffectStep>(), Arg.Any<CancellationToken>()).Returns(async call =>
        {
            DurableTaskStepCommitResult result = await commitStore.SubmitStepAsync(new DurableTaskStepCommitRequest(
                Target,
                call.Arg<DurableTaskEffectStep>(),
                replacement.Owner,
                ExpectedVersion: 0,
                Events: [new DurableTaskStepEvent("ProjectSetupUpdated", Encoding.UTF8.GetBytes("{}"), clock.GetUtcNow())],
                Receipt: "setup:v1"));
            return (result.Outcome, result.Receipt);
        });

        (await execution.RunIrreversibleStepAsync(replacement, 1, recoveringEffect)).ShouldBe("setup:v1");
        (await commitStore.ReadHeadAsync(Target)).Version.ShouldBe(1);
    }

    /// <summary>Plain IReadModelStore fallback works and detects partial step events without outcomes as Unresolved, and rejects cross-tenant targets.</summary>
    [Fact]
    public async Task PlainStoreFallbackCommitsDetectsPartialUnresolvedAndRejectsCrossTenantTarget()
    {
        var backing = new InMemoryReadModelStore();
        var plainStore = new PausingReadModelStore(backing);
        var clock = new ManualTimeProvider(StartedAt);
        var admission = new DurableTaskAdmission(plainStore, StoreName, Authority(), clock);
        var execution = new DurableTaskExecution(admission, clock, LeaseDuration, dependencyFailureBudget: 3);
        var commitStore = new DurableTaskStepCommitStore(plainStore, StoreName, admission, clock);

        CommittedDurableTaskAdmission task = (await admission.AdmitAsync(Scope with { IdempotencyKey = "plain-fallback" }, RequestHash)).Task.ShouldNotBeNull();
        DurableTaskLease lease = (await execution.TryAcquireAsync(task.TaskId)).ShouldNotBeNull();

        // Cross-tenant target rejected before store access.
        var foreignTarget = Target with { TenantId = "foreign-tenant" };
        var step1 = new DurableTaskEffectStep(task, 1, DurableTaskEffectStep.KeyFor(task.TaskId, 1), lease.Fence);
        await Should.ThrowAsync<ArgumentException>(() => commitStore.LookupStepAsync(foreignTarget, step1, expectedVersion: 0));

        // Happy commit on plain IReadModelStore (no IReadModelBatchStore).
        IDurableTaskEffect effect = Substitute.For<IDurableTaskEffect>();
        effect.LookupAsync(Arg.Any<DurableTaskEffectStep>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<(DurableTaskEffectLookup, string?)>((DurableTaskEffectLookup.Absent, null)));
        effect.ExecuteAsync(Arg.Any<DurableTaskEffectStep>(), Arg.Any<CancellationToken>()).Returns(async call =>
        {
            DurableTaskStepCommitResult result = await commitStore.SubmitStepAsync(new DurableTaskStepCommitRequest(
                Target,
                call.Arg<DurableTaskEffectStep>(),
                lease.Owner,
                ExpectedVersion: 0,
                Events: [new DurableTaskStepEvent("PlainEvent", Encoding.UTF8.GetBytes("{}"), StartedAt)],
                Receipt: "plain:v1"));
            return (result.Outcome, result.Receipt);
        });

        (await execution.RunIrreversibleStepAsync(lease, 1, effect)).ShouldBe("plain:v1");
        (await commitStore.ReadHeadAsync(Target)).Version.ShouldBe(1);

        // Seed partial crash state for step 2: event slot 2 exists for (taskId, step/2), outcome record is absent -> LookupStepAsync returns Unresolved!
        string step2Key = DurableTaskEffectStep.KeyFor(task.TaskId, 2);
        var step2 = new DurableTaskEffectStep(task, 2, step2Key, lease.Fence);
        string event1Key = backing.SnapshotRawEntries(StoreName).Keys.Single(k => k.StartsWith("durable-task-stream-event-v1-", StringComparison.Ordinal));
        string event2Key = event1Key[..^1] + "2";
        backing.SeedRaw(StoreName, event2Key, new DurableTaskStoredEvent(
            Target.TenantId, Target.Domain, Target.AggregateId, 2, 2, "PartialEvent", [], StartedAt,
            Scope.ActorId, task.TaskId, step2Key, RequestHash));

        DurableTaskStepCommitResult partial = await commitStore.LookupStepAsync(Target, step2, expectedVersion: 1);
        partial.Outcome.ShouldBe(DurableTaskEffectLookup.Unresolved);
        partial.FailureReason.ShouldBe("partial_step_event_without_outcome");
    }

    /// <summary>Retiring expired Fence 1 permanently blocks Fence 1 even before takeover advances the task ETag, while concurrent Fence 2 takeover and concurrent second-replica retire of Fence 1 succeed without conflict.</summary>
    [Fact]
    public async Task RetiredExpiredFencePermanentlyBlocksStalledFenceAndAllowsConcurrentTakeover()
    {
        var store = new InMemoryReadModelStore();
        var clock = new ManualTimeProvider(StartedAt);
        var admission = new DurableTaskAdmission(store, StoreName, Authority(), clock);
        var execution = new DurableTaskExecution(admission, clock, LeaseDuration, dependencyFailureBudget: 3);
        var commitStore = new DurableTaskStepCommitStore(store, StoreName, admission, clock);

        CommittedDurableTaskAdmission task = (await admission.AdmitAsync(Scope with { IdempotencyKey = "l1-bh-1" }, RequestHash)).Task.ShouldNotBeNull();
        DurableTaskLease fence1 = (await execution.TryAcquireAsync(task.TaskId)).ShouldNotBeNull();
        fence1.Fence.ShouldBe(1);

        // Start step 1 pending on Fence 1, then pause Fence 1 inside BatchFaultHook.BeforeDispatch (after EnsureLeaseUnexpired, before EnrollAsync).
        var stalledAtDispatch = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var releaseStalled = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        int pausedOnce = 0;
        store.BatchFaultHook = async (phase, _, _) =>
        {
            if (phase == ReadModelBatchPhase.BeforeDispatch && Interlocked.Exchange(ref pausedOnce, 1) == 0)
            {
                stalledAtDispatch.SetResult();
                await releaseStalled.Task.ConfigureAwait(false);
            }
        };

        IDurableTaskEffect stalledEffect = Substitute.For<IDurableTaskEffect>();
        stalledEffect.LookupAsync(Arg.Any<DurableTaskEffectStep>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<(DurableTaskEffectLookup, string?)>((DurableTaskEffectLookup.Absent, null)));
        stalledEffect.ExecuteAsync(Arg.Any<DurableTaskEffectStep>(), Arg.Any<CancellationToken>()).Returns(async call =>
        {
            DurableTaskStepCommitResult result = await commitStore.SubmitStepAsync(new DurableTaskStepCommitRequest(
                Target,
                call.Arg<DurableTaskEffectStep>(),
                fence1.Owner,
                ExpectedVersion: 0,
                Events: [new DurableTaskStepEvent("StaleFence1Event", Encoding.UTF8.GetBytes("{}"), StartedAt)],
                Receipt: "stale:v1"));
            return (result.Outcome, result.Receipt);
        });

        Task<string?> stalledTask = execution.RunIrreversibleStepAsync(fence1, 1, stalledEffect);
        await stalledAtDispatch.Task.WaitAsync(TimeSpan.FromSeconds(5));

        // Advance past Fence 1 expiry and retire Fence 1's recovery scope BEFORE any takeover advances the admission row ETag!
        clock.Advance(LeaseDuration);
        _ = await commitStore.RecoverExpiredBatchAsync(task.TaskId);

        // Release stalled Fence 1 while admission ETag is still unchanged: it MUST fail closed without committing!
        releaseStalled.SetResult();
        await Should.ThrowAsync<InvalidOperationException>(async () => await stalledTask);
        (await commitStore.ReadHeadAsync(Target)).Version.ShouldBe(0);
        var step1 = new DurableTaskEffectStep(task, 1, DurableTaskEffectStep.KeyFor(task.TaskId, 1), fence1.Fence);
        (await commitStore.LookupStepAsync(Target, step1, expectedVersion: 0)).Outcome.ShouldBe(DurableTaskEffectLookup.Absent);

        // Now run concurrent takeover + concurrent second-replica retire of expired Fence 1: zero recovery-scope-conflict!
        Task<DurableTaskLease?> takeoverA = commitStore.TakeOverWithBatchRecoveryAsync(execution, task.TaskId);
        Task<DurableTaskLease?> takeoverB = commitStore.TakeOverWithBatchRecoveryAsync(execution, task.TaskId);
        DurableTaskLease?[] acquired = await Task.WhenAll(takeoverA, takeoverB);
        DurableTaskLease fence2 = acquired.Single(l => l is not null).ShouldNotBeNull();
        fence2.Fence.ShouldBe(2);

        // Fence 2 commits cleanly under its independent per-fence scope.
        IDurableTaskEffect successorEffect = Substitute.For<IDurableTaskEffect>();
        successorEffect.LookupAsync(Arg.Any<DurableTaskEffectStep>(), Arg.Any<CancellationToken>())
            .Returns(call => commitStore.LookupStepAsync(Target, call.Arg<DurableTaskEffectStep>(), 0).ContinueWith(t => (t.Result.Outcome, t.Result.Receipt)));
        successorEffect.ExecuteAsync(Arg.Any<DurableTaskEffectStep>(), Arg.Any<CancellationToken>()).Returns(async call =>
        {
            DurableTaskStepCommitResult result = await commitStore.SubmitStepAsync(new DurableTaskStepCommitRequest(
                Target,
                call.Arg<DurableTaskEffectStep>(),
                fence2.Owner,
                ExpectedVersion: 0,
                Events: [new DurableTaskStepEvent("Fence2Event", Encoding.UTF8.GetBytes("{}"), clock.GetUtcNow())],
                Receipt: "fence2:v1"));
            return (result.Outcome, result.Receipt);
        });

        (await execution.RunIrreversibleStepAsync(fence2, 1, successorEffect)).ShouldBe("fence2:v1");
        (await commitStore.ReadHeadAsync(Target)).Version.ShouldBe(1);
    }

    /// <summary>An indeterminate batch whose commit marker succeeded before compaction must not return Committed while admission or head keys remain uncompacted envelopes.</summary>
    [Fact]
    public async Task SubmitStepAsync_UncompactedEnvelopeIndeterminateThrowsIOExceptionUntilRecoveryCompacts()
    {
        var store = new InMemoryReadModelStore();
        var clock = new ManualTimeProvider(StartedAt);
        var admission = new DurableTaskAdmission(store, StoreName, Authority(), clock);
        var execution = new DurableTaskExecution(admission, clock, LeaseDuration, dependencyFailureBudget: 3);
        var commitStore = new DurableTaskStepCommitStore(store, StoreName, admission, clock);

        CommittedDurableTaskAdmission task = (await admission.AdmitAsync(Scope with { IdempotencyKey = "uncompacted-indeterminate" }, RequestHash)).Task.ShouldNotBeNull();
        DurableTaskLease fence1 = (await execution.TryAcquireAsync(task.TaskId)).ShouldNotBeNull();

        // Fail during compaction and reconciliation after the commit marker has been written.
        store.BatchFaultHook = (phase, _, _) =>
        {
            if (phase is ReadModelBatchPhase.BeforeCompaction or ReadModelBatchPhase.Reconcile)
            {
                return Task.FromException(new IOException("Simulated compaction failure after commit."));
            }

            return Task.CompletedTask;
        };

        IDurableTaskEffect effect = Substitute.For<IDurableTaskEffect>();
        effect.LookupAsync(Arg.Any<DurableTaskEffectStep>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<(DurableTaskEffectLookup, string?)>((DurableTaskEffectLookup.Absent, null)));
        effect.ExecuteAsync(Arg.Any<DurableTaskEffectStep>(), Arg.Any<CancellationToken>()).Returns(async call =>
        {
            DurableTaskStepCommitResult result = await commitStore.SubmitStepAsync(new DurableTaskStepCommitRequest(
                Target,
                call.Arg<DurableTaskEffectStep>(),
                fence1.Owner,
                ExpectedVersion: 0,
                Events: [new DurableTaskStepEvent("UncompactedEvent", Encoding.UTF8.GetBytes("{}"), StartedAt)],
                Receipt: "uncompacted:v1"));
            return (result.Outcome, result.Receipt);
        });

        // Must throw IOException rather than returning Committed while admission/head keys still hold pending envelopes!
        await Should.ThrowAsync<IOException>(() => execution.RunIrreversibleStepAsync(fence1, 1, effect));
        store.BatchFaultHook = null;

        // Recovery settles & compacts the committed batch cleanly, then replacement Fence 2 checkpoints without re-executing!
        clock.Advance(LeaseDuration);
        DurableTaskLease fence2 = (await commitStore.TakeOverWithBatchRecoveryAsync(execution, task.TaskId)).ShouldNotBeNull();
        fence2.Fence.ShouldBe(2);

        IDurableTaskEffect recovering = Substitute.For<IDurableTaskEffect>();
        recovering.LookupAsync(Arg.Any<DurableTaskEffectStep>(), Arg.Any<CancellationToken>())
            .Returns(call => commitStore.LookupStepAsync(Target, call.Arg<DurableTaskEffectStep>(), 0).ContinueWith(t => (t.Result.Outcome, t.Result.Receipt)));
        (await execution.RunIrreversibleStepAsync(fence2, 1, recovering)).ShouldBe("uncompacted:v1");
        await recovering.DidNotReceive().ExecuteAsync(Arg.Any<DurableTaskEffectStep>(), Arg.Any<CancellationToken>());
        (await commitStore.ReadHeadAsync(Target)).Version.ShouldBe(1);
    }

    /// <summary>Setting RejectOnVersionMismatch to false returns Absent without poisoning OutcomeKey so dynamic-head retries commit cleanly.</summary>
    [Fact]
    public async Task SubmitStepAsync_RejectOnVersionMismatchFalseReturnsAbsentAndAllowsRetryAtNewHead()
    {
        var store = new InMemoryReadModelStore();
        var clock = new ManualTimeProvider(StartedAt);
        var admission = new DurableTaskAdmission(store, StoreName, Authority(), clock);
        var execution = new DurableTaskExecution(admission, clock, LeaseDuration, dependencyFailureBudget: 3);
        var commitStore = new DurableTaskStepCommitStore(store, StoreName, admission, clock);

        // Advance stream from v0 to v1 before step commit attempt.
        (await commitStore.AppendNonTaskEventsAsync(
            Target,
            expectedVersion: 0,
            [new DurableTaskStepEvent("ConcurrentEvent1", Encoding.UTF8.GetBytes("{}"), StartedAt)],
            actorId: "other-actor",
            correlationId: "corr-1",
            messageId: "msg-retry-1")).ShouldBe(1);

        CommittedDurableTaskAdmission task = (await admission.AdmitAsync(Scope with { IdempotencyKey = "dynamic-head-retry" }, RequestHash)).Task.ShouldNotBeNull();
        DurableTaskLease lease = (await execution.TryAcquireAsync(task.TaskId)).ShouldNotBeNull();

        DurableTaskStepCommitResult? firstAttempt = null;
        DurableTaskStepCommitResult? raceAttempt = null;
        DurableTaskStepCommitResult? finalAttempt = null;

        IDurableTaskEffect effect = Substitute.For<IDurableTaskEffect>();
        effect.LookupAsync(Arg.Any<DurableTaskEffectStep>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<(DurableTaskEffectLookup, string?)>((DurableTaskEffectLookup.Absent, null)));
        effect.ExecuteAsync(Arg.Any<DurableTaskEffectStep>(), Arg.Any<CancellationToken>()).Returns(async call =>
        {
            DurableTaskEffectStep step = call.Arg<DurableTaskEffectStep>();

            // Case 1: Pre-read head mismatch (expected 0, head is 1) -> returns Absent without persisting Rejected.
            firstAttempt = await commitStore.SubmitStepAsync(new DurableTaskStepCommitRequest(
                Target,
                step,
                lease.Owner,
                ExpectedVersion: 0,
                Events: [new DurableTaskStepEvent("ClaimReleased", Encoding.UTF8.GetBytes("{}"), StartedAt)],
                Receipt: "release:v1")
            {
                RejectOnVersionMismatch = false,
            });
            firstAttempt.Outcome.ShouldBe(DurableTaskEffectLookup.Absent);
            firstAttempt.FailureReason.ShouldBe("concurrent_version_mismatch");
            (await commitStore.LookupStepAsync(Target, step, expectedVersion: 0)).Outcome.ShouldBe(DurableTaskEffectLookup.Absent);

            // Case 2: Mid-flight concurrent write advances head from v1 to v2 right before batch dispatch!
            int injected = 0;
            store.BatchFaultHook = async (phase, _, _) =>
            {
                if (phase == ReadModelBatchPhase.BeforeDispatch && Interlocked.Exchange(ref injected, 1) == 0)
                {
                    store.BatchFaultHook = null;
                    _ = await commitStore.AppendNonTaskEventsAsync(
                        Target,
                        expectedVersion: 1,
                        [new DurableTaskStepEvent("ConcurrentEvent2", Encoding.UTF8.GetBytes("{}"), StartedAt)],
                        actorId: "other-actor",
                        correlationId: "corr-2",
                        messageId: "msg-retry-2");
                }
            };

            raceAttempt = await commitStore.SubmitStepAsync(new DurableTaskStepCommitRequest(
                Target,
                step,
                lease.Owner,
                ExpectedVersion: 1,
                Events: [new DurableTaskStepEvent("ClaimReleased", Encoding.UTF8.GetBytes("{}"), StartedAt)],
                Receipt: "release:v2")
            {
                RejectOnVersionMismatch = false,
            });
            raceAttempt.Outcome.ShouldBe(DurableTaskEffectLookup.Absent);
            raceAttempt.FailureReason.ShouldBe("concurrent_version_mismatch");
            (await commitStore.LookupStepAsync(Target, step, expectedVersion: 1)).Outcome.ShouldBe(DurableTaskEffectLookup.Absent);

            // Case 3: Retry against latest head v2 succeeds cleanly!
            finalAttempt = await commitStore.SubmitStepAsync(new DurableTaskStepCommitRequest(
                Target,
                step,
                lease.Owner,
                ExpectedVersion: 2,
                Events: [new DurableTaskStepEvent("ClaimReleased", Encoding.UTF8.GetBytes("{}"), StartedAt)],
                Receipt: "release:v3")
            {
                RejectOnVersionMismatch = false,
            });
            return (finalAttempt.Outcome, finalAttempt.Receipt);
        });

        (await execution.RunIrreversibleStepAsync(lease, 1, effect)).ShouldBe("release:v3");
        finalAttempt.ShouldNotBeNull();
        finalAttempt.Outcome.ShouldBe(DurableTaskEffectLookup.Committed);
        finalAttempt.CommittedVersion.ShouldBe(3);
        (await commitStore.ReadHeadAsync(Target)).Version.ShouldBe(3);
    }

    /// <summary>AppendNonTaskEventsAsync enrolls a deterministic messageId-derived recoverable batch that settles cleanly after a crash.</summary>
    [Fact]
    public async Task AppendNonTaskEventsAsync_EnrollsDiscoverableRecoverableBatch()
    {
        var store = new InMemoryReadModelStore();
        var clock = new ManualTimeProvider(StartedAt);
        var admission = new DurableTaskAdmission(store, StoreName, Authority(), clock);
        var commitStore = new DurableTaskStepCommitStore(store, StoreName, admission, clock);

        store.BatchFaultHook = (phase, ordinal, _) =>
        {
            if (phase == ReadModelBatchPhase.AfterInstallOperation && ordinal == 0)
            {
                return Task.FromException(new IOException("Simulated crash during non-task append."));
            }

            return Task.CompletedTask;
        };

        await Should.ThrowAsync<InvalidOperationException>(() => commitStore.AppendNonTaskEventsAsync(
            Target,
            expectedVersion: 0,
            [new DurableTaskStepEvent("NonTaskSeed", Encoding.UTF8.GetBytes("{}"), StartedAt)],
            actorId: "actor-1",
            correlationId: "corr-nontask",
            messageId: "msg-nontask-1"));

        store.BatchFaultHook = null;

        // Deterministic recovery scope for Target retires the stalled non-task batch cleanly!
        var recoveryScope = new ReadModelBatchScope(
            StoreName,
            Target.TenantId,
            Target.Domain,
            Target.AggregateId,
            "durable-task-nontask-append-v1",
            "recover");
        ReadModelPendingBatchRecoveryResult retired = await store.RetireRecoveryScopeAsync(recoveryScope);
        retired.IsResolved.ShouldBeTrue();
        retired.WasRecovered.ShouldBeTrue();
        await store.ReleaseRecoveryScopeAsync(recoveryScope);

        // Retry with a fresh messageId now appends cleanly at v0 -> v1.
        long v1 = await commitStore.AppendNonTaskEventsAsync(
            Target,
            expectedVersion: 0,
            [new DurableTaskStepEvent("NonTaskSeed", Encoding.UTF8.GetBytes("{}"), StartedAt)],
            actorId: "actor-1",
            correlationId: "corr-nontask-2",
            messageId: "msg-nontask-2");
        v1.ShouldBe(1);
    }

    private static IDurableTaskAdmissionAuthorizer Authority()
    {
        IDurableTaskAdmissionAuthorizer authorizer = Substitute.For<IDurableTaskAdmissionAuthorizer>();
        authorizer.AuthorizeAsync(Arg.Any<DurableTaskScope>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(new DurableTaskAdmissionAuthority(true, false, null));
        return authorizer;
    }
}
