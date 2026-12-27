using System.Text.Json;

using Dapr;
using Dapr.Client;

using Hexalith.EventStore.Admin.Abstractions.Audit;
using Hexalith.EventStore.Admin.Server.Configuration;
using Hexalith.EventStore.Contracts.Routing;

using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Hexalith.EventStore.Admin.Server.Audit;

/// <summary>
/// DAPR state-store backed implementation of <see cref="IAdminAuditStore"/> enforcing first-write ETag
/// concurrency, strong read-back proof, disjoint tenant/global indexes, and retention-safe indexing.
/// </summary>
internal sealed class DaprAdminAuditStore : IAdminAuditStore {
    private const int CurrentIndexVersion = 1;
    private const int MaxIndexEntries = 2_000;
    private const int MaxOpenEntries = 1_000;
    private const int MaxCasRetries = 5;

    private static readonly StateOptions FirstWriteStrong = new() {
        Concurrency = ConcurrencyMode.FirstWrite,
        Consistency = ConsistencyMode.Strong,
    };

    private readonly DaprClient _daprClient;
    private readonly ILogger<DaprAdminAuditStore> _logger;
    private readonly AdminServerOptions _options;
    private readonly TimeProvider _timeProvider;

    /// <summary>Initializes a new instance of the <see cref="DaprAdminAuditStore"/> class.</summary>
    /// <param name="daprClient">The DAPR client.</param>
    /// <param name="options">Admin server options.</param>
    /// <param name="logger">Logger instance.</param>
    /// <param name="timeProvider">Optional time provider for deterministic testing.</param>
    public DaprAdminAuditStore(
        DaprClient daprClient,
        IOptions<AdminServerOptions> options,
        ILogger<DaprAdminAuditStore> logger,
        TimeProvider? timeProvider = null) {
        ArgumentNullException.ThrowIfNull(daprClient);
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(logger);
        _daprClient = daprClient;
        _options = options.Value;
        _logger = logger;
        _timeProvider = timeProvider ?? TimeProvider.System;
    }

    /// <inheritdoc/>
    public async Task<AdminAuditAdmissionOutcome> TryAdmitAsync(AdminAuditRecord intent, CancellationToken ct = default) {
        ArgumentNullException.ThrowIfNull(intent);
        if (intent.State != AdminAuditState.Accepted) {
            throw new ArgumentException("Preflight audit intent must be in the Accepted state.", nameof(intent));
        }

        if (!intent.TryValidate(out string? validationError)) {
            throw new ArgumentException(validationError ?? "Preflight audit intent failed validation.", nameof(intent));
        }

        string recordKey = AdminAuditKeys.Record(intent.AuditId);
        string opKey = AdminAuditKeys.Operation(intent.ScopeKind, intent.TenantId, intent.OperationId);

        using CancellationTokenSource timeoutCts = CreateBoundedTimeout(ct);
        CancellationToken token = timeoutCts.Token;

        try {
            var existing = await ReadLinkedRecordAsync(opKey, intent.ScopeKind, intent.TenantId, intent.OperationId, token).ConfigureAwait(false);
            if (existing is { } owner) {
                return await RepairWinnerAsync(owner, token).ConfigureAwait(false);
            }

            // 1. Persist primary intent record atomically (create-if-absent) and prove via strong read-back.
            bool createdRecord = await TrySaveFirstWriteAsync(recordKey, intent, string.Empty, token).ConfigureAwait(false);
            if (!createdRecord) {
                throw new AdminAuditStoreUnavailableException("Preflight audit intent record could not be created.");
            }

            (AdminAuditRecord? readBackRecord, string recordEtag) = await ReadRecordRawAsync(recordKey, token).ConfigureAwait(false);
            if (readBackRecord is null
                || string.IsNullOrEmpty(recordEtag)
                || !readBackRecord.TryValidate(out _)
                || !readBackRecord.HasSameImmutableIdentity(intent)
                || readBackRecord.State != AdminAuditState.Accepted) {
                throw new AdminAuditStoreUnavailableException("Preflight audit intent read-back verification failed.");
            }

            // Reserve discovery and both query slots before publishing the fence. No other host
            // can execute or reconcile this provisional record until its link is proven.
            try {
                await AddToOpenIndexAsync(intent.AuditId, token).ConfigureAwait(false);
                await SyncQueryIndexesAsync(readBackRecord, token).ConfigureAwait(false);
            }
            catch (Exception ex) {
                await RollbackCandidateAsync(readBackRecord, recordEtag).ConfigureAwait(false);
                ct.ThrowIfCancellationRequested();
                throw new AdminAuditStoreUnavailableException("Preflight audit index persistence failed.", ex);
            }

            // A create-only conflict may be our own lost acknowledgement. Once attempted,
            // never delete a primary without strong evidence of a different owner.
            _ = await TrySaveFirstWriteAsync(opKey, LinkFor(intent), string.Empty, token).ConfigureAwait(false);
            var winner = await ReadLinkedRecordAsync(opKey, intent.ScopeKind, intent.TenantId, intent.OperationId, token).ConfigureAwait(false)
                ?? throw new AdminAuditStoreUnavailableException("Operation-identity fence read-back verification failed.");
            if (winner.Record.AuditId != intent.AuditId) {
                await RollbackCandidateAsync(readBackRecord, recordEtag).ConfigureAwait(false);
                return await RepairWinnerAsync(winner, token).ConfigureAwait(false);
            }

            if (!winner.Record.HasSameImmutableIdentity(intent) || winner.ETag != recordEtag) {
                throw new AdminAuditStoreUnavailableException("Preflight record changed during admission.");
            }

            return new AdminAuditAdmissionOutcome(IsNewAdmission: true, winner.Record, winner.ETag);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested) {
            throw;
        }
        catch (AdminAuditStoreUnavailableException) {
            throw;
        }
        catch (AdminAuditStoreCorruptException) {
            throw;
        }
        catch (Exception ex) {
            throw new AdminAuditStoreUnavailableException("Preflight audit persistence failed.", ex);
        }
    }

