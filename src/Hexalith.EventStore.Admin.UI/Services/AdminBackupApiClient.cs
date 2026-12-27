using Hexalith.EventStore.Admin.Abstractions.Client;
using Hexalith.EventStore.Admin.Abstractions.Models.Common;
using Hexalith.EventStore.Admin.Abstractions.Models.Storage;

namespace Hexalith.EventStore.Admin.UI.Services;

/// <summary>Adapts the shared Admin client to the existing UI methods.</summary>
public partial class AdminBackupApiClient(IHttpClientFactory httpClientFactory, ILogger<AdminBackupApiClient> logger)
{
    private readonly AdminUiAdapter _api = new(httpClientFactory, logger);
    private readonly ILogger _log = logger;

    /// <summary>Delegates to the shared Backups facet.</summary>
    public virtual Task<IReadOnlyList<BackupJob>> GetBackupJobsAsync(
        string? tenantId = null,
        CancellationToken ct = default)
        => AdminUiAdapter.RequireAsync(_api.Client.Backups.GetBackupJobsAsync(tenantId, ct), ct);

    /// <summary>Delegates to the shared Backups facet.</summary>
    public virtual async Task<AdminOperationResult?> TriggerBackupAsync(
        string tenantId,
        string? description = null,
        bool includeSnapshots = true,
        CancellationToken ct = default)
    {
        AdminResult<AdminOperationResult> result = await _api.Client.Backups
            .TriggerBackupAsync(tenantId, description, includeSnapshots, ct).ConfigureAwait(false);
        if (result.Outcome == AdminOutcome.Unavailable)
        {
            LogUnavailable(_log);
        }

        throw AdminUiAdapter.Error(result, ct);
    }

    [LoggerMessage(EventName = Abstractions.Deferred.DeferredCapabilityCatalog.BackupCreate, Level = LogLevel.Warning,
        Message = "Admin backup creation unavailable.", SkipEnabledCheck = true)]
    private static partial void LogUnavailable(ILogger logger);

    /// <summary>Delegates to the shared Backups facet.</summary>
    public virtual Task<AdminOperationResult?> ValidateBackupAsync(
        string backupId,
        string? tenantId = null,
        CancellationToken ct = default)
        => AdminUiAdapter.OptionalAsync(_api.Client.Backups.ValidateBackupAsync(backupId, tenantId, ct), ct);

    /// <summary>Delegates to the shared Backups facet.</summary>
    public virtual Task<AdminOperationResult?> TriggerRestoreAsync(
        string backupId,
        DateTimeOffset? pointInTime = null,
        bool dryRun = false,
        string? tenantId = null,
        CancellationToken ct = default)
        => AdminUiAdapter.OptionalAsync(_api.Client.Backups.TriggerRestoreAsync(backupId, pointInTime, dryRun, tenantId, ct), ct);

    /// <summary>Delegates to the shared Backups facet.</summary>
    public virtual Task<StreamExportResult?> ExportStreamAsync(
        StreamExportRequest request,
        CancellationToken ct = default)
        => AdminUiAdapter.OptionalAsync(_api.Client.Backups.ExportStreamAsync(request, ct), ct);

    /// <summary>Delegates to the shared Backups facet.</summary>
    public virtual Task<AdminOperationResult?> ImportStreamAsync(
        string tenantId,
        string content,
        CancellationToken ct = default)
        => AdminUiAdapter.OptionalAsync(_api.Client.Backups.ImportStreamAsync(tenantId, content, ct), ct);
}
