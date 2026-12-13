using System.Text.Json;

using Hexalith.EventStore.Client.Processes;
using Hexalith.EventStore.Client.Projections;
using Hexalith.EventStore.Contracts.Streams;
using Hexalith.EventStore.DomainService;
using Hexalith.EventStore.Testing.Fakes;

using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Options;

using NSubstitute;

using Shouldly;

namespace Hexalith.EventStore.DomainService.Tests.Processes;

/// <summary>Recovery of durable transition handoffs with an uncertain source CAS.</summary>
public sealed class ProcessOrphanedTransitionTests
{
    /// <summary>A restarted hosted sweep covers a quiet source after a crash between control and source writes.</summary>
    [Fact]
    public async Task QuietSourceCoversHandoffAfterWriterCrashesBetweenRecords()
    {
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        InMemoryReadModelStore inner = new();
        EventStoreProcessOptions options = new() { SourcesPerPass = 4 };
        var clock = new ManualProcessTimeProvider(DateTimeOffset.UtcNow);
        ProcessSource source = new("tenant-a", "sample", "quiet");
        string sourceId = ProcessStateKeys.SourceId(source);
        var faults = new FaultInjectingProcessStore(inner, (key, value) =>
            key == ProcessStateKeys.Sweep && value is ProcessSweepState sweep && sweep.PendingTransitions.ContainsKey(sourceId));
        var checkpoints = new ProcessCheckpointStore(faults, Options.Create(options), clock);
        await checkpoints.EnsureCandidateAsync(source, cancellationToken);
        ProcessSourceState owned = (await checkpoints.AcquireAsync(source, cancellationToken)).ShouldNotBeNull();

        await Should.ThrowAsync<InvalidOperationException>(() => checkpoints.UpdateOwnedAsync(
            owned, state => state with { Status = ProcessSourceStatus.Incomplete }, cancellationToken));
        faults.Fired.ShouldBeTrue();
        (await checkpoints.GetAsync(source, cancellationToken)).LastTransitionToken.ShouldBeNull();
        clock.Advance(options.LeaseDuration + TimeSpan.FromSeconds(1));

        var restarted = Runtime(inner, options, clock);
        using ProcessReconciler reconciler = restarted.Reconciler;
        ProcessPendingTransition handoff = (await restarted.Sweeps.GetAsync(cancellationToken)).PendingTransitions[sourceId];
        await ReconcileUntilHealthyAsync(reconciler, restarted.Sweeps, cancellationToken);
        ProcessSweepState covered = await restarted.Sweeps.GetAsync(cancellationToken);
        ProcessSourceState persisted = await restarted.Checkpoints.GetAsync(source, cancellationToken);
        covered.PendingTransitions.ShouldBeEmpty();
        covered.Complete.ShouldBeTrue();
        covered.Unresolved.ShouldBe(0);
        persisted.Status.ShouldBe(ProcessSourceStatus.Active);
        persisted.Checkpoint.ShouldBe(0);
        persisted.Fence.ShouldBeGreaterThan(owned.Fence);
        persisted.LastTransitionToken.ShouldBe(handoff.Token);
        persisted.LastTransitionGeneration.ShouldBe(handoff.Generation);
        persisted.ObservedCycle.ShouldBe(covered.Cycle);
    }

