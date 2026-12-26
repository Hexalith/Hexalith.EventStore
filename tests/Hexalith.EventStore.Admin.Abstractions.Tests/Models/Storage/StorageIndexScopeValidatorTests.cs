using Hexalith.EventStore.Admin.Abstractions.Models.Storage;

namespace Hexalith.EventStore.Admin.Abstractions.Tests.Models.Storage;

public class StorageIndexScopeValidatorTests
{
    private static StreamStorageInfo Stream(string tenant, string agg, long count)
        => new(tenant, "orders", agg, "OrdersAggregate", count, null, false, null);

    [Fact]
    public void TryValidateStorageScope_AcceptsValidTenantAllAndGlobalScopes()
    {
        var tenantAllScope = new VerifiedStreamStorageScope(
            new StorageOverview(5, null, [new TenantStorageInfo("all", 5, null, null)], 1, StorageIndexStatus.Populated),
            [Stream("all", "order-1", 5)])
        {
            ScopeKind = StorageIndexKeys.TenantScopeKind,
            ScopeTenantId = "all",
        };
        var globalScope = new VerifiedStreamStorageScope(
            new StorageOverview(12, null, [new TenantStorageInfo("all", 5, null, null), new TenantStorageInfo("tenant-a", 7, null, null)], 2, StorageIndexStatus.Populated),
            [Stream("tenant-a", "order-2", 7), Stream("all", "order-1", 5)])
        {
            ScopeKind = StorageIndexKeys.GlobalScopeKind,
            ScopeTenantId = null,
        };

        StorageIndexScopeValidator.TryValidateStorageScope(tenantAllScope, "all", out string? tenantErr).ShouldBeTrue(tenantErr);
        StorageIndexScopeValidator.TryValidateStorageScope(globalScope, null, out string? globalErr).ShouldBeTrue(globalErr);
    }

    [Fact]
    public void TryValidateStorageScope_RejectsMismatchedScopeHeaderOrMissingScope()
    {
        var overview = new StorageOverview(5, null, [new TenantStorageInfo("all", 5, null, null)], 1, StorageIndexStatus.Populated);
        StreamStorageInfo[] hot = [Stream("all", "order-1", 5)];

        // Missing ScopeKind/ScopeTenantId
        StorageIndexScopeValidator.TryValidateStorageScope(new VerifiedStreamStorageScope(overview, hot), "all", out _).ShouldBeFalse();
        // Global envelope read as tenant "all"
        StorageIndexScopeValidator.TryValidateStorageScope(
            new VerifiedStreamStorageScope(overview, hot) { ScopeKind = StorageIndexKeys.GlobalScopeKind, ScopeTenantId = null },
            "all",
            out _).ShouldBeFalse();
        // Tenant envelope read as global
        StorageIndexScopeValidator.TryValidateStorageScope(
            new VerifiedStreamStorageScope(overview, hot) { ScopeKind = StorageIndexKeys.TenantScopeKind, ScopeTenantId = "all" },
            null,
            out _).ShouldBeFalse();
        // Wrong tenant envelope
        StorageIndexScopeValidator.TryValidateStorageScope(
            new VerifiedStreamStorageScope(overview, hot) { ScopeKind = StorageIndexKeys.TenantScopeKind, ScopeTenantId = "tenant-b" },
            "tenant-a",
            out _).ShouldBeFalse();
    }

