using System.Text.Json;

using Hexalith.EventStore.Client.Reminders;
using Hexalith.EventStore.Contracts.Effects;
using Hexalith.EventStore.Contracts.Reminders;
using Hexalith.EventStore.DomainService.Tests.Fixtures;

using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

using Shouldly;

namespace Hexalith.EventStore.DomainService.Tests;

/// <summary>
/// Register/reschedule, callback-replay, and restore/HA rows of the Story 4.11 matrix, asserted against the
/// persisted fake-store state rather than call counts alone.
/// </summary>
public sealed class ReminderCoordinatorTests
{
    /// <summary>Produced invalid-message evidence retains its identity and reason after every reload.</summary>
    [Fact]
    public async Task InvalidSourceMessageQuarantineIsStableAcrossConvergenceAndRestart()
    {
        var harness = new ReminderTestHarness();
        var target = ReminderTestHarness.Target("invalid-message");
        harness.Source.Set(target, ReminderTestHarness.Intent(target, harness.Time.Now.AddHours(1)) with { SourceMessageId = " " });
        await harness.CreateRegistrar().ConvergeAsync(target);
        var original = harness.ItemState(ReminderTestHarness.ActorId(target))!.Quarantine.ShouldHaveSingleItem();
        original.ReasonCode.ShouldBe("source-message-invalid");
        for (int attempt = 0; attempt < 3; attempt++)
        {
            harness.Time.Advance(TimeSpan.FromMinutes(1));
            await harness.CreateRegistrar(new ReminderRuntimeStatus()).ConvergeAsync(target);
            harness.ItemState(ReminderTestHarness.ActorId(target))!.Quarantine.ShouldHaveSingleItem().ShouldBe(original);
        }
    }

    /// <summary>Restored entries obey the fresh optional-message rule before any callback or rescheduling can use them.</summary>
    [Theory]
    [InlineData(null, false)]
    [InlineData("committed-message", false)]
    [InlineData("", true)]
    [InlineData(" ", true)]
    [InlineData("\t", true)]
    public async Task PersistedSourceMessageValidationSurvivesReconstruction(string? sourceMessage, bool invalid)
    {
        var harness = new ReminderTestHarness();
        var target = ReminderTestHarness.Target("stored-message");
        string actor = ReminderTestHarness.ActorId(target);
        var intent = ReminderTestHarness.Intent(target, harness.Time.Now.AddHours(1));
        harness.Source.Set(target, intent);
        await harness.CreateRegistrar().ConvergeAsync(target);
        var original = harness.ItemState(actor)!;
        harness.SeedItemState(actor, original with { Entries = [original.Entries.Single() with { SourceMessageId = sourceMessage }] });
        harness.Source.Set(target, intent with { SourceMessageId = invalid ? null : sourceMessage });
        await harness.CreateRegistrar(new ReminderRuntimeStatus()).ConvergeAsync(target);
        var restored = harness.ItemState(actor)!;
        if (invalid)
        {
            var evidence = restored.Quarantine.ShouldHaveSingleItem();
            evidence.ReasonCode.ShouldBe("stored-entry-invalid");
            harness.Disposition(actor, evidence.EvidenceDigest)!.Disposition.ShouldBe(ReminderDisposition.Quarantined);
            await harness.CreateRegistrar(new ReminderRuntimeStatus()).ConvergeAsync(target);
            harness.ItemState(actor)!.Quarantine.ShouldHaveSingleItem().ShouldBe(evidence);
        }
        else
        {
            restored.Quarantine.ShouldBeEmpty();
            restored.Entries.ShouldHaveSingleItem().SourceMessageId.ShouldBe(sourceMessage);
        }
        harness.Submitter.Calls.ShouldBeEmpty();
    }

    private static readonly ReminderTarget Item = ReminderTestHarness.Target("item-1");

    /// <summary>Slow submission, audit, and cancellation failures start backoff when the failure is settled.</summary>
    [Theory]
    [InlineData(false, "submission")]
    [InlineData(true, "submission")]
    [InlineData(false, "audit")]
    [InlineData(true, "audit")]
    [InlineData(false, "cancellation")]
    [InlineData(true, "cancellation")]
    public async Task SlowFailureStartsBackoffAtSettlement(bool callback, string failure)
    {
        var harness = new ReminderTestHarness();
        string actorId = ReminderTestHarness.ActorId(Item);
        ReminderIntent intent = ReminderTestHarness.Intent(Item, harness.Time.Now.AddHours(1));
        string name = ReminderTestHarness.Name(intent);
        harness.Source.Set(Item, intent);
        _ = await harness.CreateRegistrar().ConvergeAsync(Item);
        harness.Time.Advance(TimeSpan.FromHours(1));
        FakeReminderScheduler scheduler = harness.SchedulerFor(actorId);
        if (failure == "submission")
        {
            harness.Submitter.FailuresRemaining = 1;
            harness.Submitter.OnSubmit = () => harness.Time.Advance(TimeSpan.FromSeconds(40));
        }
        else if (failure == "audit")
        {
            harness.CoordinatorStore.FailDispositionWrites = true;
            harness.CoordinatorStore.BeforeSave = _ => harness.Time.Advance(TimeSpan.FromSeconds(40));
        }
        else
        {
            scheduler.CancelFailure = new InvalidOperationException("Synthetic slow cancellation failure.");
            scheduler.OnCancel = () => harness.Time.Advance(TimeSpan.FromSeconds(40));
        }

        if (callback)
        {
            (await harness.FireAsync(actorId, name)).ShouldBe(ReminderDisposition.Retrying);
        }
        else
        {
            (await harness.CreateRegistrar().ConvergeAsync(Item)).Unresolved.ShouldBe(1);
        }

        ReminderEntry retained = harness.ItemState(actorId).ShouldNotBeNull().Entries.ShouldHaveSingleItem();
        retained.Status.ShouldBe(ReminderEntryStatus.Retrying);
        retained.UpdatedAt.ShouldBe(harness.Time.Now);
        scheduler.Armed[name].DueTime.ShouldBe(harness.Options.RetryInitialDelay);
        harness.Candidates().ShouldHaveSingleItem();
        harness.Submitter.OnSubmit = null;
        harness.CoordinatorStore.BeforeSave = null;
        harness.CoordinatorStore.FailDispositionWrites = false;
        scheduler.OnCancel = null;
        scheduler.CancelFailure = null;

        (await harness.CreateRegistrar().ConvergeAsync(Item)).Submitted.ShouldBe(0);
        (await harness.FireAsync(actorId, name)).ShouldBe(ReminderDisposition.Retrying);
        harness.Submitter.Calls.ShouldHaveSingleItem();
        harness.Time.Advance(harness.Options.RetryInitialDelay);
        (await harness.FireAsync(actorId, name)).ShouldBe(ReminderDisposition.Submitted);
        harness.Submitter.Calls.Count.ShouldBe(2);
        harness.Submitter.Receipts.ShouldHaveSingleItem();
        harness.ItemState(actorId).ShouldBeNull();
    }

    /// <summary>A lost future reminder is armed from the clock after lookup, including a crossed deadline.</summary>
    [Theory]
    [InlineData(30, 90)]
    [InlineData(180, 0)]
    public async Task SlowFutureLookupUsesRemainingDelay(int lookupSeconds, int expectedSeconds)
    {
        var harness = new ReminderTestHarness();
        string actorId = ReminderTestHarness.ActorId(Item);
        ReminderIntent intent = ReminderTestHarness.Intent(Item, harness.Time.Now.AddMinutes(2));
        string name = ReminderTestHarness.Name(intent);
        harness.Source.Set(Item, intent);
        _ = await harness.CreateRegistrar().ConvergeAsync(Item);
        FakeReminderScheduler scheduler = harness.SchedulerFor(actorId);
        scheduler.Lose(name);
        scheduler.OnLookup = () => harness.Time.Advance(TimeSpan.FromSeconds(lookupSeconds));

        ReminderConvergenceResult result = await harness.CreateRegistrar().ConvergeAsync(Item);

        result.Armed.ShouldBe(1);
        result.Submitted.ShouldBe(0);
        scheduler.Armed[name].DueTime.ShouldBe(TimeSpan.FromSeconds(expectedSeconds));
        harness.ItemState(actorId).ShouldNotBeNull().Entries.ShouldHaveSingleItem().Status.ShouldBe(ReminderEntryStatus.Armed);
        harness.Candidates().ShouldHaveSingleItem();
        harness.Submitter.Calls.ShouldBeEmpty();
    }

    /// <summary>Repairing a lost backoff reminder accounts for lookup latency and clamps an elapsed delay to zero.</summary>
    [Theory]
    [InlineData(10, 10)]
    [InlineData(30, 0)]
    public async Task SlowRetryLookupUsesRemainingDelay(int lookupSeconds, int expectedSeconds)
    {
        var harness = new ReminderTestHarness();
        string actorId = ReminderTestHarness.ActorId(Item);
        ReminderIntent intent = ReminderTestHarness.Intent(Item, harness.Time.Now);
        string name = ReminderTestHarness.Name(intent);
        harness.Source.Set(Item, intent);
        harness.Submitter.FailuresRemaining = 1;
        _ = await harness.CreateRegistrar().ConvergeAsync(Item);
        ReminderEntry retained = harness.ItemState(actorId).ShouldNotBeNull().Entries.ShouldHaveSingleItem();
        harness.Time.Advance(TimeSpan.FromSeconds(10));
        FakeReminderScheduler scheduler = harness.SchedulerFor(actorId);
        scheduler.Lose(name);
        scheduler.OnLookup = () => harness.Time.Advance(TimeSpan.FromSeconds(lookupSeconds));

        ReminderConvergenceResult result = await harness.CreateRegistrar().ConvergeAsync(Item);

        result.Armed.ShouldBe(1);
        result.Submitted.ShouldBe(0);
        scheduler.Armed[name].DueTime.ShouldBe(TimeSpan.FromSeconds(expectedSeconds));
        harness.ItemState(actorId).ShouldNotBeNull().Entries.ShouldHaveSingleItem().ShouldBe(retained);
        harness.Candidates().ShouldHaveSingleItem();
        harness.Submitter.Calls.ShouldHaveSingleItem();
    }

    /// <summary>A non-canonical domain is rejected before reading or mutating any durable state.</summary>
    [Fact]
    public async Task NonCanonicalTargetDomainIsRejected()
    {
        var harness = new ReminderTestHarness();
        string actorId = ReminderTestHarness.ActorId(Item);
        ReminderTarget nonCanonical = Item with { Domain = "Widget" };
        harness.Source.Set(nonCanonical, ReminderTestHarness.Intent(nonCanonical, harness.Time.Now));

        _ = await Should.ThrowAsync<ArgumentException>(() => harness.CreateCoordinator().ConvergeAsync(
            actorId, nonCanonical, harness.SchedulerFor(actorId), CancellationToken.None));

        harness.CoordinatorStore.Reads.ShouldBe(0);
        harness.Store.Count.ShouldBe(0);
        harness.Source.Reads.ShouldBe(0);
        harness.Candidates().ShouldBeEmpty();
        harness.SchedulerFor(actorId).ArmCalls.ShouldBe(0);
        harness.Submitter.Calls.ShouldBeEmpty();
    }

    /// <summary>Convergence refuses a missing purpose before delegation or submission and retains an audited retry.</summary>
    [Fact]
    public async Task UnconfiguredPurposeOnConvergenceIsDeniedAndRetained()
    {
        var harness = new ReminderTestHarness();
        string actorId = ReminderTestHarness.ActorId(Item);
        ReminderIntent intent = ReminderTestHarness.Intent(Item, harness.Time.Now);
        string name = ReminderTestHarness.Name(intent);
        harness.Source.Set(Item, intent);
        harness.Options.Purposes.Clear();

        ReminderConvergenceResult result = await harness.CreateRegistrar().ConvergeAsync(Item);

        result.Submitted.ShouldBe(0);
        result.Unresolved.ShouldBe(1);
        harness.Tokens.Requests.ShouldBeEmpty();
        harness.Submitter.Calls.ShouldBeEmpty();
        ReminderEntry retained = harness.ItemState(actorId).ShouldNotBeNull().Entries.ShouldHaveSingleItem();
        retained.Status.ShouldBe(ReminderEntryStatus.Retrying);
        retained.LastReasonCode.ShouldBe("purpose-unconfigured");
        retained.Attempts.ShouldBe(1);
        ReminderDispositionRecord audit = harness.Disposition(actorId, name).ShouldNotBeNull();
        audit.Disposition.ShouldBe(ReminderDisposition.Denied);
        audit.ReasonCode.ShouldBe("purpose-unconfigured");
        harness.Candidates().ShouldHaveSingleItem().ActorId.ShouldBe(actorId);
        harness.SchedulerFor(actorId).Armed.ShouldContainKey(name);
    }

    /// <summary>A foreign write after an accepted CAS cannot be adopted and overwritten by this turn.</summary>
    [Fact]
    public async Task ForeignWriteAfterSaveFailsClosed()
    {
        var harness = new ReminderTestHarness();
        string actorId = ReminderTestHarness.ActorId(Item);
        string key = ReminderStateKeys.Item(harness.Options.ActorTypeName, actorId);
        harness.Source.Set(Item, ReminderTestHarness.Intent(Item, harness.Time.Now.AddHours(2)));
        ReminderItemState? winner = null;
        harness.CoordinatorStore.AfterTrySave = savedKey =>
        {
            if (savedKey == key && winner is null)
            {
                winner = harness.ItemState(actorId).ShouldNotBeNull() with { Version = 42 };
                harness.SeedItemState(actorId, winner);
            }
        };

        ReminderConvergenceResult result = await harness.CreateRegistrar().ConvergeAsync(Item);

        result.Armed.ShouldBe(0);
        result.Submitted.ShouldBe(0);
        result.Unresolved.ShouldBe(1);
        JsonSerializer.Serialize(harness.ItemState(actorId)).ShouldBe(JsonSerializer.Serialize(winner.ShouldNotBeNull()));
        harness.Candidates().ShouldHaveSingleItem().ActorId.ShouldBe(actorId);
        harness.SchedulerFor(actorId).Armed.ShouldBeEmpty();
        harness.Submitter.Calls.ShouldBeEmpty();
        harness.Status.Snapshot().Unresolved.ShouldBe(1);
    }

    /// <summary>A mismatched actor and target are rejected before any read, state write, indexing, or scheduling.</summary>
    [Fact]
    public async Task ConvergeRejectsTargetThatDoesNotDeriveActor()
    {
        var harness = new ReminderTestHarness();
        string actorId = ReminderTestHarness.ActorId(Item);
        ReminderTarget other = ReminderTestHarness.Target("item-2");
        string otherActorId = ReminderTestHarness.ActorId(other);
        harness.Source.Set(other, ReminderTestHarness.Intent(other, harness.Time.Now.AddHours(1)));

        _ = await Should.ThrowAsync<ArgumentException>(() => harness.CreateCoordinator().ConvergeAsync(
            actorId, other, harness.SchedulerFor(actorId), CancellationToken.None));

        harness.ItemState(actorId).ShouldBeNull();
        harness.ItemState(otherActorId).ShouldBeNull();
        harness.Store.Count.ShouldBe(0);
        harness.Tenants().ShouldBeEmpty();
        harness.Candidates().ShouldBeEmpty();
        harness.SchedulerFor(actorId).ArmCalls.ShouldBe(0);
        harness.SchedulerFor(otherActorId).ArmCalls.ShouldBe(0);
        harness.Source.Reads.ShouldBe(0);
        harness.Submitter.Calls.ShouldBeEmpty();
    }

    /// <summary>A registration persists the witness and the index before the scheduler sees the reminder.</summary>
    [Fact]
    public async Task RegistrationPersistsWitnessAndIndexBeforeArming()
    {
        var harness = new ReminderTestHarness();
        string actorId = ReminderTestHarness.ActorId(Item);
        ReminderIntent intent = ReminderTestHarness.Intent(Item, harness.Time.Now.AddHours(2));
        harness.Source.Set(Item, intent);
        bool indexedBeforeArm = false;
        harness.SchedulerFor(actorId).OnArm = _ =>
            indexedBeforeArm = harness.Candidates().Any(c => c.ActorId == actorId) && harness.ItemState(actorId) is not null;

        ReminderConvergenceResult result = await harness.CreateRegistrar().ConvergeAsync(Item);

        result.ShouldBe(new ReminderConvergenceResult(1, 0, 0, 0, 0));
        indexedBeforeArm.ShouldBeTrue();
        harness.Tenants().ShouldBe([ReminderTestHarness.Tenant]);
        harness.Candidates().ShouldBe([new ReminderCandidate(Item.Domain, Item.Aggregate, actorId)]);
        ReminderItemState state = harness.ItemState(actorId).ShouldNotBeNull();
        ReminderEntry entry = state.Entries.ShouldHaveSingleItem();
        entry.ReminderName.ShouldBe(ReminderTestHarness.Name(intent));
        entry.Status.ShouldBe(ReminderEntryStatus.Armed);
        entry.SourceSequence.ShouldBe(3);
        harness.SchedulerFor(actorId).Armed[entry.ReminderName].ShouldBe((TimeSpan.FromHours(2), harness.Options.RetryMaxDelay));
        harness.Disposition(actorId, entry.ReminderName).ShouldNotBeNull().Disposition.ShouldBe(ReminderDisposition.Registered);

        // The witness is identifiers plus a digest: the domain payload never leaves the stream.
        string persisted = JsonSerializer.Serialize(state);
        persisted.ShouldNotContain(Convert.ToBase64String(intent.Payload));
        entry.PayloadDigest.Length.ShouldBe(52);
    }

    /// <summary>Aggregates differing only by case retain separate indexed state and independently armed reminders.</summary>
    [Fact]
    public async Task CaseDistinctAggregatesArmIndependently()
    {
        var harness = new ReminderTestHarness();
        ReminderTarget upperCase = ReminderTestHarness.Target("Item-1");
        ReminderIntent lowerIntent = ReminderTestHarness.Intent(Item, harness.Time.Now.AddHours(2));
        ReminderIntent upperIntent = ReminderTestHarness.Intent(upperCase, harness.Time.Now.AddHours(2));
        harness.Source.Set(Item, lowerIntent);
        harness.Source.Set(upperCase, upperIntent);
        ReminderRegistrar registrar = harness.CreateRegistrar();

        ReminderConvergenceResult lowerResult = await registrar.ConvergeAsync(Item);
        ReminderConvergenceResult upperResult = await registrar.ConvergeAsync(upperCase);

        lowerResult.ShouldBe(new ReminderConvergenceResult(1, 0, 0, 0, 0));
        upperResult.ShouldBe(new ReminderConvergenceResult(1, 0, 0, 0, 0));
        string lowerActorId = ReminderTestHarness.ActorId(Item);
        string upperActorId = ReminderTestHarness.ActorId(upperCase);
        lowerActorId.ShouldNotBe(upperActorId);
        ReminderItemState lowerState = harness.ItemState(lowerActorId).ShouldNotBeNull();
        ReminderItemState upperState = harness.ItemState(upperActorId).ShouldNotBeNull();
        lowerState.Aggregate.ShouldBe(Item.Aggregate);
        upperState.Aggregate.ShouldBe(upperCase.Aggregate);
        lowerState.Quarantine.ShouldBeEmpty();
        upperState.Quarantine.ShouldBeEmpty();
        ReminderEntry lowerEntry = lowerState.Entries.ShouldHaveSingleItem();
        ReminderEntry upperEntry = upperState.Entries.ShouldHaveSingleItem();
        lowerEntry.Status.ShouldBe(ReminderEntryStatus.Armed);
        upperEntry.Status.ShouldBe(ReminderEntryStatus.Armed);
        lowerEntry.ReminderName.ShouldBe(ReminderTestHarness.Name(lowerIntent));
        upperEntry.ReminderName.ShouldBe(ReminderTestHarness.Name(upperIntent));
        lowerEntry.ReminderName.ShouldNotBe(upperEntry.ReminderName);
        harness.SchedulerFor(lowerActorId).Armed.Keys.ShouldBe([lowerEntry.ReminderName]);
        harness.SchedulerFor(upperActorId).Armed.Keys.ShouldBe([upperEntry.ReminderName]);
        harness.Candidates().ShouldBe(
            [new ReminderCandidate(Item.Domain, Item.Aggregate, lowerActorId),
                new ReminderCandidate(upperCase.Domain, upperCase.Aggregate, upperActorId)],
            ignoreOrder: true);
        harness.Submitter.Calls.ShouldBeEmpty();
    }

