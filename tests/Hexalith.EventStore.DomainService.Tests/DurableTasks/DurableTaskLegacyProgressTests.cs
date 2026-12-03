using System.Text.Json.Nodes;

using Hexalith.EventStore.DomainService.DurableTasks;
using Hexalith.EventStore.DomainService.Tests.Fixtures;
using Hexalith.EventStore.Testing.Fakes;

using NSubstitute;

using Shouldly;

namespace Hexalith.EventStore.DomainService.Tests.DurableTasks;

/// <summary>Verifies recovery of progress written before the dependency attempt count existed.</summary>
public sealed class DurableTaskLegacyProgressTests
{
    private const string Component = DurableTaskExecutionTests.Component;
    private const string LegacyWorker = "legacy-worker";
    private const int LegacyFence = 3;
    private static readonly DateTimeOffset StartedAt = new(2026, 11, 25, 12, 0, 0, TimeSpan.Zero);
    private static readonly TimeSpan Duration = TimeSpan.FromSeconds(30);

    /// <summary>A replacement worker recovers a pending step from the legacy wire shape under the current fence.</summary>
    [Fact]
    public async Task ResumesWaitingForDependencyFromJsonWithoutAttemptsAsync()
    {
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        var store = new InMemoryReadModelStore();
        var scope = new DurableTaskScope("tenant", "original-actor", "sample.provision@1", "pre-attempt-count");
        string requestHash = new('a', 64);
        const string taskId = "01HZ9K8YQ3W6V2N4R7T5P0X1AB";
        const string rowKey = "durable-task-admission-v1-58ad29701ebfd6608aa0bb79fc5d76f5a325e1495f5204e7ff419234c2405140";
        const string indexKey = "durable-task-id-v1-1bfd6e745db1061867cf2c80abc0ebb31f4c8c88c87fb7e1fa471b4aeacf699e";
        const string legacyScope = """{"tenantId":"tenant","actorId":"original-actor","operation":"sample.provision@1","idempotencyKey":"pre-attempt-count"}""";
        var task = new CommittedDurableTaskAdmission(taskId, scope, requestHash, StartedAt);
        IDurableTaskAdmissionAuthorizer authority = Substitute.For<IDurableTaskAdmissionAuthorizer>();
        authority.AuthorizeAsync(scope, requestHash, Arg.Any<CancellationToken>())
            .Returns(new DurableTaskAdmissionAuthority(true, false, null));

        // Seed the 388b0ad67 keys and wire shapes without using today's admission writer or progress serializer.
        store.SeedRaw(Component, indexKey, JsonNode.Parse($$"""{"taskId":"{{taskId}}","admissionKey":"{{rowKey}}"}""").ShouldNotBeNull());
        store.SeedRaw(Component, rowKey, JsonNode.Parse($$"""
            {
                "scope": {{legacyScope}},
                "confirmation": null,
                "task": {
                    "taskId": "{{taskId}}",
                    "scope": {{legacyScope}},
                    "requestSha256": "{{requestHash}}",
                    "admittedAt": "2026-11-25T12:00:00+00:00"
                },
                "execution": {
                    "fence": 3,
                    "owner": "legacy-worker",
                    "expiresAt": "2026-11-25T12:00:30+00:00",
                    "progress": {
                        "receipts": ["receipt-1"],
                        "effectPending": true,
                        "status": "WaitingForDependency",
                        "irreversibleStep": 1
                    }
                }
            }
            """).ShouldNotBeNull());
        byte[] legacyBytes = store.SnapshotRaw(Component, rowKey).ShouldNotBeNull();
        JsonNode.Parse(legacyBytes)!["execution"]!["progress"]!.AsObject().ContainsKey("attempts").ShouldBeFalse();
        string ownerKey = DurableTaskExecutionTests.OwnerKey(task, 2);
        (await store.TrySaveAsync(Component, ownerKey, "receipt-2", string.Empty, cancellationToken)).ShouldBeTrue();
        var ownerBefore = await store.GetAsync<string>(Component, ownerKey, cancellationToken);

        // Recreate the admission controller and worker against the same committed rows.
        var clock = new ManualTimeProvider(StartedAt);
        var restored = new DurableTaskAdmission(store, Component, authority, clock);
        var replacement = new DurableTaskExecution(restored, clock, Duration, dependencyFailureBudget: 1);
        (await restored.GetCommittedAsync(scope, requestHash, cancellationToken)).ShouldBe(task);
        DurableTaskSnapshot waiting = (await restored.GetStatusAsync(task.TaskId, cancellationToken)).ShouldNotBeNull();
        waiting.Task.ShouldBe(task);
        waiting.Progress.Status.ShouldBe(DurableTaskStatus.WaitingForDependency);
        waiting.Progress.EffectPending.ShouldBeTrue();
        waiting.Progress.Receipts.ShouldBe(["receipt-1"]);
        waiting.Progress.IrreversibleStep.ShouldBe(1);
        waiting.Progress.Attempts.ShouldBe(0);
        string stepKey = $"{task.TaskId}/step/2";
        (await restored.ResolveStepAsync(task.TaskId, stepKey, cancellationToken))
            .ShouldNotBeNull().AcceptsExecution(LegacyFence).ShouldBeTrue();
        (await replacement.TryAcquireAsync(task.TaskId, cancellationToken)).ShouldBeNull();
        store.SnapshotRaw(Component, rowKey).ShouldBe(legacyBytes);

        clock.Advance(Duration);
        DurableTaskLease current = (await replacement.TryAcquireAsync(task.TaskId, cancellationToken)).ShouldNotBeNull();
        current.Task.ShouldBe(task);
        current.Fence.ShouldBe(LegacyFence + 1);
        current.Owner.ShouldNotBe(LegacyWorker);
        DurableTaskStepBinding pending = (await restored.ResolveStepAsync(task.TaskId, stepKey, cancellationToken)).ShouldNotBeNull();
        pending.AcceptsExecution(LegacyFence).ShouldBeFalse();
        pending.AcceptsExecution(current.Fence).ShouldBeTrue();

        IDurableTaskEffect owner = Substitute.For<IDurableTaskEffect>();
        var expectedStep = new DurableTaskEffectStep(task, 2, stepKey, current.Fence);
        owner.LookupAsync(expectedStep, Arg.Any<CancellationToken>()).Returns(async call =>
        {
            CancellationToken ownerToken = call.Arg<CancellationToken>();
            DurableTaskExecutionState charged = (await store.GetAsync<DurableTaskAdmissionState>(Component, rowKey, ownerToken))
                .Value.ShouldNotBeNull().Execution.ShouldNotBeNull();
            charged.Fence.ShouldBe(current.Fence);
            charged.Progress.EffectPending.ShouldBeTrue();
            charged.Progress.Attempts.ShouldBe(1);

            string? receipt = (await store.GetAsync<string>(Component, ownerKey, ownerToken)).Value;
            return (DurableTaskEffectLookup.Committed, receipt);
        });

        byte[] beforeStale = store.SnapshotRaw(Component, rowKey).ShouldNotBeNull();
        string? beforeStaleEtag = (await store.GetAsync<DurableTaskAdmissionState>(Component, rowKey, cancellationToken)).ETag;
        await Should.ThrowAsync<InvalidOperationException>(() =>
            replacement.RunStepAsync(current with { Fence = LegacyFence }, 2, owner, cancellationToken));
        store.SnapshotRaw(Component, rowKey).ShouldBe(beforeStale);
        (await store.GetAsync<DurableTaskAdmissionState>(Component, rowKey, cancellationToken)).ETag.ShouldBe(beforeStaleEtag);
        await owner.DidNotReceive().LookupAsync(Arg.Any<DurableTaskEffectStep>(), Arg.Any<CancellationToken>());
        (await replacement.RunStepAsync(current, 2, owner, cancellationToken)).ShouldBe("receipt-2");
        await owner.Received(1).LookupAsync(expectedStep, Arg.Any<CancellationToken>());
        await owner.DidNotReceive().ExecuteAsync(Arg.Any<DurableTaskEffectStep>(), Arg.Any<CancellationToken>());
        await replacement.CompleteAsync(current, DurableTaskStatus.Succeeded, cancellationToken);

        DurableTaskAdmissionState terminal = (await store.GetAsync<DurableTaskAdmissionState>(Component, rowKey, cancellationToken))
            .Value.ShouldNotBeNull();
        terminal.Task.ShouldBe(task);
        DurableTaskExecutionState execution = terminal.Execution.ShouldNotBeNull();
        execution.Fence.ShouldBe(current.Fence);
        execution.Owner.ShouldBeNull();
        execution.ExpiresAt.ShouldBeNull();
        execution.Progress.Status.ShouldBe(DurableTaskStatus.Succeeded);
        execution.Progress.Receipts.ShouldBe(["receipt-1", "receipt-2"]);
        execution.Progress.EffectPending.ShouldBeFalse();
        execution.Progress.Attempts.ShouldBe(0);
        execution.Progress.IrreversibleStep.ShouldBe(1);
        byte[] terminalBytes = store.SnapshotRaw(Component, rowKey).ShouldNotBeNull();
        clock.Advance(Duration);
        (await replacement.TryAcquireAsync(task.TaskId, cancellationToken)).ShouldBeNull();
        store.SnapshotRaw(Component, rowKey).ShouldBe(terminalBytes);
        (await store.GetAsync<string>(Component, ownerKey, cancellationToken)).ShouldBe(ownerBefore);
    }
}
