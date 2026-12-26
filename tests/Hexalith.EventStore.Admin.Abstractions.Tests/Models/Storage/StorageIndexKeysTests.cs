using Hexalith.EventStore.Admin.Abstractions.Models.Storage;

namespace Hexalith.EventStore.Admin.Abstractions.Tests.Models.Storage;

public class StorageIndexKeysTests
{
    [Fact]
    public void AllStorageIndexFamilies_KeepLiteralTenantAllDisjointFromGlobal()
    {
        StorageIndexKeys.TenantVerifiedStorageScope("all").ShouldBe("admin:storage-activity:v3:tenant:all");
        StorageIndexKeys.GlobalVerifiedStorageScope.ShouldBe("admin:storage-activity:v3:global");
        StorageIndexKeys.TenantVerifiedStorageScope("all").ShouldNotBe(StorageIndexKeys.GlobalVerifiedStorageScope);

        StorageIndexKeys.TenantStorageOverview("all").ShouldBe("admin:storage-overview:v2:tenant:all");
        StorageIndexKeys.GlobalStorageOverview.ShouldBe("admin:storage-overview:v2:global");
        StorageIndexKeys.TenantStorageOverview("all").ShouldNotBe(StorageIndexKeys.GlobalStorageOverview);

        StorageIndexKeys.TenantHotStreams("all").ShouldBe("admin:storage-hot-streams:v2:tenant:all");
        StorageIndexKeys.GlobalHotStreams.ShouldBe("admin:storage-hot-streams:v2:global");
        StorageIndexKeys.TenantHotStreams("all").ShouldNotBe(StorageIndexKeys.GlobalHotStreams);

        StorageIndexKeys.TenantStreamCount("all").ShouldBe("admin:storage-stream-count:v2:tenant:all");
        StorageIndexKeys.GlobalStreamCount.ShouldBe("admin:storage-stream-count:v2:global");
        StorageIndexKeys.TenantStreamCount("all").ShouldNotBe(StorageIndexKeys.GlobalStreamCount);

        StorageIndexKeys.TenantSnapshotPolicies("all").ShouldBe("admin:storage-snapshot-policies:v2:tenant:all");
        StorageIndexKeys.GlobalSnapshotPolicies.ShouldBe("admin:storage-snapshot-policies:v2:global");
        StorageIndexKeys.TenantSnapshotPolicies("all").ShouldNotBe(StorageIndexKeys.GlobalSnapshotPolicies);

        StorageIndexKeys.TenantCompactionJobs("all").ShouldBe("admin:storage-compaction-jobs:v2:tenant:all");
        StorageIndexKeys.GlobalCompactionJobs.ShouldBe("admin:storage-compaction-jobs:v2:global");
        StorageIndexKeys.TenantCompactionJobs("all").ShouldNotBe(StorageIndexKeys.GlobalCompactionJobs);

        StorageIndexKeys.TenantSnapshotJobs("all").ShouldBe("admin:storage-snapshot-jobs:v2:tenant:all");
        StorageIndexKeys.GlobalSnapshotJobs.ShouldBe("admin:storage-snapshot-jobs:v2:global");
        StorageIndexKeys.TenantSnapshotJobs("all").ShouldNotBe(StorageIndexKeys.GlobalSnapshotJobs);

        StorageIndexKeys.StorageActivityWatermark("all:orders:order-1").ShouldBe("admin:storage-activity:v3:watermark:all:orders:order-1");
        StorageIndexKeys.StorageActivityWatermark("all:orders:order-1")
            .ShouldNotBe(StorageIndexKeys.StreamActivityWatermark("all:orders:order-1"));
    }