    /// <summary>Duplicate intents and repeated registration keep one witness, one reminder, and one candidate.</summary>
    [Fact]
    public async Task DuplicateRegistrationKeepsOneReminder()
    {
        var harness = new ReminderTestHarness();
        string actorId = ReminderTestHarness.ActorId(Item);
        ReminderIntent intent = ReminderTestHarness.Intent(Item, harness.Time.Now.AddHours(2));
        harness.Source.Set(Item, intent, intent);
        ReminderRegistrar registrar = harness.CreateRegistrar();

        _ = await registrar.ConvergeAsync(Item);
        long version = harness.ItemState(actorId).ShouldNotBeNull().Version;
        ReminderConvergenceResult second = await registrar.ConvergeAsync(Item);

        second.Unresolved.ShouldBe(0);
        ReminderItemState state = harness.ItemState(actorId).ShouldNotBeNull();
        state.Entries.ShouldHaveSingleItem();
        state.Version.ShouldBe(version);
        harness.SchedulerFor(actorId).Armed.Count.ShouldBe(1);
        harness.Candidates().Count.ShouldBe(1);
    }

    /// <summary>A new schedule witness replaces the obsolete one, whose reminder is cancelled and audited.</summary>
    [Fact]
    public async Task RescheduleCancelsObsoleteWitness()
    {
        var harness = new ReminderTestHarness();
        string actorId = ReminderTestHarness.ActorId(Item);
        ReminderIntent first = ReminderTestHarness.Intent(Item, harness.Time.Now.AddHours(2), revision: 1);
        ReminderIntent rescheduled = ReminderTestHarness.Intent(Item, harness.Time.Now.AddHours(5), revision: 2, sequence: 4);
        harness.Source.Set(Item, first);
        _ = await harness.CreateRegistrar().ConvergeAsync(Item);

        harness.Source.Set(Item, rescheduled);
        ReminderConvergenceResult result = await harness.CreateRegistrar().ConvergeAsync(Item);

        result.ShouldBe(new ReminderConvergenceResult(1, 0, 1, 0, 0));
        harness.ItemState(actorId).ShouldNotBeNull().Entries.ShouldHaveSingleItem().ReminderName.ShouldBe(ReminderTestHarness.Name(rescheduled));
        FakeReminderScheduler scheduler = harness.SchedulerFor(actorId);
        scheduler.Armed.Keys.ShouldBe([ReminderTestHarness.Name(rescheduled)]);
        scheduler.Cancelled.ShouldContain(ReminderTestHarness.Name(first));
        harness.Disposition(actorId, ReminderTestHarness.Name(first)).ShouldNotBeNull().Disposition.ShouldBe(ReminderDisposition.Cancelled);
    }

    /// <summary>An obsolete witness stays durable and scheduled until its cancellation audit can be written.</summary>
    [Fact]
    public async Task ObsoleteWitnessIsRetainedWhenAuditFails()
    {
        var harness = new ReminderTestHarness();
        string actorId = ReminderTestHarness.ActorId(Item);
        ReminderIntent intent = ReminderTestHarness.Intent(Item, harness.Time.Now.AddHours(2));
        string name = ReminderTestHarness.Name(intent);
        harness.Source.Set(Item, intent);
        _ = await harness.CreateRegistrar().ConvergeAsync(Item);
        harness.Source.Set(Item);
        harness.CoordinatorStore.FailDispositionWrites = true;

        ReminderConvergenceResult retained = await harness.CreateRegistrar().ConvergeAsync(Item);

        retained.Cancelled.ShouldBe(0);
        retained.Unresolved.ShouldBe(1);
        ReminderEntry entry = harness.ItemState(actorId).ShouldNotBeNull().Entries.ShouldHaveSingleItem();
        entry.ReminderName.ShouldBe(name);
        entry.LastReasonCode.ShouldBe("audit-unavailable");
        harness.SchedulerFor(actorId).Armed.ShouldContainKey(name);
        harness.SchedulerFor(actorId).Cancelled.ShouldBeEmpty();
        harness.Candidates().ShouldHaveSingleItem();

        harness.CoordinatorStore.FailDispositionWrites = false;
        ReminderConvergenceResult released = await harness.CreateRegistrar().ConvergeAsync(Item);

        released.Cancelled.ShouldBe(1);
        harness.ItemState(actorId).ShouldBeNull();
        harness.SchedulerFor(actorId).Armed.ShouldBeEmpty();
        harness.Candidates().ShouldBeEmpty();
    }

    /// <summary>An obsolete witness stays durable while Scheduler cancellation is unavailable.</summary>
    [Fact]
    public async Task ObsoleteWitnessIsRetainedWhenCancellationFails()
    {
        var harness = new ReminderTestHarness();
        string actorId = ReminderTestHarness.ActorId(Item);
        ReminderIntent intent = ReminderTestHarness.Intent(Item, harness.Time.Now.AddHours(2));
        string name = ReminderTestHarness.Name(intent);
        harness.Source.Set(Item, intent);
        _ = await harness.CreateRegistrar().ConvergeAsync(Item);
        harness.Source.Set(Item);
        harness.SchedulerFor(actorId).CancelFailure = new InvalidOperationException("Synthetic Scheduler outage.");

        ReminderConvergenceResult retained = await harness.CreateRegistrar().ConvergeAsync(Item);

        retained.Cancelled.ShouldBe(0);
        ReminderEntry entry = harness.ItemState(actorId).ShouldNotBeNull().Entries.ShouldHaveSingleItem();
        entry.LastReasonCode.ShouldBe("cancel-failed");
        harness.Candidates().ShouldHaveSingleItem();

        harness.SchedulerFor(actorId).CancelFailure = null;
        ReminderConvergenceResult released = await harness.CreateRegistrar().ConvergeAsync(Item);

        released.Cancelled.ShouldBe(1);
        harness.ItemState(actorId).ShouldBeNull();
        harness.Candidates().ShouldBeEmpty();
    }

    /// <summary>A failed obsolete cancellation keeps successive witnesses of one logical submission until retirement succeeds.</summary>
    [Fact]
    public async Task RescheduleWithSameSourceCoordinatesRecoversCancellationFailure()
    {
        var harness = new ReminderTestHarness();
        string actorId = ReminderTestHarness.ActorId(Item);
        ReminderIntent stale = ReminderTestHarness.Intent(Item, harness.Time.Now.AddHours(1), revision: 1, sequence: 3);
        ReminderIntent current = ReminderTestHarness.Intent(Item, harness.Time.Now.AddHours(8), revision: 2, sequence: 3);
        string staleName = ReminderTestHarness.Name(stale);
        string currentName = ReminderTestHarness.Name(current);
        harness.Source.Set(Item, stale);
        _ = await harness.CreateRegistrar().ConvergeAsync(Item);
        harness.Source.Set(Item, current);
        FakeReminderScheduler scheduler = harness.SchedulerFor(actorId);
        scheduler.CancelFailure = new InvalidOperationException("Synthetic Scheduler outage.");

        ReminderConvergenceResult retained = await harness.CreateRegistrar().ConvergeAsync(Item);

        retained.Unresolved.ShouldBe(1);
        ReminderItemState state = harness.ItemState(actorId).ShouldNotBeNull();
        state.Entries.Count.ShouldBe(2);
        state.Quarantine.ShouldBeEmpty();
        scheduler.Armed.Keys.Order().ShouldBe(new[] { staleName, currentName }.Order());
        harness.Submitter.Calls.ShouldBeEmpty();

        scheduler.CancelFailure = null;
        ReminderConvergenceResult recovered = await harness.CreateRegistrar().ConvergeAsync(Item);

        recovered.Cancelled.ShouldBe(1);
        ReminderItemState replacement = harness.ItemState(actorId).ShouldNotBeNull();
        replacement.Entries.ShouldHaveSingleItem().ReminderName.ShouldBe(currentName);
        replacement.Quarantine.ShouldBeEmpty();
        scheduler.Cancelled.ShouldContain(staleName);
        scheduler.Armed.Keys.ShouldBe([currentName]);

        harness.Time.Advance(TimeSpan.FromHours(8));
        (await harness.FireAsync(actorId, currentName)).ShouldBe(ReminderDisposition.Submitted);
        harness.Submitter.Calls.ShouldHaveSingleItem();
        harness.Submitter.Receipts.ShouldHaveSingleItem();
        harness.ItemState(actorId).ShouldBeNull();
        harness.Status.Snapshot().Quarantined.ShouldBe(0);
    }

    /// <summary>A failed obsolete audit keeps successive witnesses of one logical submission without quarantining the replacement.</summary>
    /// <param name="advanceRevision">Whether the reschedule also advances the schedule revision or changes only the due instant.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task RescheduleWithSameSourceCoordinatesRecoversAuditFailure(bool advanceRevision)
    {
        var harness = new ReminderTestHarness();
        string actorId = ReminderTestHarness.ActorId(Item);
        ReminderIntent stale = ReminderTestHarness.Intent(Item, harness.Time.Now.AddHours(1), revision: 1, sequence: 3);
        ReminderIntent current = ReminderTestHarness.Intent(Item, harness.Time.Now.AddHours(8), revision: advanceRevision ? 2 : 1, sequence: 3);
        string staleName = ReminderTestHarness.Name(stale);
        string currentName = ReminderTestHarness.Name(current);
        currentName.ShouldNotBe(staleName);
        harness.Source.Set(Item, stale);
        _ = await harness.CreateRegistrar().ConvergeAsync(Item);
        harness.Source.Set(Item, current);
        harness.CoordinatorStore.FailDispositionWrites = true;

        ReminderConvergenceResult retained = await harness.CreateRegistrar().ConvergeAsync(Item);

        retained.Cancelled.ShouldBe(0);
        retained.Quarantined.ShouldBe(0);
        retained.Unresolved.ShouldBe(2);
        ReminderItemState state = harness.ItemState(actorId).ShouldNotBeNull();
        state.Entries.Count.ShouldBe(2);
        state.Quarantine.ShouldBeEmpty();
        ReminderEntry retainedStale = state.Entries.Single(entry => entry.ReminderName == staleName);
        retainedStale.Status.ShouldBe(ReminderEntryStatus.Retrying);
        retainedStale.LastReasonCode.ShouldBe("audit-unavailable");
        ReminderEntry retainedCurrent = state.Entries.Single(entry => entry.ReminderName == currentName);
        retainedCurrent.Status.ShouldBe(ReminderEntryStatus.Pending);
        retainedCurrent.LastReasonCode.ShouldBe("audit-unavailable");
        FakeReminderScheduler scheduler = harness.SchedulerFor(actorId);
        scheduler.Armed.Keys.Order().ShouldBe(new[] { staleName, currentName }.Order());
        harness.Submitter.Calls.ShouldBeEmpty();

        harness.CoordinatorStore.FailDispositionWrites = false;
        ReminderConvergenceResult recovered = await harness.CreateRegistrar().ConvergeAsync(Item);

        recovered.Cancelled.ShouldBe(1);
        recovered.Quarantined.ShouldBe(0);
        recovered.Unresolved.ShouldBe(0);
        ReminderItemState replacement = harness.ItemState(actorId).ShouldNotBeNull();
        ReminderEntry armed = replacement.Entries.ShouldHaveSingleItem();
        armed.ReminderName.ShouldBe(currentName);
        armed.Status.ShouldBe(ReminderEntryStatus.Armed);
        replacement.Quarantine.ShouldBeEmpty();
        scheduler.Cancelled.ShouldContain(staleName);
        scheduler.Armed.Keys.ShouldBe([currentName]);

        harness.Time.Advance(TimeSpan.FromHours(8));
        (await harness.FireAsync(actorId, currentName)).ShouldBe(ReminderDisposition.Submitted);
        harness.Submitter.Calls.ShouldHaveSingleItem();
        harness.Submitter.Receipts.ShouldHaveSingleItem();
        harness.ItemState(actorId).ShouldBeNull();
        harness.Status.Snapshot().Quarantined.ShouldBe(0);
    }

    /// <summary>A same-source reschedule replays a committed uncertain receipt only when its command semantics match.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task CommittedUncertainSameSourceReschedulePreservesReceiptBindings(bool changedCommand)
    {
        var harness = new ReminderTestHarness();
        string actorId = ReminderTestHarness.ActorId(Item);
        ReminderIntent original = ReminderTestHarness.Intent(Item, harness.Time.Now.AddHours(1));
        string originalName = ReminderTestHarness.Name(original);
        harness.Source.Set(Item, original);
        _ = await harness.CreateRegistrar().ConvergeAsync(Item);
        harness.Submitter.FailuresRemaining = 1;
        harness.Submitter.PersistBeforeFailure = true;
        harness.Time.Advance(TimeSpan.FromHours(1));

        (await harness.FireAsync(actorId, originalName)).ShouldBe(ReminderDisposition.Retrying);
        harness.Submitter.Receipts.ShouldHaveSingleItem();
        harness.ItemState(actorId).ShouldNotBeNull().Entries.ShouldHaveSingleItem().LastReasonCode.ShouldBe("submission-uncertain");

        ReminderIntent replacement = original with
        {
            DueUtc = harness.Time.Now.AddHours(8),
            ScheduleRevision = 2,
            Payload = changedCommand ? [8, 8, 8] : original.Payload,
        };
        string replacementName = ReminderTestHarness.Name(replacement);
        replacementName.ShouldNotBe(originalName);
        harness.Source.Set(Item, replacement);
        (await harness.CreateRegistrar().ConvergeAsync(Item)).Armed.ShouldBe(1);
        harness.ItemState(actorId).ShouldNotBeNull().Quarantine.ShouldBeEmpty();
        harness.SchedulerFor(actorId).Cancelled.ShouldContain(originalName);
        harness.Time.Advance(TimeSpan.FromHours(8));

        ReminderDisposition? result = await harness.FireAsync(actorId, replacementName);

        var identity = new EffectIdentity(Item.Tenant, Item.Domain, Item.Aggregate, 3,
            EffectKindCatalog.DateResume, Item.Domain, Item.Aggregate, 0);
        string effectId = EffectIdentityCodec.ComputeEffectId(identity);
        harness.Submitter.Calls.Count.ShouldBe(2);
        harness.Submitter.Calls.ShouldAllBe(call => call.Submission.Identity == identity && call.Context.CausationId == "wrk-" + effectId);
        harness.Tokens.Requests.Count.ShouldBe(2);
        harness.Tokens.Requests.ShouldAllBe(request => request.CausationId == "wrk-" + effectId);
        harness.Submitter.Receipts.ShouldHaveSingleItem().Key.ShouldBe(effectId);
        if (changedCommand)
        {
            result.ShouldBe(ReminderDisposition.Retrying);
            harness.Submitter.Collisions.ShouldBe([effectId]);
            ReminderEntry retained = harness.ItemState(actorId).ShouldNotBeNull().Entries.ShouldHaveSingleItem();
            retained.ReminderName.ShouldBe(replacementName);
            retained.LastReasonCode.ShouldBe("submission-uncertain");
            harness.SchedulerFor(actorId).Armed.ShouldContainKey(replacementName);
        }
        else
        {
            result.ShouldBe(ReminderDisposition.Submitted);
            harness.Submitter.Collisions.ShouldBeEmpty();
            ReminderDispositionRecord replay = harness.Disposition(actorId, replacementName).ShouldNotBeNull();
            replay.EffectId.ShouldBe(effectId);
            replay.Replayed.ShouldBeTrue();
            harness.ItemState(actorId).ShouldBeNull();
            harness.SchedulerFor(actorId).Armed.ShouldBeEmpty();
        }
    }

    /// <summary>A scheduler outage leaves the persisted, indexed witness pending and the item unresolved until re-armed.</summary>
    [Fact]
    public async Task PendingStateSurvivesSchedulerFailure()
    {
        var harness = new ReminderTestHarness();
        string actorId = ReminderTestHarness.ActorId(Item);
        harness.Source.Set(Item, ReminderTestHarness.Intent(Item, harness.Time.Now.AddHours(2)));
        harness.SchedulerFor(actorId).ArmFailure = new InvalidOperationException("scheduler unavailable");

        ReminderConvergenceResult failed = await harness.CreateRegistrar().ConvergeAsync(Item);

        failed.ShouldBe(new ReminderConvergenceResult(0, 0, 0, 1, 0));
        ReminderEntry pending = harness.ItemState(actorId).ShouldNotBeNull().Entries.ShouldHaveSingleItem();
        pending.Status.ShouldBe(ReminderEntryStatus.Pending);
        pending.LastReasonCode.ShouldBe("arm-failed");
        harness.Candidates().ShouldHaveSingleItem();
        harness.Status.Snapshot().Unresolved.ShouldBe(1);

        harness.SchedulerFor(actorId).ArmFailure = null;
        ReminderConvergenceResult recovered = await harness.CreateRegistrar().ConvergeAsync(Item);

        recovered.ShouldBe(new ReminderConvergenceResult(1, 0, 0, 0, 0));
        harness.ItemState(actorId).ShouldNotBeNull().Entries.ShouldHaveSingleItem().Status.ShouldBe(ReminderEntryStatus.Armed);
        harness.Status.Snapshot().Unresolved.ShouldBe(0);
    }

