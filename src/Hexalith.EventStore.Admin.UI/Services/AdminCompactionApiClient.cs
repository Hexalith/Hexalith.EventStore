using Hexalith.EventStore.Admin.Abstractions.Deferred;
using Hexalith.EventStore.Admin.Abstractions.Models.Common;
using Hexalith.EventStore.Admin.Abstractions.Models.Storage;
using Hexalith.EventStore.Admin.UI.Services.Exceptions;

namespace Hexalith.EventStore.Admin.UI.Services;

/// <summary>
/// HTTP client for Admin.Server compaction REST API endpoints.
/// Wraps the "AdminApi" named HttpClient for compaction jobs and trigger operations.
/// </summary>
public class AdminCompactionApiClient(
    IHttpClientFactory httpClientFactory,
    ILogger<AdminCompactionApiClient> logger) {
    /// <summary>
    /// Gets the compaction jobs, optionally filtered by tenant.
    /// </summary>
    /// <param name="tenantId">Optional tenant filter.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A list of compaction jobs.</returns>
    public virtual async Task<IReadOnlyList<CompactionJob>> GetCompactionJobsAsync(
        string? tenantId = null,
        CancellationToken ct = default) {
        HttpClient client = httpClientFactory.CreateClient("AdminApi");
        string url = string.IsNullOrEmpty(tenantId)
            ? "api/v1/admin/storage/compaction-jobs"
            : $"api/v1/admin/storage/compaction-jobs?tenantId={Uri.EscapeDataString(tenantId)}";
        try {
            using HttpResponseMessage response = await client.GetAsync(url, ct).ConfigureAwait(false);
            await AdminProblemResponseParser.ThrowIfErrorAsync(response, ct).ConfigureAwait(false);
            IReadOnlyList<CompactionJob>? result = await response.Content
                .ReadFromJsonAsync<IReadOnlyList<CompactionJob>>(ct)
                .ConfigureAwait(false);
            return result ?? [];
        }
        catch (OperationCanceledException ex) when (!ct.IsCancellationRequested) {
            logger.LogWarning(ex, "Request timed out fetching compaction jobs from {Url}", url);
            throw new TimeoutException("The request to load compaction jobs timed out.", ex);
        }
        catch (HttpRequestException ex) {
            logger.LogError(ex, "Failed to fetch compaction jobs from {Url}", url);
            throw new ServiceUnavailableException("Unable to load compaction jobs.", ex);
        }
    }

    /// <summary>
    /// Calls the deferred compaction trigger endpoint.
    /// Rejects spoofed success responses while the capability remains deferred in <see cref="DeferredCapabilityCatalog"/>.
    /// </summary>
    /// <param name="tenantId">The tenant identifier.</param>
    /// <param name="domain">Optional domain scope.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The operation result when the capability is promoted.</returns>
    public virtual async Task<AdminOperationResult?> TriggerCompactionAsync(
        string tenantId,
        string? domain = null,
        CancellationToken ct = default) {
        HttpClient client = httpClientFactory.CreateClient("AdminApi");
        string url = string.IsNullOrEmpty(domain)
            ? $"api/v1/admin/storage/{Uri.EscapeDataString(tenantId)}/compact"
            : $"api/v1/admin/storage/{Uri.EscapeDataString(tenantId)}/compact?domain={Uri.EscapeDataString(domain)}";
        try {
            using HttpResponseMessage response = await client.PostAsync(url, null, ct).ConfigureAwait(false);
            await AdminProblemResponseParser.ThrowIfErrorAsync(response, ct, allowAccepted: true).ConfigureAwait(false);
            AdminOperationResult? result = await response.Content
                .ReadFromJsonAsync<AdminOperationResult>(ct)
                .ConfigureAwait(false);

            if (DeferredCapabilityCatalog.IsDeferredServerEndpoint(DeferredCapabilityCatalog.CompactionTrigger)) {
                throw AdminProblemResponseParser.CreateDeferredCapabilityException(
                    DeferredCapabilityCatalog.GetRequired(DeferredCapabilityCatalog.CompactionTrigger));
            }

            return result;
        }
        catch (OperationCanceledException ex) when (!ct.IsCancellationRequested) {
            logger.LogWarning(ex, "Request timed out triggering compaction at {Url}", url);
            throw new TimeoutException("The compaction request timed out.", ex);
        }
        catch (HttpRequestException ex) {
            logger.LogError(ex, "Failed to trigger compaction at {Url}", url);
            throw new ServiceUnavailableException("Unable to trigger compaction.", ex);
        }
    }
}
