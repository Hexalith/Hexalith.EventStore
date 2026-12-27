using Hexalith.EventStore.Admin.Abstractions.Client;
using Hexalith.EventStore.Admin.Abstractions.Models.Commands;
using Hexalith.EventStore.Admin.Abstractions.Models.Common;
using Hexalith.EventStore.Admin.Abstractions.Models.Health;
using Hexalith.EventStore.Admin.Abstractions.Models.Streams;
using Hexalith.EventStore.Admin.Abstractions.Models.Tenants;
using Hexalith.EventStore.Admin.Abstractions.Models.TypeCatalog;

namespace Hexalith.EventStore.Admin.UI.Services;

/// <summary>Adapts the shared Admin client to the existing UI methods.</summary>
public class AdminStreamApiClient(IHttpClientFactory httpClientFactory, ILogger<AdminStreamApiClient> logger)
{
    private readonly AdminUiAdapter _api = new(httpClientFactory, logger);

    /// <summary>Delegates to the shared Commands facet.</summary>
    public virtual Task<PagedResult<CommandSummary>> GetRecentCommandsAsync(
        string? tenantId,
        string? status,
        string? commandType,
        int count = 1000,
        CancellationToken ct = default)
        => AdminUiAdapter.RequireAsync(_api.Client.Commands.GetRecentCommandsAsync(tenantId, status, commandType, count, ct), ct);

    /// <summary>Delegates to the shared Streams facet.</summary>
    public virtual Task<PagedResult<StreamSummary>> GetRecentlyActiveStreamsAsync(
        string? tenantId,
        string? domain,
        int count = 1000,
        CancellationToken ct = default)
        => AdminUiAdapter.RequireAsync(_api.Client.Streams.GetRecentlyActiveStreamsAsync(tenantId, domain, count, ct), ct);

    /// <summary>Delegates to the shared Health facet.</summary>
    public virtual Task<SystemHealthReport?> GetSystemHealthAsync(CancellationToken ct = default)
        => AdminUiAdapter.OptionalAsync(_api.Client.Health.GetSystemHealthAsync(ct), ct, optional: true);

    /// <summary>Delegates to the shared Tenants facet.</summary>
    public virtual Task<IReadOnlyList<TenantSummary>> GetTenantsAsync(CancellationToken ct = default)
        => AdminUiAdapter.RequireAsync(_api.Client.Tenants.ListTenantsAsync(ct), ct);

    /// <summary>Delegates to the shared Streams facet.</summary>
    public virtual Task<PagedResult<TimelineEntry>> GetStreamTimelineAsync(
        string tenantId,
        string domain,
        string aggregateId,
        long? fromSequence = null,
        long? toSequence = null,
        int count = 50,
        CancellationToken ct = default)
        => AdminUiAdapter.RequireAsync(_api.Client.Streams.GetStreamTimelineAsync(tenantId, domain, aggregateId, fromSequence, toSequence, count, ct), ct);

    /// <summary>Delegates to the shared Streams facet.</summary>
    public virtual Task<EventDetail?> GetEventDetailAsync(
        string tenantId,
        string domain,
        string aggregateId,
        long sequenceNumber,
        CancellationToken ct = default)
        => AdminUiAdapter.OptionalAsync(_api.Client.Streams.GetEventDetailAsync(tenantId, domain, aggregateId, sequenceNumber, ct), ct, optional: true);

    /// <summary>Delegates to the shared Streams facet.</summary>
    public virtual Task<AggregateStateSnapshot?> GetAggregateStateAtPositionAsync(
        string tenantId,
        string domain,
        string aggregateId,
        long sequenceNumber,
        CancellationToken ct = default)
        => AdminUiAdapter.OptionalAsync(_api.Client.Streams.GetAggregateStateAtPositionAsync(tenantId, domain, aggregateId, sequenceNumber, ct), ct, optional: true);

    /// <summary>Delegates to the shared Streams facet.</summary>
    public virtual Task<AggregateStateDiff?> GetAggregateStateDiffAsync(
        string tenantId,
        string domain,
        string aggregateId,
        long fromSequence,
        long toSequence,
        CancellationToken ct = default)
        => AdminUiAdapter.OptionalAsync(_api.Client.Streams.GetAggregateStateDiffAsync(tenantId, domain, aggregateId, fromSequence, toSequence, ct), ct, optional: true);

    /// <summary>Delegates to the shared Streams facet.</summary>
    public virtual Task<AggregateBlameView?> GetAggregateBlameAsync(
        string tenantId,
        string domain,
        string aggregateId,
        long? atSequence,
        CancellationToken ct = default)
        => AdminUiAdapter.OptionalAsync(_api.Client.Streams.GetAggregateBlameAsync(tenantId, domain, aggregateId, atSequence, ct), ct, optional: true);

