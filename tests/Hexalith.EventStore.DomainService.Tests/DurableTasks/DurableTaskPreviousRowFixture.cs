using System.Security.Cryptography;
using System.Text.Json;

using Dapr.Client;

using Hexalith.EventStore.Client.Projections;
using Hexalith.EventStore.DomainService.DurableTasks;
using Hexalith.EventStore.DomainService.Tests.Fixtures;

using NSubstitute;
using Shouldly;

namespace Hexalith.EventStore.DomainService.Tests.DurableTasks;

/// <summary>Exercises a numbered task persisted before the attempt budget was introduced.</summary>
internal static class DurableTaskPreviousRowFixture
{
    private const string Component = DurableTaskExecutionTests.Component;
    private const string TaskId = "01M899X5KMPR6KZA85DFN63VN5";
    private const string LegacyWorker = "legacy-worker";
    private const string AdmissionKey = "durable-task-admission-v1-d2fd768fcb7e019773329712b00f42a29ec69912cefb1b4597dea2c8355c8e00";
    private const string IndexKey = "durable-task-id-v1-2ef8bf060d415362695001abe83b64e93c28c2edbf41c94bdeca32038fa16593";
    private const string OwnerKey = "owner-" + TaskId + "/step/2";
    private static readonly DateTimeOffset AdmittedAt = new(2026, 11, 25, 12, 0, 0, TimeSpan.Zero);
    private static readonly TimeSpan LeaseDuration = TimeSpan.FromSeconds(30);
    private static readonly DurableTaskScope Scope = new("g1-legacy-tenant", "original-actor", "sample.provision@1", "pre-attempt-budget");
    private static readonly string RequestHash = new('a', 64);

    // Frozen bytes serialized with Dapr.Client 1.19.1 from the actual admission and index record
    // definitions at EventStore 8e205908765dac0358c92f65058ea05b231287a0, before Attempts existed.
    // Keep these as bytes rather than generating them from the current model with a property removed.
    private static readonly byte[] PreviousAdmission = """
        {"scope":{"tenantId":"g1-legacy-tenant","actorId":"original-actor","operation":"sample.provision@1","idempotencyKey":"pre-attempt-budget"},"confirmation":null,"task":{"taskId":"01M899X5KMPR6KZA85DFN63VN5","scope":{"tenantId":"g1-legacy-tenant","actorId":"original-actor","operation":"sample.provision@1","idempotencyKey":"pre-attempt-budget"},"requestSha256":"aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa","admittedAt":"2026-11-25T12:00:00+00:00"},"execution":{"fence":1,"owner":"legacy-worker","expiresAt":"2026-11-25T12:00:30+00:00","progress":{"receipts":["receipt-1"],"effectPending":true,"status":"WaitingForDependency","irreversibleStep":2}}}
        """u8.ToArray();
    private static readonly byte[] PreviousIndex = """
        {"taskId":"01M899X5KMPR6KZA85DFN63VN5","admissionKey":"durable-task-admission-v1-d2fd768fcb7e019773329712b00f42a29ec69912cefb1b4597dea2c8355c8e00"}
        """u8.ToArray();

    /// <summary>Installs the immutable previous-candidate rows before the provider restarts.</summary>
    internal static async Task PersistAsync(DaprClient primary, DaprClient replica, ITestOutputHelper output)
    {
        CancellationToken token = TestContext.Current.CancellationToken;
        var firstWrite = new StateOptions { Concurrency = ConcurrencyMode.FirstWrite };
        (await primary.TrySaveByteStateAsync(Component, IndexKey, PreviousIndex, string.Empty, firstWrite, cancellationToken: token)).ShouldBeTrue();
        (await primary.TrySaveByteStateAsync(Component, AdmissionKey, PreviousAdmission, string.Empty, firstWrite, cancellationToken: token)).ShouldBeTrue();
        (await primary.TrySaveByteStateAsync(Component, OwnerKey, "\"receipt-2\""u8.ToArray(), string.Empty, firstWrite, cancellationToken: token)).ShouldBeTrue();
        string etag = await RequirePreviousRowAsync(replica, token);
        output.WriteLine($"g1-previous-row persisted etag={etag}, sha256={Convert.ToHexStringLower(SHA256.HashData(PreviousAdmission))}");
    }

