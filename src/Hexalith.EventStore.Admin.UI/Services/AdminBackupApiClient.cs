using System.Net.Http.Json;
using System.Text;
using System.Text.Json;

using Hexalith.EventStore.Admin.Abstractions.Deferred;
using Hexalith.EventStore.Admin.Abstractions.Models.Common;
using Hexalith.EventStore.Admin.Abstractions.Models.Storage;
using Hexalith.EventStore.Admin.UI.Services.Exceptions;

using Polly.CircuitBreaker;
using Polly.Timeout;

namespace Hexalith.EventStore.Admin.UI.Services;

/// <summary>
/// HTTP client for Admin.Server backup and restore REST API endpoints.
/// Wraps the "AdminApi" named HttpClient for backup operations.
/// </summary>
public class AdminBackupApiClient(
    IHttpClientFactory httpClientFactory,
    ILogger<AdminBackupApiClient> logger) {
    private static readonly JsonSerializerOptions HistoryJson = new(JsonSerializerDefaults.Web)
    {
        RespectRequiredConstructorParameters = true,
        RespectNullableAnnotations = true,
    };

    /// <summary>
    /// Gets backup jobs, scoped by tenant.
    /// </summary>
    /// <param name="tenantId">Tenant identifier.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A list of backup jobs.</returns>
    public virtual async Task<IReadOnlyList<BackupJob>> GetBackupJobsAsync(
        string? tenantId = null,
        CancellationToken ct = default) {
        HttpClient client = httpClientFactory.CreateClient("AdminApi");
        string url = string.IsNullOrEmpty(tenantId)
            ? "api/v1/admin/backups"
            : $"api/v1/admin/backups?tenantId={Uri.EscapeDataString(tenantId)}";
        try {
            using HttpRequestMessage request = new(HttpMethod.Get, url);
            using CancellationTokenSource deadline = AdminProblemResponseParser.StartDeadline(client, ct);
            using HttpResponseMessage response = await client
                .SendAsync(request, HttpCompletionOption.ResponseHeadersRead, deadline.Token)
                .ConfigureAwait(false);
            await AdminProblemResponseParser.ThrowIfErrorAsync(response, deadline.Token).ConfigureAwait(false);
            IReadOnlyList<BackupJob>? result = await response.Content.ReadFromJsonAsync<IReadOnlyList<BackupJob>>(HistoryJson, deadline.Token)
                .ConfigureAwait(false);
            if (result is null || result.Any(job => job is null || string.IsNullOrWhiteSpace(job.BackupId) || !Enum.IsDefined(job.Status))) {
                throw new JsonException("Admin API returned invalid backup job history.");
            }

            return result;
        }
        catch (TimeoutRejectedException ex) {
            logger.LogWarning("Request timed out fetching backup jobs.");
            throw new TimeoutException("The request to load backup jobs timed out.", ex);
        }
        catch (BrokenCircuitException ex) {
            logger.LogWarning("Circuit breaker open fetching backup jobs.");
            throw new ServiceUnavailableException("Unable to load backup jobs.", ex);
        }
        catch (OperationCanceledException ex) when (!ct.IsCancellationRequested) {
            logger.LogWarning("Request timed out fetching backup jobs.");
            throw new TimeoutException("The request to load backup jobs timed out.", ex);
        }
        catch (Exception ex) when (ex is HttpRequestException or IOException) {
            logger.LogError("Failed to fetch backup jobs.");
            throw new ServiceUnavailableException("Unable to load backup jobs.", ex);
        }
    }

    /// <summary>
    /// Calls the deferred tenant backup creation endpoint.
    /// Rejects spoofed success responses while the capability remains deferred in <see cref="DeferredCapabilityCatalog"/>.
    /// </summary>
    /// <param name="tenantId">The tenant identifier.</param>
    /// <param name="description">Optional description.</param>
    /// <param name="includeSnapshots">Whether to include snapshots.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The operation result when the capability is promoted.</returns>
    public virtual async Task<AdminOperationResult?> TriggerBackupAsync(
        string tenantId,
        string? description = null,
        bool includeSnapshots = true,
        CancellationToken ct = default) {
        HttpClient client = httpClientFactory.CreateClient("AdminApi");
        StringBuilder urlBuilder = new();
        _ = urlBuilder.Append($"api/v1/admin/backups/{Uri.EscapeDataString(tenantId)}?includeSnapshots={includeSnapshots}");
        if (!string.IsNullOrEmpty(description)) {
            _ = urlBuilder.Append($"&description={Uri.EscapeDataString(description)}");
        }

        string url = urlBuilder.ToString();
        return await PostDeferredOperationAsync(
            client,
            url,
            content: null,
            DeferredCapabilityCatalog.BackupCreate,
            "Unable to trigger backup.",
            ct).ConfigureAwait(false);
    }

    /// <summary>
    /// Calls the deferred backup validation endpoint.
    /// Rejects spoofed success responses while the capability remains deferred in <see cref="DeferredCapabilityCatalog"/>.
    /// </summary>
    /// <param name="backupId">The backup identifier.</param>
    /// <param name="tenantId">The explicit tenant identifier.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The operation result when the capability is promoted.</returns>
    public virtual async Task<AdminOperationResult?> ValidateBackupAsync(
        string backupId,
        string? tenantId = null,
        CancellationToken ct = default) {
        HttpClient client = httpClientFactory.CreateClient("AdminApi");
        string url = string.IsNullOrWhiteSpace(tenantId)
            ? $"api/v1/admin/backups/{Uri.EscapeDataString(backupId)}/validate"
            : $"api/v1/admin/backups/{Uri.EscapeDataString(backupId)}/validate?tenantId={Uri.EscapeDataString(tenantId)}";
        return await PostDeferredOperationAsync(
            client,
            url,
            content: null,
            DeferredCapabilityCatalog.BackupValidate,
            "Unable to validate backup.",
            ct).ConfigureAwait(false);
    }

    /// <summary>
    /// Calls the deferred backup restore endpoint.
    /// Rejects spoofed success responses while the capability remains deferred in <see cref="DeferredCapabilityCatalog"/>.
    /// </summary>
    /// <param name="backupId">The backup identifier.</param>
    /// <param name="pointInTime">Optional point-in-time cutoff.</param>
    /// <param name="dryRun">Whether to validate without applying.</param>
    /// <param name="tenantId">The explicit tenant identifier.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The operation result when the capability is promoted.</returns>
    public virtual async Task<AdminOperationResult?> TriggerRestoreAsync(
        string backupId,
        DateTimeOffset? pointInTime = null,
        bool dryRun = false,
        string? tenantId = null,
        CancellationToken ct = default) {
        HttpClient client = httpClientFactory.CreateClient("AdminApi");
        StringBuilder urlBuilder = new();
        _ = urlBuilder.Append($"api/v1/admin/backups/{Uri.EscapeDataString(backupId)}/restore?dryRun={dryRun}");
        if (!string.IsNullOrWhiteSpace(tenantId)) {
            _ = urlBuilder.Append($"&tenantId={Uri.EscapeDataString(tenantId)}");
        }

        if (pointInTime.HasValue) {
            _ = urlBuilder.Append($"&pointInTime={Uri.EscapeDataString(pointInTime.Value.ToString("o"))}");
        }

        string url = urlBuilder.ToString();
        return await PostDeferredOperationAsync(
            client,
            url,
            content: null,
            DeferredCapabilityCatalog.BackupRestore,
            "Unable to trigger restore.",
            ct).ConfigureAwait(false);
    }

    /// <summary>
    /// Exports a single stream as downloadable content.
    /// </summary>
    /// <param name="request">The export request.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The export result with content.</returns>
    public virtual async Task<StreamExportResult?> ExportStreamAsync(
        StreamExportRequest request,
        CancellationToken ct = default) {
        HttpClient client = httpClientFactory.CreateClient("AdminApi");
        const string url = "api/v1/admin/backups/export-stream";
        try {
            using HttpRequestMessage httpRequest = new(HttpMethod.Post, url) {
                Content = JsonContent.Create(request),
            };
            using CancellationTokenSource deadline = AdminProblemResponseParser.StartDeadline(client, ct);
            using HttpResponseMessage response = await client
                .SendAsync(httpRequest, HttpCompletionOption.ResponseHeadersRead, deadline.Token)
                .ConfigureAwait(false);
            await AdminProblemResponseParser.ThrowIfErrorAsync(response, deadline.Token).ConfigureAwait(false);
            return await response.Content.ReadFromJsonAsync<StreamExportResult>(deadline.Token)
                .ConfigureAwait(false);
        }
        catch (TimeoutRejectedException ex) {
            logger.LogWarning("Request timed out exporting stream.");
            throw new TimeoutException("The stream export request timed out.", ex);
        }
        catch (BrokenCircuitException ex) {
            logger.LogWarning("Circuit breaker open exporting stream.");
            throw new ServiceUnavailableException("Unable to export stream.", ex);
        }
        catch (OperationCanceledException ex) when (!ct.IsCancellationRequested) {
            logger.LogWarning("Request timed out exporting stream.");
            throw new TimeoutException("The stream export request timed out.", ex);
        }
        catch (Exception ex) when (ex is HttpRequestException or IOException) {
            logger.LogError("Failed to export stream.");
            throw new ServiceUnavailableException("Unable to export stream.", ex);
        }
    }

    /// <summary>
    /// Calls the deferred stream import endpoint.
    /// Rejects spoofed success responses while the capability remains deferred in <see cref="DeferredCapabilityCatalog"/>.
    /// </summary>
    /// <param name="tenantId">The tenant identifier.</param>
    /// <param name="content">The exported content to import.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The operation result when the capability is promoted.</returns>
    public virtual async Task<AdminOperationResult?> ImportStreamAsync(
        string tenantId,
        string content,
        CancellationToken ct = default) {
        HttpClient client = httpClientFactory.CreateClient("AdminApi");
        string url = $"api/v1/admin/backups/import-stream?tenantId={Uri.EscapeDataString(tenantId)}";
        using StringContent httpContent = new(JsonSerializer.Serialize(content), Encoding.UTF8, "application/json");
        return await PostDeferredOperationAsync(
            client,
            url,
            httpContent,
            DeferredCapabilityCatalog.StreamImport,
            "Unable to import stream.",
            ct).ConfigureAwait(false);
    }

    private async Task<AdminOperationResult?> PostDeferredOperationAsync(
        HttpClient client,
        string url,
        HttpContent? content,
        string capabilityId,
        string unavailableMessage,
        CancellationToken ct) {
        try {
            using HttpRequestMessage request = new(HttpMethod.Post, url) {
                Content = content,
            };
            using CancellationTokenSource deadline = AdminProblemResponseParser.StartDeadline(client, ct);
            using HttpResponseMessage response = await client
                .SendAsync(request, HttpCompletionOption.ResponseHeadersRead, deadline.Token)
                .ConfigureAwait(false);
            await AdminProblemResponseParser.ThrowIfErrorAsync(response, deadline.Token, allowAccepted: true).ConfigureAwait(false);
            AdminOperationResult? result = await response.Content.ReadFromJsonAsync<AdminOperationResult>(deadline.Token)
                .ConfigureAwait(false);

            if (DeferredCapabilityCatalog.IsDeferredServerEndpoint(capabilityId)) {
                throw AdminProblemResponseParser.CreateDeferredCapabilityException(
                    DeferredCapabilityCatalog.GetRequired(capabilityId));
            }

            return result;
        }
        catch (TimeoutRejectedException ex) {
            logger.LogWarning("Request timed out calling {Operation}", capabilityId);
            throw new TimeoutException("The admin API request timed out.", ex);
        }
        catch (BrokenCircuitException ex) {
            logger.LogWarning("Circuit breaker open calling {Operation}", capabilityId);
            throw new ServiceUnavailableException(unavailableMessage, ex);
        }
        catch (OperationCanceledException ex) when (!ct.IsCancellationRequested) {
            logger.LogWarning("Request timed out calling {Operation}", capabilityId);
            throw new TimeoutException("The admin API request timed out.", ex);
        }
        catch (Exception ex) when (ex is HttpRequestException or IOException) {
            logger.LogError("Failed calling {Operation}", capabilityId);
            throw new ServiceUnavailableException(unavailableMessage, ex);
        }
    }
}
