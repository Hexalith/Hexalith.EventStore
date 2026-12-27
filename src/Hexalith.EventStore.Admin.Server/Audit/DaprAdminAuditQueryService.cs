using Hexalith.EventStore.Admin.Abstractions.Audit;
using Hexalith.EventStore.Admin.Abstractions.Models.Common;
using Hexalith.EventStore.Admin.Abstractions.Services;
using Hexalith.EventStore.Admin.Server.Configuration;
using Hexalith.EventStore.Contracts.Identity;

using Microsoft.Extensions.Options;

namespace Hexalith.EventStore.Admin.Server.Audit;

/// <summary>
/// Read-only DAPR-backed implementation of <see cref="IAdminAuditQueryService"/> enforcing
/// pre-access tenant/platform partitioning, stable ordering, opaque scope-bound pagination,
/// bounded export, and fail-closed handling of corrupt or unavailable records.
/// </summary>
internal sealed class DaprAdminAuditQueryService : IAdminAuditQueryService {
    private readonly AdminAuditCursorCodec _cursorCodec;
    private readonly AdminServerOptions _options;
    private readonly IAdminAuditStore _store;
    private readonly TimeProvider _timeProvider;

    /// <summary>Initializes a new instance of the <see cref="DaprAdminAuditQueryService"/> class.</summary>
    /// <param name="store">Durable audit store.</param>
    /// <param name="cursorCodec">Opaque scope-bound pagination cursor codec.</param>
    /// <param name="options">Admin server options.</param>
    /// <param name="timeProvider">Optional time provider.</param>
    public DaprAdminAuditQueryService(
        IAdminAuditStore store,
        AdminAuditCursorCodec cursorCodec,
        IOptions<AdminServerOptions> options,
        TimeProvider? timeProvider = null) {
        ArgumentNullException.ThrowIfNull(store);
        ArgumentNullException.ThrowIfNull(cursorCodec);
        ArgumentNullException.ThrowIfNull(options);
        _store = store;
        _cursorCodec = cursorCodec;
        _options = options.Value;
        _timeProvider = timeProvider ?? TimeProvider.System;
    }

    /// <inheritdoc/>
    public async Task<PagedResult<AdminAuditSummary>> QueryAuditRecordsAsync(
        AdminAuditQueryFilter filter,
        CancellationToken ct = default) {
        ArgumentNullException.ThrowIfNull(filter);

        string? canonicalTenant = ValidateOptionalTenant(filter.TenantId);
        int pageSize = Math.Clamp(filter.Count, 1, Math.Clamp(_options.MaxAuditPageSize, 1, 500));
        string scopeBinding = AdminAuditCursorCodec.BuildScopeBinding(canonicalTenant);
        string filterHash = AdminAuditCursorCodec.ComputeFilterHash(filter);

        DateTimeOffset? cursorTimestamp = null;
        string? cursorAuditId = null;
        if (!string.IsNullOrWhiteSpace(filter.Cursor)) {
            if (!_cursorCodec.TryDecode(filter.Cursor, scopeBinding, filterHash, out DateTimeOffset decodedTime, out string decodedId)) {
                throw new ArgumentException("The supplied pagination cursor is invalid for this query scope.", nameof(filter));
            }

            cursorTimestamp = decodedTime;
            cursorAuditId = decodedId;
        }

        // Tenant-filtered BEFORE data access: tenant queries read ONLY admin:audit:v1:index:tenant:{tenant}.
        IReadOnlyList<AdminAuditIndexEntry> indexEntries = await _store.GetIndexEntriesAsync(canonicalTenant, ct).ConfigureAwait(false);
        IReadOnlyList<AdminAuditIndexEntry> orderedCandidates = FilterIndexEntries(indexEntries, filter, canonicalTenant);

        DateTimeOffset nowUtc = _timeProvider.GetUtcNow();
        List<AdminAuditRecord> allMatching = [];
        List<AdminAuditRecord> pageItems = [];
        bool hasMore = false;

        foreach (AdminAuditIndexEntry candidate in orderedCandidates) {
            (AdminAuditRecord Record, string ETag)? loaded = await _store.GetRecordAsync(candidate.AuditId, ct).ConfigureAwait(false);
            if (loaded is null) {
                throw new AdminAuditStoreCorruptException("Audit index references a missing durable audit record.");
            }

            AdminAuditRecord record = loaded.Value.Record;
            if (canonicalTenant is not null
                && (record.ScopeKind != AdminAuditScopeKind.Tenant
                    || !string.Equals(record.TenantId, canonicalTenant, StringComparison.Ordinal))) {
                throw new AdminAuditStoreCorruptException("Tenant-scoped audit index contains a cross-tenant record.");
            }

            if (!MatchesRecordFilters(record, filter)) {
                continue;
            }

            allMatching.Add(record);

            if (cursorTimestamp.HasValue && cursorAuditId is not null
                && !IsStrictlyAfterCursor(record.RequestedAtUtc, record.AuditId, cursorTimestamp.Value, cursorAuditId)) {
                continue;
            }

            if (pageItems.Count < pageSize) {
                pageItems.Add(record);
            }
            else {
                hasMore = true;
            }
        }

        string? nextCursor = hasMore && pageItems.Count > 0
            ? _cursorCodec.Encode(scopeBinding, filterHash, pageItems[^1].RequestedAtUtc, pageItems[^1].AuditId)
            : null;

        IReadOnlyList<AdminAuditSummary> summaries = pageItems
            .Select(record => record.ToSummary(nowUtc))
            .ToArray();

        return new PagedResult<AdminAuditSummary>(summaries, allMatching.Count, nextCursor);
    }

