using System.Diagnostics.CodeAnalysis;

using Hexalith.EventStore.Contracts.Identity;

namespace Hexalith.EventStore.Admin.Abstractions.Models.Storage;

/// <summary>
/// Validates scope ownership and row/total consistency for versioned Admin storage indexes.
/// </summary>
public static class StorageIndexScopeValidator
{
    /// <summary>
    /// Validates a persisted <see cref="VerifiedStreamStorageScope"/> against the expected global or canonical tenant scope.
    /// </summary>
    /// <param name="scope">The loaded storage scope payload.</param>
    /// <param name="expectedTenantId">The expected canonical tenant identifier, or <see langword="null"/> for global scope.</param>
    /// <param name="failureReason">A diagnostic reason when validation fails; otherwise <see langword="null"/>.</param>
    /// <returns><see langword="true"/> when the payload establishes consistent ownership for the requested scope; otherwise <see langword="false"/>.</returns>
    public static bool TryValidateStorageScope(
        VerifiedStreamStorageScope? scope,
        string? expectedTenantId,
        out string? failureReason)
    {
        if (!TryValidateExpectedScopeArgument(expectedTenantId, out failureReason))
        {
            return false;
        }

        if (scope is null)
        {
            failureReason = "Storage scope payload is missing.";
            return false;
        }

        if (!HasExpectedScopeHeader(scope.ScopeKind, scope.ScopeTenantId, expectedTenantId, out failureReason))
        {
            return false;
        }

        return TryValidateStorageContent(scope.Overview, scope.HotStreams, expectedTenantId, out failureReason);
    }

    /// <summary>
    /// Validates storage overview and hot-stream contents against an expected scope (used both for versioned reads and unambiguous legacy tenant migration).
    /// </summary>
    /// <param name="overview">The storage overview payload.</param>
    /// <param name="hotStreams">The hot-streams collection.</param>
    /// <param name="expectedTenantId">The expected canonical tenant identifier, or <see langword="null"/> for global scope.</param>
    /// <param name="failureReason">A diagnostic reason when validation fails; otherwise <see langword="null"/>.</param>
    /// <returns><see langword="true"/> when overview totals, breakdown rows, and hot-stream rows are mutually consistent and belong to the expected scope; otherwise <see langword="false"/>.</returns>
    public static bool TryValidateStorageContent(
        StorageOverview? overview,
        IReadOnlyList<StreamStorageInfo>? hotStreams,
        string? expectedTenantId,
        out string? failureReason)
    {
        if (!TryValidateExpectedScopeArgument(expectedTenantId, out failureReason))
        {
            return false;
        }

        if (overview is null)
        {
            failureReason = "Storage overview payload is missing.";
            return false;
        }

        if (hotStreams is null)
        {
            failureReason = "Hot streams collection is missing.";
            return false;
        }

        if (!Enum.IsDefined(overview.IndexStatus)
            || overview.IndexStatus is StorageIndexStatus.Unavailable or StorageIndexStatus.MissingWriter)
        {
            failureReason = "Storage overview index status does not represent verified data.";
            return false;
        }

        if (overview.TotalEventCount < 0)
        {
            failureReason = "Total event count cannot be negative.";
            return false;
        }

        if (overview.TotalSizeBytes is < 0)
        {
            failureReason = "Total size bytes cannot be negative.";
            return false;
        }

        if (overview.TotalStreamCount is < 0)
        {
            failureReason = "Total stream count cannot be negative.";
            return false;
        }

        if (overview.TotalStreamCount == 0 && overview.TotalEventCount > 0)
        {
            failureReason = "Total event count is positive while total stream count is zero.";
            return false;
        }

        if (overview.IndexStatus == StorageIndexStatus.Empty
            && (overview.TotalEventCount > 0 || overview.TotalStreamCount is > 0 || hotStreams.Count > 0))
        {
            failureReason = "Storage overview is marked Empty but contains non-zero counts or rows.";
            return false;
        }

        var breakdownByTenant = new Dictionary<string, long>(StringComparer.Ordinal);
        long breakdownTotal = 0;
        try
        {
            foreach (TenantStorageInfo row in overview.TenantBreakdown)
            {
                if (row is null)
                {
                    failureReason = "Tenant breakdown contains a null entry.";
                    return false;
                }

                if (!IsCanonicalTenantOwnedByScope(row.TenantId, expectedTenantId, out failureReason))
                {
                    return false;
                }

                if (row.EventCount < 0 || row.SizeBytes is < 0)
                {
                    failureReason = "Tenant breakdown contains a negative event count or size.";
                    return false;
                }

                if (!breakdownByTenant.TryAdd(row.TenantId, row.EventCount))
                {
                    failureReason = "Tenant breakdown contains duplicate tenant entries.";
                    return false;
                }

                breakdownTotal = checked(breakdownTotal + row.EventCount);
            }
        }
        catch (OverflowException)
        {
            failureReason = "Tenant breakdown event counts overflowed.";
            return false;
        }

        if (breakdownTotal != overview.TotalEventCount)
        {
            failureReason = "Storage overview total event count does not match tenant breakdown sum.";
            return false;
        }

        if (overview.TotalStreamCount.HasValue && hotStreams.Count > overview.TotalStreamCount.Value)
        {
            failureReason = "Hot streams count exceeds total stream count.";
            return false;
        }

        var seenStreams = new HashSet<(string TenantId, string Domain, string AggregateId)>();
        var hotEventsByTenant = new Dictionary<string, long>(StringComparer.Ordinal);
        long totalHotEvents = 0;

        try
        {
            foreach (StreamStorageInfo stream in hotStreams)
            {
                if (stream is null)
                {
                    failureReason = "Hot streams contains a null entry.";
                    return false;
                }

                if (!IsCanonicalTenantOwnedByScope(stream.TenantId, expectedTenantId, out failureReason))
                {
                    return false;
                }

                if (string.IsNullOrWhiteSpace(stream.Domain) || string.IsNullOrWhiteSpace(stream.AggregateId))
                {
                    failureReason = "Hot stream entry is missing domain or aggregate identifier.";
                    return false;
                }

                if (stream.EventCount < 0 || stream.SizeBytes is < 0)
                {
                    failureReason = "Hot stream entry contains a negative event count or size.";
                    return false;
                }

                if (!seenStreams.Add((stream.TenantId, stream.Domain, stream.AggregateId)))
                {
                    failureReason = "Hot streams contains duplicate stream entries.";
                    return false;
                }

                long tenantHotSum = hotEventsByTenant.GetValueOrDefault(stream.TenantId);
                hotEventsByTenant[stream.TenantId] = checked(tenantHotSum + stream.EventCount);
                totalHotEvents = checked(totalHotEvents + stream.EventCount);
            }
        }
        catch (OverflowException)
        {
            failureReason = "Hot stream event counts overflowed.";
            return false;
        }

        if (totalHotEvents > overview.TotalEventCount)
        {
            failureReason = "Hot streams event sum exceeds overview total event count.";
            return false;
        }

        foreach ((string tenantId, long tenantHotSum) in hotEventsByTenant)
        {
            if (tenantHotSum > 0
                && (!breakdownByTenant.TryGetValue(tenantId, out long tenantBreakdownTotal) || tenantHotSum > tenantBreakdownTotal))
            {
                failureReason = "Hot streams event sum for a tenant exceeds its breakdown event count.";
                return false;
            }
        }

        failureReason = null;
        return true;
    }