    /// <summary>An armed reminder whose registration audit failed stays pending until that audit can be retried.</summary>
    [Fact]
    public async Task RegisteredAuditFailureKeepsArmedWitnessUnresolved()
    {
        var harness = new ReminderTestHarness();
        string actorId = ReminderTestHarness.ActorId(Item);
        ReminderIntent intent = ReminderTestHarness.Intent(Item, harness.Time.Now.AddHours(2));
        string name = ReminderTestHarness.Name(intent);
        harness.Source.Set(Item, intent);
        harness.CoordinatorStore.FailDispositionWrites = true;

        ReminderConvergenceResult retained = await harness.CreateRegistrar().ConvergeAsync(Item);

        retained.Armed.ShouldBe(1);
        retained.Unresolved.ShouldBe(1);
        ReminderEntry pending = harness.ItemState(actorId).ShouldNotBeNull().Entries.ShouldHaveSingleItem();
        pending.Status.ShouldBe(ReminderEntryStatus.Pending);
        pending.LastReasonCode.ShouldBe("audit-unavailable");
        harness.SchedulerFor(actorId).Armed.ShouldContainKey(name);
        harness.Disposition(actorId, name).ShouldBeNull();
        harness.Candidates().ShouldHaveSingleItem();

        harness.CoordinatorStore.FailDispositionWrites = false;
        ReminderConvergenceResult recovered = await harness.CreateRegistrar().ConvergeAsync(Item);

        recovered.Armed.ShouldBe(1);
        recovered.Unresolved.ShouldBe(0);
        harness.ItemState(actorId).ShouldNotBeNull().Entries.ShouldHaveSingleItem().Status.ShouldBe(ReminderEntryStatus.Armed);
        harness.Disposition(actorId, name).ShouldNotBeNull().Disposition.ShouldBe(ReminderDisposition.Registered);
    }

    /// <summary>When the stream no longer holds an intent, the state is released, the reminder cancelled, and the index entry removed last.</summary>
    [Fact]
    public async Task RemovedIntentReleasesStateThenIndex()
    {
        var harness = new ReminderTestHarness();
        string actorId = ReminderTestHarness.ActorId(Item);
        ReminderIntent intent = ReminderTestHarness.Intent(Item, harness.Time.Now.AddHours(2));
        harness.Source.Set(Item, intent);
        _ = await harness.CreateRegistrar().ConvergeAsync(Item);

        harness.Source.Set(Item);
        ReminderConvergenceResult result = await harness.CreateRegistrar().ConvergeAsync(Item);

        result.ShouldBe(new ReminderConvergenceResult(0, 0, 1, 0, 0));
        harness.ItemState(actorId).ShouldBeNull();
        harness.Candidates().ShouldBeEmpty();
        harness.SchedulerFor(actorId).Armed.ShouldBeEmpty();
    }

    /// <summary>A valid witness submits one deterministic effect built only from the stored tuple and the re-folded intent.</summary>
    [Fact]
    public async Task CallbackSubmitsDeterministicEffect()
    {
        var harness = new ReminderTestHarness();
        string actorId = ReminderTestHarness.ActorId(Item);
        ReminderIntent intent = ReminderTestHarness.Intent(Item, harness.Time.Now.AddHours(2));
        string name = ReminderTestHarness.Name(intent);
        harness.Source.Set(Item, intent);
        _ = await harness.CreateRegistrar().ConvergeAsync(Item);
        harness.Time.Advance(TimeSpan.FromHours(2));

        ReminderDisposition? disposition = await harness.FireAsync(actorId, name);

        disposition.ShouldBe(ReminderDisposition.Submitted);
        (TrustedEffectSubmission submission, TrustedEffectContext context) = harness.Submitter.Calls.ShouldHaveSingleItem();
        submission.Identity.ShouldBe(new EffectIdentity(
            ReminderTestHarness.Tenant, Item.Domain, Item.Aggregate, 3, EffectKindCatalog.DateResume, Item.Domain, Item.Aggregate, 0));
        string effectId = EffectIdentityCodec.ComputeEffectId(submission.Identity);
        submission.MessageId.ShouldBe("wrk-" + effectId);
        submission.IdempotencyKey.ShouldBe(submission.MessageId);
        submission.CommandType.ShouldBe("ResumeWidget");
        context.ShouldBe(new TrustedEffectContext("widget-service", ReminderTestHarness.DatePurpose, submission.MessageId, "synthetic-delegation"));
        harness.Tokens.Requests.ShouldHaveSingleItem().ShouldBe(
            new ReminderDelegationRequest(submission, "widget-service", ReminderTestHarness.DatePurpose, submission.MessageId));

        ReminderDispositionRecord audit = harness.Disposition(actorId, name).ShouldNotBeNull();
        audit.Disposition.ShouldBe(ReminderDisposition.Submitted);
        audit.EffectId.ShouldBe(effectId);
        audit.TargetDisposition.ShouldBe(TrustedEffectDisposition.Success);
        audit.Replayed.ShouldBeFalse();
        harness.ItemState(actorId).ShouldBeNull();
        harness.Candidates().ShouldHaveSingleItem();
        harness.SchedulerFor(actorId).Cancelled.ShouldContain(name);
    }

    /// <summary>After a restart the same valid witness yields the same effect identity and a replayed persisted receipt.</summary>
    [Fact]
    public async Task CallbackReplayAfterRestartReturnsSameEffectAndReceipt()
    {
        var harness = new ReminderTestHarness();
        string actorId = ReminderTestHarness.ActorId(Item);
        ReminderIntent intent = ReminderTestHarness.Intent(Item, harness.Time.Now.AddHours(2));
        string name = ReminderTestHarness.Name(intent);
        harness.Source.Set(Item, intent);
        _ = await harness.CreateRegistrar().ConvergeAsync(Item);
        harness.Time.Advance(TimeSpan.FromHours(3));
        _ = await harness.FireAsync(actorId, name);
        string firstEffect = harness.Disposition(actorId, name).ShouldNotBeNull().EffectId.ShouldNotBeNull();

        // Restart: a fresh host re-registers the still-current witness and the scheduler fires it again.
        var restarted = new ReminderRuntimeStatus();
        _ = await harness.CreateRegistrar(restarted).ConvergeAsync(Item);
        ReminderDispositionRecord replay = harness.Disposition(actorId, name).ShouldNotBeNull();

        replay.Disposition.ShouldBe(ReminderDisposition.Submitted);
        replay.EffectId.ShouldBe(firstEffect);
        replay.Replayed.ShouldBeTrue();
        harness.Submitter.Receipts.Count.ShouldBe(1);
        harness.Submitter.Calls.Count.ShouldBe(2);
        harness.ItemState(actorId).ShouldBeNull();
    }

    /// <summary>A host that loses its release after the receipt persisted replays the same receipt from another host.</summary>
    [Fact]
    public async Task CrashBetweenReceiptAndReleaseReplaysOnAnotherHost()
    {
        var harness = new ReminderTestHarness();
        string actorId = ReminderTestHarness.ActorId(Item);
        ReminderIntent intent = ReminderTestHarness.Intent(Item, harness.Time.Now.AddHours(2));
        string name = ReminderTestHarness.Name(intent);
        harness.Source.Set(Item, intent);
        _ = await harness.CreateRegistrar().ConvergeAsync(Item);
        harness.Time.Advance(TimeSpan.FromHours(2));
        harness.Store.ConcurrentWriteBeforeTryErase = () => throw new InvalidOperationException("host crashed");

        ReminderDisposition? crashed = await harness.FireAsync(actorId, name);

        crashed.ShouldBe(ReminderDisposition.Retrying);
        harness.ItemState(actorId).ShouldNotBeNull().Entries.ShouldHaveSingleItem().ReminderName.ShouldBe(name);
        harness.Candidates().ShouldHaveSingleItem();
        harness.Submitter.Receipts.Count.ShouldBe(1);

        harness.Store.ConcurrentWriteBeforeTryErase = null;
        ReminderDisposition? replayed = await harness.FireAsync(actorId, name, new ReminderRuntimeStatus());

        replayed.ShouldBe(ReminderDisposition.Submitted);
        ReminderDispositionRecord audit = harness.Disposition(actorId, name).ShouldNotBeNull();
        audit.Replayed.ShouldBeTrue();
        audit.EffectId.ShouldBe(harness.Submitter.Receipts.Keys.Single());
        harness.Submitter.Receipts.Count.ShouldBe(1);
        harness.ItemState(actorId).ShouldBeNull();
        harness.Candidates().ShouldHaveSingleItem();
    }

    /// <summary>A callback keeps a submitted receipt unresolved until its Scheduler reminder is cancelled.</summary>
    [Fact]
    public async Task SubmittedCallbackWaitsForCancellationBeforeRelease()
    {
        var harness = new ReminderTestHarness();
        string actorId = ReminderTestHarness.ActorId(Item);
        ReminderIntent intent = ReminderTestHarness.Intent(Item, harness.Time.Now.AddHours(1));
        string name = ReminderTestHarness.Name(intent);
        harness.Source.Set(Item, intent);
        _ = await harness.CreateRegistrar().ConvergeAsync(Item);
        harness.Time.Advance(TimeSpan.FromHours(1));
        harness.SchedulerFor(actorId).CancelFailure = new InvalidOperationException("Synthetic Scheduler outage.");

        ReminderDisposition? retained = await harness.FireAsync(actorId, name);

        retained.ShouldBe(ReminderDisposition.Retrying);
        harness.Submitter.Receipts.Count.ShouldBe(1);
        ReminderEntry retrying = harness.ItemState(actorId).ShouldNotBeNull().Entries.ShouldHaveSingleItem();
        retrying.Status.ShouldBe(ReminderEntryStatus.Retrying);
        retrying.LastReasonCode.ShouldBe("cancel-failed");
        harness.SchedulerFor(actorId).Armed.ShouldContainKey(name);
        harness.Candidates().ShouldHaveSingleItem();
        harness.Status.Snapshot().Unresolved.ShouldBe(1);

        harness.SchedulerFor(actorId).CancelFailure = null;
        harness.Time.Advance(TimeSpan.FromSeconds(31));
        ReminderDisposition? released = await harness.FireAsync(actorId, name);

        released.ShouldBe(ReminderDisposition.Submitted);
        harness.Disposition(actorId, name).ShouldNotBeNull().Replayed.ShouldBeTrue();
        harness.ItemState(actorId).ShouldBeNull();
        harness.SchedulerFor(actorId).Armed.ShouldBeEmpty();
        harness.Candidates().ShouldHaveSingleItem();
        harness.Status.Snapshot().Unresolved.ShouldBe(0);
    }

    /// <summary>Convergence also retains a submitted receipt until Scheduler cancellation recovers.</summary>
    [Fact]
    public async Task SubmittedConvergenceWaitsForCancellationBeforeRelease()
    {
        var harness = new ReminderTestHarness();
        string actorId = ReminderTestHarness.ActorId(Item);
        ReminderIntent intent = ReminderTestHarness.Intent(Item, harness.Time.Now.AddMinutes(-1));
        string name = ReminderTestHarness.Name(intent);
        harness.Source.Set(Item, intent);
        harness.SchedulerFor(actorId).CancelFailure = new InvalidOperationException("Synthetic Scheduler outage.");

        ReminderConvergenceResult retained = await harness.CreateRegistrar().ConvergeAsync(Item);

        retained.Submitted.ShouldBe(0);
        retained.Unresolved.ShouldBe(1);
        harness.Submitter.Receipts.Count.ShouldBe(1);
        harness.ItemState(actorId).ShouldNotBeNull().Entries.ShouldHaveSingleItem().LastReasonCode.ShouldBe("cancel-failed");
        harness.SchedulerFor(actorId).Armed.ShouldContainKey(name);
        harness.Candidates().ShouldHaveSingleItem();

        harness.SchedulerFor(actorId).CancelFailure = null;
        harness.Time.Advance(TimeSpan.FromSeconds(31));
        ReminderConvergenceResult released = await harness.CreateRegistrar().ConvergeAsync(Item);

        released.Submitted.ShouldBe(1);
        harness.Disposition(actorId, name).ShouldNotBeNull().Replayed.ShouldBeTrue();
        harness.ItemState(actorId).ShouldBeNull();
        harness.SchedulerFor(actorId).Armed.ShouldBeEmpty();
        harness.Candidates().ShouldHaveSingleItem();
    }

    /// <summary>An uncertain receipt keeps the witness, re-arms a backoff reminder, and is never acknowledged by throwing.</summary>
    [Fact]
    public async Task UncertainReceiptIsRetriedWithoutAcknowledgement()
    {
        var harness = new ReminderTestHarness();
        string actorId = ReminderTestHarness.ActorId(Item);
        ReminderIntent intent = ReminderTestHarness.Intent(Item, harness.Time.Now.AddHours(2));
        string name = ReminderTestHarness.Name(intent);
        harness.Source.Set(Item, intent);
        _ = await harness.CreateRegistrar().ConvergeAsync(Item);
        harness.Time.Advance(TimeSpan.FromHours(2));
        harness.Submitter.FailuresRemaining = 3;
        harness.Submitter.PersistBeforeFailure = true;

        ReminderDisposition? first = await harness.FireAsync(actorId, name);

        first.ShouldBe(ReminderDisposition.Retrying);
        ReminderEntry retained = harness.ItemState(actorId).ShouldNotBeNull().Entries.ShouldHaveSingleItem();
        retained.Status.ShouldBe(ReminderEntryStatus.Retrying);
        retained.Attempts.ShouldBe(1);
        retained.LastReasonCode.ShouldBe("submission-uncertain");
        harness.SchedulerFor(actorId).Armed[name].DueTime.ShouldBe(TimeSpan.FromSeconds(30));
        harness.Disposition(actorId, name).ShouldNotBeNull().Disposition.ShouldBe(ReminderDisposition.Retrying);
        harness.Candidates().ShouldHaveSingleItem();
        harness.Status.Snapshot().Unresolved.ShouldBe(1);

        ReminderDisposition? duplicate = await harness.FireAsync(actorId, name);

        duplicate.ShouldBe(ReminderDisposition.Retrying);
        harness.Submitter.Calls.Count.ShouldBe(1);
        harness.ItemState(actorId).ShouldNotBeNull().Entries.ShouldHaveSingleItem().Attempts.ShouldBe(1);
        harness.SchedulerFor(actorId).Armed[name].DueTime.ShouldBe(TimeSpan.FromSeconds(30));

        harness.Time.Advance(TimeSpan.FromSeconds(31));
        _ = await harness.FireAsync(actorId, name);
        harness.SchedulerFor(actorId).Armed[name].DueTime.ShouldBe(TimeSpan.FromSeconds(60));
        harness.Time.Advance(TimeSpan.FromSeconds(61));
        _ = await harness.FireAsync(actorId, name);
        harness.SchedulerFor(actorId).Armed[name].DueTime.ShouldBe(TimeSpan.FromSeconds(120));

        harness.Time.Advance(TimeSpan.FromSeconds(121));
        ReminderDisposition? settled = await harness.FireAsync(actorId, name);

        settled.ShouldBe(ReminderDisposition.Submitted);
        harness.Disposition(actorId, name).ShouldNotBeNull().Replayed.ShouldBeTrue();
        harness.Submitter.Receipts.Count.ShouldBe(1);
        harness.ItemState(actorId).ShouldBeNull();
        harness.Status.Snapshot().Unresolved.ShouldBe(0);
    }

    /// <summary>Without a delegation issuer or a submitter, submission fails closed and the work stays retained.</summary>
    [Theory]
    [InlineData(false, true, "delegation-unavailable")]
    [InlineData(true, false, "submitter-unavailable")]
    public async Task MissingSubmissionSeamsFailClosed(bool withTokens, bool withSubmitter, string reasonCode)
    {
        var harness = new ReminderTestHarness { WithTokens = withTokens, WithSubmitter = withSubmitter };
        string actorId = ReminderTestHarness.ActorId(Item);
        ReminderIntent intent = ReminderTestHarness.Intent(Item, harness.Time.Now.AddHours(2));
        harness.Source.Set(Item, intent);
        _ = await harness.CreateRegistrar().ConvergeAsync(Item);
        harness.Time.Advance(TimeSpan.FromHours(2));

        ReminderDisposition? disposition = await harness.FireAsync(actorId, ReminderTestHarness.Name(intent));

        disposition.ShouldBe(ReminderDisposition.Retrying);
        harness.Submitter.Calls.ShouldBeEmpty();
        ReminderEntry retained = harness.ItemState(actorId).ShouldNotBeNull().Entries.ShouldHaveSingleItem();
        retained.Status.ShouldBe(ReminderEntryStatus.Retrying);
        retained.LastReasonCode.ShouldBe(reasonCode);
        harness.Status.Snapshot().Unresolved.ShouldBe(1);
    }

    /// <summary>A blank workload is denied before delegation or submission, and the witness stays retained.</summary>
    [Fact]
    public async Task BlankWorkloadIsDeniedAndRetained()
    {
        var harness = new ReminderTestHarness();
        string actorId = ReminderTestHarness.ActorId(Item);
        ReminderIntent intent = ReminderTestHarness.Intent(Item, harness.Time.Now.AddHours(2));
        harness.Source.Set(Item, intent);
        _ = await harness.CreateRegistrar().ConvergeAsync(Item);
        harness.Options.Workload = " ";
        harness.Time.Advance(TimeSpan.FromHours(2));

        ReminderDisposition? disposition = await harness.FireAsync(actorId, ReminderTestHarness.Name(intent));

        disposition.ShouldBe(ReminderDisposition.Denied);
        harness.Submitter.Calls.ShouldBeEmpty();
        ReminderEntry retained = harness.ItemState(actorId).ShouldNotBeNull().Entries.ShouldHaveSingleItem();
        retained.Status.ShouldBe(ReminderEntryStatus.Retrying);
        retained.LastReasonCode.ShouldBe("workload-unconfigured");
        harness.Tokens.Requests.ShouldBeEmpty();
        ReminderDispositionRecord audit = harness.Disposition(actorId, ReminderTestHarness.Name(intent)).ShouldNotBeNull();
        audit.Disposition.ShouldBe(ReminderDisposition.Denied);
        audit.ReasonCode.ShouldBe("workload-unconfigured");
    }

    /// <summary>A null fold is not an empty stream: stored reminders stay armed.</summary>
    [Fact]
    public async Task NullIntentSourceDoesNotCancelStoredReminders()
    {
        var harness = new ReminderTestHarness();
        string actorId = ReminderTestHarness.ActorId(Item);
        ReminderIntent intent = ReminderTestHarness.Intent(Item, harness.Time.Now.AddHours(2));
        string name = ReminderTestHarness.Name(intent);
        harness.Source.Set(Item, intent);
        _ = await harness.CreateRegistrar().ConvergeAsync(Item);
        harness.Source.ReturnNull = true;

        ReminderConvergenceResult result = await harness.CreateRegistrar().ConvergeAsync(Item);
        ReminderDisposition? callback = await harness.FireAsync(actorId, name);

        result.Cancelled.ShouldBe(0);
        callback.ShouldBe(ReminderDisposition.Retrying);
        harness.SchedulerFor(actorId).Cancelled.ShouldBeEmpty();
        ReminderEntry retained = harness.ItemState(actorId).ShouldNotBeNull().Entries.ShouldHaveSingleItem();
        retained.ReminderName.ShouldBe(name);
        retained.LastReasonCode.ShouldBe("source-unavailable");
    }

    /// <summary>A blank domain is rejected before it can be stored.</summary>
    [Fact]
    public async Task BlankTargetDomainIsRejected()
    {
        var harness = new ReminderTestHarness();
        var blank = new ReminderTarget(ReminderTestHarness.Tenant, " ", "item-1");
        harness.Source.Set(blank, ReminderTestHarness.Intent(blank, harness.Time.Now.AddHours(2)));

        ArgumentException failure = await Should.ThrowAsync<ArgumentException>(
            () => harness.CreateRegistrar().ConvergeAsync(blank));

        failure.ParamName.ShouldBe("target");
        harness.ItemState(ReminderTestHarness.ActorId(blank)).ShouldBeNull();
        harness.Candidates().ShouldBeEmpty();
    }