    private static AdminAuditOperationLink LinkFor(AdminAuditRecord record)
        => new(record.AuditId, record.OperationId, record.Action, record.ScopeKind,
            record.TenantId, record.RequestFingerprint, record.RequestedAtUtc);

    private async Task RollbackCandidateAsync(AdminAuditRecord record, string etag) {
        using CancellationTokenSource cleanup = CreateBoundedTimeout(CancellationToken.None);
        bool tenant = record.TenantId is null || await BestEffortRemoveFromIndexAsync(
            AdminAuditKeys.TenantIndex(record.TenantId), record.AuditId, cleanup.Token).ConfigureAwait(false);
        bool global = await BestEffortRemoveFromIndexAsync(AdminAuditKeys.GlobalIndex, record.AuditId, cleanup.Token).ConfigureAwait(false);
        if (tenant && global && await BestEffortRemoveFromOpenIndexInternalAsync(record.AuditId, cleanup.Token).ConfigureAwait(false)) {
            _ = await BestEffortDeleteUncommittedAsync(AdminAuditKeys.Record(record.AuditId), etag, cleanup.Token).ConfigureAwait(false);
        }
    }

    private async Task<AdminAuditAdmissionOutcome> RepairWinnerAsync((AdminAuditRecord Record, string ETag) owner, CancellationToken token) {
        if (AdminAuditStateTransitions.IsUnresolved(owner.Record.State)) {
            await AddToOpenIndexAsync(owner.Record.AuditId, token).ConfigureAwait(false);
        }

        await SyncQueryIndexesAsync(owner.Record, token).ConfigureAwait(false);
        var current = await ReadAndValidateRecordAsync(owner.Record.AuditId, token).ConfigureAwait(false)
            ?? throw new AdminAuditStoreCorruptException("Missing audit owner during repair.");
        if (!current.Record.HasSameImmutableIdentity(owner.Record)) {
            throw new AdminAuditStoreCorruptException("Audit identity changed during repair.");
        }

        if (AdminAuditStateTransitions.IsTerminal(current.Record.State)) {
            if (current.ETag != owner.ETag) {
                await SyncQueryIndexesAsync(current.Record, token).ConfigureAwait(false);
            }

            _ = await RemoveFromOpenIndexCoreAsync(current.Record.AuditId, token).ConfigureAwait(false);
        }

        return new AdminAuditAdmissionOutcome(false, current.Record, current.ETag);
    }

    /// <inheritdoc/>
    public async Task<AdminAuditRecord?> RepairOpenRecordAsync(string auditId, CancellationToken ct = default) {
        using CancellationTokenSource timeout = CreateBoundedTimeout(ct);
        CancellationToken token = timeout.Token;
        var loaded = await ReadAndValidateRecordAsync(auditId, token).ConfigureAwait(false);
        if (loaded is null) {
            _ = await RemoveFromOpenIndexCoreAsync(auditId, token).ConfigureAwait(false);
            return null;
        }

        AdminAuditRecord record = loaded.Value.Record;
        var owner = await ReadLinkedRecordAsync(AdminAuditKeys.Operation(record.ScopeKind, record.TenantId, record.OperationId),
            record.ScopeKind, record.TenantId, record.OperationId, token).ConfigureAwait(false);
        if (owner is null) {
            // The fence write can still be in flight. Absence is not proof of a losing candidate.
            return null;
        }

        if (owner.Value.Record.AuditId != auditId) {
            if (record.State == AdminAuditState.Accepted) {
                await RollbackCandidateAsync(record, loaded.Value.ETag).ConfigureAwait(false);
            }

            return null;
        }

        return (await RepairWinnerAsync(owner.Value, token).ConfigureAwait(false)).Record;
    }