    /// <summary>
    /// Validates a versioned snapshot policy index envelope against the expected scope.
    /// </summary>
    /// <param name="index">The loaded scoped policy index.</param>
    /// <param name="expectedTenantId">The expected canonical tenant identifier, or <see langword="null"/> for global scope.</param>
    /// <param name="failureReason">A diagnostic reason when validation fails; otherwise <see langword="null"/>.</param>
    /// <returns><see langword="true"/> when the envelope and every policy row belong to the expected scope; otherwise <see langword="false"/>.</returns>
    public static bool TryValidateSnapshotPolicies(
        ScopedStorageIndex<SnapshotPolicy>? index,
        string? expectedTenantId,
        out string? failureReason)
    {
        if (index is null)
        {
            failureReason = "Storage index envelope is missing.";
            return false;
        }

        if (!TryValidateEnvelope(index, expectedTenantId, out failureReason))
        {
            return false;
        }

        return TryValidateSnapshotPolicyItems(index.Items, expectedTenantId, out failureReason);
    }

    /// <summary>
    /// Validates snapshot policy rows against an expected canonical tenant or global scope.
    /// </summary>
    /// <param name="policies">The policy rows.</param>
    /// <param name="expectedTenantId">The expected canonical tenant identifier, or <see langword="null"/> for global scope.</param>
    /// <param name="failureReason">A diagnostic reason when validation fails; otherwise <see langword="null"/>.</param>
    /// <returns><see langword="true"/> when every row is valid, unique, and owned by the expected scope; otherwise <see langword="false"/>.</returns>
    public static bool TryValidateSnapshotPolicyItems(
        IReadOnlyList<SnapshotPolicy>? policies,
        string? expectedTenantId,
        out string? failureReason)
    {
        if (!TryValidateExpectedScopeArgument(expectedTenantId, out failureReason))
        {
            return false;
        }

        if (policies is null)
        {
            failureReason = "Snapshot policies list is missing.";
            return false;
        }

        var seen = new HashSet<(string TenantId, string Domain, string AggregateTypeKey)>();
        foreach (SnapshotPolicy policy in policies)
        {
            if (policy is null)
            {
                failureReason = "Snapshot policies list contains a null entry.";
                return false;
            }

            if (!IsCanonicalTenantOwnedByScope(policy.TenantId, expectedTenantId, out failureReason))
            {
                return false;
            }

            if (string.IsNullOrWhiteSpace(policy.Domain) || string.IsNullOrWhiteSpace(policy.AggregateType))
            {
                failureReason = "Snapshot policy entry is missing domain or aggregate type.";
                return false;
            }

            if (policy.IntervalEvents <= 0)
            {
                failureReason = "Snapshot policy interval must be positive.";
                return false;
            }

            string domainKey = policy.Domain.Trim().ToLowerInvariant();
            string aggregateKey = NormalizeAggregateTypeKey(policy.AggregateType);
            if (!seen.Add((policy.TenantId, domainKey, aggregateKey)))
            {
                failureReason = "Snapshot policies list contains duplicate policy entries.";
                return false;
            }
        }

        failureReason = null;
        return true;
    }

