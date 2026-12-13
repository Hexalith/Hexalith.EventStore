using System.Text.Json;

using Hexalith.EventStore.Client.Projections;
using Hexalith.EventStore.Testing.Fakes;

using NSubstitute;

using Shouldly;

namespace Hexalith.EventStore.Client.Tests.Projections;

// Keep real-time admission assertions free of competing test collections.
[Collection("GatewayNativeSourceMetadataAdmission")]
public sealed class SharedProjectionControlIndexTests
{
    private const string ControlIndexName = "widget-discovery";

    private static readonly SharedProjectionScope s_scope = new(
        "statestore", "tenant-a", "widget", "widget-index", ["ordinary-dispatch"]);

    [Fact]
    public async Task ConcurrentTenantsAndDuplicateDelivery_PersistOneGlobalMembershipPerTenant()
    {
        var store = new InMemoryReadModelStore();
        var coordinator = new SharedProjectionEpochCoordinator(store, store);
        SharedProjectionScope other = s_scope with { TenantId = "tenant-b" };
        SharedProjectionLease firstLease = await coordinator.RegisterWriterAsync(s_scope, "ordinary-dispatch");
        SharedProjectionLease secondLease = await coordinator.RegisterWriterAsync(other, "ordinary-dispatch");

        using var barrier = new Barrier(2);
        int arrivals = 0;
        store.ConcurrentWriteBeforeTrySave = () =>
        {
            if (Interlocked.Increment(ref arrivals) <= 2)
            {
                barrier.SignalAndWait(TimeSpan.FromSeconds(5)).ShouldBeTrue();
            }
        };
        SharedProjectionJournalResult[] results = await Task.WhenAll(
            Task.Run(() => coordinator.JournalAsync(s_scope, firstLease, Delivery(1))),
            Task.Run(() => coordinator.JournalAsync(other, secondLease, Delivery(1))));
        store.ConcurrentWriteBeforeTrySave = null;
        results.ShouldAllBe(result => result == SharedProjectionJournalResult.Journaled);

        ReadModelEntry<SharedProjectionControlIndexState> persisted = await store
            .GetAsync<SharedProjectionControlIndexState>(s_scope.StoreName, SharedProjectionControlIndexWriter.StateKey(ControlIndexName));
        persisted.Value.ShouldNotBeNull();
        persisted.Value.TenantIds.ShouldBe(["tenant-a", "tenant-b"]);
        persisted.Value.ScopeReceipts.Count.ShouldBe(2);
        (await coordinator.GetControlIndexTenantsAsync(s_scope.StoreName, ControlIndexName))
            .ShouldBe(["tenant-a", "tenant-b"]);

        (await coordinator.JournalAsync(s_scope, firstLease, Delivery(1)))
            .ShouldBe(SharedProjectionJournalResult.AlreadyJournaled);
        (await coordinator.JournalAsync(s_scope, firstLease, Delivery(1) with
        {
            ControlIndexIntent = new SharedProjectionControlIndexIntent("different-discovery"),
        })).ShouldBe(SharedProjectionJournalResult.IdentityConflict);
        (await coordinator.GetControlIndexTenantsAsync(s_scope.StoreName, "different-discovery"))
            .ShouldBeEmpty();
    }

    [Fact]
    public async Task CrashAfterGlobalReceiptBeforeTenantJournal_RetryConvergesWithoutStrandingDiscovery()
    {
        var store = new InMemoryReadModelStore();
        var coordinator = new SharedProjectionEpochCoordinator(store, store);
        SharedProjectionLease lease = await coordinator.RegisterWriterAsync(s_scope, "ordinary-dispatch");
        int writes = 0;
        store.ConcurrentWriteBeforeTrySave = () =>
        {
            if (Interlocked.Increment(ref writes) == 2)
            {
                throw new InvalidOperationException("crash before journal CAS");
            }
        };

        _ = await Should.ThrowAsync<InvalidOperationException>(() => coordinator.JournalAsync(s_scope, lease, Delivery(1)));
        store.ConcurrentWriteBeforeTrySave = null;
        ReadModelEntry<SharedProjectionControlIndexState> global = await store
            .GetAsync<SharedProjectionControlIndexState>(s_scope.StoreName, SharedProjectionControlIndexWriter.StateKey(ControlIndexName));
        global.Value.ShouldNotBeNull();
        global.Value.TenantIds.ShouldBe(["tenant-a"]);
        global.Value.ScopeReceipts.Count.ShouldBe(1);
        ReadModelEntry<SharedProjectionEpochState> epoch = await store
            .GetAsync<SharedProjectionEpochState>(s_scope.StoreName, s_scope.StateKey);
        epoch.Value!.Journal.ShouldBeEmpty();

        var restarted = new SharedProjectionEpochCoordinator(store, store);
        (await restarted.JournalAsync(s_scope, lease, Delivery(1))).ShouldBe(SharedProjectionJournalResult.Journaled);
        (await restarted.ReconcileControlIndexAsync(s_scope)).ShouldBe(1);
        (await restarted.CatchUpAsync(s_scope, Fold())).ShouldBe(1);
        (await restarted.ReadAsync<SharedProjectionControlIndexIntent>(s_scope, "index"))
            .Value!.IndexName.ShouldBe(ControlIndexName);
        (await store.GetAsync<SharedProjectionDeliveryReceipt>(
            s_scope.StoreName,
            s_scope.ReceiptKey(0, "widget-a", 1))).Value.ShouldNotBeNull();
        (await restarted.GetStatusAsync(s_scope)).PendingDeliveryCount.ShouldBe(0);
        (await restarted.JournalAsync(s_scope, lease, Delivery(1)))
            .ShouldBe(SharedProjectionJournalResult.AlreadyJournaled);
    }