    /// <summary>A restored blank domain is quarantined instead of being retired as a stale witness.</summary>
    [Fact]
    public async Task BlankStoredDomainIsQuarantined()
    {
        var harness = new ReminderTestHarness();
        string actorId = ReminderTestHarness.ActorId(Item);
        ReminderIntent intent = ReminderTestHarness.Intent(Item, harness.Time.Now.AddHours(1));
        string name = ReminderTestHarness.Name(intent);
        harness.Source.Set(Item, intent);
        _ = await harness.CreateRegistrar().ConvergeAsync(Item);
        ReminderItemState stored = harness.ItemState(actorId).ShouldNotBeNull();
        harness.SeedItemState(actorId, stored with { Domain = " " });
        harness.Time.Advance(TimeSpan.FromHours(1));

        ReminderDisposition? disposition = await harness.FireAsync(actorId, name);

        disposition.ShouldBe(ReminderDisposition.Quarantined);
        harness.Submitter.Calls.ShouldBeEmpty();
        ReminderDispositionRecord audit = harness.Disposition(actorId, name).ShouldNotBeNull();
        audit.Disposition.ShouldBe(ReminderDisposition.Quarantined);
        audit.ReasonCode.ShouldBe("domain-invalid");
        harness.ItemState(actorId).ShouldNotBeNull().Entries.ShouldHaveSingleItem().LastReasonCode.ShouldBe("domain-invalid");
    }

    /// <summary>A null persisted candidate list does not throw when a candidate is removed.</summary>
    [Fact]
    public async Task NullCandidateListIsIgnoredOnRemoval()
    {
        var harness = new ReminderTestHarness();
        harness.Store.SeedRaw(
            harness.Options.StateStoreName,
            ReminderStateKeys.TenantCandidates(harness.Options.ActorTypeName, ReminderTestHarness.Tenant),
            new ReminderTenantCandidates(ReminderTestHarness.Tenant, null!));

        await harness.CreateIndex().RemoveCandidateAsync(Item, ReminderTestHarness.ActorId(Item), CancellationToken.None);

        harness.Candidates().ShouldBeEmpty();
    }

    /// <summary>Concurrent registrations from two hosts serialize in the actor turn and produce one registration.</summary>
    [Fact]
    public async Task TwoHostsRacingRegisterOnce()
    {
        var harness = new ReminderTestHarness();
        string actorId = ReminderTestHarness.ActorId(Item);
        harness.Source.Set(Item, ReminderTestHarness.Intent(Item, harness.Time.Now.AddHours(2)));
        ReminderRegistrar hostA = harness.CreateRegistrar(new ReminderRuntimeStatus());
        ReminderRegistrar hostB = harness.CreateRegistrar(new ReminderRuntimeStatus());

        _ = await Task.WhenAll(Enumerable.Range(0, 8).Select(i => (i % 2 == 0 ? hostA : hostB).ConvergeAsync(Item)));

        harness.ItemState(actorId).ShouldNotBeNull().Entries.ShouldHaveSingleItem();
        harness.SchedulerFor(actorId).Armed.Count.ShouldBe(1);
        harness.Candidates().ShouldHaveSingleItem();
        harness.Tenants().ShouldHaveSingleItem();
    }

    /// <summary>Independent items retry a contested discovery write without losing either accepted registration.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task IndependentRegistrationsRetryDiscoveryCas(bool differentTenants)
    {
        var harness = new ReminderTestHarness();
        ReminderTarget other = ReminderTestHarness.Target("item-2", differentTenants ? "tenant-b" : Item.Tenant);
        harness.Source.Set(Item, ReminderTestHarness.Intent(Item, harness.Time.Now.AddHours(1)));
        harness.Source.Set(other, ReminderTestHarness.Intent(other, harness.Time.Now.AddHours(1)));
        if (!differentTenants)
        {
            // Skip the registry write so the forced race contests the shared tenant candidate document.
            harness.Store.SeedRaw(harness.Options.StateStoreName,
                ReminderStateKeys.TenantRegistry(harness.Options.ActorTypeName), new ReminderTenantRegistry([Item.Tenant]));
        }

        ReminderConvergenceResult? competing = null;
        harness.Store.ConcurrentWriteBeforeTrySave = () =>
        {
            // The first registrar has read its old ETag. Complete another actor's registration before its CAS.
            harness.Store.ConcurrentWriteBeforeTrySave = null;
            competing = Task.Run(() => harness.CreateRegistrar().ConvergeAsync(other)).GetAwaiter().GetResult();
        };

        ReminderConvergenceResult accepted = await harness.CreateRegistrar().ConvergeAsync(Item);

        accepted.ShouldBe(new ReminderConvergenceResult(1, 0, 0, 0, 0));
        competing.ShouldBe(new ReminderConvergenceResult(1, 0, 0, 0, 0));
        harness.Tenants().ShouldBe(new[] { Item.Tenant, other.Tenant }.Distinct(), ignoreOrder: true);
        foreach (ReminderTarget target in new[] { Item, other })
        {
            string actorId = ReminderTestHarness.ActorId(target);
            harness.ItemState(actorId).ShouldNotBeNull().Entries.ShouldHaveSingleItem().Status.ShouldBe(ReminderEntryStatus.Armed);
            harness.Candidates(target.Tenant).ShouldContain(new ReminderCandidate(target.Domain, target.Aggregate, actorId));
            harness.SchedulerFor(actorId).Armed.ShouldHaveSingleItem();
        }

        harness.Tenants().Sum(tenant => harness.Candidates(tenant).Count).ShouldBe(2);
    }

    /// <summary>
    /// A first writer that lost the compare-and-swap race fails closed by throwing, so its caller retries: nothing is
    /// scheduled and the winner's state stands.
    /// </summary>
    [Fact]
    public async Task ConflictingWriterFailsClosed()
    {
        var harness = new ReminderTestHarness();
        string actorId = ReminderTestHarness.ActorId(Item);
        harness.Source.Set(Item, ReminderTestHarness.Intent(Item, harness.Time.Now.AddHours(2)));
        var winner = new ReminderItemState(Item.Tenant, Item.Domain, Item.Aggregate, 42, [], []);
        bool raced = false;
        harness.Store.ConcurrentWriteBeforeTrySave = () =>
        {
            if (!raced)
            {
                raced = true;
                harness.SeedItemState(actorId, winner);
            }
        };

        ReminderFailClosedException failure = await Should.ThrowAsync<ReminderFailClosedException>(() => harness.CreateCoordinator()
            .ConvergeAsync(actorId, Item, harness.SchedulerFor(actorId), CancellationToken.None));

        failure.ReasonCode.ShouldBe("state-conflict");
        harness.SchedulerFor(actorId).Armed.ShouldBeEmpty();
        harness.ItemState(actorId).ShouldNotBeNull().Version.ShouldBe(42);
    }

    /// <summary>A competing write that refuses an erase retains the winning work and discovery as unresolved.</summary>
    [Fact]
    public async Task ConflictingEraseFailsClosed()
    {
        var harness = new ReminderTestHarness();
        string actorId = ReminderTestHarness.ActorId(Item);
        ReminderIntent intent = ReminderTestHarness.Intent(Item, harness.Time.Now.AddHours(2));
        harness.Source.Set(Item, intent);
        _ = await harness.CreateRegistrar().ConvergeAsync(Item);
        ReminderItemState winner = harness.ItemState(actorId).ShouldNotBeNull() with { Version = 42 };
        harness.Source.Set(Item);
        harness.Store.ConcurrentWriteBeforeTryErase = () => harness.SeedItemState(actorId, winner);

        ReminderConvergenceResult result = await harness.CreateRegistrar().ConvergeAsync(Item);

        result.Cancelled.ShouldBe(0);
        result.Unresolved.ShouldBe(1);
        ReminderItemState persisted = harness.ItemState(actorId).ShouldNotBeNull();
        persisted.Version.ShouldBe(winner.Version);
        persisted.Entries.ShouldBe(winner.Entries);
        persisted.Quarantine.ShouldBeEmpty();
        harness.Candidates().ShouldHaveSingleItem().ActorId.ShouldBe(actorId);
        harness.Status.Snapshot().UnresolvedItems.ShouldBe(1);
        harness.Status.Snapshot().Unresolved.ShouldBe(1);
        harness.Submitter.Calls.ShouldBeEmpty();
    }

    /// <summary>A full tenant index fails the first registration closed by throwing, so the caller's delivery retries.</summary>
    [Fact]
    public async Task FullTenantIndexThrowsWithoutState()
    {
        var harness = new ReminderTestHarness();
        harness.Options.MaxCandidatesPerTenant = 1;
        ReminderTarget second = ReminderTestHarness.Target("item-2");
        harness.Source.Set(Item, ReminderTestHarness.Intent(Item, harness.Time.Now.AddHours(2)));
        harness.Source.Set(second, ReminderTestHarness.Intent(second, harness.Time.Now.AddHours(2)));
        _ = await harness.CreateRegistrar().ConvergeAsync(Item);

        ReminderFailClosedException failure = await Should.ThrowAsync<ReminderFailClosedException>(
            () => harness.CreateRegistrar().ConvergeAsync(second));

        failure.ReasonCode.ShouldBe("index-capacity");
        string secondActor = ReminderTestHarness.ActorId(second);
        harness.ItemState(secondActor).ShouldBeNull();
        harness.SchedulerFor(secondActor).ArmCalls.ShouldBe(0);
        harness.Candidates().ShouldHaveSingleItem().Aggregate.ShouldBe(Item.Aggregate);
    }

    /// <summary>An exhausted index compare-and-swap budget fails the first registration closed by throwing.</summary>
    [Fact]
    public async Task ExhaustedIndexWriteAttemptsThrowWithoutState()
    {
        var harness = new ReminderTestHarness();
        string actorId = ReminderTestHarness.ActorId(Item);
        harness.Options.IndexWriteAttempts = 2;
        harness.Source.Set(Item, ReminderTestHarness.Intent(Item, harness.Time.Now.AddHours(2)));
        string registryKey = ReminderStateKeys.TenantRegistry(harness.Options.ActorTypeName);
        int competingWrites = 0;
        harness.Store.ConcurrentWriteBeforeTrySave = () => harness.Store.SeedRaw(
            harness.Options.StateStoreName,
            registryKey,
            new ReminderTenantRegistry([$"competitor-{++competingWrites}"]));

        ReminderFailClosedException failure = await Should.ThrowAsync<ReminderFailClosedException>(
            () => harness.CreateRegistrar().ConvergeAsync(Item));

        failure.ReasonCode.ShouldBe("index-conflict");
        competingWrites.ShouldBe(2);
        harness.ItemState(actorId).ShouldBeNull();
        harness.SchedulerFor(actorId).ArmCalls.ShouldBe(0);
    }

    /// <summary>Intents with different names but one effect identity are quarantined and never submitted.</summary>
    [Fact]
    public async Task SharedEffectIdentityIsQuarantined()
    {
        var harness = new ReminderTestHarness();
        string actorId = ReminderTestHarness.ActorId(Item);
        ReminderIntent first = ReminderTestHarness.Intent(Item, harness.Time.Now.AddHours(2), revision: 1, sequence: 3);
        ReminderIntent sharesEffect = ReminderTestHarness.Intent(Item, harness.Time.Now.AddHours(4), revision: 2, sequence: 3);
        harness.Source.Set(Item, first);
        _ = await harness.CreateRegistrar().ConvergeAsync(Item);

        harness.Source.Set(Item, first, sharesEffect);
        harness.Time.Advance(TimeSpan.FromHours(5));
        ReminderConvergenceResult result = await harness.CreateRegistrar().ConvergeAsync(Item);

        result.Submitted.ShouldBe(0);
        result.Armed.ShouldBe(0);
        harness.Submitter.Calls.ShouldBeEmpty();
        ReminderItemState state = harness.ItemState(actorId).ShouldNotBeNull();
        ReminderEntry entry = state.Entries.ShouldHaveSingleItem();
        entry.Status.ShouldBe(ReminderEntryStatus.Quarantined);
        entry.LastReasonCode.ShouldBe("effect-collision");
        state.Quarantine.Count.ShouldBe(2);
        state.Quarantine.ShouldAllBe(record => record.ReasonCode == "effect-collision");
        harness.SchedulerFor(actorId).Armed.ShouldBeEmpty();
    }

    /// <summary>A name collision keeps the evidence digests of both same-name intents as quarantine records and cannot hide either source's overlap with a third effect.</summary>
    /// <param name="shareSecondSource">Whether the third witness shares the second same-name intent's source.</param>
    /// <param name="inputOrder">The permutation of the three current intents.</param>
    /// <param name="future">Whether the colliding intents are future work rather than due work.</param>
    [Theory]
    [InlineData(false, 0, false)]
    [InlineData(false, 1, false)]
    [InlineData(false, 2, false)]
    [InlineData(false, 3, false)]
    [InlineData(false, 4, false)]
    [InlineData(false, 5, false)]
    [InlineData(true, 0, false)]
    [InlineData(true, 1, false)]
    [InlineData(true, 2, false)]
    [InlineData(true, 3, false)]
    [InlineData(true, 4, false)]
    [InlineData(true, 5, false)]
    [InlineData(false, 0, true)]
    [InlineData(false, 1, true)]
    [InlineData(false, 2, true)]
    [InlineData(false, 3, true)]
    [InlineData(false, 4, true)]
    [InlineData(false, 5, true)]
    [InlineData(true, 0, true)]
    [InlineData(true, 1, true)]
    [InlineData(true, 2, true)]
    [InlineData(true, 3, true)]
    [InlineData(true, 4, true)]
    [InlineData(true, 5, true)]
    public async Task OverlappingWitnessAndEffectCollisionsQuarantineEveryIntent(bool shareSecondSource, int inputOrder, bool future)
    {
        var harness = new ReminderTestHarness();
        string actorId = ReminderTestHarness.ActorId(Item);
        DateTimeOffset due = future ? harness.Time.Now.AddHours(1) : harness.Time.Now.AddMinutes(-2);
        ReminderIntent first = ReminderTestHarness.Intent(Item, due, sequence: 3);
        ReminderIntent second = first with { SourceSequence = 4 };
        ReminderIntent third = ReminderTestHarness.Intent(Item, due.AddMinutes(1), revision: 2, sequence: shareSecondSource ? 4 : 3);
        string collidedName = ReminderTestHarness.Name(first);
        string thirdName = ReminderTestHarness.Name(third);
        ReminderTestHarness.Name(second).ShouldBe(collidedName);
        thirdName.ShouldNotBe(collidedName);
        ReminderIntent[] intents = inputOrder switch
        {
            0 => [first, second, third],
            1 => [first, third, second],
            2 => [second, first, third],
            3 => [second, third, first],
            4 => [third, first, second],
            _ => [third, second, first],
        };
        harness.Source.Set(Item, intents);

        ReminderConvergenceResult result = await harness.CreateRegistrar().ConvergeAsync(Item);

        result.Submitted.ShouldBe(0);
        result.Armed.ShouldBe(0);
        harness.Submitter.Calls.ShouldBeEmpty();
        harness.Submitter.Receipts.ShouldBeEmpty();
        harness.SchedulerFor(actorId).Armed.ShouldBeEmpty();
        harness.SchedulerFor(actorId).ArmCalls.ShouldBe(0);
        ReminderItemState state = harness.ItemState(actorId).ShouldNotBeNull();
        state.Entries.ShouldBeEmpty();
        state.Quarantine.Count.ShouldBe(3);
        state.Quarantine.Select(record => record.EvidenceDigest).Distinct().Count().ShouldBe(3);
        state.Quarantine.Count(record => record.ReminderName == collidedName && record.ReasonCode == "witness-collision").ShouldBe(2);
        state.Quarantine.Where(record => record.ReminderName == thirdName).ShouldHaveSingleItem().ReasonCode.ShouldBe("effect-collision");
        foreach (ReminderQuarantineRecord record in state.Quarantine)
        {
            ReminderDispositionRecord audit = harness.Disposition(actorId, record.EvidenceDigest).ShouldNotBeNull();
            audit.Disposition.ShouldBe(ReminderDisposition.Quarantined);
            audit.ReasonCode.ShouldBe(record.ReasonCode);
        }

        harness.Candidates().ShouldHaveSingleItem().ActorId.ShouldBe(actorId);
        harness.Status.Snapshot().Quarantined.ShouldBe(3);
    }

    /// <summary>Equal sequence, kind, and target coordinates remain distinct effects when their source domains and aggregates differ.</summary>
    [Fact]
    public async Task DistinctSourceAggregatesProduceDistinctReminderReceipts()
    {
        var harness = new ReminderTestHarness();
        string actorId = ReminderTestHarness.ActorId(Item);
        ReminderIntent first = ReminderTestHarness.Intent(Item, harness.Time.Now.AddMinutes(-2), revision: 1)
            with { SourceDomain = "source-domain-one", SourceAggregate = "source-one" };
        ReminderIntent second = ReminderTestHarness.Intent(Item, harness.Time.Now.AddMinutes(-1), revision: 2)
            with { SourceDomain = "source-domain-two", SourceAggregate = "source-two" };
        string firstName = ReminderTestHarness.Name(first);
        string secondName = ReminderTestHarness.Name(second);
        firstName.ShouldNotBe(secondName);
        var expected = new Dictionary<string, EffectIdentity>
        {
            [firstName] = new(ReminderTestHarness.Tenant, "source-domain-one", "source-one", 3,
                EffectKindCatalog.DateResume, Item.Domain, Item.Aggregate, 0),
            [secondName] = new(ReminderTestHarness.Tenant, "source-domain-two", "source-two", 3,
                EffectKindCatalog.DateResume, Item.Domain, Item.Aggregate, 0),
        };
        harness.Source.Set(Item, first, second);

        ReminderConvergenceResult result = await harness.CreateRegistrar().ConvergeAsync(Item);

        result.ShouldBe(new ReminderConvergenceResult(0, 2, 0, 0, 0));
        harness.Submitter.Receipts.Keys.ShouldBe(expected.Values.Select(EffectIdentityCodec.ComputeEffectId), ignoreOrder: true);
        foreach ((string name, EffectIdentity identity) in expected)
        {
            string effectId = EffectIdentityCodec.ComputeEffectId(identity);
            harness.Submitter.Calls.Single(call => call.Submission.Identity == identity).Context.CausationId.ShouldBe("wrk-" + effectId);
            TrustedEffectResult receipt = harness.Submitter.Receipts[effectId];
            receipt.EffectId.ShouldBe(effectId);
            receipt.Disposition.ShouldBe(TrustedEffectDisposition.Success);
            receipt.Replayed.ShouldBeFalse();
            ReminderDispositionRecord audit = harness.Disposition(actorId, name).ShouldNotBeNull();
            audit.Disposition.ShouldBe(ReminderDisposition.Submitted);
            audit.EffectId.ShouldBe(effectId);
            audit.TargetDisposition.ShouldBe(TrustedEffectDisposition.Success);
        }

        harness.ItemState(actorId).ShouldBeNull();
        harness.Status.Snapshot().Quarantined.ShouldBe(0);
        harness.Status.Snapshot().Unresolved.ShouldBe(0);
    }