    /// <summary>Reopens the historical row, fences the old worker and recovers the owner's durable receipt.</summary>
    internal static async Task RecoverAsync(DaprClient primary, DaprClient replica, ITestOutputHelper output)
    {
        CancellationToken token = TestContext.Current.CancellationToken;
        string originalETag = await RequirePreviousRowAsync(replica, token);
        IDurableTaskAdmissionAuthorizer authorizer = Substitute.For<IDurableTaskAdmissionAuthorizer>();
        authorizer.AuthorizeAsync(Scope, RequestHash, Arg.Any<CancellationToken>())
            .Returns(new DurableTaskAdmissionAuthority(true, false, null));
        var previousClock = new ManualTimeProvider(AdmittedAt + LeaseDuration - TimeSpan.FromTicks(1));
        var replacementClock = new ManualTimeProvider(AdmittedAt + LeaseDuration);
        var primaryStore = new DaprReadModelStore(primary);
        var replicaStore = new DaprReadModelStore(replica);
        var previousAdmission = new DurableTaskAdmission(primaryStore, Component, authorizer, previousClock);
        var replacementAdmission = new DurableTaskAdmission(replicaStore, Component, authorizer, replacementClock);
        var previousWorker = new DurableTaskExecution(previousAdmission, previousClock, LeaseDuration, dependencyFailureBudget: 1);
        var replacementWorker = new DurableTaskExecution(replacementAdmission, replacementClock, LeaseDuration, dependencyFailureBudget: 1);

        DurableTaskSnapshot old = (await previousAdmission.GetStatusAsync(TaskId, token)).ShouldNotBeNull();
        old.Task.ShouldBe(new CommittedDurableTaskAdmission(TaskId, Scope, RequestHash, AdmittedAt));
        old.Progress.Status.ShouldBe(DurableTaskStatus.WaitingForDependency);
        old.Progress.Receipts.ShouldBe(["receipt-1"]);
        old.Progress.EffectPending.ShouldBeTrue();
        old.Progress.Attempts.ShouldBe(0);
        old.Progress.IrreversibleStep.ShouldBe(2);
        (await previousWorker.TryAcquireAsync(TaskId, token)).ShouldBeNull();
        (await RequirePreviousRowAsync(primary, token)).ShouldBe(originalETag);

        ReadModelEntry<string> ownerBefore = await primaryStore.GetAsync<string>(Component, OwnerKey, token);
        ownerBefore.Value.ShouldBe("receipt-2");
        ownerBefore.ETag.ShouldNotBeNullOrWhiteSpace();
        DurableTaskLease replacement = (await replacementWorker.TryAcquireAsync(TaskId, token)).ShouldNotBeNull();
        replacement.Task.ShouldBe(old.Task);
        replacement.Owner.ShouldNotBe(LegacyWorker);
        replacement.Fence.ShouldBe(2);

        IDurableTaskEffect effect = Substitute.For<IDurableTaskEffect>();
        var step = new DurableTaskEffectStep(old.Task, 2, $"{TaskId}/step/2", replacement.Fence);
        effect.LookupAsync(step, Arg.Any<CancellationToken>()).Returns(async _ =>
        {
            DurableTaskProgress current = (await previousAdmission.GetStatusAsync(TaskId, token)).ShouldNotBeNull().Progress;
            current.Status.ShouldBe(DurableTaskStatus.Running);
            current.EffectPending.ShouldBeTrue();
            current.Attempts.ShouldBe(1);
            string receipt = (await primaryStore.GetAsync<string>(Component, OwnerKey, token)).Value.ShouldNotBeNull();
            return (DurableTaskEffectLookup.Committed, (string?)receipt);
        });
        await Should.ThrowAsync<InvalidOperationException>(() => previousWorker.RunIrreversibleStepAsync(
            new DurableTaskLease(old.Task, LegacyWorker, 1), 2, effect, token));
        await effect.DidNotReceive().LookupAsync(Arg.Any<DurableTaskEffectStep>(), Arg.Any<CancellationToken>());
        (await replacementWorker.RunIrreversibleStepAsync(replacement, 2, effect, token)).ShouldBe("receipt-2");
        (await replacementWorker.RunIrreversibleStepAsync(replacement, 2, effect, token)).ShouldBe("receipt-2");
        await effect.Received(1).LookupAsync(Arg.Any<DurableTaskEffectStep>(), Arg.Any<CancellationToken>());
        await effect.DidNotReceive().ExecuteAsync(Arg.Any<DurableTaskEffectStep>(), Arg.Any<CancellationToken>());
        await replacementWorker.CompleteAsync(replacement, DurableTaskStatus.Succeeded, token);
        replacementClock.Advance(LeaseDuration);
        (await replacementWorker.TryAcquireAsync(TaskId, token)).ShouldBeNull();

        DurableTaskSnapshot terminal = (await previousAdmission.GetStatusAsync(TaskId, token)).ShouldNotBeNull();
        terminal.Task.ShouldBe(old.Task);
        terminal.Progress.Status.ShouldBe(DurableTaskStatus.Succeeded);
        terminal.Progress.Receipts.ShouldBe(["receipt-1", "receipt-2"]);
        terminal.Progress.EffectPending.ShouldBeFalse();
        terminal.Progress.Attempts.ShouldBe(0);
        terminal.Progress.IrreversibleStep.ShouldBe(2);
        (await replicaStore.GetAsync<string>(Component, OwnerKey, token)).ShouldBe(ownerBefore);
        (ReadOnlyMemory<byte> bytes, string terminalETag) = await primary.GetByteStateAndETagAsync(Component, AdmissionKey,
            ConsistencyMode.Strong, cancellationToken: token);
        terminalETag.ShouldNotBe(originalETag);
        using JsonDocument terminalRow = JsonDocument.Parse(bytes);
        JsonElement execution = terminalRow.RootElement.GetProperty("execution");
        execution.GetProperty("fence").GetInt64().ShouldBe(2);
        execution.GetProperty("owner").ValueKind.ShouldBe(JsonValueKind.Null);
        execution.GetProperty("expiresAt").ValueKind.ShouldBe(JsonValueKind.Null);
        execution.GetProperty("progress").GetProperty("attempts").GetInt32().ShouldBe(0);
        output.WriteLine($"g1-previous-row recovered fence={replacement.Fence}, etag={terminalETag}, status={terminal.Progress.Status}");
    }

    private static async Task<string> RequirePreviousRowAsync(DaprClient client, CancellationToken token)
    {
        (ReadOnlyMemory<byte> bytes, string etag) = await client.GetByteStateAndETagAsync(Component, AdmissionKey,
            ConsistencyMode.Strong, cancellationToken: token);
        etag.ShouldNotBeNullOrWhiteSpace();
        bytes.ToArray().ShouldBe(PreviousAdmission);
        (ReadOnlyMemory<byte> index, string indexETag) = await client.GetByteStateAndETagAsync(Component, IndexKey,
            ConsistencyMode.Strong, cancellationToken: token);
        indexETag.ShouldNotBeNullOrWhiteSpace();
        index.ToArray().ShouldBe(PreviousIndex);
        return etag;
    }
}