    /// <summary>Readiness stays degraded under a live older lease and a late CAS cannot overwrite recovered coverage.</summary>
    [Fact]
    public async Task RecoveryFencesATimedOutWriteBeforeCoveringItsHandoff()
    {
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        InMemoryReadModelStore inner = new();
        EventStoreProcessOptions options = new() { SourcesPerPass = 4 };
        var clock = new ManualProcessTimeProvider(DateTimeOffset.UtcNow);
        ProcessSource source = new("tenant-a", "sample", "late-writer");
        string sourceId = ProcessStateKeys.SourceId(source);
        var delayed = new LateProcessTransitionStore(inner, ProcessStateKeys.Source(source));
        var checkpoints = new ProcessCheckpointStore(delayed, Options.Create(options), clock);
        await checkpoints.EnsureCandidateAsync(source, cancellationToken);
        ProcessSourceState owned = (await checkpoints.AcquireAsync(source, cancellationToken)).ShouldNotBeNull();
        Task<ProcessSourceState> write = checkpoints.UpdateOwnedAsync(
            owned, state => state with { Status = ProcessSourceStatus.Incomplete }, cancellationToken);
        var restarted = Runtime(inner, options, clock);
        using ProcessReconciler reconciler = restarted.Reconciler;
        try
        {
            await delayed.Started.WaitAsync(TimeSpan.FromSeconds(5), cancellationToken);
            await Should.ThrowAsync<TimeoutException>(() => write);
            ProcessPendingTransition handoff = (await restarted.Sweeps.GetAsync(cancellationToken)).PendingTransitions[sourceId];

            (await restarted.Checkpoints.AcquireAsync(source, handoff, cancellationToken)).ShouldBeNull();
            (await restarted.Sweeps.GetAsync(cancellationToken)).PendingTransitions[sourceId].ShouldBe(handoff);
            var health = new ProcessReadinessHealthCheck(restarted.Sweeps, Options.Create(options), clock);
            (await health.CheckHealthAsync(new HealthCheckContext(), cancellationToken)).Status.ShouldBe(HealthStatus.Degraded);

            clock.Advance(options.LeaseDuration + TimeSpan.FromSeconds(1));
            await ReconcileUntilHealthyAsync(reconciler, restarted.Sweeps, cancellationToken);
            ProcessSweepState covered = await restarted.Sweeps.GetAsync(cancellationToken);
            covered.PendingTransitions.ShouldBeEmpty();
            covered.Complete.ShouldBeTrue();
            covered.Unresolved.ShouldBe(0);
            (await health.CheckHealthAsync(new HealthCheckContext(), cancellationToken)).Status.ShouldBe(HealthStatus.Healthy);
        }
        finally
        {
            delayed.Release();
            (await delayed.Result.WaitAsync(TimeSpan.FromSeconds(5), cancellationToken)).ShouldBeFalse();
        }

        ProcessSourceState persisted = await restarted.Checkpoints.GetAsync(source, cancellationToken);
        persisted.Status.ShouldBe(ProcessSourceStatus.Active);
        persisted.Checkpoint.ShouldBe(0);
        persisted.Fence.ShouldBeGreaterThan(owned.Fence);
    }

    /// <summary>A stale hosted snapshot cannot replace a later committed handoff at the same sweep generation.</summary>
    [Fact]
    public async Task StaleHostedSnapshotPreservesNewerHandoffInTheSameGeneration()
    {
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        InMemoryReadModelStore store = new();
        EventStoreProcessOptions options = new();
        var checkpoints = new ProcessCheckpointStore(store, Options.Create(options), TimeProvider.System);
        var sweeps = new ProcessSweepStore(store, Options.Create(options), TimeProvider.System);
        ProcessSource source = new("tenant-a", "sample", "updated-handoff");
        string sourceId = ProcessStateKeys.SourceId(source);
        await checkpoints.EnsureCandidateAsync(source, cancellationToken);
        ProcessSweepState sweepOwner = (await sweeps.AcquireAsync(cancellationToken)).ShouldNotBeNull();
        ProcessPendingTransition older = await sweeps.InvalidateSourceAsync(source, sweepOwner, cancellationToken);
        ProcessSourceState owned = (await checkpoints.AcquireAsync(source, cancellationToken)).ShouldNotBeNull();
        ProcessSourceState written = await checkpoints.UpdateOwnedAsync(
            owned, state => state with { Status = ProcessSourceStatus.Incomplete }, cancellationToken, sweepOwner);
        await checkpoints.ReleaseAsync(written, cancellationToken);
        ProcessPendingTransition newer = (await sweeps.GetAsync(cancellationToken)).PendingTransitions[sourceId];
        newer.Generation.ShouldBe(older.Generation);
        newer.Token.ShouldNotBe(older.Token);

        ProcessSourceState hosted = (await checkpoints.AcquireAsync(source, older, cancellationToken)).ShouldNotBeNull();

        hosted.LastTransitionToken.ShouldBe(newer.Token);
        hosted.Status.ShouldBe(ProcessSourceStatus.Incomplete);
        (await checkpoints.GetAsync(source, cancellationToken)).ShouldBe(hosted);
        (await sweeps.GetAsync(cancellationToken)).PendingTransitions[sourceId].ShouldBe(newer);
    }