    /// <inheritdoc/>
    public async Task<AdminAuditTransitionOutcome> TryAdvanceAsync(
        string auditId,
        string expectedEtag,
        AdminAuditRecord updated,
        CancellationToken ct = default) {
        ArgumentException.ThrowIfNullOrWhiteSpace(auditId);
        ArgumentNullException.ThrowIfNull(updated);

        if (!string.Equals(auditId, updated.AuditId, StringComparison.Ordinal)) {
            throw new ArgumentException("AuditId must match updated record AuditId.", nameof(updated));
        }

        string recordKey = AdminAuditKeys.Record(auditId);
        using CancellationTokenSource timeoutCts = CreateBoundedTimeout(ct);
        CancellationToken token = timeoutCts.Token;

        try {
            (AdminAuditRecord Record, string ETag)? currentTuple = await ReadAndValidateRecordAsync(auditId, token).ConfigureAwait(false);
            if (currentTuple is null) {
                throw new AdminAuditStoreCorruptException("Target audit record does not exist.");
            }

            AdminAuditRecord current = currentTuple.Value.Record;
            string currentEtag = currentTuple.Value.ETag;

            if (!current.HasSameImmutableIdentity(updated)) {
                throw new InvalidOperationException("Audit record immutable identity and attribution fields cannot be modified.");
            }

            if (AdminAuditStateTransitions.IsTerminal(current.State)) {
                return new AdminAuditTransitionOutcome(Committed: false, current, currentEtag);
            }

            if (!updated.TryValidate(out string? validationError) || !updated.History.Take(current.History.Count).SequenceEqual(current.History)) {
                throw new ArgumentException(validationError ?? "Audit history must preserve every previous transition.", nameof(updated));
            }

            bool isSameStateReconciliationUpdate = current.State == updated.State
                && AdminAuditStateTransitions.IsUnresolved(current.State)
                && updated.History.Count >= current.History.Count;
            if (!isSameStateReconciliationUpdate && !AdminAuditStateTransitions.IsAllowed(current.State, updated.State)) {
                return new AdminAuditTransitionOutcome(Committed: false, current, currentEtag);
            }

            if (!string.IsNullOrEmpty(expectedEtag) && !string.Equals(currentEtag, expectedEtag, StringComparison.Ordinal)) {
                return new AdminAuditTransitionOutcome(Committed: false, current, currentEtag);
            }

            bool saved = await TrySaveFirstWriteAsync(recordKey, updated, currentEtag, token).ConfigureAwait(false);
            if (!saved) {
                (AdminAuditRecord Record, string ETag)? latest = await ReadAndValidateRecordAsync(auditId, token).ConfigureAwait(false);
                if (latest is null) {
                    throw new AdminAuditStoreCorruptException("Audit record disappeared after optimistic concurrency conflict.");
                }

                return new AdminAuditTransitionOutcome(Committed: false, latest.Value.Record, latest.Value.ETag);
            }

            // Mandatory read-back verification before claiming committed state.
            (AdminAuditRecord? readBack, string readBackEtag) = await ReadRecordRawAsync(recordKey, token).ConfigureAwait(false);
            if (readBack is null
                || string.IsNullOrEmpty(readBackEtag)
                || !readBack.TryValidate(out _)
                || !readBack.HasSameImmutableIdentity(updated)
                || readBack.State != updated.State
                || readBack.CachedOutcome != updated.CachedOutcome
                || readBack.EvidenceReference != updated.EvidenceReference
                || !readBack.History.SequenceEqual(updated.History)) {
                throw new AdminAuditStoreUnavailableException("Audit transition read-back verification failed.");
            }

            // Best-effort index synchronization after primary terminal record is read-back-proven.
            await BestEffortSyncIndexesAsync(readBack, token).ConfigureAwait(false);

            return new AdminAuditTransitionOutcome(Committed: true, readBack, readBackEtag);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested) {
            throw;
        }
        catch (AdminAuditStoreUnavailableException) {
            throw;
        }
        catch (AdminAuditStoreCorruptException) {
            throw;
        }
        catch (InvalidOperationException) {
            throw;
        }
        catch (Exception ex) {
            throw new AdminAuditStoreUnavailableException("Audit transition persistence failed.", ex);
        }
    }