    [Fact]
    public async Task CrashDuringPreparedCatchUp_ReconcilesControlReceiptBeforeOpeningGeneration()
    {
        var store = new InMemoryReadModelStore();
        var coordinator = new SharedProjectionEpochCoordinator(store, store);
        SharedProjectionLease lease = await coordinator.RegisterWriterAsync(s_scope, "ordinary-dispatch");
        (await coordinator.JournalAsync(s_scope, lease, Delivery(1))).ShouldBe(SharedProjectionJournalResult.Journaled);

        bool faulted = false;
        store.BatchFaultHook = (phase, _, _) =>
        {
            if (phase == ReadModelBatchPhase.BeforeCommit && !faulted)
            {
                faulted = true;
                throw new InvalidOperationException("crash during prepared catch-up");
            }

            return Task.CompletedTask;
        };
        _ = await Should.ThrowAsync<InvalidOperationException>(() => coordinator.CatchUpAsync(s_scope, Fold()));
        ReadModelEntry<SharedProjectionEpochState> pending = await store
            .GetAsync<SharedProjectionEpochState>(s_scope.StoreName, s_scope.StateKey);
        pending.Value!.Journal.Length.ShouldBe(1);
        pending.Value.Journal[0].Prepared.ShouldNotBeNull();
        pending.Value.Journal[0].PreparedControlIndexIntent.ShouldNotBeNull();
        (await coordinator.GetStatusAsync(s_scope)).PendingDeliveryCount.ShouldBe(1);
        (await coordinator.ReadAsync<SharedProjectionControlIndexIntent>(s_scope, "index")).IsStale.ShouldBeTrue();

        store.BatchFaultHook = null;
        var restarted = new SharedProjectionEpochCoordinator(store, store);
        (await restarted.ReconcileControlIndexAsync(s_scope)).ShouldBe(1);
        (await restarted.CatchUpAsync(s_scope, Fold())).ShouldBe(1);
        (await restarted.ReadAsync<SharedProjectionControlIndexIntent>(s_scope, "index"))
            .Value!.IndexName.ShouldBe(ControlIndexName);
        (await restarted.GetStatusAsync(s_scope)).PendingDeliveryCount.ShouldBe(0);
        ReadModelEntry<SharedProjectionControlIndexState> global = await store
            .GetAsync<SharedProjectionControlIndexState>(s_scope.StoreName, SharedProjectionControlIndexWriter.StateKey(ControlIndexName));
        global.Value!.TenantIds.ShouldBe(["tenant-a"]);
        global.Value.ScopeReceipts.Count.ShouldBe(1);
    }

    [Fact]
    public async Task StagedInventoryWithoutOrdinaryDelivery_RegistersDiscoveryBeforePromotion()
    {
        var store = new InMemoryReadModelStore();
        var coordinator = new SharedProjectionEpochCoordinator(store, store);
        _ = await coordinator.RegisterWriterAsync(s_scope, "ordinary-dispatch");
        _ = await coordinator.BeginAsync(s_scope, "rebuild", "inventory", new Dictionary<string, long>());
        var intent = new SharedProjectionControlIndexIntent(ControlIndexName);
        IReadOnlyList<ReadModelBatchOperation> manifest =
        [
            ReadModelBatchOperation.Write("index", intent, ReadModelBatchConcurrency.LastWrite),
        ];

        _ = await coordinator.StageAsync(s_scope, "rebuild", manifest, controlIndexIntent: intent);
        (await coordinator.GetControlIndexTenantsAsync(s_scope.StoreName, ControlIndexName))
            .ShouldBe(["tenant-a"]);
        (await coordinator.ReadAsync<SharedProjectionControlIndexIntent>(s_scope, "index"))
            .Generation.ShouldBe(0);
        _ = await Should.ThrowAsync<InvalidOperationException>(() => coordinator.StageAsync(
            s_scope,
            "rebuild",
            manifest,
            controlIndexIntent: new SharedProjectionControlIndexIntent("different-discovery")));

        var restarted = new SharedProjectionEpochCoordinator(store, store);
        (await restarted.ReconcileControlIndexAsync(s_scope)).ShouldBe(1);
        await restarted.CommitAsync(s_scope, "rebuild");
        (await restarted.ReadAsync<SharedProjectionControlIndexIntent>(s_scope, "index"))
            .Value!.IndexName.ShouldBe(ControlIndexName);
        (await restarted.GetStatusAsync(s_scope)).PendingDeliveryCount.ShouldBe(0);
        ReadModelEntry<SharedProjectionControlIndexState> global = await store
            .GetAsync<SharedProjectionControlIndexState>(s_scope.StoreName, SharedProjectionControlIndexWriter.StateKey(ControlIndexName));
        global.Value!.ScopeReceipts.Count.ShouldBe(1);
    }