    [Fact]
    public void TryValidateStorageScope_RejectsForeignRowsNonCanonicalTenantsAndInconsistentTotals()
    {
        // Foreign tenant in breakdown
        var foreignBreakdown = new VerifiedStreamStorageScope(
            new StorageOverview(10, null, [new TenantStorageInfo("all", 5, null, null), new TenantStorageInfo("tenant-a", 5, null, null)], 2, StorageIndexStatus.Populated),
            [Stream("all", "o1", 5)])
        { ScopeKind = StorageIndexKeys.TenantScopeKind, ScopeTenantId = "all" };
        StorageIndexScopeValidator.TryValidateStorageScope(foreignBreakdown, "all", out _).ShouldBeFalse();

        // Foreign tenant in hot streams
        var foreignHot = new VerifiedStreamStorageScope(
            new StorageOverview(5, null, [new TenantStorageInfo("all", 5, null, null)], 2, StorageIndexStatus.Populated),
            [Stream("tenant-a", "o1", 5)])
        { ScopeKind = StorageIndexKeys.TenantScopeKind, ScopeTenantId = "all" };
        StorageIndexScopeValidator.TryValidateStorageScope(foreignHot, "all", out _).ShouldBeFalse();

        // Non-canonical mixed-case tenant in row
        var mixedCaseRow = new VerifiedStreamStorageScope(
            new StorageOverview(5, null, [new TenantStorageInfo("ALL", 5, null, null)], 1, StorageIndexStatus.Populated),
            [Stream("ALL", "o1", 5)])
        { ScopeKind = StorageIndexKeys.TenantScopeKind, ScopeTenantId = "all" };
        StorageIndexScopeValidator.TryValidateStorageScope(mixedCaseRow, "all", out _).ShouldBeFalse();

        // Breakdown sum does not match TotalEventCount
        var mismatchTotal = new VerifiedStreamStorageScope(
            new StorageOverview(99, null, [new TenantStorageInfo("all", 5, null, null)], 1, StorageIndexStatus.Populated),
            [Stream("all", "o1", 5)])
        { ScopeKind = StorageIndexKeys.TenantScopeKind, ScopeTenantId = "all" };
        StorageIndexScopeValidator.TryValidateStorageScope(mismatchTotal, "all", out _).ShouldBeFalse();

        // Hot stream sum exceeds overview total
        var hotExceedsTotal = new VerifiedStreamStorageScope(
            new StorageOverview(5, null, [new TenantStorageInfo("all", 5, null, null)], 1, StorageIndexStatus.Populated),
            [Stream("all", "o1", 6)])
        { ScopeKind = StorageIndexKeys.TenantScopeKind, ScopeTenantId = "all" };
        StorageIndexScopeValidator.TryValidateStorageScope(hotExceedsTotal, "all", out _).ShouldBeFalse();

        // Hot stream count exceeds TotalStreamCount
        var hotExceedsStreamCount = new VerifiedStreamStorageScope(
            new StorageOverview(10, null, [new TenantStorageInfo("all", 10, null, null)], 1, StorageIndexStatus.Populated),
            [Stream("all", "o1", 5), Stream("all", "o2", 5)])
        { ScopeKind = StorageIndexKeys.TenantScopeKind, ScopeTenantId = "all" };
        StorageIndexScopeValidator.TryValidateStorageScope(hotExceedsStreamCount, "all", out _).ShouldBeFalse();

        // Duplicate stream entry (same ordinal AggregateId)
        var duplicateStream = new VerifiedStreamStorageScope(
            new StorageOverview(10, null, [new TenantStorageInfo("all", 10, null, null)], 2, StorageIndexStatus.Populated),
            [Stream("all", "o1", 5), Stream("all", "o1", 5)])
        { ScopeKind = StorageIndexKeys.TenantScopeKind, ScopeTenantId = "all" };
        StorageIndexScopeValidator.TryValidateStorageScope(duplicateStream, "all", out _).ShouldBeFalse();

        // Case-distinct AggregateIds ARE valid!
        var caseDistinctStreams = new VerifiedStreamStorageScope(
            new StorageOverview(10, null, [new TenantStorageInfo("all", 10, null, null)], 2, StorageIndexStatus.Populated),
            [Stream("all", "Order", 5), Stream("all", "order", 5)])
        { ScopeKind = StorageIndexKeys.TenantScopeKind, ScopeTenantId = "all" };
        StorageIndexScopeValidator.TryValidateStorageScope(caseDistinctStreams, "all", out string? caseErr).ShouldBeTrue(caseErr);
    }