    /// <inheritdoc/>
    public async Task<AdminAuditTransitionOutcome> TryAcquireRecoveryLeaseAsync(
        string auditId,
        string expectedEtag,
        string newLeaseOwner,
        DateTimeOffset newLeaseExpiresAtUtc,
        DateTimeOffset nowUtc,
        CancellationToken ct = default) {
        ArgumentException.ThrowIfNullOrWhiteSpace(auditId);
        ArgumentException.ThrowIfNullOrWhiteSpace(newLeaseOwner);

        (AdminAuditRecord Record, string ETag)? currentTuple = await GetRecordAsync(auditId, ct).ConfigureAwait(false);
        if (currentTuple is null) {
            throw new AdminAuditStoreCorruptException("Target audit record for crash recovery was not found.");
        }

        AdminAuditRecord current = currentTuple.Value.Record;
        string currentEtag = currentTuple.Value.ETag;
        if (current.State != AdminAuditState.Accepted
            || (current.LeaseExpiresAtUtc.HasValue && current.LeaseExpiresAtUtc.Value > nowUtc)
            || (!string.IsNullOrEmpty(expectedEtag) && !string.Equals(currentEtag, expectedEtag, StringComparison.Ordinal))) {
            return new AdminAuditTransitionOutcome(Committed: false, current, currentEtag);
        }

        AdminAuditRecord leased = current with {
            LeaseOwner = newLeaseOwner,
            LeaseExpiresAtUtc = newLeaseExpiresAtUtc,
            UpdatedAtUtc = nowUtc >= current.UpdatedAtUtc ? nowUtc : current.UpdatedAtUtc,
            ReconciliationAttempts = current.ReconciliationAttempts + 1,
            LastReconciledAtUtc = nowUtc,
        };

        return await TryAdvanceAsync(auditId, currentEtag, leased, ct).ConfigureAwait(false);
    }

    /// <inheritdoc/>
    public async Task RecordDenialAsync(AdminAuditRecord denial, CancellationToken ct = default) {
        ArgumentNullException.ThrowIfNull(denial);
        if (denial.State != AdminAuditState.Denied) {
            throw new ArgumentException("Denial audit record must be in the Denied state.", nameof(denial));
        }

        if (!denial.TryValidate(out string? validationError)) {
            throw new ArgumentException(validationError ?? "Denial audit record failed validation.", nameof(denial));
        }

        string recordKey = AdminAuditKeys.Record(denial.AuditId);
        using CancellationTokenSource timeoutCts = CreateBoundedTimeout(ct);
        CancellationToken token = timeoutCts.Token;

        try {
            bool created = await TrySaveFirstWriteAsync(recordKey, denial, string.Empty, token).ConfigureAwait(false);
            if (!created) {
                throw new AdminAuditStoreUnavailableException("Denial audit record could not be created.");
            }

            await UpsertIndexAsync(AdminAuditKeys.GlobalIndex, denial, token).ConfigureAwait(false);
            if (denial.ScopeKind == AdminAuditScopeKind.Tenant && denial.TenantId is not null) {
                await UpsertIndexAsync(AdminAuditKeys.TenantIndex(denial.TenantId), denial, token).ConfigureAwait(false);
            }
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested) {
            throw;
        }
        catch (Exception ex) when (ex is not AdminAuditStoreUnavailableException) {
            throw new AdminAuditStoreUnavailableException("Denial audit persistence failed.", ex);
        }
    }

    /// <inheritdoc/>
    public async Task<(AdminAuditRecord Record, string ETag)?> GetRecordAsync(string auditId, CancellationToken ct = default) {
        ArgumentException.ThrowIfNullOrWhiteSpace(auditId);
        using CancellationTokenSource timeoutCts = CreateBoundedTimeout(ct);
        try {
            var current = await ReadAndValidateRecordAsync(auditId, timeoutCts.Token).ConfigureAwait(false);
            if (current is { Record.State: AdminAuditState.Accepted } pending) {
                var record = pending.Record;
                var (link, tag) = await ReadLinkRawAsync(AdminAuditKeys.Operation(record.ScopeKind, record.TenantId, record.OperationId),
                    timeoutCts.Token).ConfigureAwait(false);
                if (link is null || link.AuditId != auditId) {
                    return null;
                }

                if (string.IsNullOrEmpty(tag) || link != LinkFor(record)) {
                    throw new AdminAuditStoreCorruptException("Operation-identity link does not match its audit record.");
                }
            }

            return current;
        }
        catch (OperationCanceledException ex) when (!ct.IsCancellationRequested) {
            throw new AdminAuditStoreUnavailableException("Audit record read timed out.", ex);
        }
    }

