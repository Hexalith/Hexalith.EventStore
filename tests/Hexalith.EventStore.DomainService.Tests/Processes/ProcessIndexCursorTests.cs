using Hexalith.EventStore.Client.Processes;
using Hexalith.EventStore.Testing.Fakes;

using NSubstitute;

using Shouldly;

namespace Hexalith.EventStore.DomainService.Tests.Processes;

/// <summary>Exercises the shared page range through persisted recovery.</summary>
public sealed class ProcessIndexCursorTests
{
    /// <summary>Both active cursor types cross the former sweep limit and resume after reconstruction.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task SweepResumesLinkedPageAtFormerLimit(bool tenantPage)
    {
        const int boundary = 100_000;
        var source = new ProcessSource("tenant-a", "work", "retained");
        var store = new InMemoryReadModelStore();
        var options = new EventStoreProcessOptions { SourcesPerPass = 1 };
        string stateStore = options.StateStoreName;
        int previous = boundary - 1;
        int tenant = tenantPage ? boundary : 0;
        int candidate = tenantPage ? 0 : boundary;
        store.SeedRaw(stateStore, ProcessStateKeys.Tenants(tenant), new ProcessIndexPage<string>(1, tenant, [source.Tenant], null));
        store.SeedRaw(stateStore, ProcessStateKeys.TenantsTail, new ProcessIndexTail(1, tenant));
        store.SeedRaw(stateStore, ProcessStateKeys.Candidates(source.Tenant, candidate), new ProcessIndexPage<ProcessSource>(1, candidate, [source], null));
        store.SeedRaw(stateStore, ProcessStateKeys.CandidatesTail(source.Tenant), new ProcessIndexTail(1, candidate));
        if (tenantPage)
            store.SeedRaw(stateStore, ProcessStateKeys.Tenants(previous), new ProcessIndexPage<string>(1, previous, ["earlier-tenant"], boundary));
        else
            store.SeedRaw(stateStore, ProcessStateKeys.Candidates(source.Tenant, previous),
                new ProcessIndexPage<ProcessSource>(1, previous, [source with { Aggregate = "earlier" }], boundary));
        store.SeedRaw(stateStore, ProcessStateKeys.CandidateMarker(source), new ProcessCandidateMarker(1, source));
        store.SeedRaw(stateStore, ProcessStateKeys.TenantMarker(source.Tenant), new ProcessTenantMarker(1, source.Tenant));
        store.SeedRaw(stateStore, ProcessStateKeys.Sweep, StartedSweep() with
        {
            TenantPage = tenantPage ? previous : 0,
            TenantOffset = tenantPage ? 1 : 0,
            CandidatePage = tenantPage ? 0 : previous,
            CandidateOffset = tenantPage ? 0 : 1,
        });

        var first = ProcessRecoveryTests.Runtime(store, options, EmptyCatalog());
        using (first.Reconciler) _ = await first.Reconciler.RunPassAsync();

        var reopened = ProcessRecoveryTests.Runtime(store, options, EmptyCatalog());
        using (reopened.Reconciler)
        {
            ProcessSweepState cursor = await reopened.Sweeps.GetAsync();
            cursor.TenantPage.ShouldBe(tenant);
            cursor.CandidatePage.ShouldBe(candidate);
            cursor.Owner.ShouldBeNull();
            (await reopened.Checkpoints.GetAsync(source)).Checkpoint.ShouldBe(0);

            _ = await reopened.Reconciler.RunPassAsync();
        }

        (await reopened.Checkpoints.GetAsync(source)).Checkpoint.ShouldBe(1);
        (await reopened.Sweeps.GetAsync()).Unresolved.ShouldBe(0);
    }

    /// <summary>A deferred missing-page probe beyond the former limit persists and reaches the retained source.</summary>
    [Fact]
    public async Task SweepResumesDeferredProbeAtFormerLimit()
    {
        const int boundary = 100_000;
        var source = new ProcessSource("tenant-a", "work", "retained");
        var store = new InMemoryReadModelStore();
        var options = new EventStoreProcessOptions { SourcesPerPass = 1 };
        string stateStore = options.StateStoreName;
        store.SeedRaw(stateStore, ProcessStateKeys.Tenants(0), new ProcessIndexPage<string>(1, 0, [source.Tenant], null));
        store.SeedRaw(stateStore, ProcessStateKeys.Candidates(source.Tenant, boundary), new ProcessIndexPage<ProcessSource>(1, boundary, [source], null));
        store.SeedRaw(stateStore, ProcessStateKeys.CandidatesTail(source.Tenant), new ProcessIndexTail(1, boundary));
        store.SeedRaw(stateStore, ProcessStateKeys.CandidateMarker(source), new ProcessCandidateMarker(1, source));
        store.SeedRaw(stateStore, ProcessStateKeys.TenantMarker(source.Tenant), new ProcessTenantMarker(1, source.Tenant));
        store.SeedRaw(stateStore, ProcessStateKeys.Sweep, StartedSweep() with
        {
            CandidatePage = boundary - 1,
            ExpectedCandidatePage = true,
            CandidateRecoveryProbes = ProcessSweepState.CandidateRecoveryProbeBudget,
            Unresolved = 1,
            Reasons = new Dictionary<string, int>(StringComparer.Ordinal) { ["candidate-page-missing"] = 1 },
        });

        var first = ProcessRecoveryTests.Runtime(store, options, EmptyCatalog());
        using (first.Reconciler) _ = await first.Reconciler.RunPassAsync();

        var reopened = ProcessRecoveryTests.Runtime(store, options, EmptyCatalog());
        using (reopened.Reconciler)
        {
            ProcessSweepState deferred = await reopened.Sweeps.GetAsync();
            deferred.DeferredCandidateScan.ShouldNotBeNull().CandidatePage.ShouldBe(boundary);
            deferred.TenantOffset.ShouldBe(1);

            _ = await reopened.Reconciler.RunPassAsync();
            (await reopened.Sweeps.GetAsync()).CandidatePage.ShouldBe(boundary);
            _ = await reopened.Reconciler.RunPassAsync();
        }

        (await reopened.Checkpoints.GetAsync(source)).Checkpoint.ShouldBe(1);
        (await reopened.Sweeps.GetAsync()).Reasons["candidate-page-missing"].ShouldBe(2);
    }

