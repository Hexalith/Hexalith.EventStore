using System.Text;
using System.Text.Json;

using Hexalith.EventStore.Admin.Abstractions.Deferred;
using Hexalith.EventStore.Admin.Abstractions.Models.Common;
using Hexalith.EventStore.Admin.Abstractions.Models.Storage;
using Hexalith.EventStore.Admin.UI.Services.Exceptions;

namespace Hexalith.EventStore.Admin.UI.Services;

/// <summary>
/// HTTP client for Admin.Server backup and restore REST API endpoints.
/// Wraps the "AdminApi" named HttpClient for backup operations.
/// </summary>
public class AdminBackupApiClient(
    IHttpClientFactory httpClientFactory,
    ILogger<AdminBackupApiClient> logger) {
    /// <summary>
    /// Gets backup jobs, optionally filtered by tenant.
    /// </summary>
    /// <param name="tenantId">Optional tenant filter.</param>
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
            using HttpResponseMessage response = await client.GetAsync(url, ct).ConfigureAwait(false);
            await AdminProblemResponseParser.ThrowIfErrorAsync(response, ct).ConfigureAwait(false);
            IReadOnlyList<BackupJob>? result = await response.Content
                .ReadFromJsonAsync<IReadOnlyList<BackupJob>>(ct)
                .ConfigureAwait(false);
            return result ?? [];
        }
        catch (OperationCanceledException ex) when (!ct.IsCancellationRequested) {
            logger.LogWarning(ex, "Request timed out fetching backup jobs from {Url}", url);
            throw new TimeoutException("The request to load backup jobs timed out.", ex);
        }
        catch (HttpRequestException ex) {
            logger.LogError(ex, "Failed to fetch backup jobs from {Url}", url);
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
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The operation result when the capability is promoted.</returns>
    public virtual async Task<AdminOperationResult?> ValidateBackupAsync(
        string backupId,
        CancellationToken ct = default) {
        HttpClient client = httpClientFactory.CreateClient("AdminApi");
        string url = $"api/v1/admin/backups/{Uri.EscapeDataString(backupId)}/validate";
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
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The operation result when the capability is promoted.</returns>
    public virtual async Task<AdminOperationResult?> TriggerRestoreAsync(
        string backupId,
        DateTimeOffset? pointInTime = null,
        bool dryRun = false,
        CancellationToken ct = default) {
        HttpClient client = httpClientFactory.CreateClient("AdminApi");
        StringBuilder urlBuilder = new();
        _ = urlBuilder.Append($"api/v1/admin/backups/{Uri.EscapeDataString(backupId)}/restore?dryRun={dryRun}");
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
            using HttpResponseMessage response = await client.PostAsJsonAsync(url, request, ct).ConfigureAwait(false);
            await AdminProblemResponseParser.ThrowIfErrorAsync(response, ct, allowAccepted: true).ConfigureAwait(false);
            return await response.Content
                .ReadFromJsonAsync<StreamExportResult>(ct)
                .ConfigureAwait(false);
        }
        catch (OperationCanceledException ex) when (!ct.IsCancellationRequested) {
            logger.LogWarning(ex, "Request timed out exporting stream at {Url}", url);
            throw new TimeoutException("The stream export request timed out.", ex);
        }
        catch (HttpRequestException ex) {
            logger.LogError(ex, "Failed to export stream at {Url}", url);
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
            using HttpResponseMessage response = await client.PostAsync(url, content, ct).ConfigureAwait(false);
            await AdminProblemResponseParser.ThrowIfErrorAsync(response, ct, allowAccepted: true).ConfigureAwait(false);
            AdminOperationResult? result = await response.Content
                .ReadFromJsonAsync<AdminOperationResult>(ct)
                .ConfigureAwait(false);

            if (DeferredCapabilityCatalog.IsDeferredServerEndpoint(capabilityId)) {
                throw AdminProblemResponseParser.CreateDeferredCapabilityException(
                    DeferredCapabilityCatalog.GetRequired(capabilityId));
            }

            return result;
        }
        catch (OperationCanceledException ex) when (!ct.IsCancellationRequested) {
            logger.LogWarning(ex, "Request timed out calling {Url}", url);
            throw new TimeoutException("The admin API request timed out.", ex);
        }
        catch (HttpRequestException ex) {
            logger.LogError(ex, "Failed calling {Url}", url);
            throw new ServiceUnavailableException(unavailableMessage, ex);
        }
    }
}