    /// <inheritdoc/>
    public async Task<AdminAuditDetail?> GetAuditRecordAsync(
        string auditId,
        string? tenantId,
        CancellationToken ct = default) {
        ArgumentException.ThrowIfNullOrWhiteSpace(auditId);
        string? canonicalTenant = ValidateOptionalTenant(tenantId);

        // A caller-supplied ID alone cannot authorize a read from the shared record namespace.
        if (canonicalTenant is not null) {
            var entries = await _store.GetIndexEntriesAsync(canonicalTenant, ct).ConfigureAwait(false);
            if (!entries.Any(entry => entry.TenantId == canonicalTenant && entry.AuditId == auditId)) {
                return null;
            }
        }

        (AdminAuditRecord Record, string ETag)? loaded = await _store.GetRecordAsync(auditId, ct).ConfigureAwait(false);
        if (loaded is null) {
            return null;
        }

        AdminAuditRecord record = loaded.Value.Record;
        if (canonicalTenant is not null
            && (record.ScopeKind != AdminAuditScopeKind.Tenant
                || !string.Equals(record.TenantId, canonicalTenant, StringComparison.Ordinal))) {
            // Fail closed identically to absent record so cross-tenant existence is never disclosed.
            return null;
        }

        return record.ToDetail(_timeProvider.GetUtcNow());
    }

    /// <inheritdoc/>
    public async Task<AdminAuditDetail?> GetAuditRecordByOperationAsync(
        string operationId,
        string? tenantId,
        CancellationToken ct = default) {
        ArgumentException.ThrowIfNullOrWhiteSpace(operationId);
        string? canonicalTenant = ValidateOptionalTenant(tenantId);

        (AdminAuditRecord Record, string ETag)? loaded;
        if (canonicalTenant is not null) {
            loaded = await _store.GetByOperationAsync(AdminAuditScopeKind.Tenant, canonicalTenant, operationId, ct).ConfigureAwait(false);
        }
        else {
            // Platform-scoped read checks global operations first, then falls back to global index for tenant operationId,
            // preferring the authoritative non-Denied operation owner over any subsequent 409 conflict denial record.
            loaded = await _store.GetByOperationAsync(AdminAuditScopeKind.Global, null, operationId, ct).ConfigureAwait(false);
            if (loaded is null) {
                IReadOnlyList<AdminAuditIndexEntry> globalEntries = await _store.GetIndexEntriesAsync(null, ct).ConfigureAwait(false);
                AdminAuditIndexEntry? match = globalEntries.FirstOrDefault(item =>
                        string.Equals(item.OperationId, operationId, StringComparison.Ordinal)
                        && item.State != AdminAuditState.Denied)
                    ?? globalEntries.FirstOrDefault(item => string.Equals(item.OperationId, operationId, StringComparison.Ordinal));
                if (match is not null) {
                    loaded = match.TenantId is not null
                        ? await _store.GetByOperationAsync(AdminAuditScopeKind.Tenant, match.TenantId, operationId, ct).ConfigureAwait(false)
                            ?? await _store.GetRecordAsync(match.AuditId, ct).ConfigureAwait(false)
                        : await _store.GetRecordAsync(match.AuditId, ct).ConfigureAwait(false);
                }
            }
        }

        if (loaded is null) {
            return null;
        }

        AdminAuditRecord record = loaded.Value.Record;
        if (canonicalTenant is not null
            && (record.ScopeKind != AdminAuditScopeKind.Tenant
                || !string.Equals(record.TenantId, canonicalTenant, StringComparison.Ordinal))) {
            return null;
        }

        return record.ToDetail(_timeProvider.GetUtcNow());
    }