    /// <summary>
    /// Validates a versioned compaction jobs index envelope against the expected scope.
    /// </summary>
    /// <param name="index">The loaded scoped compaction jobs index.</param>
    /// <param name="expectedTenantId">The expected canonical tenant identifier, or <see langword="null"/> for global scope.</param>
    /// <param name="failureReason">A diagnostic reason when validation fails; otherwise <see langword="null"/>.</param>
    /// <returns><see langword="true"/> when the envelope and every job row belong to the expected scope; otherwise <see langword="false"/>.</returns>
    public static bool TryValidateCompactionJobs(
        ScopedStorageIndex<CompactionJob>? index,
        string? expectedTenantId,
        out string? failureReason)
    {
        if (index is null)
        {
            failureReason = "Storage index envelope is missing.";
            return false;
        }

        if (!TryValidateEnvelope(index, expectedTenantId, out failureReason))
        {
            return false;
        }

        var seenOperations = new HashSet<string>(StringComparer.Ordinal);
        foreach (CompactionJob job in index.Items)
        {
            if (job is null)
            {
                failureReason = "Compaction jobs list contains a null entry.";
                return false;
            }

            if (string.IsNullOrWhiteSpace(job.OperationId))
            {
                failureReason = "Compaction job entry is missing operation identifier.";
                return false;
            }

            if (!seenOperations.Add(job.OperationId))
            {
                failureReason = "Compaction jobs list contains duplicate operation identifiers.";
                return false;
            }

            if (!IsCanonicalTenantOwnedByScope(job.TenantId, expectedTenantId, out failureReason))
            {
                return false;
            }

            if (!Enum.IsDefined(job.Status))
            {
                failureReason = "Compaction job contains an undefined status value.";
                return false;
            }

            if (job.EventsCompacted is < 0 || job.SpaceReclaimedBytes is < 0)
            {
                failureReason = "Compaction job contains negative counts or reclaimed bytes.";
                return false;
            }
        }

        failureReason = null;
        return true;
    }

    /// <summary>
    /// Validates a versioned manual snapshot jobs index envelope against the expected scope.
    /// </summary>
    /// <param name="index">The loaded scoped snapshot jobs index.</param>
    /// <param name="expectedTenantId">The expected canonical tenant identifier, or <see langword="null"/> for global scope.</param>
    /// <param name="failureReason">A diagnostic reason when validation fails; otherwise <see langword="null"/>.</param>
    /// <returns><see langword="true"/> when the envelope and every snapshot job row belong to the expected scope; otherwise <see langword="false"/>.</returns>
    public static bool TryValidateSnapshotJobs(
        ScopedStorageIndex<SnapshotJob>? index,
        string? expectedTenantId,
        out string? failureReason)
    {
        if (index is null)
        {
            failureReason = "Storage index envelope is missing.";
            return false;
        }

        if (!TryValidateEnvelope(index, expectedTenantId, out failureReason))
        {
            return false;
        }

        return TryValidateSnapshotJobItems(index.Items, expectedTenantId, out failureReason);
    }