    /// <inheritdoc/>
    public async Task<(AdminAuditRecord Record, string ETag)?> GetByOperationAsync(
        AdminAuditScopeKind scopeKind,
        string? tenantId,
        string operationId,
        CancellationToken ct = default) {
        ArgumentException.ThrowIfNullOrWhiteSpace(operationId);
        string opKey = AdminAuditKeys.Operation(scopeKind, tenantId, operationId);
        using CancellationTokenSource timeoutCts = CreateBoundedTimeout(ct);
        CancellationToken token = timeoutCts.Token;

        try {
            return await ReadLinkedRecordAsync(opKey, scopeKind, tenantId, operationId, token).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested) {
            throw;
        }
        catch (AdminAuditStoreCorruptException) {
            throw;
        }
        catch (AdminAuditStoreUnavailableException) {
            throw;
        }
        catch (Exception ex) {
            throw new AdminAuditStoreUnavailableException("Failed to read audit record by operation identity.", ex);
        }
    }

    /// <inheritdoc/>
    public async Task<IReadOnlyList<AdminAuditIndexEntry>> GetIndexEntriesAsync(string? tenantId, CancellationToken ct = default) {
        string indexKey = AdminAuditKeys.Index(tenantId);
        using CancellationTokenSource timeoutCts = CreateBoundedTimeout(ct);
        CancellationToken token = timeoutCts.Token;

        try {
            var (document, _) = await ReadIndexAsync(indexKey, token).ConfigureAwait(false);
            if (document is null) {
                return [];
            }

            List<AdminAuditIndexEntry> visible = [];
            foreach (AdminAuditIndexEntry entry in document.Entries) {
                if (entry.State == AdminAuditState.Accepted) {
                    var scope = entry.TenantId is null ? AdminAuditScopeKind.Global : AdminAuditScopeKind.Tenant;
                    var (link, _) = await ReadLinkRawAsync(AdminAuditKeys.Operation(scope, entry.TenantId, entry.OperationId), token).ConfigureAwait(false);
                    if (link?.AuditId != entry.AuditId) {
                        continue;
                    }
                }

                visible.Add(entry);
            }

            return visible;
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested) {
            throw;
        }
        catch (JsonException ex) {
            throw new AdminAuditStoreCorruptException("Audit index document is corrupt.", ex);
        }
        catch (AdminAuditStoreCorruptException) {
            throw;
        }
        catch (Exception ex) {
            throw new AdminAuditStoreUnavailableException("Failed to read audit index.", ex);
        }
    }

    /// <inheritdoc/>
    public async Task<IReadOnlyList<string>> GetOpenAuditIdsAsync(CancellationToken ct = default) {
        using CancellationTokenSource timeoutCts = CreateBoundedTimeout(ct);
        CancellationToken token = timeoutCts.Token;

        try {
            var (document, _) = await ReadOpenIndexAsync(token).ConfigureAwait(false);
            return document?.AuditIds ?? [];
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested) {
            throw;
        }
        catch (JsonException ex) {
            throw new AdminAuditStoreCorruptException("Open audit reconciliation index is corrupt.", ex);
        }
        catch (AdminAuditStoreCorruptException) {
            throw;
        }
        catch (Exception ex) {
            throw new AdminAuditStoreUnavailableException("Failed to read open audit reconciliation index.", ex);
        }
    }

    private CancellationTokenSource CreateBoundedTimeout(CancellationToken ct) {
        CancellationTokenSource cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        int timeoutSeconds = Math.Clamp(_options.AuditPersistenceTimeoutSeconds, 1, 30);
        cts.CancelAfter(TimeSpan.FromSeconds(timeoutSeconds));
        return cts;
    }

    private async Task<bool> TrySaveFirstWriteAsync<T>(string key, T value, string etag, CancellationToken token) {
        try {
            return await RouteCatalogRemoteExecution.InvokeAsync(
                () => _daprClient.TrySaveStateAsync(
                    _options.StateStoreName,
                    key,
                    value,
                    etag ?? string.Empty,
                    FirstWriteStrong,
                    cancellationToken: token),
                token).ConfigureAwait(false);
        }
        catch (DaprException) when (string.IsNullOrEmpty(etag) && !token.IsCancellationRequested) {
            // Redis can surface create-only contention as an internal error; confirm existence before treating as race.
            (T? existing, _) = await RouteCatalogRemoteExecution.InvokeAsync(
                () => _daprClient.GetStateAndETagAsync<T>(
                    _options.StateStoreName,
                    key,
                    ConsistencyMode.Strong,
                    cancellationToken: token),
                token).ConfigureAwait(false);
            if (existing is not null) {
                return false;
            }

            throw;
        }
    }

    private async Task<(AdminAuditRecord? Record, string ETag)> ReadRecordRawAsync(string recordKey, CancellationToken token) {
        try {
            return await RouteCatalogRemoteExecution.InvokeAsync(
                () => _daprClient.GetStateAndETagAsync<AdminAuditRecord>(
                    _options.StateStoreName,
                    recordKey,
                    ConsistencyMode.Strong,
                    cancellationToken: token),
                token).ConfigureAwait(false);
        }
        catch (JsonException ex) {
            throw new AdminAuditStoreCorruptException("Persisted audit record JSON is corrupt.", ex);
        }
    }