    [Fact]
    public async Task CapturedPosition_CannotPublishUnjournaledDiscoveryIntent()
    {
        var store = new InMemoryReadModelStore();
        var coordinator = new SharedProjectionEpochCoordinator(store, store);
        _ = await coordinator.RegisterWriterAsync(s_scope, "ordinary-dispatch");
        _ = await coordinator.BeginAsync(
            s_scope,
            "rebuild",
            "inventory",
            new Dictionary<string, long> { ["widget-a"] = 1 });
        SharedProjectionLease lease = await coordinator.RefreshLeaseAsync(s_scope, "ordinary-dispatch");

        (await coordinator.JournalAsync(s_scope, lease, Delivery(1)))
            .ShouldBe(SharedProjectionJournalResult.Backpressure);
        (await coordinator.GetControlIndexTenantsAsync(s_scope.StoreName, ControlIndexName))
            .ShouldBeEmpty();

        var intent = new SharedProjectionControlIndexIntent(ControlIndexName);
        _ = await coordinator.StageAsync(
            s_scope,
            "rebuild",
            [ReadModelBatchOperation.Write("index", intent, ReadModelBatchConcurrency.LastWrite)],
            controlIndexIntent: intent);
        (await coordinator.GetControlIndexTenantsAsync(s_scope.StoreName, ControlIndexName))
            .ShouldBe(["tenant-a"]);
        await coordinator.CommitAsync(s_scope, "rebuild");
        (await coordinator.JournalAsync(s_scope, lease, Delivery(1)))
            .ShouldBe(SharedProjectionJournalResult.AlreadyCaptured);
    }

    [Fact]
    public async Task RestartWithMissingGlobalReceipt_ReconcilesPreparedJournalBeforeStatus()
    {
        var store = new InMemoryReadModelStore();
        var coordinator = new SharedProjectionEpochCoordinator(store, store);
        SharedProjectionLease lease = await coordinator.RegisterWriterAsync(s_scope, "ordinary-dispatch");
        (await coordinator.JournalAsync(s_scope, lease, Delivery(1)))
            .ShouldBe(SharedProjectionJournalResult.Journaled);
        string key = SharedProjectionControlIndexWriter.StateKey(ControlIndexName);
        ReadModelEntry<SharedProjectionControlIndexState> applied = await store
            .GetAsync<SharedProjectionControlIndexState>(s_scope.StoreName, key);
        applied.Value!.ScopeReceipts.Count.ShouldBe(1);

        // Model a restore of the global control document that lagged the tenant journal snapshot.
        (await store.TryEraseAsync(s_scope.StoreName, key, applied.ETag!)).ShouldBeTrue();
        (await coordinator.GetControlIndexTenantsAsync(s_scope.StoreName, ControlIndexName)).ShouldBeEmpty();

        var restarted = new SharedProjectionEpochCoordinator(store, store);
        (await restarted.GetStatusAsync(s_scope)).PendingDeliveryCount.ShouldBe(1);
        ReadModelEntry<SharedProjectionControlIndexState> restored = await store
            .GetAsync<SharedProjectionControlIndexState>(s_scope.StoreName, key);
        restored.Value!.TenantIds.ShouldBe(["tenant-a"]);
        restored.Value.ScopeReceipts.Count.ShouldBe(1);
        (await restarted.CatchUpAsync(s_scope, Fold())).ShouldBe(1);
        (await restarted.GetStatusAsync(s_scope)).PendingDeliveryCount.ShouldBe(0);
    }