    /// <summary>A quarantine audit outage retains the original witness and does not cancel its Scheduler reminder.</summary>
    [Fact]
    public async Task QuarantineAuditFailureRetainsOriginalWitness()
    {
        var harness = new ReminderTestHarness();
        string actorId = ReminderTestHarness.ActorId(Item);
        ReminderIntent original = ReminderTestHarness.Intent(Item, harness.Time.Now.AddHours(2), sequence: 3);
        string name = ReminderTestHarness.Name(original);
        harness.Source.Set(Item, original);
        _ = await harness.CreateRegistrar().ConvergeAsync(Item);
        harness.Source.Set(Item, original with { SourceSequence = 9 });
        harness.CoordinatorStore.FailDispositionWrites = true;

        ReminderConvergenceResult retained = await harness.CreateRegistrar().ConvergeAsync(Item);

        retained.Unresolved.ShouldBe(1);
        ReminderEntry entry = harness.ItemState(actorId).ShouldNotBeNull().Entries.ShouldHaveSingleItem();
        entry.Status.ShouldBe(ReminderEntryStatus.Retrying);
        entry.LastReasonCode.ShouldBe("audit-unavailable");
        harness.SchedulerFor(actorId).Armed.ShouldContainKey(name);
        harness.SchedulerFor(actorId).Cancelled.ShouldBeEmpty();

        harness.CoordinatorStore.FailDispositionWrites = false;
        ReminderConvergenceResult quarantined = await harness.CreateRegistrar().ConvergeAsync(Item);

        quarantined.Quarantined.ShouldBe(2);
        harness.ItemState(actorId).ShouldNotBeNull().Entries.ShouldHaveSingleItem().Status.ShouldBe(ReminderEntryStatus.Quarantined);
        harness.SchedulerFor(actorId).Armed.ShouldBeEmpty();
    }

    /// <summary>Due retained work waits out its backoff window on every pass, then is resubmitted after it.</summary>
    [Fact]
    public async Task RetryingWorkWaitsOutBackoffAcrossPasses()
    {
        var harness = new ReminderTestHarness();
        string actorId = ReminderTestHarness.ActorId(Item);
        ReminderIntent intent = ReminderTestHarness.Intent(Item, harness.Time.Now.AddMinutes(-1));
        harness.Source.Set(Item, intent);
        harness.Submitter.FailuresRemaining = 1;
        _ = await harness.CreateRegistrar().ConvergeAsync(Item);
        harness.Submitter.Calls.Count.ShouldBe(1);
        int armCalls = harness.SchedulerFor(actorId).ArmCalls;

        harness.Time.Advance(TimeSpan.FromSeconds(10));
        ReminderReconciliationPass inside = await harness.CreateReconciler().RunPassAsync(CancellationToken.None);

        inside.Submitted.ShouldBe(0);
        inside.Unresolved.ShouldBe(1);
        harness.Submitter.Calls.Count.ShouldBe(1);
        harness.SchedulerFor(actorId).ArmCalls.ShouldBe(armCalls);

        harness.Time.Advance(TimeSpan.FromSeconds(25));
        ReminderReconciliationPass after = await harness.CreateReconciler().RunPassAsync(CancellationToken.None);

        after.Submitted.ShouldBe(1);
        harness.Submitter.Calls.Count.ShouldBe(2);
        harness.ItemState(actorId).ShouldBeNull();
    }

    /// <summary>Repeated uncertain submissions retain one witness and receipt while retry delays stop at the maximum.</summary>
    [Theory]
    [InlineData(30_000, 900_000, 7)]
    [InlineData(1, 3_600_000, 24)]
    public async Task RetryBackoffStopsAtMaximumDelay(int initialMilliseconds, int maximumMilliseconds, int attempts)
    {
        var harness = new ReminderTestHarness();
        harness.Options.RetryInitialDelay = TimeSpan.FromMilliseconds(initialMilliseconds);
        harness.Options.RetryMaxDelay = TimeSpan.FromMilliseconds(maximumMilliseconds);
        harness.Options.Validate().ShouldBeEmpty();
        string actorId = ReminderTestHarness.ActorId(Item);
        ReminderIntent intent = ReminderTestHarness.Intent(Item, harness.Time.Now.AddHours(1));
        string name = ReminderTestHarness.Name(intent);
        harness.Source.Set(Item, intent);
        _ = await harness.CreateRegistrar().ConvergeAsync(Item);
        harness.Time.Advance(TimeSpan.FromHours(1));
        harness.Submitter.FailuresRemaining = attempts;
        harness.Submitter.PersistBeforeFailure = true;
        TimeSpan expectedDelay = harness.Options.RetryInitialDelay;

        for (int attempt = 1; attempt <= attempts; attempt++)
        {
            (await harness.FireAsync(actorId, name)).ShouldBe(ReminderDisposition.Retrying);

            harness.SchedulerFor(actorId).Armed[name].ShouldBe((expectedDelay, harness.Options.RetryMaxDelay));
            ReminderEntry retained = harness.ItemState(actorId).ShouldNotBeNull().Entries.ShouldHaveSingleItem();
            retained.Status.ShouldBe(ReminderEntryStatus.Retrying);
            retained.Attempts.ShouldBe(attempt);
            retained.LastReasonCode.ShouldBe("submission-uncertain");
            harness.Time.Advance(expectedDelay);
            expectedDelay = TimeSpan.FromTicks(Math.Min(expectedDelay.Ticks * 2, harness.Options.RetryMaxDelay.Ticks));
        }

        harness.SchedulerFor(actorId).Armed[name].DueTime.ShouldBe(harness.Options.RetryMaxDelay);
        harness.Submitter.Calls.Count.ShouldBe(attempts);
        harness.Submitter.Receipts.Count.ShouldBe(1);
        harness.Candidates().ShouldHaveSingleItem().ActorId.ShouldBe(actorId);
        harness.Disposition(actorId, name).ShouldNotBeNull().Attempts.ShouldBe(attempts);
        harness.Status.Snapshot().Unresolved.ShouldBe(1);
    }

    /// <summary>A retrying witness whose backoff reminder was lost is re-armed without an early submission.</summary>
    [Fact]
    public async Task LostRetryReminderIsRearmedDuringBackoff()
    {
        var harness = new ReminderTestHarness();
        string actorId = ReminderTestHarness.ActorId(Item);
        ReminderIntent intent = ReminderTestHarness.Intent(Item, harness.Time.Now.AddMinutes(-1));
        string name = ReminderTestHarness.Name(intent);
        harness.Source.Set(Item, intent);
        harness.Submitter.FailuresRemaining = 1;
        _ = await harness.CreateRegistrar().ConvergeAsync(Item);
        harness.SchedulerFor(actorId).Lose(name);
        harness.Time.Advance(TimeSpan.FromSeconds(10));

        ReminderConvergenceResult result = await harness.CreateRegistrar().ConvergeAsync(Item);

        result.Submitted.ShouldBe(0);
        result.Armed.ShouldBe(1);
        harness.Submitter.Calls.Count.ShouldBe(1);
        harness.SchedulerFor(actorId).Armed[name].DueTime.ShouldBe(TimeSpan.FromSeconds(20));
        harness.ItemState(actorId).ShouldNotBeNull().Entries.ShouldHaveSingleItem().Status.ShouldBe(ReminderEntryStatus.Retrying);
    }

    /// <summary>An armed reminder the scheduler still holds is not re-registered by a later convergence.</summary>
    [Fact]
    public async Task HeldArmedReminderIsNotRearmed()
    {
        var harness = new ReminderTestHarness();
        string actorId = ReminderTestHarness.ActorId(Item);
        harness.Source.Set(Item, ReminderTestHarness.Intent(Item, harness.Time.Now.AddHours(2)));
        _ = await harness.CreateRegistrar().ConvergeAsync(Item);

        ReminderConvergenceResult again = await harness.CreateRegistrar().ConvergeAsync(Item);

        again.Armed.ShouldBe(0);
        harness.SchedulerFor(actorId).ArmCalls.ShouldBe(1);
    }

    /// <summary>An inconclusive Scheduler lookup re-registers the deterministic reminder name.</summary>
    [Fact]
    public async Task SchedulerLookupFailureRearmsFutureWitness()
    {
        var harness = new ReminderTestHarness();
        string actorId = ReminderTestHarness.ActorId(Item);
        ReminderIntent intent = ReminderTestHarness.Intent(Item, harness.Time.Now.AddHours(2));
        harness.Source.Set(Item, intent);
        _ = await harness.CreateRegistrar().ConvergeAsync(Item);
        harness.SchedulerFor(actorId).LookupFailure = new HttpRequestException("Synthetic lookup outage.");

        ReminderConvergenceResult result = await harness.CreateRegistrar().ConvergeAsync(Item);

        result.Armed.ShouldBe(1);
        harness.SchedulerFor(actorId).ArmCalls.ShouldBe(2);
        harness.SchedulerFor(actorId).Armed.ShouldContainKey(ReminderTestHarness.Name(intent));
    }

    /// <summary>The Scheduler due time is calculated from a fresh clock after the authoritative stream fold.</summary>
    [Fact]
    public async Task FutureIntentUsesFreshClockWhenArmed()
    {
        var harness = new ReminderTestHarness();
        string actorId = ReminderTestHarness.ActorId(Item);
        ReminderIntent intent = ReminderTestHarness.Intent(Item, harness.Time.Now.AddHours(2));
        harness.Source.Set(Item, intent);
        harness.Source.OnRead = _ => harness.Time.Advance(TimeSpan.FromHours(1));

        _ = await harness.CreateRegistrar().ConvergeAsync(Item);

        harness.SchedulerFor(actorId).Armed[ReminderTestHarness.Name(intent)].DueTime.ShouldBe(TimeSpan.FromHours(1));
    }

    /// <summary>Item state that holds work but lost its index entry, as after an older index restore, is re-indexed.</summary>
    [Fact]
    public async Task MissingIndexEntryIsRestored()
    {
        var harness = new ReminderTestHarness();
        string actorId = ReminderTestHarness.ActorId(Item);
        harness.Source.Set(Item, ReminderTestHarness.Intent(Item, harness.Time.Now.AddHours(2)));
        _ = await harness.CreateRegistrar().ConvergeAsync(Item);
        harness.Store.SeedRaw(
            harness.Options.StateStoreName,
            ReminderStateKeys.TenantCandidates(harness.Options.ActorTypeName, ReminderTestHarness.Tenant),
            new ReminderTenantCandidates(ReminderTestHarness.Tenant, []));
        harness.ItemState(actorId).ShouldNotBeNull();

        _ = await harness.CreateRegistrar().ConvergeAsync(Item);

        harness.Candidates().ShouldBe([new ReminderCandidate(Item.Domain, Item.Aggregate, actorId)]);
    }

    /// <summary>The fail-closed catch retries discovery for existing unindexed state before acknowledging it.</summary>
    [Fact]
    public async Task FailClosedCatchRestoresDiscoveryAfterIndexConflict()
    {
        var harness = new ReminderTestHarness();
        string actorId = ReminderTestHarness.ActorId(Item);
        ReminderIntent intent = ReminderTestHarness.Intent(Item, harness.Time.Now.AddHours(2));
        harness.Source.Set(Item, intent);
        _ = await harness.CreateRegistrar().ConvergeAsync(Item);
        harness.Store.SeedRaw(
            harness.Options.StateStoreName,
            ReminderStateKeys.TenantCandidates(harness.Options.ActorTypeName, ReminderTestHarness.Tenant),
            new ReminderTenantCandidates(ReminderTestHarness.Tenant, []));
        harness.Options.IndexWriteAttempts = 1;
        bool conflicted = false;
        harness.Store.ConcurrentWriteBeforeTrySave = () =>
        {
            if (conflicted)
            {
                return;
            }

            conflicted = true;
            harness.Store.ConcurrentWriteBeforeTrySave = null;
            harness.Store.SeedRaw(
                harness.Options.StateStoreName,
                ReminderStateKeys.TenantCandidates(harness.Options.ActorTypeName, ReminderTestHarness.Tenant),
                new ReminderTenantCandidates(ReminderTestHarness.Tenant, []));
        };

        ReminderConvergenceResult result = await harness.CreateRegistrar().ConvergeAsync(Item);

        conflicted.ShouldBeTrue();
        result.Unresolved.ShouldBe(1);
        harness.Candidates().ShouldBe([new ReminderCandidate(Item.Domain, Item.Aggregate, actorId)]);
        harness.ItemState(actorId).ShouldNotBeNull();
        harness.SchedulerFor(actorId).ArmCalls.ShouldBe(1);
    }

    /// <summary>An actor collision re-indexes the restored state under its stored target, not the colliding caller.</summary>
    [Fact]
    public async Task ActorCollisionRestoresStoredTargetIndex()
    {
        var harness = new ReminderTestHarness();
        string actorId = ReminderTestHarness.ActorId(Item);
        var foreign = new ReminderItemState(Item.Tenant, "other-domain", Item.Aggregate, 3, [], []);
        harness.SeedItemState(actorId, foreign);
        harness.Source.Set(Item, ReminderTestHarness.Intent(Item, harness.Time.Now.AddHours(2)));

        _ = await harness.CreateRegistrar().ConvergeAsync(Item);

        harness.Candidates().ShouldBe([new ReminderCandidate("other-domain", Item.Aggregate, actorId)]);
    }

    /// <summary>Malformed persisted elements are quarantined and null collections are normalized while current intents converge.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task MalformedPersistedCollectionElementsAreQuarantined(bool nullCollections)
    {
        var harness = new ReminderTestHarness();
        string actorId = ReminderTestHarness.ActorId(Item);
        ReminderIntent intent = ReminderTestHarness.Intent(Item, harness.Time.Now.AddHours(2));
        harness.SeedItemState(actorId, new ReminderItemState(
            Item.Tenant,
            Item.Domain,
            Item.Aggregate,
            3,
            nullCollections ? null! : [null!],
            nullCollections ? null! : [null!]));
        harness.Source.Set(Item, intent);

        ReminderConvergenceResult result = await harness.CreateRegistrar().ConvergeAsync(Item);

        result.Armed.ShouldBe(1);
        result.Quarantined.ShouldBe(nullCollections ? 0 : 2);
        ReminderItemState state = harness.ItemState(actorId).ShouldNotBeNull();
        ReminderEntry entry = state.Entries.ShouldNotBeNull().ShouldHaveSingleItem();
        entry.ReminderName.ShouldBe(ReminderTestHarness.Name(intent));
        entry.Status.ShouldBe(ReminderEntryStatus.Armed);
        state.Quarantine.ShouldNotBeNull();
        if (nullCollections)
        {
            state.Quarantine.ShouldBeEmpty();
        }
        else
        {
            state.Quarantine.Select(static record => record.ReasonCode).Order().ShouldBe([
                "stored-entry-invalid",
                "stored-quarantine-invalid",
            ]);
        }
        state.Quarantine.ShouldAllBe(record => harness.Disposition(actorId, record.EvidenceDigest) != null);
        harness.Candidates().ShouldHaveSingleItem();
    }

    /// <summary>Duplicate persisted reminder identities become audited quarantine before any execution.</summary>
    [Fact]
    public async Task DuplicatePersistedReminderIdentitiesAreQuarantined()
    {
        var harness = new ReminderTestHarness();
        string actorId = ReminderTestHarness.ActorId(Item);
        ReminderIntent intent = ReminderTestHarness.Intent(Item, harness.Time.Now.AddHours(2));
        string name = ReminderTestHarness.Name(intent);
        harness.Source.Set(Item, intent);
        _ = await harness.CreateRegistrar().ConvergeAsync(Item);
        ReminderItemState stored = harness.ItemState(actorId).ShouldNotBeNull();
        ReminderEntry entry = stored.Entries.ShouldHaveSingleItem();
        harness.SeedItemState(actorId, stored with { Entries = [entry, entry] });

        ReminderConvergenceResult result = await harness.CreateRegistrar().ConvergeAsync(Item);

        result.Armed.ShouldBe(0);
        result.Submitted.ShouldBe(0);
        result.Quarantined.ShouldBe(2);
        ReminderItemState quarantined = harness.ItemState(actorId).ShouldNotBeNull();
        quarantined.Entries.ShouldBeEmpty();
        quarantined.Quarantine.Count.ShouldBe(2);
        quarantined.Quarantine.ShouldAllBe(record => record.ReasonCode == "stored-entry-duplicate" && record.ReminderName == name);
        quarantined.Quarantine.ShouldAllBe(record =>
            harness.Disposition(actorId, record.EvidenceDigest) != null
            && harness.Disposition(actorId, record.EvidenceDigest)!.Disposition == ReminderDisposition.Quarantined);
        harness.Submitter.Calls.ShouldBeEmpty();
        harness.SchedulerFor(actorId).Armed.ShouldNotContainKey(name);
        harness.Candidates().ShouldHaveSingleItem();
    }

    /// <summary>A fail-closed error after a durable write reports the reloaded state rather than the turn's stale snapshot.</summary>
    [Fact]
    public async Task ExistingStateFailClosedUsesReloadedSnapshot()
    {
        var harness = new ReminderTestHarness();
        string actorId = ReminderTestHarness.ActorId(Item);
        ReminderIntent colliding = ReminderTestHarness.Intent(Item, harness.Time.Now.AddHours(1), sequence: 3);
        ReminderIntent due = ReminderTestHarness.Intent(Item, harness.Time.Now.AddHours(2), revision: 2, sequence: 4);
        harness.Source.Set(Item, colliding, due);
        _ = await harness.CreateRegistrar().ConvergeAsync(Item);
        harness.Source.Set(Item, colliding with { SourceSequence = 9 }, due);
        harness.Time.Advance(TimeSpan.FromHours(3));
        string itemKey = ReminderStateKeys.Item(harness.Options.ActorTypeName, actorId);
        int itemWrites = 0;
        harness.CoordinatorStore.RejectTrySave = key => string.Equals(key, itemKey, StringComparison.Ordinal)
            && ++itemWrites == 2;

        ReminderConvergenceResult result = await harness.CreateRegistrar().ConvergeAsync(Item);

        result.Unresolved.ShouldBe(1);
        result.Quarantined.ShouldBe(2);
        ReminderItemState state = harness.ItemState(actorId).ShouldNotBeNull();
        state.Entries.Count(static entry => entry.Status != ReminderEntryStatus.Quarantined).ShouldBe(1);
        state.Entries.Count(static entry => entry.Status == ReminderEntryStatus.Quarantined).ShouldBe(1);
        state.Quarantine.ShouldHaveSingleItem();
    }