    private async Task<(AdminAuditRecord Record, string ETag)?> ReadLinkedRecordAsync(
        string opKey, AdminAuditScopeKind scope, string? tenantId, string operationId, CancellationToken token) {
        (AdminAuditOperationLink? link, string linkTag) = await ReadLinkRawAsync(opKey, token).ConfigureAwait(false);
        if (link is null) {
            return null;
        }

        if (string.IsNullOrEmpty(linkTag) || string.IsNullOrWhiteSpace(link.AuditId) || link.ScopeKind != scope || link.TenantId != tenantId || link.OperationId != operationId) {
            throw new AdminAuditStoreCorruptException("Operation-identity link does not match the requested scope and operation.");
        }

        var resolved = await ReadAndValidateRecordAsync(link.AuditId, token).ConfigureAwait(false)
            ?? throw new AdminAuditStoreCorruptException("Operation-identity audit link references a missing record.");
        AdminAuditRecord record = resolved.Record;
        if (link != LinkFor(record)) {
            throw new AdminAuditStoreCorruptException("Operation-identity link does not match its audit record.");
        }

        return resolved;
    }

    private async Task<(AdminAuditRecord Record, string ETag)?> ReadAndValidateRecordAsync(string auditId, CancellationToken token) {
        string recordKey = AdminAuditKeys.Record(auditId);
        (AdminAuditRecord? record, string etag) = await ReadRecordRawAsync(recordKey, token).ConfigureAwait(false);
        if (record is null) {
            return null;
        }

        if (string.IsNullOrEmpty(etag) || !string.Equals(record.AuditId, auditId, StringComparison.Ordinal)) {
            throw new AdminAuditStoreCorruptException("Persisted audit record AuditId does not match key.");
        }

        if (!record.TryValidate(out string? error)) {
            throw new AdminAuditStoreCorruptException(error ?? "Persisted audit record failed structural validation.");
        }

        return (record, etag);
    }

    private async Task<(AdminAuditOperationLink? Link, string ETag)> ReadLinkRawAsync(string opKey, CancellationToken token) {
        try {
            return await RouteCatalogRemoteExecution.InvokeAsync(
                () => _daprClient.GetStateAndETagAsync<AdminAuditOperationLink>(
                    _options.StateStoreName,
                    opKey,
                    ConsistencyMode.Strong,
                    cancellationToken: token),
                token).ConfigureAwait(false);
        }
        catch (JsonException ex) {
            throw new AdminAuditStoreCorruptException("Persisted operation-identity link JSON is corrupt.", ex);
        }
    }

    private async Task<(AdminAuditIndexDocument? Document, string ETag)> ReadIndexAsync(string indexKey, CancellationToken token) {
        var (document, etag) = await RouteCatalogRemoteExecution.InvokeAsync(
            () => _daprClient.GetStateAndETagAsync<AdminAuditIndexDocument>(
                _options.StateStoreName, indexKey, ConsistencyMode.Strong, cancellationToken: token),
            token).ConfigureAwait(false);

        if ((document is null) != string.IsNullOrEmpty(etag)
            || (document is not null && (document.Version != CurrentIndexVersion || document.Entries is null
                || document.Entries.Any(item => item is null || !Enum.IsDefined(item.State)
                    || (indexKey != AdminAuditKeys.GlobalIndex && indexKey != AdminAuditKeys.Index(item.TenantId)))))) {
            throw new AdminAuditStoreCorruptException("Audit index is corrupt or contains an entry from another partition.");
        }

        return (document, etag);
    }

