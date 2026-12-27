using Hexalith.EventStore.Admin.Abstractions.Models.Common;
using Hexalith.EventStore.Admin.Abstractions.Models.Streams;

namespace Hexalith.EventStore.Admin.Abstractions.Client;

/// <summary>Typed Streams operations.</summary>
public sealed class AdminStreamsClient
{
    private readonly AdminTransport _transport;

    /// <summary>Uses the shared transport.</summary>
    internal AdminStreamsClient(AdminTransport transport) => _transport = transport;

    /// <summary>Calls Streams.GetRecentlyActiveStreams through the shared Admin transport.</summary>
    public Task<AdminResult<PagedResult<StreamSummary>>> GetRecentlyActiveStreamsAsync(string? tenantId, string? domain, int count = 1000, CancellationToken ct = default)
        => _transport.SendAsync<PagedResult<StreamSummary>>("streams.active.list", ct,
            [("count", count), ("tenantId", tenantId), ("domain", domain)]);

    /// <summary>Calls Streams.GetStreamTimeline through the shared Admin transport.</summary>
    public Task<AdminResult<PagedResult<TimelineEntry>>> GetStreamTimelineAsync(string tenantId, string domain, string aggregateId, long? fromSequence = null, long? toSequence = null, int count = 50, CancellationToken ct = default)
        => _transport.SendAsync<PagedResult<TimelineEntry>>("streams.timeline.read", ct,
            [("count", count), ("tenantId", tenantId), ("domain", domain), ("aggregateId", aggregateId), ("fromSequence", fromSequence), ("toSequence", toSequence)],
            valid: !(fromSequence > toSequence));

    /// <summary>Calls Streams.GetEventDetail through the shared Admin transport.</summary>
    public Task<AdminResult<EventDetail>> GetEventDetailAsync(string tenantId, string domain, string aggregateId, long sequenceNumber, CancellationToken ct = default)
        => _transport.SendAsync<EventDetail>("streams.event.read", ct,
            [("tenantId", tenantId), ("domain", domain), ("aggregateId", aggregateId), ("sequenceNumber", sequenceNumber)]);

    /// <summary>Calls Streams.GetAggregateState through the shared Admin transport.</summary>
    public Task<AdminResult<AggregateStateSnapshot>> GetAggregateStateAtPositionAsync(string tenantId, string domain, string aggregateId, long sequenceNumber, CancellationToken ct = default)
        => _transport.SendAsync<AggregateStateSnapshot>("streams.state.read", ct,
            [("tenantId", tenantId), ("domain", domain), ("aggregateId", aggregateId), ("sequenceNumber", sequenceNumber)]);

    /// <summary>Calls Streams.DiffAggregateState through the shared Admin transport.</summary>
    public Task<AdminResult<AggregateStateDiff>> GetAggregateStateDiffAsync(string tenantId, string domain, string aggregateId, long fromSequence, long toSequence, CancellationToken ct = default)
        => _transport.SendAsync<AggregateStateDiff>("streams.diff.read", ct,
            [("tenantId", tenantId), ("domain", domain), ("aggregateId", aggregateId), ("fromSequence", fromSequence), ("toSequence", toSequence)],
            valid: fromSequence >= 0 && toSequence >= fromSequence);

    /// <summary>Calls Streams.GetAggregateBlame through the shared Admin transport.</summary>
    public Task<AdminResult<AggregateBlameView>> GetAggregateBlameAsync(string tenantId, string domain, string aggregateId, long? atSequence, CancellationToken ct = default)
        => _transport.SendAsync<AggregateBlameView>("streams.blame.read", ct,
            [("tenantId", tenantId), ("domain", domain), ("aggregateId", aggregateId), ("at", atSequence)]);

    /// <summary>Calls Streams.BisectAggregateState through the shared Admin transport.</summary>
    public Task<AdminResult<BisectResult>> BisectAsync(string tenantId, string domain, string aggregateId, long goodSequence, long badSequence, IReadOnlyList<string>? fieldPaths, CancellationToken ct = default)
    {
        if (fieldPaths is not null && (fieldPaths.Count > 64 || fieldPaths.Any(p => !AdminInput.Text(p) || p.Contains(','))))
        {
            return Task.FromResult(new AdminResult<BisectResult>(AdminOutcome.Validation));
        }

        return _transport.SendAsync<BisectResult>("streams.bisect.read", ct,
            [("tenantId", tenantId), ("domain", domain), ("aggregateId", aggregateId), ("good", goodSequence), ("bad", badSequence), ("fields", fieldPaths is { Count: > 0 } ? string.Join(",", fieldPaths) : null)],
            valid: goodSequence >= 0 && badSequence > goodSequence);
    }

    /// <summary>Calls Streams.GetEventStepFrame through the shared Admin transport.</summary>
    public Task<AdminResult<EventStepFrame>> GetEventStepFrameAsync(string tenantId, string domain, string aggregateId, long sequenceNumber, CancellationToken ct = default)
        => _transport.SendAsync<EventStepFrame>("streams.step.read", ct,
            [("tenantId", tenantId), ("domain", domain), ("aggregateId", aggregateId), ("at", sequenceNumber)]);

    /// <summary>Calls Streams.SandboxCommand through the shared Admin transport.</summary>
    public Task<AdminResult<SandboxResult>> SandboxCommandAsync(string tenantId, string domain, string aggregateId, SandboxCommandRequest request, CancellationToken ct = default)
        => _transport.SendAsync<SandboxResult>("streams.sandbox.dry-run", ct,
            [("tenantId", tenantId), ("domain", domain), ("aggregateId", aggregateId)],
            body: request,
            valid: AdminInput.Sandbox(request));

    /// <summary>Calls Streams.TraceCausationChain through the shared Admin transport.</summary>
    public Task<AdminResult<CausationChain>> TraceCausationChainAsync(string tenantId, string domain, string aggregateId, long sequenceNumber, CancellationToken ct = default)
        => _transport.SendAsync<CausationChain>("streams.causation.read", ct,
            [("tenantId", tenantId), ("domain", domain), ("aggregateId", aggregateId), ("sequenceNumber", sequenceNumber)]);

    /// <summary>Calls Traces.GetCorrelationTraceMap through the shared Admin transport.</summary>
    public Task<AdminResult<CorrelationTraceMap>> GetCorrelationTraceMapAsync(string tenantId, string correlationId, string? domain, string? aggregateId, CancellationToken ct = default)
        => _transport.SendAsync<CorrelationTraceMap>("traces.correlation.read", ct,
            [("tenantId", tenantId), ("correlationId", correlationId), ("domain", domain), ("aggregateId", aggregateId)]);
}
