using System.Text.Json;

using Hexalith.EventStore.Admin.Abstractions.Deferred;
using Hexalith.EventStore.Admin.Abstractions.Models.Common;
using Hexalith.EventStore.Admin.Abstractions.Models.Storage;
using Hexalith.EventStore.Admin.UI.Services.Exceptions;
using Hexalith.EventStore.Contracts.Routing;

using Polly.CircuitBreaker;
using Polly.Timeout;

namespace Hexalith.EventStore.Admin.UI.Services;

/// <summary>
/// HTTP client for Admin.Server compaction REST API endpoints.
/// Wraps the "AdminApi" named HttpClient for compaction jobs and trigger operations.
/// </summary>
public class AdminCompactionApiClient(
    IHttpClientFactory httpClientFactory,
    ILogger<AdminCompactionApiClient> logger) {
    private static readonly JsonSerializerOptions HistoryJson = new(JsonSerializerDefaults.Web)
    {
        RespectRequiredConstructorParameters = true,
        RespectNullableAnnotations = true,
    };

    /// <summary>
    /// Gets the compaction jobs, scoped by tenant.
    /// </summary>
    /// <param name="tenantId">Tenant identifier.</param>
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
            using HttpRequestMessage request = new(HttpMethod.Get, url);
            if (string.IsNullOrEmpty(tenantId)) {
                _ = request.Headers.TryAddWithoutValidation("X-Hexalith-Scope", AdminPlatformScopeCatalog.Namespace);
            }

            using CancellationTokenSource deadline = AdminProblemResponseParser.StartDeadline(client, ct);
            using HttpResponseMessage response = await client
                .SendAsync(request, HttpCompletionOption.ResponseHeadersRead, deadline.Token)
                .ConfigureAwait(false);
            await AdminProblemResponseParser.ThrowIfErrorAsync(response, deadline.Token).ConfigureAwait(false);
            IReadOnlyList<CompactionJob>? result = await response.Content.ReadFromJsonAsync<IReadOnlyList<CompactionJob>>(HistoryJson, deadline.Token)
                .ConfigureAwait(false);
            if (result is null || result.Any(job => job is null || string.IsNullOrWhiteSpace(job.OperationId) || !Enum.IsDefined(job.Status))) {
                throw new JsonException("Admin API returned invalid compaction job history.");
            }

            return result;
        }
        catch (TimeoutRejectedException ex) {
            logger.LogWarning("Request timed out fetching compaction jobs.");
            throw new TimeoutException("The request to load compaction jobs timed out.", ex);
        }
        catch (BrokenCircuitException ex) {
            logger.LogWarning("Circuit breaker open fetching compaction jobs.");
            throw new ServiceUnavailableException("Unable to load compaction jobs.", ex);
        }
        catch (OperationCanceledException ex) when (!ct.IsCancellationRequested) {
            logger.LogWarning("Request timed out fetching compaction jobs.");
            throw new TimeoutException("The request to load compaction jobs timed out.", ex);
        }
        catch (Exception ex) when (ex is HttpRequestException or IOException) {
            logger.LogError("Failed to fetch compaction jobs.");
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
            using HttpRequestMessage request = new(HttpMethod.Post, url);
            using CancellationTokenSource deadline = AdminProblemResponseParser.StartDeadline(client, ct);
            using HttpResponseMessage response = await client
                .SendAsync(request, HttpCompletionOption.ResponseHeadersRead, deadline.Token)
                .ConfigureAwait(false);
            await AdminProblemResponseParser.ThrowIfErrorAsync(response, deadline.Token, allowAccepted: true).ConfigureAwait(false);
            AdminOperationResult? result = await response.Content.ReadFromJsonAsync<AdminOperationResult>(deadline.Token)
                .ConfigureAwait(false);

            if (DeferredCapabilityCatalog.IsDeferredServerEndpoint(DeferredCapabilityCatalog.CompactionTrigger)) {
                throw AdminProblemResponseParser.CreateDeferredCapabilityException(
                    DeferredCapabilityCatalog.GetRequired(DeferredCapabilityCatalog.CompactionTrigger));
            }

            return result;
        }
        catch (TimeoutRejectedException ex) {
            logger.LogWarning("Request timed out triggering compaction.");
            throw new TimeoutException("The compaction request timed out.", ex);
        }
        catch (BrokenCircuitException ex) {
            logger.LogWarning("Circuit breaker open triggering compaction.");
            throw new ServiceUnavailableException("Unable to trigger compaction.", ex);
        }
        catch (OperationCanceledException ex) when (!ct.IsCancellationRequested) {
            logger.LogWarning("Request timed out triggering compaction.");
            throw new TimeoutException("The compaction request timed out.", ex);
        }
        catch (Exception ex) when (ex is HttpRequestException or IOException) {
            logger.LogError("Failed to trigger compaction.");
            throw new ServiceUnavailableException("Unable to trigger compaction.", ex);
        }
    }
}