    private async Task UpsertIndexAsync(string indexKey, AdminAuditRecord record, CancellationToken token) {
        DateTimeOffset nowUtc = _timeProvider.GetUtcNow();

        for (int attempt = 0; attempt < MaxCasRetries; attempt++) {
            var (existing, etag) = await ReadIndexAsync(indexKey, token).ConfigureAwait(false);

            // Read the primary after the index ETag, on every attempt. A later transition
            // either wins the index CAS or leaves its open reference for another sweep.
            if (record.State != AdminAuditState.Denied) {
                var latest = await ReadAndValidateRecordAsync(record.AuditId, token).ConfigureAwait(false)
                    ?? throw new AdminAuditStoreCorruptException("Missing audit record during index update.");
                if (!latest.Record.HasSameImmutableIdentity(record)) {
                    throw new AdminAuditStoreCorruptException("Audit identity changed during index update.");
                }

                record = latest.Record;
            }

            AdminAuditIndexEntry entry = new(record.AuditId, record.OperationId, record.Action, record.State,
                record.TenantId, record.RequestedAtUtc, record.RetentionExpiresAtUtc);
            List<AdminAuditIndexEntry> entries = existing?.Entries?.ToList() ?? [];
            int existingIndex = entries.FindIndex(item => string.Equals(item.AuditId, record.AuditId, StringComparison.Ordinal));
            if (existingIndex >= 0 && entries[existingIndex] == entry) {
                return;
            }

            if (existingIndex < 0 && AdminAuditStateTransitions.IsTerminal(record.State) && record.RetentionExpiresAtUtc <= nowUtc) {
                return;
            }

            if (existingIndex >= 0) {
                entries[existingIndex] = entry;
            }
            else {
                entries.Add(entry);
            }

            // Retention-safe pruning: ONLY prune terminal records past their retention boundary first.
            // Unresolved Accepted/Pending/Indeterminate records are NEVER silently evicted by compaction or TTL.
            List<AdminAuditIndexEntry> ordered = entries
                .OrderByDescending(static item => item.RequestedAtUtc)
                .ThenByDescending(static item => item.AuditId, StringComparer.Ordinal)
                .ToList();

            if (ordered.Count > MaxIndexEntries) {
                List<AdminAuditIndexEntry> unresolved = ordered
                    .Where(static item => AdminAuditStateTransitions.IsUnresolved(item.State))
                    .ToList();
                List<AdminAuditIndexEntry> terminalWithinRetention = ordered
                    .Where(item => AdminAuditStateTransitions.IsTerminal(item.State) && item.RetentionExpiresAtUtc > nowUtc)
                    .ToList();
                List<AdminAuditIndexEntry> terminalExpired = ordered
                    .Where(item => AdminAuditStateTransitions.IsTerminal(item.State) && item.RetentionExpiresAtUtc <= nowUtc)
                    .ToList();

                if (unresolved.Count + terminalWithinRetention.Count > MaxIndexEntries) {
                    throw new AdminAuditStoreUnavailableException("Audit index at capacity within the retention window.");
                }

                List<AdminAuditIndexEntry> retained = [.. unresolved];
                retained.AddRange(terminalWithinRetention);
                int leftover = Math.Max(0, MaxIndexEntries - retained.Count);
                if (leftover > 0) {
                    retained.AddRange(terminalExpired.Take(leftover));
                }

                ordered = retained
                    .OrderByDescending(static item => item.RequestedAtUtc)
                    .ThenByDescending(static item => item.AuditId, StringComparer.Ordinal)
                    .ToList();
            }

            AdminAuditIndexDocument updatedDoc = new(CurrentIndexVersion, ordered);
            bool saved = await TrySaveFirstWriteAsync(indexKey, updatedDoc, etag, token).ConfigureAwait(false);
            if (saved) {
                var (verified, _) = await ReadIndexAsync(indexKey, token).ConfigureAwait(false);
                if (verified?.Entries.Contains(entry) == true) {
                    return;
                }
            }
        }

        throw new AdminAuditStoreUnavailableException("Failed to update audit index after bounded optimistic-concurrency retries.");
    }

    private async Task<(AdminAuditOpenIndexDocument? Document, string ETag)> ReadOpenIndexAsync(CancellationToken token) {
        var (document, etag) = await RouteCatalogRemoteExecution.InvokeAsync(
            () => _daprClient.GetStateAndETagAsync<AdminAuditOpenIndexDocument>(_options.StateStoreName,
                AdminAuditKeys.OpenReconciliationIndex, ConsistencyMode.Strong, cancellationToken: token),
            token).ConfigureAwait(false);
        if ((document is null) != string.IsNullOrEmpty(etag)
            || (document is not null && (document.Version != CurrentIndexVersion || document.AuditIds is null
                || document.AuditIds.Count > MaxOpenEntries || document.AuditIds.Any(string.IsNullOrWhiteSpace)
                || document.AuditIds.Distinct(StringComparer.Ordinal).Count() != document.AuditIds.Count))) {
            throw new AdminAuditStoreCorruptException("Open audit reconciliation index is corrupt.");
        }

        return (document, etag);
    }

    private async Task AddToOpenIndexAsync(string auditId, CancellationToken token) {
        for (int attempt = 0; attempt < MaxCasRetries; attempt++) {
            var (existing, etag) = await ReadOpenIndexAsync(token).ConfigureAwait(false);
            List<string> ids = existing?.AuditIds?.ToList() ?? [];
            if (ids.Contains(auditId, StringComparer.Ordinal)) {
                return;
            }

            ids.Add(auditId);

            if (ids.Count > MaxOpenEntries) {
                throw new AdminAuditStoreUnavailableException("Open reconciliation index capacity reached; reconcile abandoned audit records.");
            }

            AdminAuditOpenIndexDocument updated = new(CurrentIndexVersion, ids);
            bool saved = await TrySaveFirstWriteAsync(AdminAuditKeys.OpenReconciliationIndex, updated, etag, token).ConfigureAwait(false);
            if (saved) {
                var (verified, _) = await ReadOpenIndexAsync(token).ConfigureAwait(false);
                if (verified?.AuditIds.Contains(auditId, StringComparer.Ordinal) == true) {
                    return;
                }
            }
        }

        throw new AdminAuditStoreUnavailableException("Failed to register open audit record for reconciliation.");
    }

