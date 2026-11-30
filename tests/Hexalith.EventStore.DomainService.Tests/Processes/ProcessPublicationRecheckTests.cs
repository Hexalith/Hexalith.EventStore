using System.Text.Json;
using System.Text.Json.Nodes;

using Hexalith.EventStore.Client.Processes;
using Hexalith.EventStore.DomainService;
using Hexalith.EventStore.Testing.Fakes;

using Microsoft.Extensions.Options;

using Shouldly;

namespace Hexalith.EventStore.DomainService.Tests.Processes;

/// <summary>Verifies repair of pending publications after restoring linked index pages.</summary>
public sealed class ProcessPublicationRecheckTests
{
    private static readonly ProcessSource Source = new("tenant-a", "sample", "source");

    /// <summary>A pending legacy publication requires a full linked recheck before appending after restoration.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task RestoredPageResumesPublicationAfterCompleteRecheck(bool tenantPage)
    {
        const int missing = 3;
        const int tail = 10;
        InMemoryReadModelStore store = new();
        EventStoreProcessOptions options = new();
        string stateStore = options.StateStoreName;
        ProcessSweepStore sweeps = new(store, Options.Create(options), TimeProvider.System);
        string sourceId = ProcessStateKeys.SourceId(Source);
        string tailKey = tenantPage ? ProcessStateKeys.TenantsTail : ProcessStateKeys.CandidatesTail(Source.Tenant);
        string recheckField = tenantPage ? "publicationTenantRechecks" : "publicationCandidateRechecks";
        JsonSerializerOptions serializer = new(JsonSerializerDefaults.Web);

        for (int page = 0; page <= tail; page++)
        {
            if (page != missing) SeedPage(page, page == tail ? null : page + 1);
        }
        store.SeedRaw(stateStore, tailKey, new ProcessIndexTail(1, tail));
        if (tenantPage)
        {
            store.SeedRaw(stateStore, ProcessStateKeys.Candidates(Source.Tenant, 0), new ProcessIndexPage<ProcessSource>(1, 0, [Source], null));
            store.SeedRaw(stateStore, ProcessStateKeys.CandidateMarker(Source), new ProcessCandidateMarker(1, Source));
        }
        else
        {
            store.SeedRaw(stateStore, ProcessStateKeys.Tenants(0), new ProcessIndexPage<string>(1, 0, [Source.Tenant], null));
            store.SeedRaw(stateStore, ProcessStateKeys.TenantMarker(Source.Tenant), new ProcessTenantMarker(1, Source.Tenant));
        }

        (await sweeps.PreparePublicationAsync(Source)).ShouldBeTrue();
        ProcessSweepState pending = await sweeps.GetAsync();
        var historicalCursor = new Dictionary<string, int>(StringComparer.Ordinal) { [sourceId] = missing + 1 };
        var unknown = new Dictionary<string, bool>(StringComparer.Ordinal) { [sourceId] = true };
        pending = tenantPage
            ? pending with { PublicationTenantUnknownPages = unknown, PublicationTenantRepairPages = historicalCursor }
            : pending with { PublicationCandidateUnknownPages = unknown, PublicationCandidateRepairPages = historicalCursor };
        JsonObject legacy = JsonSerializer.SerializeToNode(pending, serializer).ShouldNotBeNull().AsObject();
        legacy.ContainsKey(recheckField).ShouldBeFalse();
        SaveSerializedSweep(legacy);

        (await AttemptPublicationAsync()).ShouldBeFalse();
        Rechecks(await sweeps.GetAsync()).ShouldNotBeNull()[sourceId].ShouldBe(new ProcessPublicationRecheck(missing, 0));
        await AssertPendingAsync();

        // A restored page with a missing link still does not cover the durable tail.
        SeedPage(missing, null);
        (await AttemptPublicationAsync()).ShouldBeFalse();
        Rechecks(await sweeps.GetAsync()).ShouldNotBeNull()[sourceId].ShouldBe(new ProcessPublicationRecheck(missing, 0));
        await AssertPendingAsync();

        SeedPage(missing, missing + 1);
        (await AttemptPublicationAsync()).ShouldBeFalse();
        ProcessSweepState paused = await sweeps.GetAsync();
        Rechecks(paused).ShouldNotBeNull()[sourceId].ShouldBe(new ProcessPublicationRecheck(missing, 8));
        await AssertPendingAsync();

        // Simulate an older writer round-tripping known fields only. Unknown-page
        // evidence survives, so the recheck begins again without trusting the suffix.
        JsonObject downgraded = JsonSerializer.SerializeToNode(paused, serializer).ShouldNotBeNull().AsObject();
        downgraded.Remove(recheckField).ShouldBeTrue();
        SaveSerializedSweep(downgraded);
        (await AttemptPublicationAsync()).ShouldBeFalse();
        Rechecks(await sweeps.GetAsync()).ShouldNotBeNull()[sourceId].ShouldBe(new ProcessPublicationRecheck(missing, 8));

        JsonObject resumed = JsonSerializer.SerializeToNode(await sweeps.GetAsync(), serializer).ShouldNotBeNull().AsObject();
        resumed[recheckField]![sourceId]!["nextPage"]!.GetValue<int>().ShouldBe(8);
        SaveSerializedSweep(resumed);
        RejectProcessMarkerStore rejection = new(store, ProcessStateKeys.Sweep, alwaysReject: true);
        ProcessCheckpointStore competing = new(rejection, Options.Create(options), TimeProvider.System);
        (await competing.EnsureCandidateAsync(Source, null, CancellationToken.None)).ShouldBeFalse();
        await AssertPendingAsync();
        Rechecks(await sweeps.GetAsync()).ShouldNotBeNull()[sourceId].NextPage.ShouldBe(8);
        (await AttemptPublicationAsync()).ShouldBeTrue();
        ProcessSweepState complete = await sweeps.GetAsync();
        complete.PendingPublications.ShouldBeEmpty();
        complete.PublicationCandidateUnknownPages.ShouldBeEmpty();
        complete.PublicationTenantUnknownPages.ShouldBeEmpty();
        Rechecks(complete).ShouldBeNull();

        ProcessCheckpointStore reopened = new(store, Options.Create(options), TimeProvider.System);
        (await reopened.ContainsCandidateAsync(Source)).ShouldBeTrue();
        if (tenantPage)
        {
            (await reopened.ReadTenantPageAsync(missing)).ShouldNotBeNull().Entries.ShouldBe([$"tenant-{missing}"]);
            (await reopened.ReadTenantPageAsync(tail)).ShouldNotBeNull().Entries.ShouldBe([$"tenant-{tail}", Source.Tenant]);
        }
        else
        {
            (await reopened.ReadCandidatePageAsync(Source.Tenant, missing)).ShouldNotBeNull().Entries.ShouldBe([Previous(missing)]);
            (await reopened.ReadCandidatePageAsync(Source.Tenant, tail)).ShouldNotBeNull().Entries.ShouldBe([Previous(tail), Source]);
        }

        void SeedPage(int page, int? next)
        {
            if (tenantPage)
            {
                store.SeedRaw(stateStore, ProcessStateKeys.Tenants(page), new ProcessIndexPage<string>(1, page, [$"tenant-{page}"], next));
            }
            else
            {
                store.SeedRaw(stateStore, ProcessStateKeys.Candidates(Source.Tenant, page), new ProcessIndexPage<ProcessSource>(1, page, [Previous(page)], next));
            }
        }

        void SaveSerializedSweep(JsonObject json)
            => store.SeedRaw(stateStore, ProcessStateKeys.Sweep, json.Deserialize<ProcessSweepState>(serializer).ShouldNotBeNull());

        IReadOnlyDictionary<string, ProcessPublicationRecheck>? Rechecks(ProcessSweepState state)
            => tenantPage ? state.PublicationTenantRechecks : state.PublicationCandidateRechecks;

        Task<bool> AttemptPublicationAsync()
            => new ProcessCheckpointStore(store, Options.Create(options), TimeProvider.System).EnsureCandidateAsync(Source, null, CancellationToken.None);

        async Task AssertPendingAsync()
        {
            ProcessSweepState state = await sweeps.GetAsync();
            state.PendingPublications[sourceId].ShouldBe(Source);
            (tenantPage ? state.PublicationTenantUnknownPages : state.PublicationCandidateUnknownPages)[sourceId].ShouldBeTrue();
            (await new ProcessCheckpointStore(store, Options.Create(options), TimeProvider.System).ContainsCandidateAsync(Source)).ShouldBeFalse();
        }
    }