    /// <summary>Without a durable audit record a durable receipt does not release the witness; it is retried after backoff.</summary>
    [Fact]
    public async Task UnwritableAuditKeepsReceiptWitnessRetrying()
    {
        var harness = new ReminderTestHarness();
        string actorId = ReminderTestHarness.ActorId(Item);
        ReminderIntent intent = ReminderTestHarness.Intent(Item, harness.Time.Now.AddHours(1));
        string name = ReminderTestHarness.Name(intent);
        harness.Source.Set(Item, intent);
        _ = await harness.CreateRegistrar().ConvergeAsync(Item);
        harness.Time.Advance(TimeSpan.FromHours(1));
        harness.CoordinatorStore.FailDispositionWrites = true;

        ReminderDisposition? disposition = await harness.FireAsync(actorId, name);

        disposition.ShouldBe(ReminderDisposition.Retrying);
        harness.Submitter.Receipts.Count.ShouldBe(1);
        ReminderEntry retained = harness.ItemState(actorId).ShouldNotBeNull().Entries.ShouldHaveSingleItem();
        retained.Status.ShouldBe(ReminderEntryStatus.Retrying);
        retained.LastReasonCode.ShouldBe("audit-unavailable");
        harness.SchedulerFor(actorId).Armed[name].DueTime.ShouldBe(TimeSpan.FromSeconds(30));
        harness.Candidates().ShouldHaveSingleItem();
    }

    /// <summary>A mismatched, undefined, or absent receipt is uncertain: nothing is released.</summary>
    [Theory]
    [InlineData("effect-id")]
    [InlineData("disposition")]
    [InlineData("conflict")]
    [InlineData("unavailable")]
    [InlineData("null")]
    public async Task MismatchedReceiptIsRetained(string invalidReceipt)
    {
        var harness = new ReminderTestHarness();
        string actorId = ReminderTestHarness.ActorId(Item);
        ReminderIntent intent = ReminderTestHarness.Intent(Item, harness.Time.Now.AddHours(1));
        harness.Source.Set(Item, intent);
        _ = await harness.CreateRegistrar().ConvergeAsync(Item);
        harness.Time.Advance(TimeSpan.FromHours(1));
        harness.Submitter.ReceiptOverride = receipt => invalidReceipt switch
        {
            "effect-id" => receipt with { EffectId = "NOT-THIS-EFFECT" },
            "disposition" => receipt with { Disposition = (TrustedEffectDisposition)99 },
            "conflict" => receipt with { Disposition = TrustedEffectDisposition.Conflict },
            "unavailable" => receipt with { Disposition = TrustedEffectDisposition.Unavailable },
            _ => null,
        };

        ReminderDisposition? disposition = await harness.FireAsync(actorId, ReminderTestHarness.Name(intent));

        disposition.ShouldBe(ReminderDisposition.Retrying);
        ReminderEntry retained = harness.ItemState(actorId).ShouldNotBeNull().Entries.ShouldHaveSingleItem();
        retained.Status.ShouldBe(ReminderEntryStatus.Retrying);
        retained.LastReasonCode.ShouldBe("receipt-mismatch");
        harness.Candidates().ShouldHaveSingleItem();
        harness.SchedulerFor(actorId).Cancelled.ShouldBeEmpty();
        ReminderDispositionRecord audit = harness.Disposition(actorId, ReminderTestHarness.Name(intent)).ShouldNotBeNull();
        audit.Disposition.ShouldBe(ReminderDisposition.Retrying);
        audit.ReasonCode.ShouldBe("receipt-mismatch");
        audit.TargetDisposition.ShouldBeNull();
    }

    /// <summary>A delegation issuer that throws fails the submission closed as <c>delegation-failed</c>.</summary>
    [Fact]
    public async Task ThrowingDelegationIssuerIsRetained()
    {
        var harness = new ReminderTestHarness();
        string actorId = ReminderTestHarness.ActorId(Item);
        ReminderIntent intent = ReminderTestHarness.Intent(Item, harness.Time.Now.AddHours(1));
        harness.Source.Set(Item, intent);
        _ = await harness.CreateRegistrar().ConvergeAsync(Item);
        harness.Time.Advance(TimeSpan.FromHours(1));
        harness.Tokens.Failure = new HttpRequestException("Synthetic issuer outage.");

        ReminderDisposition? disposition = await harness.FireAsync(actorId, ReminderTestHarness.Name(intent));

        disposition.ShouldBe(ReminderDisposition.Retrying);
        harness.Submitter.Calls.ShouldBeEmpty();
        harness.ItemState(actorId).ShouldNotBeNull().Entries.ShouldHaveSingleItem().LastReasonCode.ShouldBe("delegation-failed");
    }

    /// <summary>Every durable target disposition releases the witness as <c>Submitted</c> and records it.</summary>
    [Theory]
    [InlineData(TrustedEffectDisposition.Success)]
    [InlineData(TrustedEffectDisposition.Rejection)]
    [InlineData(TrustedEffectDisposition.NoOp)]
    [InlineData(TrustedEffectDisposition.Denied)]
    public async Task EveryDurableTargetDispositionReleases(TrustedEffectDisposition targetDisposition)
    {
        var harness = new ReminderTestHarness();
        string actorId = ReminderTestHarness.ActorId(Item);
        ReminderIntent intent = ReminderTestHarness.Intent(Item, harness.Time.Now.AddHours(1));
        string name = ReminderTestHarness.Name(intent);
        harness.Source.Set(Item, intent);
        _ = await harness.CreateRegistrar().ConvergeAsync(Item);
        harness.Time.Advance(TimeSpan.FromHours(1));
        harness.Submitter.Disposition = targetDisposition;

        ReminderDisposition? disposition = await harness.FireAsync(actorId, name);

        disposition.ShouldBe(ReminderDisposition.Submitted);
        ReminderDispositionRecord audit = harness.Disposition(actorId, name).ShouldNotBeNull();
        audit.Disposition.ShouldBe(ReminderDisposition.Submitted);
        audit.TargetDisposition.ShouldBe(targetDisposition);
        harness.ItemState(actorId).ShouldBeNull();
        harness.Candidates().ShouldHaveSingleItem();
    }

    /// <summary>A complete pass prunes items it no longer discovers from readiness; an incomplete pass prunes nothing.</summary>
    [Fact]
    public void RuntimeStatusPrunesOnlyAfterCompletePass()
    {
        var status = new ReminderRuntimeStatus();
        status.RecordItem("wra-A", 1, 0);
        status.RecordItem("wra-B", 0, 2);

        status.CompletePass(DateTimeOffset.UnixEpoch, 1, [], status.BeginPass());

        status.Snapshot().ShouldBe(new ReminderRuntimeSnapshot(true, DateTimeOffset.UnixEpoch, 1, 2, 1, 2));

        status.CompletePass(DateTimeOffset.UnixEpoch.AddMinutes(5), 0, ["wra-A"], status.BeginPass());

        status.Snapshot().ShouldBe(new ReminderRuntimeSnapshot(true, DateTimeOffset.UnixEpoch.AddMinutes(5), 0, 1, 1, 0));
    }

    /// <summary>State restored from an older backup converges to the stream: the stale witness is cancelled, the current one armed.</summary>
    [Fact]
    public async Task RestoredStateConvergesToStream()
    {
        var harness = new ReminderTestHarness();
        string actorId = ReminderTestHarness.ActorId(Item);
        ReminderIntent restored = ReminderTestHarness.Intent(Item, harness.Time.Now.AddHours(1), revision: 1);
        ReminderIntent current = ReminderTestHarness.Intent(Item, harness.Time.Now.AddHours(6), revision: 2, sequence: 5);
        harness.Source.Set(Item, restored);
        _ = await harness.CreateRegistrar().ConvergeAsync(Item);

        harness.Source.Set(Item, current);
        ReminderConvergenceResult result = await harness.CreateRegistrar(new ReminderRuntimeStatus()).ConvergeAsync(Item);

        result.ShouldBe(new ReminderConvergenceResult(1, 0, 1, 0, 0));
        harness.ItemState(actorId).ShouldNotBeNull().Entries.ShouldHaveSingleItem().ReminderName.ShouldBe(ReminderTestHarness.Name(current));
        harness.SchedulerFor(actorId).Armed.Keys.ShouldBe([ReminderTestHarness.Name(current)]);
    }

    /// <summary>A target whose identifiers collide with another item's persisted actor state is quarantined without touching it.</summary>
    [Fact]
    public async Task ActorCollisionIsQuarantined()
    {
        var harness = new ReminderTestHarness();
        string actorId = ReminderTestHarness.ActorId(Item);
        var foreign = new ReminderItemState(Item.Tenant, "other-domain", Item.Aggregate, 3, [], []);
        harness.SeedItemState(actorId, foreign);
        harness.Source.Set(Item, ReminderTestHarness.Intent(Item, harness.Time.Now.AddHours(2)));

        ReminderConvergenceResult result = await harness.CreateRegistrar().ConvergeAsync(Item);

        result.ShouldBe(new ReminderConvergenceResult(0, 0, 0, 0, 1));
        ReminderItemState state = harness.ItemState(actorId).ShouldNotBeNull();
        state.Domain.ShouldBe("other-domain");
        state.Quarantine.ShouldHaveSingleItem().ReasonCode.ShouldBe("actor-collision");
        harness.SchedulerFor(actorId).Armed.ShouldBeEmpty();
    }

    /// <summary>
    /// Attempt counters at <see cref="int.MaxValue"/> saturate instead of wrapping negative on every increment path,
    /// so subsequent loads accept the witness and recovery succeeds cleanly.
    /// </summary>
    /// <param name="path">The coordinator retry increment path under test.</param>
    [Theory]
    [InlineData("obsolete-audit-failed")]
    [InlineData("quarantine-audit-failed")]
    [InlineData("registered-audit-failed")]
    [InlineData("stale-audit-failed")]
    [InlineData("stale-cancel-failed")]
    [InlineData("settle-retrying")]
    [InlineData("settle-denied")]
    [InlineData("settle-cancel-failed")]
    public async Task AttemptsAtIntMaxValueSaturatesAndReloadsCleanly(string path)
    {
        var harness = new ReminderTestHarness();
        string actorId = ReminderTestHarness.ActorId(Item);
        ReminderIntent intent = ReminderTestHarness.Intent(Item, harness.Time.Now.AddHours(1));
        string name = ReminderTestHarness.Name(intent);
        harness.Source.Set(Item, intent);
        _ = await harness.CreateRegistrar().ConvergeAsync(Item);

        ReminderItemState seeded = harness.ItemState(actorId).ShouldNotBeNull();
        ReminderEntry entry = seeded.Entries.ShouldHaveSingleItem();
        ReminderEntryStatus initialStatus = path == "registered-audit-failed"
            ? ReminderEntryStatus.Pending
            : ReminderEntryStatus.Armed;
        harness.SeedItemState(actorId, seeded with
        {
            Entries = [entry with { Status = initialStatus, Attempts = int.MaxValue }],
        });

        switch (path)
        {
            case "obsolete-audit-failed":
                harness.Source.Set(Item);
                harness.CoordinatorStore.FailDispositionWrites = true;
                _ = await harness.CreateRegistrar().ConvergeAsync(Item);
                break;

            case "quarantine-audit-failed":
                harness.Source.Set(Item, intent with { SourceSequence = 9 });
                harness.CoordinatorStore.FailDispositionWrites = true;
                _ = await harness.CreateRegistrar().ConvergeAsync(Item);
                break;

            case "registered-audit-failed":
                harness.CoordinatorStore.FailDispositionWrites = true;
                _ = await harness.CreateRegistrar().ConvergeAsync(Item);
                break;

            case "stale-audit-failed":
                harness.Source.Set(Item, ReminderTestHarness.Intent(Item, harness.Time.Now.AddHours(8), revision: 2, sequence: 6));
                harness.Time.Advance(TimeSpan.FromHours(1));
                harness.CoordinatorStore.FailDispositionWrites = true;
                (await harness.FireAsync(actorId, name)).ShouldBe(ReminderDisposition.Retrying);
                break;

            case "stale-cancel-failed":
                harness.Source.Set(Item, ReminderTestHarness.Intent(Item, harness.Time.Now.AddHours(8), revision: 2, sequence: 6));
                harness.Time.Advance(TimeSpan.FromHours(1));
                harness.SchedulerFor(actorId).CancelFailure = new InvalidOperationException("Synthetic Scheduler outage.");
                (await harness.FireAsync(actorId, name)).ShouldBe(ReminderDisposition.Retrying);
                break;

            case "settle-retrying":
                harness.Time.Advance(TimeSpan.FromHours(1));
                harness.Submitter.FailuresRemaining = 1;
                (await harness.FireAsync(actorId, name)).ShouldBe(ReminderDisposition.Retrying);
                break;

            case "settle-denied":
                harness.Time.Advance(TimeSpan.FromHours(1));
                harness.Options.Purposes.Clear();
                (await harness.FireAsync(actorId, name)).ShouldBe(ReminderDisposition.Denied);
                harness.Disposition(actorId, name).ShouldNotBeNull().Attempts.ShouldBe(int.MaxValue);
                break;

            case "settle-cancel-failed":
                harness.Time.Advance(TimeSpan.FromHours(1));
                harness.SchedulerFor(actorId).CancelFailure = new InvalidOperationException("Synthetic Scheduler outage.");
                (await harness.FireAsync(actorId, name)).ShouldBe(ReminderDisposition.Retrying);
                break;

            default:
                throw new InvalidOperationException($"Unknown path '{path}'.");
        }

        ReminderItemState afterFailure = harness.ItemState(actorId).ShouldNotBeNull();
        ReminderEntry retained = afterFailure.Entries.Single(candidate => candidate.ReminderName == name);
        retained.Attempts.ShouldBe(int.MaxValue);
        afterFailure.Quarantine.ShouldNotContain(record => record.ReasonCode == "stored-entry-invalid");

        // Recover the fault and reload through a fresh coordinator to verify LoadAsync accepts the saturated counter.
        harness.CoordinatorStore.FailDispositionWrites = false;
        harness.SchedulerFor(actorId).CancelFailure = null;
        harness.Submitter.FailuresRemaining = 0;
        harness.Options.Purposes[EffectKindCatalog.DateResume] = ReminderTestHarness.DatePurpose;
        harness.Time.Advance(harness.Options.RetryMaxDelay);

        switch (path)
        {
            case "obsolete-audit-failed":
                _ = await harness.CreateRegistrar(new ReminderRuntimeStatus()).ConvergeAsync(Item);
                harness.ItemState(actorId).ShouldBeNull();
                break;

            case "quarantine-audit-failed":
                _ = await harness.CreateRegistrar(new ReminderRuntimeStatus()).ConvergeAsync(Item);
                ReminderItemState quarantined = harness.ItemState(actorId).ShouldNotBeNull();
                quarantined.Entries.ShouldHaveSingleItem().Status.ShouldBe(ReminderEntryStatus.Quarantined);
                quarantined.Entries.ShouldHaveSingleItem().Attempts.ShouldBe(int.MaxValue);
                quarantined.Quarantine.ShouldNotContain(record => record.ReasonCode == "stored-entry-invalid");
                break;

            case "registered-audit-failed":
                _ = await harness.CreateRegistrar(new ReminderRuntimeStatus()).ConvergeAsync(Item);
                ReminderItemState armed = harness.ItemState(actorId).ShouldNotBeNull();
                armed.Entries.ShouldHaveSingleItem().Status.ShouldBe(ReminderEntryStatus.Armed);
                armed.Entries.ShouldHaveSingleItem().Attempts.ShouldBe(int.MaxValue);
                armed.Quarantine.ShouldBeEmpty();
                break;

            case "stale-audit-failed":
            case "stale-cancel-failed":
                (await harness.FireAsync(actorId, name, new ReminderRuntimeStatus())).ShouldBe(ReminderDisposition.Stale);
                ReminderItemState replaced = harness.ItemState(actorId).ShouldNotBeNull();
                replaced.Entries.ShouldHaveSingleItem().ReminderName.ShouldNotBe(name);
                replaced.Quarantine.ShouldBeEmpty();
                break;

            case "settle-retrying":
            case "settle-denied":
            case "settle-cancel-failed":
                (await harness.FireAsync(actorId, name, new ReminderRuntimeStatus())).ShouldBe(ReminderDisposition.Submitted);
                harness.ItemState(actorId).ShouldBeNull();
                harness.Disposition(actorId, name).ShouldNotBeNull().Attempts.ShouldBe(int.MaxValue);
                break;
        }
    }

    /// <summary>
    /// A convergence-created quarantine record is logged at Error, audited with its original timestamp,
    /// and cancelled in the Scheduler once; subsequent convergence passes do not repeat any of those actions.
    /// </summary>
    /// <param name="withReminderName">Whether the quarantined record carries an orphaned reminder name.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task StoredQuarantineRecordIsNotReauditedReloggedOrRecancelledAcrossConvergences(bool withReminderName)
    {
        var harness = new ReminderTestHarness();
        string actorId = ReminderTestHarness.ActorId(Item);
        DateTimeOffset initialTime = harness.Time.Now;
        ReminderIntent intent = ReminderTestHarness.Intent(Item, initialTime.AddHours(1));
        string? affectedName = null;
        if (withReminderName)
        {
            affectedName = ReminderTestHarness.Name(intent);
            harness.Source.Set(Item, intent, intent with { Payload = [1] });
            await harness.SchedulerFor(actorId).ArmAsync(affectedName, TimeSpan.FromHours(1), harness.Options.RetryMaxDelay, CancellationToken.None);
        }
        else
        {
            harness.Source.Set(Item, intent with { Payload = null! });
        }

        int dispositionSaves = 0;
        harness.CoordinatorStore.BeforeSave = key =>
        {
            if (key.Contains(":disposition:", StringComparison.Ordinal))
            {
                dispositionSaves++;
            }
        };
        int cancelAttempts = 0;
        FakeReminderScheduler scheduler = harness.SchedulerFor(actorId);
        scheduler.OnCancel = () => cancelAttempts++;
        var logger = new ReminderDiagnosticLogger<ReminderCoordinator>();
        ReminderCoordinator coordinator = CreateLoggedCoordinator(harness, logger);

        ReminderConvergenceResult first = await coordinator.ConvergeAsync(actorId, Item, scheduler, CancellationToken.None);

        int expectedRecords = withReminderName ? 2 : 1;
        first.Quarantined.ShouldBe(expectedRecords);
        ReminderItemState afterFirst = harness.ItemState(actorId).ShouldNotBeNull();
        afterFirst.Quarantine.Count.ShouldBe(expectedRecords);
        afterFirst.Quarantine.ShouldAllBe(record => record.DispositionAudited);
        afterFirst.Quarantine.ShouldAllBe(record => record.SchedulerCancelled == withReminderName);
        dispositionSaves.ShouldBe(expectedRecords);
        logger.Entries.Count(static entry => entry.EventId.Id == 200207 && entry.Level == LogLevel.Error).ShouldBe(expectedRecords);
        cancelAttempts.ShouldBe(withReminderName ? 1 : 0);
        if (affectedName is not null)
        {
            scheduler.Armed.ShouldNotContainKey(affectedName);
        }

        foreach (ReminderQuarantineRecord record in afterFirst.Quarantine)
        {
            ReminderDispositionRecord audit = harness.Disposition(actorId, record.EvidenceDigest).ShouldNotBeNull();
            audit.Disposition.ShouldBe(ReminderDisposition.Quarantined);
            audit.RecordedAt.ShouldBe(initialTime);
        }

        long versionAfterFirst = afterFirst.Version;

        // Advance time across multiple reconciliation passes and verify complete idempotency.
        for (int pass = 0; pass < 3; pass++)
        {
            harness.Time.Advance(TimeSpan.FromMinutes(5));
            ReminderConvergenceResult next = await CreateLoggedCoordinator(harness, logger)
                .ConvergeAsync(actorId, Item, scheduler, CancellationToken.None);
            next.Quarantined.ShouldBe(expectedRecords);
        }

        dispositionSaves.ShouldBe(expectedRecords);
        logger.Entries.Count(static entry => entry.EventId.Id == 200207 && entry.Level == LogLevel.Error).ShouldBe(expectedRecords);
        cancelAttempts.ShouldBe(withReminderName ? 1 : 0);
        ReminderItemState afterSubsequent = harness.ItemState(actorId).ShouldNotBeNull();
        afterSubsequent.Version.ShouldBe(versionAfterFirst);
        foreach (ReminderQuarantineRecord record in afterSubsequent.Quarantine)
        {
            harness.Disposition(actorId, record.EvidenceDigest).ShouldNotBeNull().RecordedAt.ShouldBe(initialTime);
        }
    }