    [Fact]
    public void MixedCaseTenantAll_CanonicalizesToTenantAllDisjointFromGlobal()
    {
        StorageIndexKeys.VerifiedStorageScope("ALL").ShouldBe("admin:storage-activity:v3:tenant:all");
        StorageIndexKeys.VerifiedStorageScope(null).ShouldBe("admin:storage-activity:v3:global");
        StorageIndexKeys.StorageOverview("All").ShouldBe("admin:storage-overview:v2:tenant:all");
        StorageIndexKeys.HotStreams("ALL").ShouldBe("admin:storage-hot-streams:v2:tenant:all");
        StorageIndexKeys.StreamCount("ALL").ShouldBe("admin:storage-stream-count:v2:tenant:all");
        StorageIndexKeys.SnapshotPolicies("ALL").ShouldBe("admin:storage-snapshot-policies:v2:tenant:all");
        StorageIndexKeys.CompactionJobs("ALL").ShouldBe("admin:storage-compaction-jobs:v2:tenant:all");
        StorageIndexKeys.SnapshotJobs("ALL").ShouldBe("admin:storage-snapshot-jobs:v2:tenant:all");
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("system")]
    [InlineData("SYSTEM")]
    [InlineData(" all")]
    [InlineData("all ")]
    [InlineData("tenant:bad")]
    [InlineData("tenant_bad")]
    public void InvalidOrReservedTenants_AreRejectedAcrossAllKeyHelpers(string invalidTenant)
    {
        _ = Should.Throw<ArgumentException>(() => StorageIndexKeys.TenantVerifiedStorageScope(invalidTenant));
        _ = Should.Throw<ArgumentException>(() => StorageIndexKeys.TenantStorageOverview(invalidTenant));
        _ = Should.Throw<ArgumentException>(() => StorageIndexKeys.TenantHotStreams(invalidTenant));
        _ = Should.Throw<ArgumentException>(() => StorageIndexKeys.TenantStreamCount(invalidTenant));
        _ = Should.Throw<ArgumentException>(() => StorageIndexKeys.TenantSnapshotPolicies(invalidTenant));
        _ = Should.Throw<ArgumentException>(() => StorageIndexKeys.TenantCompactionJobs(invalidTenant));
        _ = Should.Throw<ArgumentException>(() => StorageIndexKeys.TenantSnapshotJobs(invalidTenant));
    }

    [Theory]
    [InlineData("all")]
    [InlineData("ALL")]
    [InlineData("system")]
    [InlineData("")]
    [InlineData(null)]
    public void LegacyUnambiguousTenantHelpers_RejectLiteralAllAndInvalidTenants(string? tenantId)
    {
        StorageIndexKeys.TryLegacyUnambiguousTenantSnapshotPolicies(tenantId, out string policyKey).ShouldBeFalse();
        policyKey.ShouldBeEmpty();
        StorageIndexKeys.TryLegacyUnambiguousTenantSnapshotJobs(tenantId, out string jobKey).ShouldBeFalse();
        jobKey.ShouldBeEmpty();
        StorageIndexKeys.TryLegacyUnambiguousTenantVerifiedStorageScope(tenantId, out string scopeKey).ShouldBeFalse();
        scopeKey.ShouldBeEmpty();
    }

    [Fact]
    public void LegacyUnambiguousTenantHelpers_ReturnCanonicalKeyForOrdinaryTenants()
    {
        StorageIndexKeys.TryLegacyUnambiguousTenantSnapshotPolicies("TENANT-A", out string policyKey).ShouldBeTrue();
        policyKey.ShouldBe("admin:storage-snapshot-policies:tenant-a");

        StorageIndexKeys.TryLegacyUnambiguousTenantSnapshotJobs("TENANT-A", out string jobKey).ShouldBeTrue();
        jobKey.ShouldBe("admin:storage-snapshot-jobs:tenant-a");

        StorageIndexKeys.TryLegacyUnambiguousTenantVerifiedStorageScope("TENANT-A", out string scopeKey).ShouldBeTrue();
        scopeKey.ShouldBe("admin:storage-activity:v2:scope:tenant-a");
    }
}