    private async Task<bool> RemoveFromOpenIndexCoreAsync(string auditId, CancellationToken token) {
        for (int attempt = 0; attempt < MaxCasRetries; attempt++) {
            var (existing, etag) = await ReadOpenIndexAsync(token).ConfigureAwait(false);
            if (existing?.AuditIds is null || !existing.AuditIds.Contains(auditId, StringComparer.Ordinal)) {
                return true;
            }

            List<string> ids = existing.AuditIds
                .Where(id => !string.Equals(id, auditId, StringComparison.Ordinal))
                .ToList();
            AdminAuditOpenIndexDocument updated = new(CurrentIndexVersion, ids);
            bool saved = await TrySaveFirstWriteAsync(AdminAuditKeys.OpenReconciliationIndex, updated, etag, token).ConfigureAwait(false);
            if (saved) {
                return true;
            }
        }

        return false;
    }

    private async Task<bool> BestEffortRemoveFromOpenIndexInternalAsync(string auditId, CancellationToken token) {
        try {
            return await RemoveFromOpenIndexCoreAsync(auditId, token).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OperationCanceledException) {
            _logger.LogDebug("Best-effort open-index rollback skipped. FailureType={FailureType}", ex.GetType().Name);
            return false;
        }
    }

    private async Task<bool> BestEffortRemoveFromIndexAsync(string indexKey, string auditId, CancellationToken token) {
        try {
            for (int attempt = 0; attempt < MaxCasRetries; attempt++) {
                var (existing, etag) = await ReadIndexAsync(indexKey, token).ConfigureAwait(false);
                if (existing?.Entries is null || !existing.Entries.Any(item => string.Equals(item.AuditId, auditId, StringComparison.Ordinal))) {
                    return true;
                }

                List<AdminAuditIndexEntry> remaining = existing.Entries
                    .Where(item => !string.Equals(item.AuditId, auditId, StringComparison.Ordinal))
                    .ToList();
                AdminAuditIndexDocument updated = new(CurrentIndexVersion, remaining);
                bool saved = await TrySaveFirstWriteAsync(indexKey, updated, etag, token).ConfigureAwait(false);
                if (saved) {
                    return true;
                }
            }

            return false;
        }
        catch (Exception ex) when (ex is not OperationCanceledException) {
            _logger.LogDebug("Best-effort index rollback skipped. FailureType={FailureType}", ex.GetType().Name);
            return false;
        }
    }

    private async Task SyncQueryIndexesAsync(AdminAuditRecord record, CancellationToken token) {
        await UpsertIndexAsync(AdminAuditKeys.GlobalIndex, record, token).ConfigureAwait(false);
        if (record.ScopeKind == AdminAuditScopeKind.Tenant && record.TenantId is not null) {
            await UpsertIndexAsync(AdminAuditKeys.TenantIndex(record.TenantId), record, token).ConfigureAwait(false);
        }
    }

    private async Task BestEffortSyncIndexesAsync(AdminAuditRecord record, CancellationToken token) {
        try {
            await SyncQueryIndexesAsync(record, token).ConfigureAwait(false);
            if (AdminAuditStateTransitions.IsTerminal(record.State)) {
                _ = await RemoveFromOpenIndexCoreAsync(record.AuditId, token).ConfigureAwait(false);
            }
        }
        catch (Exception ex) when (ex is not OperationCanceledException) {
            _logger.LogWarning(
                "Audit index sync deferred after committed transition. AuditId={AuditId} State={State} FailureType={FailureType}",
                record.AuditId,
                record.State,
                ex.GetType().Name);
        }
    }

    private async Task<bool> BestEffortDeleteUncommittedAsync(string key, string etag, CancellationToken token) {
        try {
            if (!string.IsNullOrEmpty(etag)) {
                return await RouteCatalogRemoteExecution.InvokeAsync(
                    () => _daprClient.TryDeleteStateAsync(
                        _options.StateStoreName,
                        key,
                        etag,
                        FirstWriteStrong,
                        cancellationToken: token),
                    token).ConfigureAwait(false);
            }

            return false;
        }
        catch (Exception ex) when (ex is not OperationCanceledException) {
            _logger.LogDebug("Best-effort cleanup skipped for uncommitted audit key. FailureType={FailureType}", ex.GetType().Name);
            return false;
        }
    }
}