    /// <summary>An already-observed caught-up source repairs an abandoned transition in the active cycle once its lease expires.</summary>
    [Fact]
    public async Task AlreadyObservedCaughtUpSourceRepairsAbandonedTransitionWithinActiveCycle()
    {
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        InMemoryReadModelStore inner = new();
        EventStoreProcessOptions options = new() { SourcesPerPass = 4 };
        var clock = new ManualProcessTimeProvider(DateTimeOffset.UtcNow);
        ProcessSource source = new("tenant-a", "sample", "already-observed");
        string sourceId = ProcessStateKeys.SourceId(source);
        var delayed = new LateProcessTransitionStore(inner, ProcessStateKeys.Source(source));
        var writerCheckpoints = new ProcessCheckpointStore(delayed, Options.Create(options), clock);
        var runtime = Runtime(inner, options, clock);
        using ProcessReconciler reconciler = runtime.Reconciler;
        await runtime.Checkpoints.EnsureCandidateAsync(source, cancellationToken);

        ProcessSweepState activeCycle = (await runtime.Sweeps.AcquireAsync(cancellationToken)).ShouldNotBeNull();
        activeCycle = await runtime.Sweeps.UpdateOwnedAsync(activeCycle, current => current with { CatalogComplete = true, NextCatalog = false }, cancellationToken);
        _ = await runtime.Checkpoints.MarkObservedAsync(source, activeCycle.Cycle, unresolved: false, cancellationToken);
        await runtime.Sweeps.ReleaseAsync(activeCycle, cancellationToken);

        ProcessSourceState owned = (await writerCheckpoints.AcquireAsync(source, cancellationToken)).ShouldNotBeNull();
        Task<ProcessSourceState> stalledWrite = writerCheckpoints.UpdateOwnedAsync(
            owned, state => state with { Status = ProcessSourceStatus.Incomplete }, cancellationToken);
        try
        {
            await delayed.Started.WaitAsync(TimeSpan.FromSeconds(5), cancellationToken);
            await Should.ThrowAsync<TimeoutException>(() => stalledWrite);

            ProcessSweepState blocked = await runtime.Sweeps.GetAsync(cancellationToken);
            blocked.Cycle.ShouldBe(activeCycle.Cycle);
            blocked.Complete.ShouldBeFalse();
            ProcessPendingTransition handoff = blocked.PendingTransitions[sourceId];
            (await runtime.Checkpoints.GetAsync(source, cancellationToken)).LastTransitionToken.ShouldBeNull();

            // While the writer lease is still live, repair and reconciliation must NOT clear the pending transition.
            (await runtime.Checkpoints.FenceAbandonedTransitionAsync(handoff, cancellationToken)).ShouldBeFalse();
            _ = await reconciler.RunPassAsync(cancellationToken);
            ProcessSweepState stillLive = await runtime.Sweeps.GetAsync(cancellationToken);
            stillLive.PendingTransitions[sourceId].ShouldBe(handoff);
            stillLive.Complete.ShouldBeFalse();
            var health = new ProcessReadinessHealthCheck(runtime.Sweeps, Options.Create(options), clock);
            (await health.CheckHealthAsync(new HealthCheckContext(), cancellationToken)).Status.ShouldBe(HealthStatus.Degraded);

            // Once the writer lease expires, repair fences the stale writer and reconciliation completes cleanly.
            clock.Advance(options.LeaseDuration + TimeSpan.FromSeconds(1));
            await ReconcileUntilHealthyAsync(reconciler, runtime.Sweeps, cancellationToken);
            ProcessSweepState covered = await runtime.Sweeps.GetAsync(cancellationToken);
            covered.PendingTransitions.ShouldBeEmpty();
            covered.Complete.ShouldBeTrue();
            covered.Unresolved.ShouldBe(0);
            (await health.CheckHealthAsync(new HealthCheckContext(), cancellationToken)).Status.ShouldBe(HealthStatus.Healthy);
        }
        finally
        {
            delayed.Release();
            (await delayed.Result.WaitAsync(TimeSpan.FromSeconds(5), cancellationToken)).ShouldBeFalse();
        }

        ProcessSourceState persisted = await runtime.Checkpoints.GetAsync(source, cancellationToken);
        persisted.Status.ShouldBe(ProcessSourceStatus.Active);
        persisted.Checkpoint.ShouldBe(0);
        persisted.Fence.ShouldBeGreaterThan(owned.Fence);
    }