    /// <summary>A lagging tail cannot override a historically required page whose link has been lost.</summary>
    [Theory]
    [InlineData(2, true)]
    [InlineData(3, false)]
    public async Task LaggingTailCannotClearKnownMissingLink(int oldProbe, bool fullyVerified)
    {
        InMemoryReadModelStore store = new();
        EventStoreProcessOptions options = new();
        string stateStore = options.StateStoreName;
        ProcessSweepStore sweeps = new(store, Options.Create(options), TimeProvider.System);
        ProcessCheckpointStore checkpoints = new(store, Options.Create(options), TimeProvider.System);
        string sourceId = ProcessStateKeys.SourceId(Source);
        string candidateRoot = ProcessStateKeys.Candidates(Source.Tenant, 0);
        store.SeedRaw(stateStore, candidateRoot, new ProcessIndexPage<ProcessSource>(1, 0, [Previous(0)], null));
        store.SeedRaw(stateStore, ProcessStateKeys.CandidatesTail(Source.Tenant), new ProcessIndexTail(1, 0));
        store.SeedRaw(stateStore, ProcessStateKeys.TenantMarker(Source.Tenant), new ProcessTenantMarker(1, Source.Tenant));
        (await sweeps.PreparePublicationAsync(Source)).ShouldBeTrue();
        store.SeedRaw(stateStore, ProcessStateKeys.Sweep, (await sweeps.GetAsync()) with
        {
            PublicationCandidateUnknownPages = new Dictionary<string, bool>(StringComparer.Ordinal) { [sourceId] = true },
            PublicationCandidateRepairPages = new Dictionary<string, int>(StringComparer.Ordinal) { [sourceId] = oldProbe },
        });

        (await checkpoints.EnsureCandidateAsync(Source, null, CancellationToken.None)).ShouldBeFalse();
        (await sweeps.GetAsync()).PublicationCandidateUnknownPages[sourceId].ShouldBeTrue();
        (await checkpoints.ContainsCandidateAsync(Source)).ShouldBeFalse();
        (await checkpoints.ReadCandidatePageAsync(Source.Tenant, 0)).ShouldNotBeNull().Entries.ShouldBe([Previous(0)]);

        store.SeedRaw(stateStore, candidateRoot, new ProcessIndexPage<ProcessSource>(1, 0, [Previous(0)], 1));
        store.SeedRaw(stateStore, ProcessStateKeys.Candidates(Source.Tenant, 1),
            new ProcessIndexPage<ProcessSource>(1, 1, [Previous(1)], null));
        (await checkpoints.EnsureCandidateAsync(Source, null, CancellationToken.None)).ShouldBe(fullyVerified);
        (await checkpoints.ContainsCandidateAsync(Source)).ShouldBe(fullyVerified);
        (await checkpoints.ReadCandidatePageAsync(Source.Tenant, 1)).ShouldNotBeNull().Entries
            .ShouldBe(fullyVerified ? [Previous(1), Source] : [Previous(1)]);
    }