    /// <summary>
    /// A quarantine record created by <c>LoadAsync</c> repair is audited, logged at Error, and cancelled once
    /// on the first convergence pass, and skipped on subsequent passes with its original timestamp preserved.
    /// </summary>
    [Fact]
    public async Task LoadRepairQuarantineRecordIsReconciledOnceAcrossConvergences()
    {
        var harness = new ReminderTestHarness();
        string actorId = ReminderTestHarness.ActorId(Item);
        ReminderIntent intent = ReminderTestHarness.Intent(Item, harness.Time.Now.AddHours(2));
        string name = ReminderTestHarness.Name(intent);
        harness.Source.Set(Item, intent);
        _ = await harness.CreateRegistrar().ConvergeAsync(Item);

        // Corrupt the stored entry so LoadAsync repairs it into stored-entry-invalid on the next turn.
        ReminderItemState stored = harness.ItemState(actorId).ShouldNotBeNull();
        ReminderEntry original = stored.Entries.ShouldHaveSingleItem();
        harness.SeedItemState(actorId, stored with { Entries = [original with { DueUtc = original.DueUtc.AddDays(1) }] });
        harness.Time.Advance(TimeSpan.FromMinutes(10));
        DateTimeOffset repairTime = harness.Time.Now;

        int dispositionSaves = 0;
        harness.CoordinatorStore.BeforeSave = key =>
        {
            if (key.Contains(":disposition:", StringComparison.Ordinal))
            {
                dispositionSaves++;
            }
        };
        int cancelAttempts = 0;
        FakeReminderScheduler scheduler = harness.SchedulerFor(actorId);
        scheduler.OnCancel = () => cancelAttempts++;
        var logger = new ReminderDiagnosticLogger<ReminderCoordinator>();

        ReminderConvergenceResult first = await CreateLoggedCoordinator(harness, logger)
            .ConvergeAsync(actorId, Item, scheduler, CancellationToken.None);

        first.Quarantined.ShouldBe(1);
        ReminderItemState afterFirst = harness.ItemState(actorId).ShouldNotBeNull();
        ReminderQuarantineRecord record = afterFirst.Quarantine.ShouldHaveSingleItem();
        record.ReasonCode.ShouldBe("stored-entry-invalid");
        record.ReminderName.ShouldBe(name);
        record.RecordedAt.ShouldBe(repairTime);
        record.DispositionAudited.ShouldBeTrue();
        record.SchedulerCancelled.ShouldBeTrue();
        dispositionSaves.ShouldBe(1);
        cancelAttempts.ShouldBe(1);
        scheduler.Armed.ShouldNotContainKey(name);
        logger.Entries.Where(static entry => entry.EventId.Id == 200207 && entry.Level == LogLevel.Error).ShouldHaveSingleItem();
        harness.Disposition(actorId, record.EvidenceDigest).ShouldNotBeNull().RecordedAt.ShouldBe(repairTime);

        long versionAfterFirst = afterFirst.Version;

        harness.Time.Advance(TimeSpan.FromMinutes(15));
        ReminderConvergenceResult second = await CreateLoggedCoordinator(harness, logger)
            .ConvergeAsync(actorId, Item, scheduler, CancellationToken.None);

        second.Quarantined.ShouldBe(1);
        dispositionSaves.ShouldBe(1);
        cancelAttempts.ShouldBe(1);
        logger.Entries.Where(static entry => entry.EventId.Id == 200207 && entry.Level == LogLevel.Error).ShouldHaveSingleItem();
        harness.ItemState(actorId).ShouldNotBeNull().Version.ShouldBe(versionAfterFirst);
        harness.Disposition(actorId, record.EvidenceDigest).ShouldNotBeNull().RecordedAt.ShouldBe(repairTime);
    }

    /// <summary>
    /// When the audit store fails on pass 1 and recovers on pass 2, pass 2 retries auditing with the record's
    /// original quarantine timestamp and cancels the orphaned reminder; pass 3 repeats neither.
    /// </summary>
    [Fact]
    public async Task QuarantineAuditFailureRetriesWithOriginalTimestampAndStopsOnceAudited()
    {
        var harness = new ReminderTestHarness();
        string actorId = ReminderTestHarness.ActorId(Item);
        ReminderIntent intent = ReminderTestHarness.Intent(Item, harness.Time.Now.AddHours(2));
        string name = ReminderTestHarness.Name(intent);
        harness.Source.Set(Item, intent);
        _ = await harness.CreateRegistrar().ConvergeAsync(Item);

        // Corrupt the stored entry so LoadAsync creates an unaudited quarantine record with ReminderName.
        ReminderItemState stored = harness.ItemState(actorId).ShouldNotBeNull();
        ReminderEntry original = stored.Entries.ShouldHaveSingleItem();
        harness.SeedItemState(actorId, stored with { Entries = [original with { DueUtc = original.DueUtc.AddDays(1) }] });
        harness.Time.Advance(TimeSpan.FromMinutes(5));
        DateTimeOffset originalQuarantineTime = harness.Time.Now;

        int dispositionSaves = 0;
        harness.CoordinatorStore.BeforeSave = key =>
        {
            if (key.Contains(":disposition:", StringComparison.Ordinal))
            {
                dispositionSaves++;
            }
        };
        int cancelAttempts = 0;
        FakeReminderScheduler scheduler = harness.SchedulerFor(actorId);
        scheduler.OnCancel = () => cancelAttempts++;
        var logger = new ReminderDiagnosticLogger<ReminderCoordinator>();

        // Pass 1: audit store is unavailable.
        harness.CoordinatorStore.FailDispositionWrites = true;
        ReminderConvergenceResult pass1 = await CreateLoggedCoordinator(harness, logger)
            .ConvergeAsync(actorId, Item, scheduler, CancellationToken.None);

        pass1.Quarantined.ShouldBe(1);
        ReminderQuarantineRecord afterPass1 = harness.ItemState(actorId).ShouldNotBeNull().Quarantine.ShouldHaveSingleItem();
        afterPass1.RecordedAt.ShouldBe(originalQuarantineTime);
        afterPass1.DispositionAudited.ShouldBeFalse();
        afterPass1.SchedulerCancelled.ShouldBeFalse();
        harness.Disposition(actorId, afterPass1.EvidenceDigest).ShouldBeNull();
        logger.Entries.ShouldNotContain(static entry => entry.EventId.Id == 200207);
        logger.Entries.ShouldContain(static entry => entry.EventId.Id == 200217 && entry.Level == LogLevel.Warning);
        cancelAttempts.ShouldBe(0);
        scheduler.Armed.ShouldContainKey(name);

        // Pass 2: audit store recovers later; original RecordedAt must be preserved.
        harness.CoordinatorStore.FailDispositionWrites = false;
        harness.Time.Advance(TimeSpan.FromMinutes(10));
        ReminderConvergenceResult pass2 = await CreateLoggedCoordinator(harness, logger)
            .ConvergeAsync(actorId, Item, scheduler, CancellationToken.None);

        pass2.Quarantined.ShouldBe(1);
        ReminderItemState afterPass2 = harness.ItemState(actorId).ShouldNotBeNull();
        ReminderQuarantineRecord reconciled = afterPass2.Quarantine.ShouldHaveSingleItem();
        reconciled.RecordedAt.ShouldBe(originalQuarantineTime);
        reconciled.DispositionAudited.ShouldBeTrue();
        reconciled.SchedulerCancelled.ShouldBeTrue();
        ReminderDispositionRecord audit = harness.Disposition(actorId, reconciled.EvidenceDigest).ShouldNotBeNull();
        audit.Disposition.ShouldBe(ReminderDisposition.Quarantined);
        audit.RecordedAt.ShouldBe(originalQuarantineTime);
        logger.Entries.Where(static entry => entry.EventId.Id == 200207 && entry.Level == LogLevel.Error).ShouldHaveSingleItem();
        cancelAttempts.ShouldBe(1);
        scheduler.Armed.ShouldNotContainKey(name);

        int savesAfterPass2 = dispositionSaves;
        long versionAfterPass2 = afterPass2.Version;

        // Pass 3: already audited and cancelled; nothing is repeated.
        harness.Time.Advance(TimeSpan.FromMinutes(10));
        ReminderConvergenceResult pass3 = await CreateLoggedCoordinator(harness, logger)
            .ConvergeAsync(actorId, Item, scheduler, CancellationToken.None);

        pass3.Quarantined.ShouldBe(1);
        dispositionSaves.ShouldBe(savesAfterPass2);
        cancelAttempts.ShouldBe(1);
        logger.Entries.Where(static entry => entry.EventId.Id == 200207 && entry.Level == LogLevel.Error).ShouldHaveSingleItem();
        harness.ItemState(actorId).ShouldNotBeNull().Version.ShouldBe(versionAfterPass2);
        harness.Disposition(actorId, reconciled.EvidenceDigest).ShouldNotBeNull().RecordedAt.ShouldBe(originalQuarantineTime);
    }

    /// <summary>
    /// When audit succeeds on pass 1 but Scheduler cancellation fails, pass 2 retries cancellation without
    /// overwriting the original disposition timestamp or re-logging Error; pass 3 does neither.
    /// </summary>
    [Fact]
    public async Task QuarantineCancelFailureRetriesCancellationWithoutReauditingOrRelogging()
    {
        var harness = new ReminderTestHarness();
        string actorId = ReminderTestHarness.ActorId(Item);
        ReminderIntent intent = ReminderTestHarness.Intent(Item, harness.Time.Now.AddHours(2));
        string name = ReminderTestHarness.Name(intent);
        harness.Source.Set(Item, intent);
        _ = await harness.CreateRegistrar().ConvergeAsync(Item);

        ReminderItemState stored = harness.ItemState(actorId).ShouldNotBeNull();
        ReminderEntry original = stored.Entries.ShouldHaveSingleItem();
        harness.SeedItemState(actorId, stored with { Entries = [original with { DueUtc = original.DueUtc.AddDays(1) }] });
        harness.Time.Advance(TimeSpan.FromMinutes(5));
        DateTimeOffset originalQuarantineTime = harness.Time.Now;

        int dispositionSaves = 0;
        harness.CoordinatorStore.BeforeSave = key =>
        {
            if (key.Contains(":disposition:", StringComparison.Ordinal))
            {
                dispositionSaves++;
            }
        };
        int cancelAttempts = 0;
        FakeReminderScheduler scheduler = harness.SchedulerFor(actorId);
        scheduler.OnCancel = () => cancelAttempts++;
        var logger = new ReminderDiagnosticLogger<ReminderCoordinator>();

        // Pass 1: audit succeeds, but Scheduler cancellation fails.
        scheduler.CancelFailure = new InvalidOperationException("Synthetic Scheduler outage.");
        ReminderConvergenceResult pass1 = await CreateLoggedCoordinator(harness, logger)
            .ConvergeAsync(actorId, Item, scheduler, CancellationToken.None);

        pass1.Quarantined.ShouldBe(1);
        ReminderQuarantineRecord afterPass1 = harness.ItemState(actorId).ShouldNotBeNull().Quarantine.ShouldHaveSingleItem();
        afterPass1.DispositionAudited.ShouldBeTrue();
        afterPass1.SchedulerCancelled.ShouldBeFalse();
        dispositionSaves.ShouldBe(1);
        cancelAttempts.ShouldBe(1);
        scheduler.Armed.ShouldContainKey(name);
        logger.Entries.Where(static entry => entry.EventId.Id == 200207 && entry.Level == LogLevel.Error).ShouldHaveSingleItem();
        logger.Entries.ShouldContain(static entry => entry.EventId.Id == 200215 && entry.Level == LogLevel.Warning);
        harness.Disposition(actorId, afterPass1.EvidenceDigest).ShouldNotBeNull().RecordedAt.ShouldBe(originalQuarantineTime);

        // Pass 2: Scheduler recovers; cancellation retries without re-auditing or re-logging Error.
        scheduler.CancelFailure = null;
        harness.Time.Advance(TimeSpan.FromMinutes(10));
        ReminderConvergenceResult pass2 = await CreateLoggedCoordinator(harness, logger)
            .ConvergeAsync(actorId, Item, scheduler, CancellationToken.None);

        pass2.Quarantined.ShouldBe(1);
        ReminderItemState afterPass2 = harness.ItemState(actorId).ShouldNotBeNull();
        ReminderQuarantineRecord completed = afterPass2.Quarantine.ShouldHaveSingleItem();
        completed.DispositionAudited.ShouldBeTrue();
        completed.SchedulerCancelled.ShouldBeTrue();
        dispositionSaves.ShouldBe(1);
        cancelAttempts.ShouldBe(2);
        scheduler.Armed.ShouldNotContainKey(name);
        logger.Entries.Where(static entry => entry.EventId.Id == 200207 && entry.Level == LogLevel.Error).ShouldHaveSingleItem();
        harness.Disposition(actorId, completed.EvidenceDigest).ShouldNotBeNull().RecordedAt.ShouldBe(originalQuarantineTime);

        long versionAfterPass2 = afterPass2.Version;

        // Pass 3: neither audit nor cancellation repeats.
        harness.Time.Advance(TimeSpan.FromMinutes(10));
        ReminderConvergenceResult pass3 = await CreateLoggedCoordinator(harness, logger)
            .ConvergeAsync(actorId, Item, scheduler, CancellationToken.None);

        pass3.Quarantined.ShouldBe(1);
        dispositionSaves.ShouldBe(1);
        cancelAttempts.ShouldBe(2);
        logger.Entries.Where(static entry => entry.EventId.Id == 200207 && entry.Level == LogLevel.Error).ShouldHaveSingleItem();
        harness.ItemState(actorId).ShouldNotBeNull().Version.ShouldBe(versionAfterPass2);
        harness.Disposition(actorId, completed.EvidenceDigest).ShouldNotBeNull().RecordedAt.ShouldBe(originalQuarantineTime);
    }

    /// <summary>
    /// A legacy persisted quarantine record deserialized from version-one JSON without completion flags passes
    /// validation, preserves any existing disposition timestamp without re-logging Error, and reconciles cleanly.
    /// </summary>
    /// <param name="existingDisposition">Whether an audit disposition already exists in the store before convergence.</param>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task LegacyPersistedQuarantineRecordReconcilesCleanlyWithoutOverwritingOriginalTimestamp(bool existingDisposition)
    {
        var harness = new ReminderTestHarness();
        string actorId = ReminderTestHarness.ActorId(Item);
        DateTimeOffset legacyRecordedAt = harness.Time.Now;
        DateTimeOffset existingDispositionAt = legacyRecordedAt.AddMinutes(1);
        ReminderIntent intent = ReminderTestHarness.Intent(Item, legacyRecordedAt.AddHours(2));
        string name = ReminderTestHarness.Name(intent);
        string digest = actorId[4..];

        // Deserialize a version-one JSON document that omits dispositionAudited and schedulerCancelled.
        string legacyJson = $$"""
            {"tenant":"{{Item.Tenant}}","domain":"{{Item.Domain}}","aggregate":"{{Item.Aggregate}}","version":3,"entries":[],"quarantine":[{"evidenceDigest":"{{digest}}","reasonCode":"witness-collision","reminderName":"{{name}}","recordedAt":"{{legacyRecordedAt:O}}"}]}
            """;
        ReminderItemState legacyState = JsonSerializer.Deserialize<ReminderItemState>(legacyJson, JsonSerializerOptions.Web).ShouldNotBeNull();
        legacyState.Quarantine.ShouldHaveSingleItem().DispositionAudited.ShouldBeFalse();
        legacyState.Quarantine.ShouldHaveSingleItem().SchedulerCancelled.ShouldBeFalse();

        harness.SeedItemState(actorId, legacyState);
        harness.Source.Set(Item);
        await harness.SchedulerFor(actorId).ArmAsync(name, TimeSpan.FromHours(2), harness.Options.RetryMaxDelay, CancellationToken.None);
        if (existingDisposition)
        {
            harness.Store.SeedRaw(
                harness.Options.StateStoreName,
                ReminderStateKeys.Disposition(harness.Options.ActorTypeName, actorId, digest),
                new ReminderDispositionRecord(
                    Item.Tenant,
                    actorId,
                    digest,
                    ReminderDisposition.Quarantined,
                    "witness-collision",
                    null,
                    null,
                    false,
                    0,
                    existingDispositionAt));
        }

        int dispositionSaves = 0;
        harness.CoordinatorStore.BeforeSave = key =>
        {
            if (key.Contains(":disposition:", StringComparison.Ordinal))
            {
                dispositionSaves++;
            }
        };
        int cancelAttempts = 0;
        FakeReminderScheduler scheduler = harness.SchedulerFor(actorId);
        scheduler.OnCancel = () => cancelAttempts++;
        var logger = new ReminderDiagnosticLogger<ReminderCoordinator>();

        // Pass 1 after upgrade.
        harness.Time.Advance(TimeSpan.FromHours(1));
        ReminderConvergenceResult pass1 = await CreateLoggedCoordinator(harness, logger)
            .ConvergeAsync(actorId, Item, scheduler, CancellationToken.None);

        pass1.Quarantined.ShouldBe(1);
        ReminderItemState afterPass1 = harness.ItemState(actorId).ShouldNotBeNull();
        ReminderQuarantineRecord upgraded = afterPass1.Quarantine.ShouldHaveSingleItem();
        upgraded.EvidenceDigest.ShouldBe(digest);
        upgraded.ReasonCode.ShouldBe("witness-collision");
        upgraded.RecordedAt.ShouldBe(legacyRecordedAt);
        upgraded.DispositionAudited.ShouldBeTrue();
        upgraded.SchedulerCancelled.ShouldBeTrue();

        DateTimeOffset expectedTimestamp = existingDisposition ? existingDispositionAt : legacyRecordedAt;
        harness.Disposition(actorId, digest).ShouldNotBeNull().RecordedAt.ShouldBe(expectedTimestamp);
        dispositionSaves.ShouldBe(existingDisposition ? 0 : 1);
        logger.Entries.Count(static entry => entry.EventId.Id == 200207 && entry.Level == LogLevel.Error).ShouldBe(existingDisposition ? 0 : 1);
        cancelAttempts.ShouldBe(1);
        scheduler.Armed.ShouldNotContainKey(name);

        long versionAfterPass1 = afterPass1.Version;

        // Pass 2 after upgrade: completely quiet.
        harness.Time.Advance(TimeSpan.FromHours(1));
        ReminderConvergenceResult pass2 = await CreateLoggedCoordinator(harness, logger)
            .ConvergeAsync(actorId, Item, scheduler, CancellationToken.None);

        pass2.Quarantined.ShouldBe(1);
        dispositionSaves.ShouldBe(existingDisposition ? 0 : 1);
        logger.Entries.Count(static entry => entry.EventId.Id == 200207 && entry.Level == LogLevel.Error).ShouldBe(existingDisposition ? 0 : 1);
        cancelAttempts.ShouldBe(1);
        harness.ItemState(actorId).ShouldNotBeNull().Version.ShouldBe(versionAfterPass1);
        harness.Disposition(actorId, digest).ShouldNotBeNull().RecordedAt.ShouldBe(expectedTimestamp);
    }