    /// <inheritdoc/>
    public async Task<AdminAuditExportResult> ExportAuditRecordsAsync(
        AdminAuditQueryFilter filter,
        CancellationToken ct = default) {
        ArgumentNullException.ThrowIfNull(filter);
        string? canonicalTenant = ValidateOptionalTenant(filter.TenantId);
        int maxExport = Math.Clamp(_options.MaxAuditExportRecords, 1, 2_000);
        int requestedCap = filter.Count > 0 ? Math.Min(filter.Count, maxExport) : maxExport;

        IReadOnlyList<AdminAuditIndexEntry> indexEntries = await _store.GetIndexEntriesAsync(canonicalTenant, ct).ConfigureAwait(false);
        IReadOnlyList<AdminAuditIndexEntry> orderedCandidates = FilterIndexEntries(indexEntries, filter, canonicalTenant);

        DateTimeOffset nowUtc = _timeProvider.GetUtcNow();
        List<AdminAuditDetail> details = [];
        bool truncated = false;

        foreach (AdminAuditIndexEntry candidate in orderedCandidates) {
            (AdminAuditRecord Record, string ETag)? loaded = await _store.GetRecordAsync(candidate.AuditId, ct).ConfigureAwait(false);
            if (loaded is null) {
                throw new AdminAuditStoreCorruptException("Audit index references a missing durable audit record.");
            }

            AdminAuditRecord record = loaded.Value.Record;
            if (canonicalTenant is not null
                && (record.ScopeKind != AdminAuditScopeKind.Tenant
                    || !string.Equals(record.TenantId, canonicalTenant, StringComparison.Ordinal))) {
                throw new AdminAuditStoreCorruptException("Tenant-scoped audit index contains a cross-tenant record.");
            }

            if (!MatchesRecordFilters(record, filter)) {
                continue;
            }

            if (details.Count < requestedCap) {
                details.Add(record.ToDetail(nowUtc));
            }
            else {
                truncated = true;
                break;
            }
        }

        return new AdminAuditExportResult("JSON", details.Count, truncated, nowUtc, details);
    }

    private static string? ValidateOptionalTenant(string? tenantId) {
        if (tenantId is null) {
            return null;
        }

        return TenantCanonicalizer.TryCanonicalize(tenantId, out string canonical)
            ? canonical
            : throw new ArgumentException("Tenant identifier is invalid or reserved.", nameof(tenantId));
    }

    private static IReadOnlyList<AdminAuditIndexEntry> FilterIndexEntries(
        IReadOnlyList<AdminAuditIndexEntry> entries,
        AdminAuditQueryFilter filter,
        string? canonicalTenant) {
        if (entries.Any(entry => entry is null || (canonicalTenant is not null && entry.TenantId != canonicalTenant))) {
            throw new AdminAuditStoreCorruptException("Audit index contains an invalid or cross-tenant entry.");
        }

        return entries
            .Where(entry =>
                (string.IsNullOrWhiteSpace(filter.Action) || string.Equals(entry.Action, filter.Action, StringComparison.Ordinal))
                && (string.IsNullOrWhiteSpace(filter.OperationId) || string.Equals(entry.OperationId, filter.OperationId, StringComparison.Ordinal))
                && (!filter.FromUtc.HasValue || entry.RequestedAtUtc >= filter.FromUtc.Value)
                && (!filter.ToUtc.HasValue || entry.RequestedAtUtc <= filter.ToUtc.Value))
            .OrderByDescending(static entry => entry.RequestedAtUtc)
            .ThenByDescending(static entry => entry.AuditId, StringComparer.Ordinal)
            .ToArray();
    }

    private static bool MatchesRecordFilters(AdminAuditRecord record, AdminAuditQueryFilter filter)
        => (string.IsNullOrWhiteSpace(filter.Action) || string.Equals(record.Action, filter.Action, StringComparison.Ordinal))
            && (!filter.State.HasValue || record.State == filter.State.Value)
            && (string.IsNullOrWhiteSpace(filter.ActorSubject) || string.Equals(record.ActorSubject, filter.ActorSubject, StringComparison.Ordinal))
            && (string.IsNullOrWhiteSpace(filter.CorrelationId) || string.Equals(record.CorrelationId, filter.CorrelationId, StringComparison.Ordinal))
            && (string.IsNullOrWhiteSpace(filter.OperationId) || string.Equals(record.OperationId, filter.OperationId, StringComparison.Ordinal))
            && (!filter.FromUtc.HasValue || record.RequestedAtUtc >= filter.FromUtc.Value)
            && (!filter.ToUtc.HasValue || record.RequestedAtUtc <= filter.ToUtc.Value);

    private static bool IsStrictlyAfterCursor(
        DateTimeOffset candidateTime,
        string candidateAuditId,
        DateTimeOffset cursorTime,
        string cursorAuditId) {
        int timeComparison = candidateTime.CompareTo(cursorTime);
        if (timeComparison < 0) {
            return true;
        }

        if (timeComparison > 0) {
            return false;
        }

        return string.CompareOrdinal(candidateAuditId, cursorAuditId) < 0;
    }
}