    [Fact]
    public void TryValidateSnapshotPolicies_RejectsCrossScopeForeignAndDuplicateRows()
    {
        DateTimeOffset now = DateTimeOffset.UtcNow;
        var validTenantAll = ScopedStorageIndex<SnapshotPolicy>.ForTenant("all", [new SnapshotPolicy("all", "orders", "OrderAggregate", 100, now)]);
        StorageIndexScopeValidator.TryValidateSnapshotPolicies(validTenantAll, "all", out string? err).ShouldBeTrue(err);

        // Wrong envelope scope
        StorageIndexScopeValidator.TryValidateSnapshotPolicies(
            ScopedStorageIndex<SnapshotPolicy>.Global([new SnapshotPolicy("all", "orders", "OrderAggregate", 100, now)]),
            "all",
            out _).ShouldBeFalse();

        // Foreign tenant row inside tenant "all" envelope
        StorageIndexScopeValidator.TryValidateSnapshotPolicies(
            ScopedStorageIndex<SnapshotPolicy>.ForTenant("all", [
                new SnapshotPolicy("all", "orders", "OrderAggregate", 100, now),
                new SnapshotPolicy("tenant-a", "orders", "OrderAggregate", 50, now),
            ]),
            "all",
            out _).ShouldBeFalse();

        // Reserved "system" tenant in global envelope
        StorageIndexScopeValidator.TryValidateSnapshotPolicies(
            ScopedStorageIndex<SnapshotPolicy>.Global([new SnapshotPolicy("system", "orders", "OrderAggregate", 100, now)]),
            null,
            out _).ShouldBeFalse();

        // Duplicate policy identity (qualified vs simple name)
        StorageIndexScopeValidator.TryValidateSnapshotPolicies(
            ScopedStorageIndex<SnapshotPolicy>.ForTenant("all", [
                new SnapshotPolicy("all", "orders", "OrderAggregate", 100, now),
                new SnapshotPolicy("all", "orders", "Samples.Orders.OrderAggregate", 200, now),
            ]),
            "all",
            out _).ShouldBeFalse();
    }

    [Fact]
    public void TryValidateCompactionJobs_RejectsForeignNonCanonicalAndDuplicateRows()
    {
        DateTimeOffset now = DateTimeOffset.UtcNow;
        var valid = ScopedStorageIndex<CompactionJob>.ForTenant("all", [
            new CompactionJob("op-1", "all", null, CompactionJobStatus.Completed, now, now, 10, null, null),
        ]);
        StorageIndexScopeValidator.TryValidateCompactionJobs(valid, "all", out string? err).ShouldBeTrue(err);

        // Foreign tenant row
        var foreign = ScopedStorageIndex<CompactionJob>.ForTenant("all", [
            new CompactionJob("op-1", "all", null, CompactionJobStatus.Completed, now, now, 10, null, null),
            new CompactionJob("op-2", "tenant-a", null, CompactionJobStatus.Completed, now, now, 20, null, null),
        ]);
        StorageIndexScopeValidator.TryValidateCompactionJobs(foreign, "all", out _).ShouldBeFalse();

        // Non-canonical tenant
        var mixedCase = ScopedStorageIndex<CompactionJob>.ForTenant("all", [
            new CompactionJob("op-1", "ALL", null, CompactionJobStatus.Completed, now, now, 10, null, null),
        ]);
        StorageIndexScopeValidator.TryValidateCompactionJobs(mixedCase, "all", out _).ShouldBeFalse();

        // Duplicate operation ID
        var duplicate = ScopedStorageIndex<CompactionJob>.Global([
            new CompactionJob("op-1", "all", null, CompactionJobStatus.Completed, now, now, 10, null, null),
            new CompactionJob("op-1", "tenant-a", null, CompactionJobStatus.Completed, now, now, 20, null, null),
        ]);
        StorageIndexScopeValidator.TryValidateCompactionJobs(duplicate, null, out _).ShouldBeFalse();
    }

    [Fact]
    public void TryValidateSnapshotJobs_RejectsForeignAndMismatchedScope()
    {
        DateTimeOffset now = DateTimeOffset.UtcNow;
        var valid = ScopedStorageIndex<SnapshotJob>.ForTenant("all", [
            new SnapshotJob("op-1", "all", "orders", "order-1", 5, SnapshotJobStatus.Done, now, now, "k", null, null),
        ]);
        StorageIndexScopeValidator.TryValidateSnapshotJobs(valid, "all", out string? err).ShouldBeTrue(err);

        var foreign = ScopedStorageIndex<SnapshotJob>.ForTenant("all", [
            new SnapshotJob("op-1", "tenant-a", "orders", "order-1", 5, SnapshotJobStatus.Done, now, now, "k", null, null),
        ]);
        StorageIndexScopeValidator.TryValidateSnapshotJobs(foreign, "all", out _).ShouldBeFalse();
    }
}