    /// <summary>
    /// Validates manual snapshot job rows against an expected canonical tenant or global scope.
    /// </summary>
    /// <param name="jobs">The snapshot job rows.</param>
    /// <param name="expectedTenantId">The expected canonical tenant identifier, or <see langword="null"/> for global scope.</param>
    /// <param name="failureReason">A diagnostic reason when validation fails; otherwise <see langword="null"/>.</param>
    /// <returns><see langword="true"/> when every row is valid, unique, and owned by the expected scope; otherwise <see langword="false"/>.</returns>
    public static bool TryValidateSnapshotJobItems(
        IReadOnlyList<SnapshotJob>? jobs,
        string? expectedTenantId,
        out string? failureReason)
    {
        if (!TryValidateExpectedScopeArgument(expectedTenantId, out failureReason))
        {
            return false;
        }

        if (jobs is null)
        {
            failureReason = "Snapshot jobs list is missing.";
            return false;
        }

        var seenOperations = new HashSet<string>(StringComparer.Ordinal);
        foreach (SnapshotJob job in jobs)
        {
            if (job is null)
            {
                failureReason = "Snapshot jobs list contains a null entry.";
                return false;
            }

            if (string.IsNullOrWhiteSpace(job.OperationId))
            {
                failureReason = "Snapshot job entry is missing operation identifier.";
                return false;
            }

            if (!seenOperations.Add(job.OperationId))
            {
                failureReason = "Snapshot jobs list contains duplicate operation identifiers.";
                return false;
            }

            if (!IsCanonicalTenantOwnedByScope(job.TenantId, expectedTenantId, out failureReason))
            {
                return false;
            }

            if (string.IsNullOrWhiteSpace(job.Domain) || string.IsNullOrWhiteSpace(job.AggregateId))
            {
                failureReason = "Snapshot job entry is missing domain or aggregate identifier.";
                return false;
            }

            if (job.SequenceNumber < 0 || !Enum.IsDefined(job.Status))
            {
                failureReason = "Snapshot job contains an invalid sequence number or undefined status.";
                return false;
            }
        }

        failureReason = null;
        return true;
    }

    private static bool TryValidateEnvelope<T>(
        [NotNullWhen(true)] ScopedStorageIndex<T>? index,
        string? expectedTenantId,
        out string? failureReason)
    {
        if (!TryValidateExpectedScopeArgument(expectedTenantId, out failureReason))
        {
            return false;
        }

        if (index is null)
        {
            failureReason = "Storage index envelope is missing.";
            return false;
        }

        if (!HasExpectedScopeHeader(index.ScopeKind, index.ScopeTenantId, expectedTenantId, out failureReason))
        {
            return false;
        }

        if (index.Items is null)
        {
            failureReason = "Storage index items collection is missing.";
            return false;
        }

        return true;
    }

    private static bool TryValidateExpectedScopeArgument(string? expectedTenantId, out string? failureReason)
    {
        if (expectedTenantId is not null
            && (!TenantCanonicalizer.TryCanonicalize(expectedTenantId, out string canonical)
                || !string.Equals(expectedTenantId, canonical, StringComparison.Ordinal)))
        {
            failureReason = "Expected tenant scope must be canonical.";
            return false;
        }

        failureReason = null;
        return true;
    }

    private static bool HasExpectedScopeHeader(
        string? scopeKind,
        string? scopeTenantId,
        string? expectedTenantId,
        out string? failureReason)
    {
        if (expectedTenantId is null)
        {
            if (!string.Equals(scopeKind, StorageIndexKeys.GlobalScopeKind, StringComparison.Ordinal)
                || scopeTenantId is not null)
            {
                failureReason = "Storage index envelope does not declare global scope.";
                return false;
            }

            failureReason = null;
            return true;
        }

        if (!string.Equals(scopeKind, StorageIndexKeys.TenantScopeKind, StringComparison.Ordinal)
            || !string.Equals(scopeTenantId, expectedTenantId, StringComparison.Ordinal))
        {
            failureReason = "Storage index envelope does not match the requested canonical tenant scope.";
            return false;
        }

        failureReason = null;
        return true;
    }

    private static bool IsCanonicalTenantOwnedByScope(
        string? candidateTenantId,
        string? expectedTenantId,
        out string? failureReason)
    {
        if (!TenantCanonicalizer.TryCanonicalize(candidateTenantId, out string canonical)
            || !string.Equals(candidateTenantId, canonical, StringComparison.Ordinal))
        {
            failureReason = "Storage index row contains an invalid, reserved, or non-canonical tenant identifier.";
            return false;
        }

        if (expectedTenantId is not null
            && !string.Equals(candidateTenantId, expectedTenantId, StringComparison.Ordinal))
        {
            failureReason = "Storage index row belongs to a different tenant than the requested scope.";
            return false;
        }

        failureReason = null;
        return true;
    }

    private static string NormalizeAggregateTypeKey(string aggregateType)
    {
        string trimmed = aggregateType.Trim();
        int lastDot = trimmed.LastIndexOf('.');
        string simpleName = lastDot >= 0 ? trimmed[(lastDot + 1)..] : trimmed;
        return simpleName.ToLowerInvariant();
    }
}