    [Fact]
    public async Task RestoreAfterJournalDrain_ReconstructsMembershipFromRetainedTenantIntent()
    {
        var store = new InMemoryReadModelStore();
        var coordinator = new SharedProjectionEpochCoordinator(store, store);
        SharedProjectionLease lease = await coordinator.RegisterWriterAsync(s_scope, "ordinary-dispatch");
        (await coordinator.JournalAsync(s_scope, lease, Delivery(1)))
            .ShouldBe(SharedProjectionJournalResult.Journaled);
        (await coordinator.CatchUpAsync(s_scope, Fold())).ShouldBe(1);
        ReadModelEntry<SharedProjectionEpochState> durable = await store
            .GetAsync<SharedProjectionEpochState>(s_scope.StoreName, s_scope.StateKey);
        durable.Value!.Journal.ShouldBeEmpty();
        durable.Value.RetainedControlIndexNames.ShouldBe([ControlIndexName]);

        string key = SharedProjectionControlIndexWriter.StateKey(ControlIndexName);
        ReadModelEntry<SharedProjectionControlIndexState> prior = await store
            .GetAsync<SharedProjectionControlIndexState>(s_scope.StoreName, key);
        (await store.TryEraseAsync(s_scope.StoreName, key, prior.ETag!)).ShouldBeTrue();

        var restarted = new SharedProjectionEpochCoordinator(store, store);
        (await restarted.GetStatusAsync(s_scope)).PendingDeliveryCount.ShouldBe(0);
        ReadModelEntry<SharedProjectionControlIndexState> restored = await store
            .GetAsync<SharedProjectionControlIndexState>(s_scope.StoreName, key);
        restored.Value!.TenantIds.ShouldBe(["tenant-a"]);
        restored.Value.ScopeReceipts.Count.ShouldBe(1);
        (await restarted.ReadAsync<SharedProjectionControlIndexIntent>(s_scope, "index"))
            .Value!.IndexName.ShouldBe(ControlIndexName);
    }

    [Fact]
    public async Task CapacityRefusesAcknowledgement_UntilAuditedOffboardingPrunesAMember()
    {
        var store = new InMemoryReadModelStore();
        var coordinator = new SharedProjectionEpochCoordinator(store, store);
        var writer = new SharedProjectionControlIndexWriter(store);
        SharedProjectionLease firstLease = await coordinator.RegisterWriterAsync(s_scope, "ordinary-dispatch");
        (await coordinator.JournalAsync(s_scope, firstLease, Delivery(1)))
            .ShouldBe(SharedProjectionJournalResult.Journaled);
        _ = await coordinator.CatchUpAsync(s_scope, Fold());
        for (int number = 1; number < SharedProjectionControlIndexWriter.MaxTenants; number++)
        {
            SharedProjectionScope member = s_scope with { TenantId = $"tenant-{number:000}" };
            await writer.ApplyAsync(member, new SharedProjectionControlIndexIntent(ControlIndexName), CancellationToken.None);
        }

        SharedProjectionScope overflow = s_scope with { TenantId = "tenant-overflow" };
        SharedProjectionLease overflowLease = await coordinator.RegisterWriterAsync(overflow, "ordinary-dispatch");
        _ = await Should.ThrowAsync<SharedProjectionControlIndexCapacityException>(() =>
            coordinator.JournalAsync(overflow, overflowLease, Delivery(1)));
        ReadModelEntry<SharedProjectionEpochState> refused = await store
            .GetAsync<SharedProjectionEpochState>(overflow.StoreName, overflow.StateKey);
        refused.Value!.Journal.ShouldBeEmpty();
        ReadModelEntry<SharedProjectionControlIndexState> full = await store
            .GetAsync<SharedProjectionControlIndexState>(s_scope.StoreName, SharedProjectionControlIndexWriter.StateKey(ControlIndexName));
        full.Value!.TenantIds.Length.ShouldBe(SharedProjectionControlIndexWriter.MaxTenants);

        await coordinator.OffboardTenantAsync(s_scope, "audit-offboard-001");
        ReadModelEntry<SharedProjectionControlIndexTombstone> tombstone = await store
            .GetAsync<SharedProjectionControlIndexTombstone>(
                s_scope.StoreName,
                SharedProjectionControlIndexWriter.TombstoneKey(ControlIndexName, s_scope.TenantId));
        tombstone.Value!.AuditId.ShouldBe("audit-offboard-001");
        (await coordinator.GetStatusAsync(s_scope)).IsOffboarded.ShouldBeTrue();
        (await coordinator.GetControlIndexTenantsAsync(s_scope.StoreName, ControlIndexName))
            .ShouldNotContain(s_scope.TenantId);
        _ = await Should.ThrowAsync<InvalidOperationException>(() => coordinator.JournalAsync(s_scope, firstLease, Delivery(2)));

        (await coordinator.JournalAsync(overflow, overflowLease, Delivery(1)))
            .ShouldBe(SharedProjectionJournalResult.Journaled);
        (await coordinator.GetControlIndexTenantsAsync(s_scope.StoreName, ControlIndexName)).Count
            .ShouldBe(SharedProjectionControlIndexWriter.MaxTenants);
    }

