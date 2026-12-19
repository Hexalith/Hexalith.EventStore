using Hexalith.EventStore.Admin.Abstractions.Models.Dapr;
using Hexalith.EventStore.Admin.UI.Services.Exceptions;

namespace Hexalith.EventStore.Admin.UI.Services;

/// <summary>
/// HTTP client for Admin.Server DAPR health history REST API endpoints.
/// </summary>
public class AdminHealthHistoryApiClient(
    IHttpClientFactory httpClientFactory,
    ILogger<AdminHealthHistoryApiClient> logger) {
    /// <summary>
    /// Gets DAPR component health history for a time range.
    /// Surfaces HTTP 501 Not Implemented as <see cref="AdminApiProblemException"/> when collection is disabled.
    /// </summary>
    /// <param name="from">Start of the time range.</param>
    /// <param name="to">End of the time range.</param>
    /// <param name="component">Optional component name filter.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The health timeline.</returns>
    public virtual async Task<DaprComponentHealthTimeline?> GetHealthHistoryAsync(
        DateTimeOffset from,
        DateTimeOffset to,
        string? component = null,
        CancellationToken ct = default) {
        HttpClient client = httpClientFactory.CreateClient("AdminApi");
        string url = $"api/v1/admin/health/dapr/history?from={Uri.EscapeDataString(from.ToString("O"))}&to={Uri.EscapeDataString(to.ToString("O"))}";
        if (!string.IsNullOrEmpty(component)) {
            url += $"&component={Uri.EscapeDataString(component)}";
        }

        try {
            using HttpResponseMessage response = await client
                .GetAsync(url, ct)
                .ConfigureAwait(false);
            await AdminProblemResponseParser.ThrowIfErrorAsync(response, ct).ConfigureAwait(false);
            return await response.Content
                .ReadFromJsonAsync<DaprComponentHealthTimeline>(ct)
                .ConfigureAwait(false);
        }
        catch (OperationCanceledException ex) when (!ct.IsCancellationRequested) {
            logger.LogWarning(ex, "Request timed out fetching health history from {Url}", url);
            throw new TimeoutException("The health history request timed out.", ex);
        }
        catch (HttpRequestException ex) {
            logger.LogWarning(ex, "Failed to fetch health history from {Url}", url);
            throw new ServiceUnavailableException("Unable to load DAPR health history.", ex);
        }
    }
}