    /// <summary>A missing final page leaves durable evidence without creating an out-of-range cursor.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task MissingFinalPageKeepsSweepReadableAndDegraded(bool tenantPage)
    {
        const int lastPage = 999_999;
        const string tenant = "tenant-a";
        var store = new InMemoryReadModelStore();
        var options = new EventStoreProcessOptions { SourcesPerPass = 1 };
        if (tenantPage)
            store.SeedRaw(options.StateStoreName, ProcessStateKeys.TenantsTail, new ProcessIndexTail(1, lastPage));
        else
        {
            store.SeedRaw(options.StateStoreName, ProcessStateKeys.Tenants(0), new ProcessIndexPage<string>(1, 0, [tenant], null));
            store.SeedRaw(options.StateStoreName, ProcessStateKeys.CandidatesTail(tenant), new ProcessIndexTail(1, lastPage));
        }
        store.SeedRaw(options.StateStoreName, ProcessStateKeys.Sweep, StartedSweep() with
        {
            TenantPage = tenantPage ? lastPage : 0,
            ExpectedTenantPage = tenantPage,
            CandidatePage = tenantPage ? 0 : lastPage,
            ExpectedCandidatePage = !tenantPage,
        });
        var runtime = ProcessRecoveryTests.Runtime(store, options, EmptyCatalog());
        using (runtime.Reconciler)
        {
            _ = await runtime.Reconciler.RunPassAsync();
            if (!tenantPage) _ = await runtime.Reconciler.RunPassAsync();
        }

        ProcessSweepState state = await runtime.Sweeps.GetAsync();
        state.Complete.ShouldBeTrue();
        state.TenantPage.ShouldBe(0);
        state.CandidatePage.ShouldBe(0);
        state.Reasons[tenantPage ? "tenant-page-missing" : "candidate-page-missing"].ShouldBe(1);
    }

    /// <summary>A full final page retains the publication without creating an unreadable successor.</summary>
    [Fact]
    public async Task AppendAtFullFinalPageRetainsPendingPublication()
    {
        const int lastPage = 999_999;
        var source = new ProcessSource("tenant-a", "work", "pending");
        var store = new InMemoryReadModelStore();
        var options = new EventStoreProcessOptions();
        string stateStore = options.StateStoreName;
        store.SeedRaw(stateStore, ProcessStateKeys.CandidatesTail(source.Tenant), new ProcessIndexTail(1, lastPage));
        ProcessSource[] fullPage = Enumerable.Range(1, 256).Select(index => source with { Aggregate = $"retained-{index}" }).ToArray();
        store.SeedRaw(stateStore, ProcessStateKeys.Candidates(source.Tenant, lastPage),
            new ProcessIndexPage<ProcessSource>(1, lastPage, fullPage, null));
        var runtime = ProcessRecoveryTests.Runtime(store, options, EmptyCatalog());
        using (runtime.Reconciler)
        {
            (await runtime.Checkpoints.EnsureCandidateAsync(source, sweepOwner: null, CancellationToken.None)).ShouldBeFalse();
        }

        (await runtime.Sweeps.GetAsync()).PendingPublications[ProcessStateKeys.SourceId(source)].ShouldBe(source);
        (await runtime.Checkpoints.ReadCandidatePageAsync(source.Tenant, lastPage)).ShouldNotBeNull().NextPage.ShouldBeNull();
        (await runtime.Checkpoints.ReadCandidateTailAsync(source.Tenant)).ShouldBe(lastPage);
        (await store.GetAsync<ProcessIndexPage<ProcessSource>>(stateStore, ProcessStateKeys.Candidates(source.Tenant, lastPage + 1)))
            .Value.ShouldBeNull();
    }

    private static ProcessSweepState StartedSweep()
        => new(1, 1, 1, false, DateTimeOffset.UtcNow, null, null, true, 0, 0, 0, 0, false, false, 0,
            new Dictionary<string, int>(StringComparer.Ordinal), new Dictionary<string, ProcessPendingDisposition>(StringComparer.Ordinal), null, null, 0);

    private static IProcessSourceCatalog EmptyCatalog()
    {
        var catalog = Substitute.For<IProcessSourceCatalog>();
        catalog.ListAsync(Arg.Any<string?>(), Arg.Any<int>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(new ProcessSourcePage([], null)));
        return catalog;
    }
}