    [Fact]
    public async Task InterruptedOffboarding_RestartReconcilesAuditedTombstoneAndPrune()
    {
        var store = new InMemoryReadModelStore();
        var coordinator = new SharedProjectionEpochCoordinator(store, store);
        SharedProjectionLease lease = await coordinator.RegisterWriterAsync(s_scope, "ordinary-dispatch");
        (await coordinator.JournalAsync(s_scope, lease, Delivery(1)))
            .ShouldBe(SharedProjectionJournalResult.Journaled);
        _ = await coordinator.CatchUpAsync(s_scope, Fold());

        int writes = 0;
        store.ConcurrentWriteBeforeTrySave = () =>
        {
            if (Interlocked.Increment(ref writes) == 2)
            {
                throw new InvalidOperationException("crash before tombstone CAS");
            }
        };
        _ = await Should.ThrowAsync<InvalidOperationException>(() =>
            coordinator.OffboardTenantAsync(s_scope, "audit-offboard-002"));
        store.ConcurrentWriteBeforeTrySave = null;
        ReadModelEntry<SharedProjectionEpochState> fenced = await store
            .GetAsync<SharedProjectionEpochState>(s_scope.StoreName, s_scope.StateKey);
        fenced.Value!.OffboardingAuditId.ShouldBe("audit-offboard-002");

        var restarted = new SharedProjectionEpochCoordinator(store, store);
        (await restarted.GetStatusAsync(s_scope)).IsOffboarded.ShouldBeTrue();
        ReadModelEntry<SharedProjectionControlIndexTombstone> tombstone = await store
            .GetAsync<SharedProjectionControlIndexTombstone>(
                s_scope.StoreName,
                SharedProjectionControlIndexWriter.TombstoneKey(ControlIndexName, s_scope.TenantId));
        tombstone.Value!.AuditId.ShouldBe("audit-offboard-002");
        (await restarted.GetControlIndexTenantsAsync(s_scope.StoreName, ControlIndexName)).ShouldBeEmpty();
        await restarted.OffboardTenantAsync(s_scope, "audit-offboard-002");
        _ = await Should.ThrowAsync<InvalidOperationException>(() =>
            restarted.OffboardTenantAsync(s_scope, "conflicting-audit"));
    }

    [Fact]
    public async Task NoncanonicalTenant_CannotCreateControlMembershipOrAcknowledgeDelivery()
    {
        var store = new InMemoryReadModelStore();
        var coordinator = new SharedProjectionEpochCoordinator(store, store);
        SharedProjectionScope invalid = s_scope with { TenantId = "Tenant-A" };
        SharedProjectionLease lease = await coordinator.RegisterWriterAsync(invalid, "ordinary-dispatch");

        _ = await Should.ThrowAsync<ArgumentException>(() => coordinator.JournalAsync(invalid, lease, Delivery(1)));
        (await coordinator.GetControlIndexTenantsAsync(invalid.StoreName, ControlIndexName)).ShouldBeEmpty();
        ReadModelEntry<SharedProjectionEpochState> epoch = await store
            .GetAsync<SharedProjectionEpochState>(invalid.StoreName, invalid.StateKey);
        epoch.Value!.Journal.ShouldBeEmpty();
    }

    [Fact]
    public async Task ControlIndexNameCannotBeSharedByUnrelatedProjectionFamilies()
    {
        var store = new InMemoryReadModelStore();
        var coordinator = new SharedProjectionEpochCoordinator(store, store);
        SharedProjectionLease firstLease = await coordinator.RegisterWriterAsync(s_scope, "ordinary-dispatch");
        (await coordinator.JournalAsync(s_scope, firstLease, Delivery(1)))
            .ShouldBe(SharedProjectionJournalResult.Journaled);
        SharedProjectionScope otherFamily = s_scope with { TenantId = "tenant-b", Family = "other-index" };
        SharedProjectionLease secondLease = await coordinator.RegisterWriterAsync(otherFamily, "ordinary-dispatch");

        _ = await Should.ThrowAsync<InvalidOperationException>(() =>
            coordinator.JournalAsync(otherFamily, secondLease, Delivery(1)));
        ReadModelEntry<SharedProjectionEpochState> refused = await store
            .GetAsync<SharedProjectionEpochState>(otherFamily.StoreName, otherFamily.StateKey);
        refused.Value!.Journal.ShouldBeEmpty();
        (await coordinator.GetControlIndexTenantsAsync(s_scope.StoreName, ControlIndexName))
            .ShouldBe(["tenant-a"]);
    }

