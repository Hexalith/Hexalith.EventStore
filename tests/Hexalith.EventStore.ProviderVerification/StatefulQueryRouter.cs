using System.Text.Json;

using Hexalith.EventStore.Contracts.Queries;
using Hexalith.EventStore.Server.Actors;
using Hexalith.EventStore.Server.Pipeline.Queries;
using Hexalith.EventStore.Server.Queries;

namespace Hexalith.EventStore.ProviderVerification;

internal sealed class StatefulQueryRouter(ProviderStateCoordinator coordinator) : IQueryRouter
{
    private int _invocationCount;

    /// <summary>Gets the number of queries admitted to this controlled router.</summary>
    internal int InvocationCount => Volatile.Read(ref _invocationCount);

    private static readonly JsonElement _emptyPayload = JsonSerializer.SerializeToElement(Array.Empty<object>());
    private static readonly JsonElement _rowPayload = JsonSerializer.SerializeToElement(new[]
    {
        new { id = "order-1", status = "Pending" },
    });

    public Task<QueryRouterResult> RouteQueryAsync(
        SubmitQuery query,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        _ = Interlocked.Increment(ref _invocationCount);
        QueryRouterResult result = SupportedProviderStates.RequireActive(coordinator) switch
        {
            "query-empty-result" => Success(_emptyPayload, 0, StatefulETagService.QueryETag),
            "query-malformed-payload" => new(false, null, false, QueryAdapterFailureReason.InvalidEnvelope),
            "query-forbidden" => new(false, null, false, QueryAdapterFailureReason.Forbidden),
            "query-not-found" => new(false, null, true),
            "query-rate-limited" => throw new BackpressureExceededException(
                query.CorrelationId,
                query.Tenant,
                query.Domain,
                query.AggregateId,
                2,
                1),
            "query-etag-match" => Success(_rowPayload, totalCount: null, StatefulETagService.CacheETag),
            "query-etag-no-cache" => Success(_rowPayload, totalCount: null, StatefulETagService.CallerETag),
            "query-fresh-data" => Success(_rowPayload, 1, StatefulETagService.QueryETag),
            "query-auth-tenant" => Success(_rowPayload, 1),
            "query-large-valid-metadata" => Success(_rowPayload, 73, StatefulETagService.QueryETag),
            _ => throw new InvalidOperationException("provider-query-state-unsupported"),
        };
        return Task.FromResult(result);
    }

    private static QueryRouterResult Success(JsonElement payload, long? totalCount, string? etag = null)
        => new(
            true,
            payload,
            false,
            ProjectionType: "orders",
            Metadata: new QueryResponseMetadata(
                ETag: etag,
                Paging: totalCount is { } count
                    ? new QueryPagingMetadata(
                        PageSize: 25,
                        Offset: 0,
                        TotalCount: count,
                        HasMore: count > 25)
                    : null)
            {
                Provenance = QueryResponseProvenance.ProjectionBacked,
                Lifecycle = ProjectionLifecycleState.Current,
            });
}
