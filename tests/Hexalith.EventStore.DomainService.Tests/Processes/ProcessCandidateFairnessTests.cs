using Hexalith.EventStore.Client.Processes;
using Hexalith.EventStore.Testing.Fakes;

using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Options;

using NSubstitute;

using Shouldly;

namespace Hexalith.EventStore.DomainService.Tests.Processes;

/// <summary>Durable progress past damaged candidate chains and exact resumption after yielding.</summary>
public sealed class ProcessCandidateFairnessTests
{
    /// <summary>A later tenant runs before the earlier chains are exhausted, while deep known pages remain recoverable.</summary>
    [Fact]
    public async Task LaterTenantRunsBeforeDeepCandidateProbesAndDeferredCoverageResumesAcrossReplicas()
    {
        InMemoryReadModelStore store = new();
        EventStoreProcessOptions options = new() { SourcesPerPass = 1 };
        ManualProcessTimeProvider clock = new(DateTimeOffset.UtcNow);
        IProcessSourceCatalog catalog = Substitute.For<IProcessSourceCatalog>();
        catalog.ListAsync(Arg.Any<string?>(), Arg.Any<int>(), Arg.Any<CancellationToken>()).Returns(new ProcessSourcePage([], null));
        ProcessSource first = new("tenant-a", "sample", "deep-a");
        ProcessSource second = new("tenant-b", "sample", "deep-b");
        ProcessSource later = new("tenant-c", "sample", "later");
        const int firstTail = 32;
        const int secondTail = 16;

        store.SeedRaw(options.StateStoreName, ProcessStateKeys.Tenants(0),
            new ProcessIndexPage<string>(1, 0, [first.Tenant, second.Tenant], 1));
        store.SeedRaw(options.StateStoreName, ProcessStateKeys.Tenants(1),
            new ProcessIndexPage<string>(1, 1, [later.Tenant], null));
        foreach ((ProcessSource source, int tail) in new[] { (first, firstTail), (second, secondTail), (later, 0) })
        {
            if (tail > 0)
            {
                store.SeedRaw(options.StateStoreName, ProcessStateKeys.Candidates(source.Tenant, 0),
                    new ProcessIndexPage<ProcessSource>(99, 0, [source], 1));
                store.SeedRaw(options.StateStoreName, ProcessStateKeys.CandidatesTail(source.Tenant), new ProcessIndexTail(1, tail));
            }
            store.SeedRaw(options.StateStoreName, ProcessStateKeys.Candidates(source.Tenant, tail),
                new ProcessIndexPage<ProcessSource>(1, tail, [source], null));
            store.SeedRaw(options.StateStoreName, ProcessStateKeys.CandidateMarker(source), new ProcessCandidateMarker(1, source));
            store.SeedRaw(options.StateStoreName, ProcessStateKeys.TenantMarker(source.Tenant), new ProcessTenantMarker(1, source.Tenant));
        }

        (_, ProcessSweepStore initialSweep, ProcessReconciler initialReconciler) = ProcessRecoveryTests.Runtime(store, options, catalog, time: clock);
        ProcessDeferredCandidateScan deferred;
        long cycle;
        long abandonedFence;
        using (initialReconciler)
        {
            for (int pass = 0; pass < 9 && (await initialSweep.GetAsync()).DeferredCandidateScan is null; pass++)
                _ = await initialReconciler.RunPassAsync();

            ProcessSweepState persisted = await initialSweep.GetAsync();
            cycle = persisted.Cycle;
            deferred = persisted.DeferredCandidateScan.ShouldNotBeNull();
            deferred.TenantPage.ShouldBe(0);
            deferred.TenantOffset.ShouldBe(0);
            deferred.CandidatePage.ShouldBe(5);
            deferred.Replaying.ShouldBeFalse();
            persisted.TenantOffset.ShouldBe(1);
            // Model a replica failing after acquiring the sweep and before its next page read.
            abandonedFence = (await initialSweep.AcquireAsync()).ShouldNotBeNull().Fence;
        }

        AdmissionFaultProcessStore temporarilyRefused = new(store, ProcessStateKeys.Candidates(second.Tenant, 0));
        (ProcessCheckpointStore checkpoints, ProcessSweepStore sweeps, ProcessReconciler laterReconciler) =
            ProcessRecoveryTests.Runtime(temporarilyRefused, options, catalog, time: clock);
        using (laterReconciler)
        {
            _ = await laterReconciler.RunPassAsync();
            (await sweeps.GetAsync()).Fence.ShouldBe(abandonedFence);
            temporarilyRefused.Fired.ShouldBeFalse();

            clock.Advance(options.LeaseDuration + TimeSpan.FromSeconds(1));
            _ = await laterReconciler.RunPassAsync();
            temporarilyRefused.Fired.ShouldBeTrue();
            ProcessSweepState refused = await sweeps.GetAsync();
            refused.Fence.ShouldBeGreaterThan(abandonedFence);
            refused.TenantOffset.ShouldBe(1);
            refused.CandidatePage.ShouldBe(0);
            refused.DeferredCandidateScan.ShouldBe(deferred);
            refused.Reasons.ShouldContainKey("read-worker-exhausted");

            for (int pass = 0; pass < 12 && (await checkpoints.GetAsync(later)).Checkpoint == 0; pass++)
                _ = await laterReconciler.RunPassAsync();

            (await checkpoints.GetAsync(first)).Checkpoint.ShouldBe(0);
            (await checkpoints.GetAsync(second)).Checkpoint.ShouldBe(0);
            (await checkpoints.GetAsync(later)).Checkpoint.ShouldBe(1);
            ProcessSweepState persisted = await sweeps.GetAsync();
            persisted.DeferredCandidateScan.ShouldBe(deferred);
            persisted.Cycle.ShouldBe(cycle);
            persisted.Unresolved.ShouldBeGreaterThan(0);
            persisted.Complete.ShouldBeFalse();
        }

        (_, ProcessSweepStore resumedSweep, ProcessReconciler resumedReconciler) = ProcessRecoveryTests.Runtime(store, options, catalog, time: clock);
        using (resumedReconciler)
        {
            for (int pass = 0; pass < 80 && !(await resumedSweep.GetAsync()).Complete; pass++)
                _ = await resumedReconciler.RunPassAsync();
        }

        ProcessSweepState completed = await resumedSweep.GetAsync();
        completed.Cycle.ShouldBe(cycle);
        completed.Complete.ShouldBeTrue();
        completed.Unresolved.ShouldBeGreaterThan(0);
        completed.Reasons.ShouldContainKey("candidate-page-unreadable");
        completed.DeferredCandidateScan.ShouldBeNull();
        (await checkpoints.GetAsync(first)).Checkpoint.ShouldBe(1);
        (await checkpoints.GetAsync(second)).Checkpoint.ShouldBe(1);
        (await checkpoints.GetAsync(later)).Checkpoint.ShouldBe(1);
        ProcessReadinessHealthCheck health = new(resumedSweep, Options.Create(options), clock);
        (await health.CheckHealthAsync(new HealthCheckContext())).Status.ShouldBe(HealthStatus.Degraded);
    }

