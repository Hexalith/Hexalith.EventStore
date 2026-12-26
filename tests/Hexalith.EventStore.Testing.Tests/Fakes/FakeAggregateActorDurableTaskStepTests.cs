using Hexalith.EventStore.Contracts.Commands;
using Hexalith.EventStore.DomainService.DurableTasks;
using Hexalith.EventStore.Server.Actors;
using Hexalith.EventStore.Testing.Fakes;

using Shouldly;

namespace Hexalith.EventStore.Testing.Tests.Fakes;

/// <summary>Verifies Durable Task step submission and lookup parity on <see cref="FakeAggregateActor"/>.</summary>
public sealed class FakeAggregateActorDurableTaskStepTests
{
    private const string TenantId = "tenant-1";
    private const string Domain = "projects";
    private const string AggregateId = "proj-001";
    private const string TaskId = "01KAZZZZZZZZZZZZZZZZZZZZZ9";
    private static readonly string RequestHash = new('a', 64);
    private static readonly string OtherHash = new('b', 64);
    private static readonly DateTimeOffset StartedAt = new(2026, 12, 1, 16, 0, 0, TimeSpan.Zero);
    private static readonly TimeSpan LeaseDuration = TimeSpan.FromSeconds(30);

    /// <summary>FakeAggregateActor supports Absent, Committed, Rejected, Unresolved, expired lease refusal and idempotent duplicate submit.</summary>
    [Fact]
    public async Task FakeAggregateActorMatchesFourStateDurableTaskStepContract()
    {
        var clock = new AdjustableTimeProvider(StartedAt);
        var fake = new FakeAggregateActor { DurableTaskTimeProvider = clock };
        string step1Key = DurableTaskEffectStep.KeyFor(TaskId, 1);
        var lookup1 = new DurableTaskStepLookupQuery(TenantId, Domain, AggregateId, TaskId, 1, step1Key, 0, RequestHash);

        (await fake.LookupDurableTaskStepAsync(lookup1)).Outcome.ShouldBe(DurableTaskEffectLookup.Absent);

        CommandEnvelope command = new(
            MessageId: "01KAZZZZZZZZZZZZZZZZZZZZ01",
            TenantId: TenantId,
            Domain: Domain,
            AggregateId: AggregateId,
            CommandType: "UpdateProjectSetup",
            Payload: [1, 2, 3],
            CorrelationId: "01KAZZZZZZZZZZZZZZZZZZZZ02",
            CausationId: null,
            UserId: "actor-1",
            Extensions: null);

        // Expired lease throws without recording Rejected.
        var expired = new DurableTaskStepSubmissionRequest(command, TaskId, 1, step1Key, 1, StartedAt, 0, RequestHash);
        await Should.ThrowAsync<InvalidOperationException>(() => fake.SubmitDurableTaskStepAsync(expired));
        (await fake.LookupDurableTaskStepAsync(lookup1)).Outcome.ShouldBe(DurableTaskEffectLookup.Absent);
        (await fake.GetCurrentSequenceAsync()).ShouldBe(0);

        // Active lease commits cleanly.
        var active = expired with { Fence = 2, LeaseExpiresAt = StartedAt + LeaseDuration };
        DurableTaskStepActorOutcome committed = await fake.SubmitDurableTaskStepAsync(active);
        committed.Outcome.ShouldBe(DurableTaskEffectLookup.Committed);
        committed.CommittedVersion.ShouldBe(1);
        committed.EventCount.ShouldBe(1);
        committed.Receipt.ShouldBe("step-committed:v1");
        (await fake.GetCurrentSequenceAsync()).ShouldBe(1);
        (await fake.LookupDurableTaskStepAsync(lookup1)).ShouldBe(committed);

        // Idempotent duplicate returns original Committed outcome without adding another event.
        (await fake.SubmitDurableTaskStepAsync(active)).ShouldBe(committed);
        (await fake.GetCurrentSequenceAsync()).ShouldBe(1);

        // Mismatched lookup returns Unresolved.
        (await fake.LookupDurableTaskStepAsync(lookup1 with { RequestSha256 = OtherHash })).Outcome.ShouldBe(DurableTaskEffectLookup.Unresolved);
        (await fake.LookupDurableTaskStepAsync(lookup1 with { ExpectedVersion = 1 })).Outcome.ShouldBe(DurableTaskEffectLookup.Unresolved);

        // Expected-version mismatch on step 2 persists Rejected with zero new events.
        string step2Key = DurableTaskEffectStep.KeyFor(TaskId, 2);
        DurableTaskStepActorOutcome mismatch = await fake.SubmitDurableTaskStepAsync(new DurableTaskStepSubmissionRequest(
            command, TaskId, 2, step2Key, 2, StartedAt + LeaseDuration, ExpectedVersion: 0, RequestHash));
        mismatch.Outcome.ShouldBe(DurableTaskEffectLookup.Rejected);
        mismatch.FailureReason.ShouldBe("expected_version_mismatch");
        (await fake.GetCurrentSequenceAsync()).ShouldBe(1);
        (await fake.LookupDurableTaskStepAsync(new DurableTaskStepLookupQuery(
            TenantId, Domain, AggregateId, TaskId, 2, step2Key, 0, RequestHash))).ShouldBe(mismatch);

        // ConfiguredResult Accepted=false persists Rejected with zero events.
        fake.ConfiguredResult = new CommandProcessingResult(Accepted: false, ErrorMessage: "domain_denied");
        string step3Key = DurableTaskEffectStep.KeyFor(TaskId, 3);
        DurableTaskStepActorOutcome rejected = await fake.SubmitDurableTaskStepAsync(new DurableTaskStepSubmissionRequest(
            command, TaskId, 3, step3Key, 2, StartedAt + LeaseDuration, ExpectedVersion: 1, RequestHash));
        rejected.Outcome.ShouldBe(DurableTaskEffectLookup.Rejected);
        rejected.FailureReason.ShouldBe("domain_denied");
        (await fake.GetCurrentSequenceAsync()).ShouldBe(1);
        fake.ReceivedDurableTaskStepSubmissions.Count.ShouldBe(5);
    }
}