    /// <summary>A released abandoned transition on an already-observed caught-up source clears within the same cycle.</summary>
    [Fact]
    public async Task ReleasedAbandonedTransitionOnAlreadyObservedSourceCompletesWithoutCycleReset()
    {
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        InMemoryReadModelStore inner = new();
        EventStoreProcessOptions options = new() { SourcesPerPass = 1 };
        var clock = new ManualProcessTimeProvider(DateTimeOffset.UtcNow);
        ProcessSource source = new("tenant-a", "sample", "released-abandoned");
        string sourceId = ProcessStateKeys.SourceId(source);
        var faults = new FaultInjectingProcessStore(inner, (key, value) =>
            key == ProcessStateKeys.Sweep && value is ProcessSweepState sweep && sweep.PendingTransitions.ContainsKey(sourceId));
        var faultingCheckpoints = new ProcessCheckpointStore(faults, Options.Create(options), clock);
        var runtime = Runtime(inner, options, clock);
        using ProcessReconciler reconciler = runtime.Reconciler;
        await runtime.Checkpoints.EnsureCandidateAsync(source, cancellationToken);

        // Seed an active cycle where Fence % 3 == 1 (non-repair turn for SourcesPerPass == 1) and the source was already observed.
        ProcessSweepState seeded = (await runtime.Sweeps.AcquireAsync(cancellationToken)).ShouldNotBeNull();
        seeded = await runtime.Sweeps.UpdateOwnedAsync(seeded, current => current with { CatalogComplete = true, NextCatalog = false }, cancellationToken);
        _ = await runtime.Checkpoints.MarkObservedAsync(source, seeded.Cycle, unresolved: false, cancellationToken);
        await runtime.Sweeps.ReleaseAsync(seeded);
        long initialCycle = seeded.Cycle;

        ProcessSourceState owned = (await faultingCheckpoints.AcquireAsync(source, cancellationToken)).ShouldNotBeNull();
        await Should.ThrowAsync<InvalidOperationException>(() => faultingCheckpoints.UpdateOwnedAsync(
            owned, state => state with { Status = ProcessSourceStatus.Incomplete }, cancellationToken));
        faults.Fired.ShouldBeTrue();
        await runtime.Checkpoints.ReleaseAsync(owned, cancellationToken);
        (await runtime.Checkpoints.GetAsync(source, cancellationToken)).Owner.ShouldBeNull();
        (await runtime.Checkpoints.GetAsync(source, cancellationToken)).LastTransitionToken.ShouldBeNull();

        await ReconcileUntilHealthyAsync(reconciler, runtime.Sweeps, cancellationToken);
        ProcessSweepState completed = await runtime.Sweeps.GetAsync(cancellationToken);
        completed.Complete.ShouldBeTrue();
        completed.Cycle.ShouldBe(initialCycle);
        completed.Unresolved.ShouldBe(0);
        completed.PendingTransitions.ShouldBeEmpty();
        ProcessSourceState persisted = await runtime.Checkpoints.GetAsync(source, cancellationToken);
        persisted.Status.ShouldBe(ProcessSourceStatus.Active);
        persisted.Fence.ShouldBeGreaterThan(owned.Fence);
        persisted.ObservedCycle.ShouldBe(initialCycle);
    }