    /// <summary>Delegates to the shared Streams facet.</summary>
    public virtual Task<BisectResult?> BisectAsync(
        string tenantId,
        string domain,
        string aggregateId,
        long goodSequence,
        long badSequence,
        IReadOnlyList<string>? fieldPaths,
        CancellationToken ct = default)
        => AdminUiAdapter.OptionalAsync(_api.Client.Streams.BisectAsync(tenantId, domain, aggregateId, goodSequence, badSequence, fieldPaths, ct), ct, optional: true);

    /// <summary>Delegates to the shared Streams facet.</summary>
    public virtual Task<EventStepFrame?> GetEventStepFrameAsync(
        string tenantId,
        string domain,
        string aggregateId,
        long sequenceNumber,
        CancellationToken ct = default)
        => AdminUiAdapter.OptionalAsync(_api.Client.Streams.GetEventStepFrameAsync(tenantId, domain, aggregateId, sequenceNumber, ct), ct, optional: true);

    /// <summary>Delegates to the shared Streams facet.</summary>
    public virtual Task<SandboxResult?> SandboxCommandAsync(
        string tenantId,
        string domain,
        string aggregateId,
        SandboxCommandRequest request,
        CancellationToken ct = default)
        => AdminUiAdapter.OptionalAsync(_api.Client.Streams.SandboxCommandAsync(tenantId, domain, aggregateId, request, ct), ct, optional: true);

    /// <summary>Finds the latest state at or before a timestamp in up to three timeline pages.</summary>
    public virtual async Task<(AggregateStateSnapshot? Snapshot, bool CapExceeded)> GetAggregateStateAtTimestampAsync(
        string tenantId,
        string domain,
        string aggregateId,
        DateTimeOffset timestamp,
        CancellationToken ct = default) {
        const int pageSize = 200;
        const int maxCalls = 3;
        long? toSequence = null;

        for (int call = 0; call < maxCalls; call++) {
            PagedResult<TimelineEntry> page = await GetStreamTimelineAsync(
                tenantId, domain, aggregateId, null, toSequence, pageSize, ct)
                .ConfigureAwait(false);

            if (page.Items.Count == 0) {
                return (null, false);
            }

            // Items are returned most-recent-first; find last entry at or before timestamp
            TimelineEntry? nearest = null;
            foreach (TimelineEntry entry in page.Items) {
                if (entry.Timestamp <= timestamp) {
                    if (nearest is null || entry.SequenceNumber > nearest.SequenceNumber) {
                        nearest = entry;
                    }
                }
            }

            if (nearest is not null) {
                AggregateStateSnapshot? snapshot = await GetAggregateStateAtPositionAsync(
                    tenantId, domain, aggregateId, nearest.SequenceNumber, ct)
                    .ConfigureAwait(false);
                return (snapshot, false);
            }

            // All entries on this page are after the timestamp — try older page
            long minSeq = page.Items.Min(e => e.SequenceNumber);
            if (minSeq <= 1) {
                return (null, false); // No more older entries
            }

            toSequence = minSeq - 1;
        }

        // Cap exceeded
        return (null, true);
    }

    /// <summary>Delegates to the shared Streams facet.</summary>
    public virtual Task<CausationChain?> TraceCausationChainAsync(
        string tenantId,
        string domain,
        string aggregateId,
        long sequenceNumber,
        CancellationToken ct = default)
        => AdminUiAdapter.OptionalAsync(_api.Client.Streams.TraceCausationChainAsync(tenantId, domain, aggregateId, sequenceNumber, ct), ct, optional: true);

    /// <summary>Delegates to the shared Streams facet.</summary>
    public virtual Task<CorrelationTraceMap?> GetCorrelationTraceMapAsync(
        string tenantId,
        string correlationId,
        string? domain,
        string? aggregateId,
        CancellationToken ct = default)
        => AdminUiAdapter.OptionalAsync(_api.Client.Streams.GetCorrelationTraceMapAsync(tenantId, correlationId, domain, aggregateId, ct), ct, optional: true);

    /// <summary>Delegates to the shared Types facet.</summary>
    public virtual Task<IReadOnlyList<AggregateTypeInfo>> GetAggregateTypesAsync(
        string? domain = null,
        CancellationToken ct = default)
        => AdminUiAdapter.RequireAsync(_api.Client.Types.ListAggregateTypesAsync(domain, ct), ct);
}
