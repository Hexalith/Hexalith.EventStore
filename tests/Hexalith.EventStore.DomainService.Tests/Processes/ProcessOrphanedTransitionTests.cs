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