    /// <summary>A child written before its predecessor link cannot stand in for the missing linked page.</summary>
    [Fact]
    public async Task DetachedChildCannotAdvanceTailOrProveMembership()
    {
        InMemoryReadModelStore store = new();
        EventStoreProcessOptions options = new();
        string stateStore = options.StateStoreName;
        ProcessSweepStore sweeps = new(store, Options.Create(options), TimeProvider.System);
        ProcessCheckpointStore checkpoints = new(store, Options.Create(options), TimeProvider.System);
        store.SeedRaw(stateStore, ProcessStateKeys.Candidates(Source.Tenant, 0), new ProcessIndexPage<ProcessSource>(1, 0, [Previous(0)], 1));
        store.SeedRaw(stateStore, ProcessStateKeys.Candidates(Source.Tenant, 2), new ProcessIndexPage<ProcessSource>(1, 2, [Source], null));
        store.SeedRaw(stateStore, ProcessStateKeys.CandidatesTail(Source.Tenant), new ProcessIndexTail(1, 0));
        store.SeedRaw(stateStore, ProcessStateKeys.TenantMarker(Source.Tenant), new ProcessTenantMarker(1, Source.Tenant));
        (await sweeps.PreparePublicationAsync(Source)).ShouldBeTrue();

        (await checkpoints.EnsureCandidateAsync(Source, null, CancellationToken.None)).ShouldBeFalse();
        (await checkpoints.EnsureCandidateAsync(Source, null, CancellationToken.None)).ShouldBeFalse();
        (await checkpoints.ReadCandidateTailAsync(Source.Tenant)).ShouldBe(0);
        (await checkpoints.ContainsCandidateAsync(Source)).ShouldBeFalse();

        ProcessSource[] full = Enumerable.Range(1, 256).Select(Previous).ToArray();
        store.SeedRaw(stateStore, ProcessStateKeys.Candidates(Source.Tenant, 1), new ProcessIndexPage<ProcessSource>(1, 1, full, null));
        (await checkpoints.EnsureCandidateAsync(Source, null, CancellationToken.None)).ShouldBeTrue();
        (await checkpoints.ReadCandidatePageAsync(Source.Tenant, 1)).ShouldNotBeNull().NextPage.ShouldBe(2);
        (await checkpoints.ReadCandidatePageAsync(Source.Tenant, 2)).ShouldNotBeNull().Entries.ShouldBe([Source]);
        (await checkpoints.ReadCandidateTailAsync(Source.Tenant)).ShouldBe(2);
        (await checkpoints.ContainsCandidateAsync(Source)).ShouldBeTrue();
    }

