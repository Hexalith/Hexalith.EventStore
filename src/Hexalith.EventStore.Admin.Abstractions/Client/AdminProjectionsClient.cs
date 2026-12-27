using Hexalith.EventStore.Admin.Abstractions.Audit;
using Hexalith.EventStore.Admin.Abstractions.Models.Common;
using Hexalith.EventStore.Admin.Abstractions.Models.Projections;
using Hexalith.EventStore.Contracts.Streams;

namespace Hexalith.EventStore.Admin.Abstractions.Client;

/// <summary>Typed Projections operations.</summary>
public sealed class AdminProjectionsClient
{
    private readonly AdminTransport _transport;

    /// <summary>Uses the shared transport.</summary>
    internal AdminProjectionsClient(AdminTransport transport) => _transport = transport;

    /// <summary>Calls Projections.ListProjections through the shared Admin transport.</summary>
    public Task<AdminResult<IReadOnlyList<ProjectionStatus>>> ListProjectionsAsync(string? tenantId, CancellationToken ct = default)
        => _transport.SendAsync<IReadOnlyList<ProjectionStatus>>("projections.list", ct,
            [("tenantId", tenantId)], valid: tenantId is not null);

    /// <summary>Calls Projections.GetProjectionDetail through the shared Admin transport.</summary>
    public Task<AdminResult<ProjectionDetail>> GetProjectionDetailAsync(string tenantId, string projectionName, CancellationToken ct = default)
        => _transport.SendAsync<ProjectionDetail>("projections.detail.read", ct,
            [("tenantId", tenantId), ("projectionName", projectionName)]);

    /// <summary>Calls Projections.PauseProjection through the shared Admin transport.</summary>
    public Task<AdminResult<AdminOperationResult>> PauseProjectionAsync(string tenantId, string projectionName, CancellationToken ct = default)
        => _transport.SendAsync<AdminOperationResult>(AdminMutationAuditCatalog.ProjectionsPause, ct,
            [("tenantId", tenantId), ("projectionName", projectionName)]);

    /// <summary>Calls Projections.ResumeProjection through the shared Admin transport.</summary>
    public Task<AdminResult<AdminOperationResult>> ResumeProjectionAsync(string tenantId, string projectionName, CancellationToken ct = default)
        => _transport.SendAsync<AdminOperationResult>(AdminMutationAuditCatalog.ProjectionsResume, ct,
            [("tenantId", tenantId), ("projectionName", projectionName)]);

    /// <summary>Calls Projections.ResetProjection through the shared Admin transport.</summary>
    public Task<AdminResult<AdminOperationResult>> ResetProjectionAsync(string tenantId, string projectionName, long? fromPosition, CancellationToken ct = default)
        => _transport.SendAsync<AdminOperationResult>(AdminMutationAuditCatalog.ProjectionsReset, ct,
            [("tenantId", tenantId), ("projectionName", projectionName)],
            body: new ProjectionResetRequest(fromPosition),
            valid: fromPosition is null or >= 0);

    /// <summary>Calls Projections.ReplayProjection through the shared Admin transport.</summary>
    public Task<AdminResult<AdminOperationResult>> ReplayProjectionAsync(string tenantId, string projectionName, long fromPosition, long toPosition, CancellationToken ct = default)
        => _transport.SendAsync<AdminOperationResult>(AdminMutationAuditCatalog.ProjectionsReplay, ct,
            [("tenantId", tenantId), ("projectionName", projectionName)],
            body: new ProjectionReplayRequest(fromPosition, toPosition),
            valid: fromPosition >= 0 && toPosition >= fromPosition);
}