    /// <summary>Readable pages with broken links still yield, and each island renews the missing-page fallback during replay.</summary>
    [Theory]
    [InlineData(false, "candidate-tail-unlinked")]
    [InlineData(true, "candidate-tail-unreadable")]
    public async Task ReadableUnlinkedIslandsYieldAndContinueProbingWithoutATail(bool unreadableTail, string expectedReason)
    {
        InMemoryReadModelStore store = new();
        EventStoreProcessOptions options = new() { SourcesPerPass = 1 };
        IProcessSourceCatalog catalog = Substitute.For<IProcessSourceCatalog>();
        catalog.ListAsync(Arg.Any<string?>(), Arg.Any<int>(), Arg.Any<CancellationToken>()).Returns(new ProcessSourcePage([], null));
        ProcessSource later = new("tenant-b", "sample", "later");
        ProcessSource[] islands = Enumerable.Range(0, 9)
            .Select(index => new ProcessSource("tenant-a", "sample", $"island-{index}"))
            .ToArray();
        int tailPage = (islands.Length - 1) * 2;

        store.SeedRaw(options.StateStoreName, ProcessStateKeys.Tenants(0),
            new ProcessIndexPage<string>(1, 0, ["tenant-a", later.Tenant], null));
        store.SeedRaw(options.StateStoreName, ProcessStateKeys.TenantMarker("tenant-a"), new ProcessTenantMarker(1, "tenant-a"));
        store.SeedRaw(options.StateStoreName, ProcessStateKeys.TenantMarker(later.Tenant), new ProcessTenantMarker(1, later.Tenant));
        store.SeedRaw(options.StateStoreName, ProcessStateKeys.CandidatesTail("tenant-a"),
            new ProcessIndexTail(unreadableTail ? 99 : 1, tailPage));
        for (int index = 0; index < islands.Length; index++)
        {
            ProcessSource source = islands[index];
            int page = index * 2;
            store.SeedRaw(options.StateStoreName, ProcessStateKeys.Candidates(source.Tenant, page),
                new ProcessIndexPage<ProcessSource>(1, page, [source], null));
            store.SeedRaw(options.StateStoreName, ProcessStateKeys.CandidateMarker(source), new ProcessCandidateMarker(1, source));
        }
        store.SeedRaw(options.StateStoreName, ProcessStateKeys.Candidates(later.Tenant, 0),
            new ProcessIndexPage<ProcessSource>(1, 0, [later], null));
        store.SeedRaw(options.StateStoreName, ProcessStateKeys.CandidateMarker(later), new ProcessCandidateMarker(1, later));

        (ProcessCheckpointStore checkpoints, ProcessSweepStore sweeps, ProcessReconciler reconciler) =
            ProcessRecoveryTests.Runtime(store, options, catalog);
        using (reconciler)
        {
            for (int pass = 0; pass < 14 && (await checkpoints.GetAsync(later)).Checkpoint == 0; pass++)
                _ = await reconciler.RunPassAsync();

            (await checkpoints.GetAsync(later)).Checkpoint.ShouldBe(1);
            (await checkpoints.GetAsync(islands[^1])).Checkpoint.ShouldBe(0);
            ProcessSweepState yielded = await sweeps.GetAsync();
            yielded.Complete.ShouldBeFalse();
            yielded.Reasons.ShouldContainKey(expectedReason);
            yielded.DeferredCandidateScan.ShouldNotBeNull().CandidateProbeMisses.ShouldBe(0);

            for (int pass = 0; pass < 65 && !(await sweeps.GetAsync()).Complete; pass++)
                _ = await reconciler.RunPassAsync();
        }

        ProcessSweepState completed = await sweeps.GetAsync();
        completed.Complete.ShouldBeTrue();
        completed.Unresolved.ShouldBeGreaterThan(0);
        completed.DeferredCandidateScan.ShouldBeNull();
        foreach (ProcessSource island in islands)
            (await checkpoints.GetAsync(island)).Checkpoint.ShouldBe(1);
    }
}