    /// <summary>A hosted run that commits a fresh transition token on an already-observed source clears it in the same cycle.</summary>
    [Fact]
    public async Task AlreadyObservedSourceTransitioningDuringHostedRunClearsFreshTokenInSameCycle()
    {
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        InMemoryReadModelStore inner = new();
        EventStoreProcessOptions options = new() { SourcesPerPass = 4 };
        var clock = new ManualProcessTimeProvider(DateTimeOffset.UtcNow);
        ProcessSource source = new("tenant-a", "sample", "fresh-token");
        var runtime = Runtime(inner, options, clock);
        using ProcessReconciler reconciler = runtime.Reconciler;
        await runtime.Checkpoints.EnsureCandidateAsync(source, cancellationToken);

        ProcessSweepState seeded = (await runtime.Sweeps.AcquireAsync(cancellationToken)).ShouldNotBeNull();
        seeded = await runtime.Sweeps.UpdateOwnedAsync(seeded, current => current with { CatalogComplete = true, NextCatalog = false }, cancellationToken);
        _ = await runtime.Checkpoints.MarkObservedAsync(source, seeded.Cycle, unresolved: false, cancellationToken);
        await runtime.Sweeps.ReleaseAsync(seeded);
        long initialCycle = seeded.Cycle;

        // Direct writer commits a transition to Incomplete while the active cycle is still running.
        ProcessSourceState owned = (await runtime.Checkpoints.AcquireAsync(source, cancellationToken)).ShouldNotBeNull();
        owned = await runtime.Checkpoints.UpdateOwnedAsync(owned, state => state with { Status = ProcessSourceStatus.Incomplete }, cancellationToken);
        await runtime.Checkpoints.ReleaseAsync(owned, cancellationToken);
        string firstToken = owned.LastTransitionToken.ShouldNotBeNull();

        // Candidate scan observes the source, transitions it back to Active (producing a fresh token), and completes the SAME cycle.
        ProcessReconciliationPass pass = await reconciler.RunPassAsync(cancellationToken);
        pass.CycleComplete.ShouldBeTrue();
        pass.Unresolved.ShouldBe(0);
        ProcessSweepState completed = await runtime.Sweeps.GetAsync(cancellationToken);
        completed.Cycle.ShouldBe(initialCycle);
        completed.Complete.ShouldBeTrue();
        completed.PendingTransitions.ShouldBeEmpty();
        ProcessSourceState persisted = await runtime.Checkpoints.GetAsync(source, cancellationToken);
        persisted.Status.ShouldBe(ProcessSourceStatus.Active);
        persisted.LastTransitionToken.ShouldNotBeNull();
        persisted.LastTransitionToken.ShouldNotBe(firstToken);
    }

    /// <summary>An abandoned transition for a source not yet published to the candidate index self-heals without blocking forever.</summary>
    [Fact]
    public async Task AbandonedTransitionOnUnpublishedSourceSelfHealsViaTransitionRepair()
    {
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        InMemoryReadModelStore inner = new();
        EventStoreProcessOptions options = new() { SourcesPerPass = 4 };
        var clock = new ManualProcessTimeProvider(DateTimeOffset.UtcNow);
        ProcessSource source = new("tenant-a", "sample", "unpublished-abandoned");
        string sourceId = ProcessStateKeys.SourceId(source);
        var delayed = new LateProcessTransitionStore(inner, ProcessStateKeys.Source(source));
        var writerCheckpoints = new ProcessCheckpointStore(delayed, Options.Create(options), clock);
        var runtime = Runtime(inner, options, clock);
        using ProcessReconciler reconciler = runtime.Reconciler;

        // Direct store caller never called EnsureCandidateAsync, and catalog is empty.
        ProcessSourceState owned = (await writerCheckpoints.AcquireAsync(source, cancellationToken)).ShouldNotBeNull();
        Task<ProcessSourceState> stalledWrite = writerCheckpoints.UpdateOwnedAsync(
            owned, state => state with { Status = ProcessSourceStatus.Incomplete }, cancellationToken);
        try
        {
            await delayed.Started.WaitAsync(TimeSpan.FromSeconds(5), cancellationToken);
            await Should.ThrowAsync<TimeoutException>(() => stalledWrite);
            (await runtime.Checkpoints.ContainsCandidateAsync(source, cancellationToken)).ShouldBeFalse();
            (await runtime.Sweeps.GetAsync(cancellationToken)).PendingTransitions.ShouldContainKey(sourceId);

            // Live lease keeps the transition unresolved and sweep incomplete.
            _ = await reconciler.RunPassAsync(cancellationToken);
            (await runtime.Sweeps.GetAsync(cancellationToken)).Complete.ShouldBeFalse();
            (await runtime.Sweeps.GetAsync(cancellationToken)).PendingTransitions.ShouldContainKey(sourceId);

            // After lease expiry, transition repair fences the stale writer, publishes the candidate, and reconciliation completes.
            clock.Advance(options.LeaseDuration + TimeSpan.FromSeconds(1));
            await ReconcileUntilHealthyAsync(reconciler, runtime.Sweeps, cancellationToken);
            ProcessSweepState completed = await runtime.Sweeps.GetAsync(cancellationToken);
            completed.Complete.ShouldBeTrue();
            completed.Unresolved.ShouldBe(0);
            completed.PendingTransitions.ShouldBeEmpty();
            (await runtime.Checkpoints.ContainsCandidateAsync(source, cancellationToken)).ShouldBeTrue();
        }
        finally
        {
            delayed.Release();
            (await delayed.Result.WaitAsync(TimeSpan.FromSeconds(5), cancellationToken)).ShouldBeFalse();
        }

        ProcessSourceState persisted = await runtime.Checkpoints.GetAsync(source, cancellationToken);
        persisted.Status.ShouldBe(ProcessSourceStatus.Active);
        persisted.Fence.ShouldBeGreaterThan(owned.Fence);
    }

