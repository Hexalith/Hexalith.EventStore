using Hexalith.EventStore.Admin.Abstractions.Client;
using Hexalith.EventStore.Admin.Abstractions.Models.Common;
using Hexalith.EventStore.Admin.Abstractions.Models.Projections;

namespace Hexalith.EventStore.Admin.UI.Services;

/// <summary>Adapts the shared Admin client to the existing UI methods.</summary>
public class AdminProjectionApiClient(IHttpClientFactory httpClientFactory, ILogger<AdminProjectionApiClient> logger)
{
    private readonly AdminUiAdapter _api = new(httpClientFactory, logger);

    /// <summary>Delegates to the shared Projections facet.</summary>
    public virtual Task<IReadOnlyList<ProjectionStatus>> ListProjectionsAsync(
        string? tenantId,
        CancellationToken ct = default)
        => AdminUiAdapter.RequireAsync(_api.Client.Projections.ListProjectionsAsync(tenantId, ct), ct, fallback: []);

    /// <summary>Delegates to the shared Projections facet.</summary>
    public virtual Task<ProjectionDetail?> GetProjectionDetailAsync(
        string tenantId,
        string projectionName,
        CancellationToken ct = default)
        => AdminUiAdapter.OptionalAsync(_api.Client.Projections.GetProjectionDetailAsync(tenantId, projectionName, ct), ct, optional: true);

    /// <summary>Delegates to the shared Projections facet.</summary>
    public virtual Task<AdminOperationResult?> PauseProjectionAsync(
        string tenantId,
        string projectionName,
        CancellationToken ct = default)
        => AdminUiAdapter.OptionalAsync(_api.Client.Projections.PauseProjectionAsync(tenantId, projectionName, ct), ct);

    /// <summary>Delegates to the shared Projections facet.</summary>
    public virtual Task<AdminOperationResult?> ResumeProjectionAsync(
        string tenantId,
        string projectionName,
        CancellationToken ct = default)
        => AdminUiAdapter.OptionalAsync(_api.Client.Projections.ResumeProjectionAsync(tenantId, projectionName, ct), ct);

    /// <summary>Delegates to the shared Projections facet.</summary>
    public virtual Task<AdminOperationResult?> ResetProjectionAsync(
        string tenantId,
        string projectionName,
        long? fromPosition,
        CancellationToken ct = default)
        => AdminUiAdapter.OptionalAsync(_api.Client.Projections.ResetProjectionAsync(tenantId, projectionName, fromPosition, ct), ct);

    /// <summary>Delegates to the shared Projections facet.</summary>
    public virtual Task<AdminOperationResult?> ReplayProjectionAsync(
        string tenantId,
        string projectionName,
        long fromPosition,
        long toPosition,
        CancellationToken ct = default)
        => AdminUiAdapter.OptionalAsync(_api.Client.Projections.ReplayProjectionAsync(tenantId, projectionName, fromPosition, toPosition, ct), ct);
}