    /// <summary>A fresh mark preserves the distinct ordinals that share a bounded probe at the maximum page.</summary>
    [Theory]
    [InlineData(ProcessStateKeys.IndexPageLimit - 2)]
    [InlineData(ProcessStateKeys.IndexPageLimit - 1)]
    public async Task FreshUnknownEvidencePreservesExactLastRequiredPage(int missing)
    {
        InMemoryReadModelStore store = new();
        EventStoreProcessOptions options = new();
        string stateStore = options.StateStoreName;
        ProcessSweepStore sweeps = new(store, Options.Create(options), TimeProvider.System);
        ProcessCheckpointStore checkpoints = new(store, Options.Create(options), TimeProvider.System);
        string sourceId = ProcessStateKeys.SourceId(Source);
        store.SeedRaw(stateStore, ProcessStateKeys.TenantMarker(Source.Tenant), new ProcessTenantMarker(1, Source.Tenant));
        (await sweeps.PreparePublicationAsync(Source)).ShouldBeTrue();
        await sweeps.MarkPublicationPageUnknownAsync(Source, false, ProcessStateKeys.IndexPageLimit - 1, missing, CancellationToken.None);
        ProcessSweepState marked = await sweeps.GetAsync();
        ProcessPublicationRecheck recheck = marked.PublicationCandidateRechecks.ShouldNotBeNull()[sourceId];
        recheck.ShouldBe(new ProcessPublicationRecheck(missing, 0));

        // Model the last bounded slice of a verified prefix, without allocating every preceding page.
        store.SeedRaw(stateStore, ProcessStateKeys.Sweep, marked with
        {
            PublicationCandidateRechecks = new Dictionary<string, ProcessPublicationRecheck>(StringComparer.Ordinal)
            {
                [sourceId] = recheck with { NextPage = missing },
            },
        });
        store.SeedRaw(stateStore, ProcessStateKeys.Candidates(Source.Tenant, missing),
            new ProcessIndexPage<ProcessSource>(1, missing, [Previous(missing)], null));
        (await checkpoints.EnsureCandidateAsync(Source, null, CancellationToken.None)).ShouldBeTrue();
        (await checkpoints.ReadCandidatePageAsync(Source.Tenant, missing)).ShouldNotBeNull().Entries.ShouldBe([Previous(missing), Source]);
    }

    /// <summary>A small complete proof releases pending publication without allocating a continuation in a full record.</summary>
    [Fact]
    public async Task OnePassProofClearsUnknownPageAtSweepByteCeiling()
    {
        InMemoryReadModelStore store = new();
        EventStoreProcessOptions options = new();
        string stateStore = options.StateStoreName;
        ProcessSweepStore sweeps = new(store, Options.Create(options), TimeProvider.System);
        ProcessCheckpointStore checkpoints = new(store, Options.Create(options), TimeProvider.System);
        string sourceId = ProcessStateKeys.SourceId(Source);
        store.SeedRaw(stateStore, ProcessStateKeys.Candidates(Source.Tenant, 0), new ProcessIndexPage<ProcessSource>(1, 0, [Previous(0)], null));
        store.SeedRaw(stateStore, ProcessStateKeys.TenantMarker(Source.Tenant), new ProcessTenantMarker(1, Source.Tenant));
        (await sweeps.PreparePublicationAsync(Source)).ShouldBeTrue();
        ProcessSweepState sweep = await sweeps.GetAsync();
        var observations = new Dictionary<string, ProcessPendingObservation>(StringComparer.Ordinal)
        {
            [sourceId] = new(Source, sweep.Cycle, false) { ObservedTransitionToken = "a" },
        };
        sweep = sweep with
        {
            PendingObservations = observations,
            PublicationCandidateRepairPages = new Dictionary<string, int>(StringComparer.Ordinal) { [sourceId] = 1 },
            PublicationCandidateUnknownPages = new Dictionary<string, bool>(StringComparer.Ordinal) { [sourceId] = true },
        };
        int padding = ProcessSweepState.MaxSerializedBytes - sweep.SerializedSize();
        observations[sourceId] = observations[sourceId] with { ObservedTransitionToken = new string('a', padding + 1) };
        sweep.SerializedSize().ShouldBe(ProcessSweepState.MaxSerializedBytes);
        store.SeedRaw(stateStore, ProcessStateKeys.Sweep, sweep);

        (await checkpoints.EnsureCandidateAsync(Source, null, CancellationToken.None)).ShouldBeTrue();
        ProcessSweepState completed = await sweeps.GetAsync();
        completed.PublicationCandidateUnknownPages.ShouldBeEmpty();
        completed.PendingPublications.ShouldBeEmpty();
        completed.PendingObservations[sourceId].ShouldBe(observations[sourceId]);
        (await checkpoints.ContainsCandidateAsync(Source)).ShouldBeTrue();
    }

    private static ProcessSource Previous(int page) => new(Source.Tenant, Source.Domain, $"prior-{page}");
}