    /// <summary>A legacy v1 persisted pending transition record is repaired and fences a delayed source CAS.</summary>
    [Fact]
    public async Task LegacyPersistedPendingTransitionIsRepairedAndFencesDelayedWriter()
    {
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        InMemoryReadModelStore inner = new();
        EventStoreProcessOptions options = new() { SourcesPerPass = 4 };
        var clock = new ManualProcessTimeProvider(new DateTimeOffset(2026, 10, 1, 9, 30, 0, TimeSpan.Zero));
        ProcessSource source = new("tenant-a", "sample", "legacy-transition");
        string sourceId = ProcessStateKeys.SourceId(source);
        var runtime = Runtime(inner, options, clock);
        using ProcessReconciler reconciler = runtime.Reconciler;
        await runtime.Checkpoints.EnsureCandidateAsync(source, cancellationToken);

        ProcessSourceState owned = (await runtime.Checkpoints.AcquireAsync(source, cancellationToken)).ShouldNotBeNull();
        ReadModelEntry<ProcessSourceState> staleEntry = await inner.GetAsync<ProcessSourceState>(
            options.StateStoreName, ProcessStateKeys.Source(source), cancellationToken);
        string staleETag = staleEntry.ETag.ShouldNotBeNull();

        // Seed a legacy v1 JSON sweep document containing only source, generation, and token in pendingTransitions.
        string legacyJson = """
            {
              "version":1,"cycle":2,"generation":4,"complete":false,
              "cycleStartedAt":"2026-10-01T09:30:00+00:00","lastCompleteAt":null,
              "catalogAfterKey":null,"catalogComplete":true,
              "tenantPage":0,"tenantOffset":0,"candidatePage":0,"candidateOffset":0,
              "candidatesComplete":false,"nextCatalog":false,"unresolved":0,"reasons":{},
              "pending":{},"owner":null,"leaseUntil":null,"fence":1,
              "pendingObservations":{},"pendingPublications":{},
              "pendingTransitions":{"SOURCE_ID":{"source":{"tenant":"tenant-a","domain":"sample","aggregate":"legacy-transition"},"generation":4,"token":"legacy-abandoned-token"}}
            }
            """.Replace("SOURCE_ID", sourceId, StringComparison.Ordinal);
        ProcessSweepState legacySweep = JsonSerializer.Deserialize<ProcessSweepState>(
            legacyJson, new JsonSerializerOptions(JsonSerializerDefaults.Web)).ShouldNotBeNull();
        inner.SeedRaw(options.StateStoreName, ProcessStateKeys.Sweep, legacySweep);
        _ = await runtime.Checkpoints.MarkObservedAsync(source, legacySweep.Cycle, unresolved: false, cancellationToken);
        staleEntry = await inner.GetAsync<ProcessSourceState>(options.StateStoreName, ProcessStateKeys.Source(source), cancellationToken);
        staleETag = staleEntry.ETag.ShouldNotBeNull();

        ProcessPendingTransition handoff = legacySweep.PendingTransitions[sourceId];
        (await runtime.Checkpoints.FenceAbandonedTransitionAsync(handoff, cancellationToken)).ShouldBeFalse();

        clock.Advance(options.LeaseDuration + TimeSpan.FromSeconds(1));
        (await runtime.Checkpoints.FenceAbandonedTransitionAsync(handoff, cancellationToken)).ShouldBeTrue();

        // A delayed CAS from the old writer using the pre-repair ETag must be rejected atomically.
        bool lateSaved = await inner.TrySaveAsync(
            options.StateStoreName,
            ProcessStateKeys.Source(source),
            owned with
            {
                Status = ProcessSourceStatus.Incomplete,
                LastTransitionGeneration = handoff.Generation,
                LastTransitionToken = handoff.Token,
                UpdatedAt = clock.GetUtcNow(),
            },
            staleETag,
            cancellationToken);
        lateSaved.ShouldBeFalse();

        await ReconcileUntilHealthyAsync(reconciler, runtime.Sweeps, cancellationToken);
        ProcessSweepState completed = await runtime.Sweeps.GetAsync(cancellationToken);
        completed.Complete.ShouldBeTrue();
        completed.Unresolved.ShouldBe(0);
        completed.PendingTransitions.ShouldBeEmpty();
        ProcessSourceState persisted = await runtime.Checkpoints.GetAsync(source, cancellationToken);
        persisted.Status.ShouldBe(ProcessSourceStatus.Active);
        persisted.LastTransitionToken.ShouldBe("legacy-abandoned-token");
        persisted.LastTransitionGeneration.ShouldBe(4);
        persisted.Fence.ShouldBeGreaterThan(owned.Fence);
    }