    [Fact]
    public async Task AuthoritativeInventoryRestoresWholeControlIndexAfterJournalDrain()
    {
        var store = new InMemoryReadModelStore();
        var coordinator = new SharedProjectionEpochCoordinator(store, store);
        SharedProjectionScope second = s_scope with { TenantId = "tenant-b" };
        foreach (SharedProjectionScope scope in new[] { s_scope, second })
        {
            SharedProjectionLease lease = await coordinator.RegisterWriterAsync(scope, "ordinary-dispatch");
            (await coordinator.JournalAsync(scope, lease, Delivery(1)))
                .ShouldBe(SharedProjectionJournalResult.Journaled);
            (await coordinator.CatchUpAsync(scope, Fold())).ShouldBe(1);
        }

        string key = SharedProjectionControlIndexWriter.StateKey(ControlIndexName);
        ReadModelEntry<SharedProjectionControlIndexState> before = await store
            .GetAsync<SharedProjectionControlIndexState>(s_scope.StoreName, key);
        (await store.TryEraseAsync(s_scope.StoreName, key, before.ETag!)).ShouldBeTrue();

        var restarted = new SharedProjectionEpochCoordinator(store, store);
        (await restarted.ReconcileControlIndexInventoryAsync([s_scope, second])).ShouldBe(2);
        ReadModelEntry<SharedProjectionControlIndexState> restored = await store
            .GetAsync<SharedProjectionControlIndexState>(s_scope.StoreName, key);
        restored.Value!.TenantIds.ShouldBe(["tenant-a", "tenant-b"]);
        restored.Value.ScopeReceipts.Count.ShouldBe(2);
        _ = await Should.ThrowAsync<ArgumentException>(() =>
            restarted.ReconcileControlIndexInventoryAsync([s_scope, s_scope]));
    }

    /// <summary>Unknown or malformed tenant tombstones never establish live membership in a partial read.</summary>
    [Theory]
    [InlineData("tenant")]
    [InlineData("index")]
    [InlineData("audit")]
    [InlineData("json")]
    public async Task PartialMembershipExcludesMalformedTombstoneWhileStrictReaderStillFails(string corruption)
    {
        var store = new InMemoryReadModelStore();
        var coordinator = new SharedProjectionEpochCoordinator(store, store);
        foreach (SharedProjectionScope scope in new[] { s_scope, s_scope with { TenantId = "tenant-b" } })
        {
            SharedProjectionLease lease = await coordinator.RegisterWriterAsync(scope, "ordinary-dispatch");
            await coordinator.JournalAsync(scope, lease, Delivery(1));
            await coordinator.CatchUpAsync(scope, Fold());
        }
        string key = SharedProjectionControlIndexWriter.TombstoneKey(ControlIndexName, s_scope.TenantId);
        if (corruption == "json") store.SeedRaw(s_scope.StoreName, key, "unreadable tombstone");
        else store.SeedRaw(s_scope.StoreName, key, new SharedProjectionControlIndexTombstone(
            corruption == "index" ? "foreign-index" : ControlIndexName,
            corruption == "tenant" ? "foreign-tenant" : s_scope.TenantId, corruption == "audit" ? "" : "audit"));
        SharedProjectionControlIndexReadResult result = await coordinator.GetAvailableControlIndexTenantsAsync(s_scope.StoreName, ControlIndexName);
        result.IsIncomplete.ShouldBeTrue();
        result.Tenants.ShouldBe(["tenant-b"]);
        await Should.ThrowAsync<Exception>(() => coordinator.GetControlIndexTenantsAsync(s_scope.StoreName, ControlIndexName));
    }

    /// <summary>A corrupt global registry cannot be turned into healthy partial membership.</summary>
    [Fact]
    public async Task PartialReadStillRequiresValidatedGlobalRegistry()
    {
        var store = new InMemoryReadModelStore();
        var coordinator = new SharedProjectionEpochCoordinator(store, store);
        store.SeedRaw(s_scope.StoreName, SharedProjectionControlIndexWriter.StateKey(ControlIndexName),
            new SharedProjectionControlIndexState(999, ControlIndexName, "widget", "widget-index", ["tenant-a"],
                new Dictionary<string, SharedProjectionControlIndexReceipt>()));
        await Should.ThrowAsync<InvalidOperationException>(() => coordinator.GetAvailableControlIndexTenantsAsync(s_scope.StoreName, ControlIndexName));
    }

