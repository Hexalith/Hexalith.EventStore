namespace Hexalith.EventStore.Admin.Abstractions.Audit;

/// <summary>
/// Bounded filter and pagination options for querying Admin audit evidence.
/// </summary>
/// <param name="TenantId">Canonical tenant scope, or <see langword="null"/> only when explicit platform read scope is authorized.</param>
/// <param name="Action">Optional exact canonical action name filter.</param>
/// <param name="State">Optional exact lifecycle state filter.</param>
/// <param name="ActorSubject">Optional exact actor subject filter.</param>
/// <param name="CorrelationId">Optional exact correlation identifier filter.</param>
/// <param name="OperationId">Optional exact operation identifier filter.</param>
/// <param name="FromUtc">Optional inclusive lower UTC timestamp bound.</param>
/// <param name="ToUtc">Optional inclusive upper UTC timestamp bound.</param>
/// <param name="Count">Maximum number of records per page (clamped/validated within bounded limits).</param>
/// <param name="Cursor">Optional opaque scope-bound pagination cursor.</param>
public sealed record AdminAuditQueryFilter(
    string? TenantId = null,
    string? Action = null,
    AdminAuditState? State = null,
    string? ActorSubject = null,
    string? CorrelationId = null,
    string? OperationId = null,
    DateTimeOffset? FromUtc = null,
    DateTimeOffset? ToUtc = null,
    int Count = 50,
    string? Cursor = null);