    /// <summary>An invalid UpdateOwnedAsync mutation throws before dirtying PendingTransitions.</summary>
    [Fact]
    public async Task InvalidUpdateOwnedMutationDoesNotLeakPendingTransition()
    {
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        InMemoryReadModelStore store = new();
        EventStoreProcessOptions options = new();
        var clock = new ManualProcessTimeProvider(DateTimeOffset.UtcNow);
        var checkpoints = new ProcessCheckpointStore(store, Options.Create(options), clock);
        var sweeps = new ProcessSweepStore(store, Options.Create(options), clock);
        ProcessSource source = new("tenant-a", "sample", "invalid-mutation");

        ProcessSourceState owned = (await checkpoints.AcquireAsync(source, cancellationToken)).ShouldNotBeNull();
        owned = await checkpoints.UpdateOwnedAsync(owned, state => state with { Checkpoint = 3 }, cancellationToken);
        await checkpoints.ReleaseAsync(owned, cancellationToken);

        // Clear the valid transition so we can prove an invalid update creates none.
        ProcessSweepState sweepOwner = (await sweeps.AcquireAsync(cancellationToken)).ShouldNotBeNull();
        sweepOwner = await sweeps.UpdateOwnedAsync(sweepOwner, current => current with
        {
            PendingObservations = new Dictionary<string, ProcessPendingObservation>(StringComparer.Ordinal)
            {
                [ProcessStateKeys.SourceId(source)] = new(source, current.Cycle, false),
            },
        }, cancellationToken);
        sweepOwner = await sweeps.FinishObservationAsync(sweepOwner, source, owned.LastTransitionToken, cancellationToken);
        await sweeps.ReleaseAsync(sweepOwner, cancellationToken);
        (await sweeps.GetAsync(cancellationToken)).PendingTransitions.ShouldBeEmpty();

        ProcessSourceState reacquired = (await checkpoints.AcquireAsync(source, cancellationToken)).ShouldNotBeNull();
        await Should.ThrowAsync<InvalidOperationException>(() => checkpoints.UpdateOwnedAsync(
            reacquired, state => state with { Checkpoint = 2 }, cancellationToken));
        await Should.ThrowAsync<InvalidOperationException>(() => checkpoints.UpdateOwnedAsync(
            reacquired, state => state with { Status = ProcessSourceStatus.Parked, ReasonCode = null }, cancellationToken));

        (await sweeps.GetAsync(cancellationToken)).PendingTransitions.ShouldBeEmpty();
    }

    private static (ProcessCheckpointStore Checkpoints, ProcessSweepStore Sweeps, ProcessReconciler Reconciler) Runtime(
        IReadModelStore store, EventStoreProcessOptions options, TimeProvider clock)
    {
        IProcessSourceCatalog catalog = Substitute.For<IProcessSourceCatalog>();
        catalog.ListAsync(Arg.Any<string?>(), Arg.Any<int>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(new ProcessSourcePage([], null)));
        return ProcessRecoveryTests.Runtime(store, options, catalog,
            request => new StreamReadPage(request.Tenant, request.Domain, request.AggregateId, [],
                new StreamReadMetadata(request.FromSequence, null, null, 0, 0, false, null)), time: clock);
    }

    private static async Task ReconcileUntilHealthyAsync(ProcessReconciler reconciler, ProcessSweepStore sweeps, CancellationToken cancellationToken)
    {
        for (int pass = 0; pass < 12; pass++)
        {
            ProcessSweepState state = await sweeps.GetAsync(cancellationToken);
            if (state.Complete && state.Unresolved == 0)
            {
                return;
            }
            _ = await reconciler.RunPassAsync(cancellationToken);
        }
    }
}