    /// <summary>Repeated actor-collision convergences do not re-audit, re-log Error, or overwrite the original disposition time.</summary>
    [Fact]
    public async Task ActorCollisionQuarantineIsNotReauditedOrReloggedAcrossConvergences()
    {
        var harness = new ReminderTestHarness();
        string actorId = ReminderTestHarness.ActorId(Item);
        DateTimeOffset initialTime = harness.Time.Now;
        var foreign = new ReminderItemState(Item.Tenant, "other-domain", Item.Aggregate, 3, [], []);
        harness.SeedItemState(actorId, foreign);
        harness.Source.Set(Item, ReminderTestHarness.Intent(Item, initialTime.AddHours(2)));

        int dispositionSaves = 0;
        harness.CoordinatorStore.BeforeSave = key =>
        {
            if (key.Contains(":disposition:", StringComparison.Ordinal))
            {
                dispositionSaves++;
            }
        };
        var logger = new ReminderDiagnosticLogger<ReminderCoordinator>();

        ReminderConvergenceResult first = await CreateLoggedCoordinator(harness, logger)
            .ConvergeAsync(actorId, Item, harness.SchedulerFor(actorId), CancellationToken.None);

        first.Quarantined.ShouldBe(1);
        ReminderItemState afterFirst = harness.ItemState(actorId).ShouldNotBeNull();
        ReminderQuarantineRecord record = afterFirst.Quarantine.ShouldHaveSingleItem();
        record.ReasonCode.ShouldBe("actor-collision");
        record.DispositionAudited.ShouldBeTrue();
        dispositionSaves.ShouldBe(1);
        logger.Entries.Where(static entry => entry.EventId.Id == 200207 && entry.Level == LogLevel.Error).ShouldHaveSingleItem();
        harness.Disposition(actorId, record.EvidenceDigest).ShouldNotBeNull().RecordedAt.ShouldBe(initialTime);

        long versionAfterFirst = afterFirst.Version;

        harness.Time.Advance(TimeSpan.FromMinutes(15));
        ReminderConvergenceResult second = await CreateLoggedCoordinator(harness, logger)
            .ConvergeAsync(actorId, Item, harness.SchedulerFor(actorId), CancellationToken.None);

        second.Quarantined.ShouldBe(1);
        dispositionSaves.ShouldBe(1);
        logger.Entries.Where(static entry => entry.EventId.Id == 200207 && entry.Level == LogLevel.Error).ShouldHaveSingleItem();
        harness.ItemState(actorId).ShouldNotBeNull().Version.ShouldBe(versionAfterFirst);
        harness.Disposition(actorId, record.EvidenceDigest).ShouldNotBeNull().RecordedAt.ShouldBe(initialTime);
    }

    /// <summary>
    /// A transient compare-and-swap conflict during the initial <c>LoadAsync</c> repair write enters
    /// <c>ConvergeAsync</c>'s fail-closed handling: it logs <c>FailedClosed</c> with <c>state-conflict</c>,
    /// re-ensures discovery, updates readiness status, and acknowledges the repaired durable state.
    /// </summary>
    [Fact]
    public async Task InitialLoadRepairTransientConflictIsHandledByFailClosedRecovery()
    {
        var harness = new ReminderTestHarness();
        string actorId = ReminderTestHarness.ActorId(Item);
        string itemKey = ReminderStateKeys.Item(harness.Options.ActorTypeName, actorId);
        ReminderIntent intent = ReminderTestHarness.Intent(Item, harness.Time.Now.AddHours(2));
        harness.Source.Set(Item, intent);
        _ = await harness.CreateRegistrar().ConvergeAsync(Item);

        // Seed a corrupt persisted entry that forces LoadAsync to perform a repair write, and clear discovery.
        ReminderItemState original = harness.ItemState(actorId).ShouldNotBeNull();
        ReminderEntry corrupt = original.Entries.Single() with { SourceSequence = 0 };
        harness.SeedItemState(actorId, original with { Entries = [corrupt] });
        await harness.CreateIndex().RemoveCandidateAsync(Item, actorId, CancellationToken.None);
        harness.Candidates().ShouldBeEmpty();

        int itemTrySaves = 0;
        harness.CoordinatorStore.RejectTrySave = key => key == itemKey && ++itemTrySaves == 1;
        var status = new ReminderRuntimeStatus();
        var logger = new ReminderDiagnosticLogger<ReminderCoordinator>();

        ReminderConvergenceResult result = await CreateLoggedCoordinator(harness, logger, status: status)
            .ConvergeAsync(actorId, Item, harness.SchedulerFor(actorId), CancellationToken.None);

        result.ShouldBe(new ReminderConvergenceResult(0, 0, 0, 1, 1));
        itemTrySaves.ShouldBe(2);
        var entry = logger.Entries.Single(static e => e.EventId.Id == 200214);
        entry.Level.ShouldBe(LogLevel.Warning);
        entry.Fields["ActorId"].ShouldBe(actorId);
        entry.Fields["ReasonCode"].ShouldBe("state-conflict");
        entry.Fields["ExceptionType"].ShouldBe(nameof(ReminderFailClosedException));
        harness.Candidates().ShouldHaveSingleItem().ActorId.ShouldBe(actorId);
        status.Snapshot().UnresolvedItems.ShouldBe(1);
        status.Snapshot().Unresolved.ShouldBe(1);
        status.Snapshot().Quarantined.ShouldBe(1);
        harness.ItemState(actorId).ShouldNotBeNull().Quarantine.ShouldHaveSingleItem().ReasonCode.ShouldBe("stored-entry-invalid");
    }

    /// <summary>
    /// A persistent compare-and-swap conflict on the initial <c>LoadAsync</c> repair write (so catch-block reload
    /// also fails) still logs <c>FailedClosed</c> once with <c>state-conflict</c>, re-ensures discovery, updates
    /// readiness status, and rethrows <c>state-conflict</c>.
    /// </summary>
    [Fact]
    public async Task InitialLoadRepairPersistentConflictLogsEnsuresDiscoveryUpdatesStatusAndRethrows()
    {
        var harness = new ReminderTestHarness();
        string actorId = ReminderTestHarness.ActorId(Item);
        string itemKey = ReminderStateKeys.Item(harness.Options.ActorTypeName, actorId);
        ReminderIntent intent = ReminderTestHarness.Intent(Item, harness.Time.Now.AddHours(2));
        harness.Source.Set(Item, intent);
        _ = await harness.CreateRegistrar().ConvergeAsync(Item);

        ReminderItemState original = harness.ItemState(actorId).ShouldNotBeNull();
        ReminderEntry corrupt = original.Entries.Single() with { SourceSequence = 0 };
        harness.SeedItemState(actorId, original with { Entries = [corrupt] });
        await harness.CreateIndex().RemoveCandidateAsync(Item, actorId, CancellationToken.None);
        harness.Candidates().ShouldBeEmpty();

        int itemTrySaves = 0;
        harness.CoordinatorStore.RejectTrySave = key =>
        {
            if (key == itemKey)
            {
                itemTrySaves++;
                return true;
            }

            return false;
        };

        var status = new ReminderRuntimeStatus();
        var logger = new ReminderDiagnosticLogger<ReminderCoordinator>();

        ReminderFailClosedException failure = await Should.ThrowAsync<ReminderFailClosedException>(() =>
            CreateLoggedCoordinator(harness, logger, status: status)
                .ConvergeAsync(actorId, Item, harness.SchedulerFor(actorId), CancellationToken.None));

        failure.ReasonCode.ShouldBe("state-conflict");
        itemTrySaves.ShouldBe(2);
        var entry = logger.Entries.Single(static e => e.EventId.Id == 200214);
        entry.Level.ShouldBe(LogLevel.Warning);
        entry.Fields["ActorId"].ShouldBe(actorId);
        entry.Fields["ReasonCode"].ShouldBe("state-conflict");
        entry.Fields["ExceptionType"].ShouldBe(nameof(ReminderFailClosedException));
        harness.Candidates().ShouldHaveSingleItem().ActorId.ShouldBe(actorId);
        status.Snapshot().UnresolvedItems.ShouldBe(1);
        status.Snapshot().Unresolved.ShouldBe(1);
        harness.ItemState(actorId).ShouldNotBeNull().Entries.ShouldHaveSingleItem().SourceSequence.ShouldBe(0);
    }

    /// <summary>
    /// When the reload inside <c>ConvergeAsync</c>'s fail-closed catch fails (either with a repair
    /// <c>state-conflict</c> or an operational store error), the original reason code is preserved,
    /// <c>FailedClosed</c> is logged once with the original reason, discovery is re-ensured, and readiness is updated.
    /// </summary>
    /// <param name="conflictOnRepair">
    /// <see langword="true"/> to fail the catch-block reload with a repair <c>state-conflict</c>;
    /// <see langword="false"/> to fail it with an operational store read exception.
    /// </param>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task FailClosedReloadFailurePreservesOriginalReasonCode(bool conflictOnRepair)
    {
        var harness = new ReminderTestHarness();
        string actorId = ReminderTestHarness.ActorId(Item);
        string itemKey = ReminderStateKeys.Item(harness.Options.ActorTypeName, actorId);
        ReminderIntent intent = ReminderTestHarness.Intent(Item, harness.Time.Now.AddHours(2));
        harness.Source.Set(Item, intent);
        _ = await harness.CreateRegistrar().ConvergeAsync(Item);

        // Remove the candidate so we prove fallback discovery re-ensure restores it.
        await harness.CreateIndex().RemoveCandidateAsync(Item, actorId, CancellationToken.None);
        harness.Candidates().ShouldBeEmpty();

        ReminderItemState validStored = harness.ItemState(actorId).ShouldNotBeNull();
        harness.Source.ReturnNull = true;

        int itemReads = 0;
        harness.CoordinatorStore.BeforeReadAsync = key =>
        {
            if (key == itemKey && ++itemReads == 2)
            {
                if (conflictOnRepair)
                {
                    ReminderEntry corrupt = validStored.Entries.Single() with { SourceSequence = 0 };
                    harness.SeedItemState(actorId, validStored with { Entries = [corrupt] });
                    harness.CoordinatorStore.RejectTrySave = saveKey => saveKey == itemKey;
                }
                else
                {
                    throw new InvalidOperationException("Synthetic reload store outage.");
                }
            }

            return Task.CompletedTask;
        };

        var status = new ReminderRuntimeStatus();
        var logger = new ReminderDiagnosticLogger<ReminderCoordinator>();

        ReminderFailClosedException failure = await Should.ThrowAsync<ReminderFailClosedException>(() =>
            CreateLoggedCoordinator(harness, logger, status: status)
                .ConvergeAsync(actorId, Item, harness.SchedulerFor(actorId), CancellationToken.None));

        failure.ReasonCode.ShouldBe("source-unavailable");
        itemReads.ShouldBe(2);
        var entry = logger.Entries.Single(static e => e.EventId.Id == 200214);
        entry.Level.ShouldBe(LogLevel.Warning);
        entry.Fields["ActorId"].ShouldBe(actorId);
        entry.Fields["ReasonCode"].ShouldBe("source-unavailable");
        entry.Fields["ExceptionType"].ShouldBe(nameof(ReminderFailClosedException));
        harness.Candidates().ShouldHaveSingleItem().ActorId.ShouldBe(actorId);
        status.Snapshot().UnresolvedItems.ShouldBe(1);
        status.Snapshot().Unresolved.ShouldBe(1);
    }

    /// <summary>
    /// When discovery re-ensure fails inside <c>ConvergeAsync</c>'s fail-closed catch (due to capacity, CAS conflict,
    /// corrupt index, operational store error, or a non-caller timeout), the original reason code is preserved,
    /// <c>FailedClosed</c> is logged once with the original reason, and readiness status is still recorded.
    /// </summary>
    /// <param name="failureMode">The secondary failure mode injected into <c>EnsureCandidateAsync</c>.</param>
    [Theory]
    [InlineData("index-capacity")]
    [InlineData("index-conflict")]
    [InlineData("index-registry-invalid")]
    [InlineData("store-error")]
    [InlineData("non-caller-timeout")]
    public async Task FailClosedDiscoveryReensureFailurePreservesOriginalReasonCode(string failureMode)
    {
        var harness = new ReminderTestHarness();
        string actorId = ReminderTestHarness.ActorId(Item);
        ReminderIntent intent = ReminderTestHarness.Intent(Item, harness.Time.Now.AddHours(2));
        harness.Source.Set(Item, intent);
        _ = await harness.CreateRegistrar().ConvergeAsync(Item);

        // Remove Item from discovery so EnsureCandidateAsync must write during catch-block recovery.
        await harness.CreateIndex().RemoveCandidateAsync(Item, actorId, CancellationToken.None);
        harness.Candidates().ShouldBeEmpty();

        var indexStore = new DispositionFailingReadModelStore(harness.Store);
        switch (failureMode)
        {
            case "index-capacity":
                harness.Options.MaxCandidatesPerTenant = 1;
                ReminderTarget occupier = ReminderTestHarness.Target("occupier");
                harness.Store.SeedRaw(
                    harness.Options.StateStoreName,
                    ReminderStateKeys.TenantCandidates(harness.Options.ActorTypeName, ReminderTestHarness.Tenant),
                    new ReminderTenantCandidates(
                        ReminderTestHarness.Tenant,
                        [new ReminderCandidate(occupier.Domain, occupier.Aggregate, ReminderTestHarness.ActorId(occupier))]));
                break;

            case "index-conflict":
                harness.Options.IndexWriteAttempts = 2;
                indexStore.RejectTrySave = _ => true;
                break;

            case "index-registry-invalid":
                harness.Store.SeedRaw(
                    harness.Options.StateStoreName,
                    ReminderStateKeys.TenantRegistry(harness.Options.ActorTypeName),
                    new ReminderTenantRegistry(null!));
                break;

            case "store-error":
                indexStore.BeforeReadAsync = _ => throw new InvalidOperationException("Synthetic index store outage.");
                break;

            case "non-caller-timeout":
                indexStore.BeforeReadAsync = _ => throw new TaskCanceledException("Synthetic non-caller timeout.");
                break;
        }

        harness.Source.ReturnNull = true;
        var status = new ReminderRuntimeStatus();
        var logger = new ReminderDiagnosticLogger<ReminderCoordinator>();
        var index = new ReminderIntentIndex(indexStore, Options.Create(harness.Options));

        ReminderFailClosedException failure = await Should.ThrowAsync<ReminderFailClosedException>(() =>
            CreateLoggedCoordinator(harness, logger, index: index, status: status)
                .ConvergeAsync(actorId, Item, harness.SchedulerFor(actorId), CancellationToken.None));

        failure.ReasonCode.ShouldBe("source-unavailable");
        var entry = logger.Entries.Single(static e => e.EventId.Id == 200214);
        entry.Level.ShouldBe(LogLevel.Warning);
        entry.Fields["ActorId"].ShouldBe(actorId);
        entry.Fields["ReasonCode"].ShouldBe("source-unavailable");
        entry.Fields["ExceptionType"].ShouldBe(nameof(ReminderFailClosedException));
        status.Snapshot().UnresolvedItems.ShouldBe(1);
        status.Snapshot().Unresolved.ShouldBe(1);
    }

    /// <summary>
    /// Caller cancellation during fail-closed catch-block cleanup (reload, discovery re-ensure, or fallback
    /// discovery re-ensure) propagates cleanly as <see cref="OperationCanceledException"/>.
    /// </summary>
    /// <param name="stage">The catch-block cleanup stage where cancellation is triggered.</param>
    [Theory]
    [InlineData("reload")]
    [InlineData("discovery")]
    [InlineData("fallback-discovery")]
    public async Task FailClosedCleanupPropagatesCancellation(string stage)
    {
        var harness = new ReminderTestHarness();
        string actorId = ReminderTestHarness.ActorId(Item);
        string itemKey = ReminderStateKeys.Item(harness.Options.ActorTypeName, actorId);
        ReminderIntent intent = ReminderTestHarness.Intent(Item, harness.Time.Now.AddHours(2));
        harness.Source.Set(Item, intent);
        _ = await harness.CreateRegistrar().ConvergeAsync(Item);

        await harness.CreateIndex().RemoveCandidateAsync(Item, actorId, CancellationToken.None);
        harness.Source.ReturnNull = true;

        using var cts = new CancellationTokenSource();
        var indexStore = new DispositionFailingReadModelStore(harness.Store);
        int itemReads = 0;

        switch (stage)
        {
            case "reload":
                harness.CoordinatorStore.BeforeReadAsync = key =>
                {
                    if (key == itemKey && ++itemReads == 2)
                    {
                        cts.Cancel();
                        cts.Token.ThrowIfCancellationRequested();
                    }

                    return Task.CompletedTask;
                };
                break;

            case "discovery":
                indexStore.BeforeReadAsync = _ =>
                {
                    cts.Cancel();
                    cts.Token.ThrowIfCancellationRequested();
                    return Task.CompletedTask;
                };
                break;

            case "fallback-discovery":
                harness.CoordinatorStore.BeforeReadAsync = key =>
                {
                    if (key == itemKey && ++itemReads == 2)
                    {
                        throw new InvalidOperationException("Synthetic reload failure before fallback discovery.");
                    }

                    return Task.CompletedTask;
                };
                indexStore.BeforeReadAsync = _ =>
                {
                    cts.Cancel();
                    cts.Token.ThrowIfCancellationRequested();
                    return Task.CompletedTask;
                };
                break;
        }

        var logger = new ReminderDiagnosticLogger<ReminderCoordinator>();
        var index = new ReminderIntentIndex(indexStore, Options.Create(harness.Options));

        _ = await Should.ThrowAsync<OperationCanceledException>(() =>
            CreateLoggedCoordinator(harness, logger, index: index)
                .ConvergeAsync(actorId, Item, harness.SchedulerFor(actorId), cts.Token));

        var entry = logger.Entries.Single(static e => e.EventId.Id == 200214);
        entry.Fields["ReasonCode"].ShouldBe("source-unavailable");
    }

    private static ReminderCoordinator CreateLoggedCoordinator(
        ReminderTestHarness harness,
        ReminderDiagnosticLogger<ReminderCoordinator> logger,
        ReminderIntentIndex? index = null,
        ReminderRuntimeStatus? status = null)
        => new(
            harness.Source,
            index ?? harness.CreateIndex(),
            harness.CoordinatorStore,
            harness.CoordinatorStore,
            Options.Create(harness.Options),
            status ?? harness.Status,
            harness.Time,
            logger,
            harness.WithSubmitter ? harness.Submitter : null,
            harness.WithTokens ? harness.Tokens : null);
}