    /// <summary>Both readers reject a globally oversized registry before acquiring any tenant tombstone.</summary>
    /// <param name="exceededLimit">The independent capacity limit exceeded by the persisted fixture.</param>
    [Theory]
    [InlineData("tenants")]
    [InlineData("receipts")]
    [InlineData("bytes")]
    [InlineData("escaped-bytes")]
    public async Task OverCapacityRegistryRefusesBothReadersBeforeTenantAcquisition(string exceededLimit)
    {
        string[] tenants = exceededLimit == "tenants"
            ? [.. Enumerable.Range(0, SharedProjectionControlIndexWriter.MaxTenants + 1).Select(number => $"tenant-{number}")]
            : [s_scope.TenantId];
        var receipts = new Dictionary<string, SharedProjectionControlIndexReceipt>(StringComparer.Ordinal);
        if (exceededLimit == "receipts")
        {
            for (int number = 0; number <= SharedProjectionControlIndexWriter.MaxReceipts; number++)
            {
                receipts.Add($"scope-{number}", new SharedProjectionControlIndexReceipt(tenants[0], "digest"));
            }
        }
        else if (exceededLimit == "bytes")
        {
            receipts.Add("scope", new SharedProjectionControlIndexReceipt(tenants[0],
                new string('a', SharedProjectionControlIndexWriter.MaxStateBytes)));
        }
        else if (exceededLimit == "escaped-bytes")
        {
            receipts.Add("scope", new SharedProjectionControlIndexReceipt(tenants[0],
                new string('\u00e9', SharedProjectionControlIndexWriter.MaxStateBytes / 4)));
        }

        var persisted = new SharedProjectionControlIndexState(2, ControlIndexName, s_scope.Domain, s_scope.Family, tenants, receipts);
        (tenants.Length > SharedProjectionControlIndexWriter.MaxTenants).ShouldBe(exceededLimit == "tenants");
        (receipts.Count > SharedProjectionControlIndexWriter.MaxReceipts).ShouldBe(exceededLimit == "receipts");
        (JsonSerializer.SerializeToUtf8Bytes(persisted).Length > SharedProjectionControlIndexWriter.MaxStateBytes)
            .ShouldBe(exceededLimit is "bytes" or "escaped-bytes");

        var store = Substitute.For<IReadModelStore>();
        store.GetAsync<SharedProjectionControlIndexState>(s_scope.StoreName, SharedProjectionControlIndexWriter.StateKey(ControlIndexName),
                Arg.Any<CancellationToken>())
            .Returns(new ReadModelEntry<SharedProjectionControlIndexState>(persisted, "v1"));
        store.GetAsync<SharedProjectionControlIndexTombstone>(s_scope.StoreName, Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(new ReadModelEntry<SharedProjectionControlIndexTombstone>(null, null));
        var coordinator = new SharedProjectionEpochCoordinator(store, new InMemoryReadModelStore());

        await Should.ThrowAsync<InvalidOperationException>(() => coordinator.GetControlIndexTenantsAsync(s_scope.StoreName, ControlIndexName));
        await Should.ThrowAsync<InvalidOperationException>(() => coordinator.GetAvailableControlIndexTenantsAsync(s_scope.StoreName, ControlIndexName));
        await store.DidNotReceive().GetAsync<SharedProjectionControlIndexTombstone>(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>());
    }

    /// <summary>Exact tenant and receipt count limits succeed on both readers and complete tombstone discovery.</summary>
    [Fact]
    public async Task ExactTenantAndReceiptLimitsAllowBothReadersToCompleteDiscovery()
    {
        string[] tenants = [.. Enumerable.Range(0, SharedProjectionControlIndexWriter.MaxTenants).Select(number => $"t{number:00}")];
        var receipts = new Dictionary<string, SharedProjectionControlIndexReceipt>(StringComparer.Ordinal);
        for (int number = 0; number < SharedProjectionControlIndexWriter.MaxReceipts; number++)
        {
            receipts.Add($"s{number:000}", new SharedProjectionControlIndexReceipt(tenants[number % tenants.Length], "d"));
        }

        var persisted = new SharedProjectionControlIndexState(2, ControlIndexName, s_scope.Domain, s_scope.Family, tenants, receipts);
        tenants.Length.ShouldBe(SharedProjectionControlIndexWriter.MaxTenants);
        receipts.Count.ShouldBe(SharedProjectionControlIndexWriter.MaxReceipts);
        JsonSerializer.SerializeToUtf8Bytes(persisted).Length.ShouldBeLessThanOrEqualTo(SharedProjectionControlIndexWriter.MaxStateBytes);

        var store = new InMemoryReadModelStore();
        store.SeedRaw(s_scope.StoreName, SharedProjectionControlIndexWriter.StateKey(ControlIndexName), persisted);
        string tombstonedTenant = tenants[0];
        store.SeedRaw(
            s_scope.StoreName,
            SharedProjectionControlIndexWriter.TombstoneKey(ControlIndexName, tombstonedTenant),
            new SharedProjectionControlIndexTombstone(ControlIndexName, tombstonedTenant, "audit-boundary-001"));
        var coordinator = new SharedProjectionEpochCoordinator(store, store);
        string[] expectedLive = [.. tenants.Skip(1)];

        IReadOnlyList<string> strictResult = await coordinator.GetControlIndexTenantsAsync(s_scope.StoreName, ControlIndexName);
        strictResult.ShouldBe(expectedLive);

        SharedProjectionControlIndexReadResult availableResult = await coordinator
            .GetAvailableControlIndexTenantsAsync(s_scope.StoreName, ControlIndexName);
        availableResult.IsIncomplete.ShouldBeFalse();
        availableResult.Tenants.ShouldBe(expectedLive);
    }

    /// <summary>The exact serialized-state byte cap succeeds while one byte over fails closed before any tombstone read.</summary>
    /// <param name="encodingCase">Whether the digest uses plain ASCII or escaped non-ASCII characters.</param>
    [Theory]
    [InlineData("ascii")]
    [InlineData("escaped-utf8")]
    public async Task ExactSerializedStateByteBoundaryAcceptsAtLimitAndRefusesOneByteOverBeforeTombstoneReads(string encodingCase)
    {
        SharedProjectionControlIndexState BuildState(string digest)
            => new(
                2,
                ControlIndexName,
                s_scope.Domain,
                s_scope.Family,
                [s_scope.TenantId],
                new Dictionary<string, SharedProjectionControlIndexReceipt>(StringComparer.Ordinal)
                {
                    ["scope"] = new SharedProjectionControlIndexReceipt(s_scope.TenantId, digest),
                });

        int baseBytes = JsonSerializer.SerializeToUtf8Bytes(BuildState(string.Empty)).Length;
        int remaining = SharedProjectionControlIndexWriter.MaxStateBytes - baseBytes;
        remaining.ShouldBeGreaterThan(16);

        string exactDigest = encodingCase == "escaped-utf8"
            ? new string('\u00e9', remaining / 6) + new string('a', remaining % 6)
            : new string('a', remaining);
        string overByOneDigest = exactDigest + "a";

        SharedProjectionControlIndexState exactState = BuildState(exactDigest);
        SharedProjectionControlIndexState overByOneState = BuildState(overByOneDigest);
        JsonSerializer.SerializeToUtf8Bytes(exactState).Length.ShouldBe(SharedProjectionControlIndexWriter.MaxStateBytes);
        JsonSerializer.SerializeToUtf8Bytes(overByOneState).Length.ShouldBe(SharedProjectionControlIndexWriter.MaxStateBytes + 1);

        string stateKey = SharedProjectionControlIndexWriter.StateKey(ControlIndexName);
        string tombstoneKey = SharedProjectionControlIndexWriter.TombstoneKey(ControlIndexName, s_scope.TenantId);

        var exactStore = Substitute.For<IReadModelStore>();
        exactStore.GetAsync<SharedProjectionControlIndexState>(s_scope.StoreName, stateKey, Arg.Any<CancellationToken>())
            .Returns(new ReadModelEntry<SharedProjectionControlIndexState>(exactState, "v1"));
        exactStore.GetAsync<SharedProjectionControlIndexTombstone>(s_scope.StoreName, tombstoneKey, Arg.Any<CancellationToken>())
            .Returns(new ReadModelEntry<SharedProjectionControlIndexTombstone>(null, null));
        var exactCoordinator = new SharedProjectionEpochCoordinator(exactStore, new InMemoryReadModelStore());

        (await exactCoordinator.GetControlIndexTenantsAsync(s_scope.StoreName, ControlIndexName))
            .ShouldBe([s_scope.TenantId]);
        SharedProjectionControlIndexReadResult exactAvailable = await exactCoordinator
            .GetAvailableControlIndexTenantsAsync(s_scope.StoreName, ControlIndexName);
        exactAvailable.IsIncomplete.ShouldBeFalse();
        exactAvailable.Tenants.ShouldBe([s_scope.TenantId]);
        await exactStore.Received(2).GetAsync<SharedProjectionControlIndexTombstone>(
            s_scope.StoreName,
            tombstoneKey,
            Arg.Any<CancellationToken>());

        var overStore = Substitute.For<IReadModelStore>();
        overStore.GetAsync<SharedProjectionControlIndexState>(s_scope.StoreName, stateKey, Arg.Any<CancellationToken>())
            .Returns(new ReadModelEntry<SharedProjectionControlIndexState>(overByOneState, "v1"));
        overStore.GetAsync<SharedProjectionControlIndexTombstone>(s_scope.StoreName, Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(new ReadModelEntry<SharedProjectionControlIndexTombstone>(null, null));
        var overCoordinator = new SharedProjectionEpochCoordinator(overStore, new InMemoryReadModelStore());

        _ = await Should.ThrowAsync<InvalidOperationException>(() => overCoordinator.GetControlIndexTenantsAsync(s_scope.StoreName, ControlIndexName));
        _ = await Should.ThrowAsync<InvalidOperationException>(() => overCoordinator.GetAvailableControlIndexTenantsAsync(s_scope.StoreName, ControlIndexName));
        await overStore.DidNotReceive().GetAsync<SharedProjectionControlIndexTombstone>(
            Arg.Any<string>(),
            Arg.Any<string>(),
            Arg.Any<CancellationToken>());
    }

    private static SharedProjectionDelivery Delivery(long position)
        => new(
            "widget-a",
            position,
            JsonSerializer.SerializeToUtf8Bytes(1),
            JsonSerializer.SerializeToUtf8Bytes(position),
            new SharedProjectionControlIndexIntent(ControlIndexName));

    private static Func<SharedProjectionDelivery, long, CancellationToken, Task<IReadOnlyList<ReadModelBatchOperation>>> Fold()
        => (delivery, _, _) => Task.FromResult<IReadOnlyList<ReadModelBatchOperation>>(
        [
            ReadModelBatchOperation.Write(
                "index",
                new SharedProjectionControlIndexIntent(ControlIndexName),
                ReadModelBatchConcurrency.LastWrite),
        ]);
}
