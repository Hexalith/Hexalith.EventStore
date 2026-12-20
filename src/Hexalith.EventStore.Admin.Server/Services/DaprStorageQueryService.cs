using Dapr.Client;

using Hexalith.EventStore.Admin.Abstractions.Models.Storage;
using Hexalith.EventStore.Admin.Abstractions.Models.Streams;
using Hexalith.EventStore.Admin.Abstractions.Services;
using Hexalith.EventStore.Admin.Server.Configuration;
using Hexalith.EventStore.Contracts.Identity;

using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Hexalith.EventStore.Admin.Server.Services;

/// <summary>
/// DAPR-backed implementation of <see cref="IStorageQueryService"/>.
/// Reads storage metrics and snapshot policies from admin index keys in the state store.
/// </summary>
public sealed partial class DaprStorageQueryService : IStorageQueryService {
    private readonly DaprClient _daprClient;
    private readonly ILogger<DaprStorageQueryService> _logger;
    private readonly AdminServerOptions _options;

    /// <summary>
    /// Initializes a new instance of the <see cref="DaprStorageQueryService"/> class.
    /// </summary>
    /// <param name="daprClient">The DAPR client.</param>
    /// <param name="options">The admin server options.</param>
    /// <param name="logger">The logger.</param>
    public DaprStorageQueryService(
        DaprClient daprClient,
        IOptions<AdminServerOptions> options,
        ILogger<DaprStorageQueryService> logger) {
        ArgumentNullException.ThrowIfNull(daprClient);
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(logger);
        _daprClient = daprClient;
        _options = options.Value;
        _logger = logger;
    }

    /// <inheritdoc/>
    public async Task<StorageOverview> GetStorageOverviewAsync(
        string? tenantId,
        CancellationToken ct = default) {
        VerifiedStreamStorageScope? state = await ReadVerifiedScopeAsync(tenantId, ct).ConfigureAwait(false);
        return state?.Overview ?? new StorageOverview(0, null, [], null, StorageIndexStatus.MissingWriter);
    }

    /// <inheritdoc/>
    public async Task<IReadOnlyList<StreamStorageInfo>> GetHotStreamsAsync(
        string? tenantId,
        int count,
        CancellationToken ct = default) {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(count);
        VerifiedStreamStorageScope? state = await ReadVerifiedScopeAsync(tenantId, ct).ConfigureAwait(false);
        return state?.HotStreams?.OrderByDescending(s => s.EventCount).Take(count).ToList() ?? [];
    }

    private async Task<VerifiedStreamStorageScope?> ReadVerifiedScopeAsync(string? tenantId, CancellationToken ct) {
        if (tenantId is not null) {
            if (!TenantCanonicalizer.TryCanonicalize(tenantId, out tenantId)) {
                throw new ArgumentException("Tenant scope is invalid or reserved.", nameof(tenantId));
            }

            if (string.Equals(tenantId, "all", StringComparison.Ordinal)) {
                LogLiteralAllScopeUnavailable(_logger, tenantId);
                return null;
            }
        }

        string key = StreamActivityIndexKeys.VerifiedStorageScope(tenantId ?? "all");
        VerifiedStreamStorageScope? state = await _daprClient.GetStateAsync<VerifiedStreamStorageScope>(
            _options.StateStoreName, key, ConsistencyMode.Strong, cancellationToken: ct).ConfigureAwait(false);
        if (state is null) {
            LogMissingIndex(_logger, key);
        }

        return state;
    }

    /// <inheritdoc/>
    public async Task<IReadOnlyList<CompactionJob>> GetCompactionJobsAsync(
        string? tenantId,
        CancellationToken ct = default) {
        if (tenantId is not null && !TenantCanonicalizer.TryCanonicalize(tenantId, out tenantId)) {
            throw new ArgumentException("Tenant scope is invalid or reserved.", nameof(tenantId));
        }

        // The legacy "all" bucket contains global history and cannot establish tenant ownership.
        string scope = tenantId == "all" ? "tenant:all" : tenantId ?? "all";
        string indexKey = $"admin:storage-compaction-jobs:{scope}";
        List<CompactionJob>? result = await _daprClient
            .GetStateAsync<List<CompactionJob>>(_options.StateStoreName, indexKey, cancellationToken: ct)
            .ConfigureAwait(false);

        if (result is null && tenantId == "all") {
            throw new HttpRequestException("The tenant-specific job index is unavailable.");
        }

        if (result is null) {
            _logger.LogWarning("Admin index '{IndexKey}' not found. Index population requires admin projection setup.", indexKey);
            return [];
        }

        return tenantId is null
            ? result
            : result.Where(job => job is not null && string.Equals(job.TenantId, tenantId, StringComparison.Ordinal)).ToArray();
    }

    /// <inheritdoc/>
    public async Task<IReadOnlyList<SnapshotPolicy>> GetSnapshotPoliciesAsync(
        string? tenantId,
        CancellationToken ct = default) {
        string indexKey = $"admin:storage-snapshot-policies:{tenantId ?? "all"}";
        List<SnapshotPolicy>? result = await _daprClient
            .GetStateAsync<List<SnapshotPolicy>>(_options.StateStoreName, indexKey, cancellationToken: ct)
            .ConfigureAwait(false);

        if (result is null) {
            _logger.LogWarning("Admin index '{IndexKey}' not found. Index population requires admin projection setup.", indexKey);
            return [];
        }

        return result;
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Admin index '{IndexKey}' not found. Index population requires admin projection setup.")]
    private static partial void LogMissingIndex(ILogger logger, string indexKey);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Verified storage index unavailable for literal tenant '{TenantId}' while global scope shares physical bucket.")]
    private static partial void LogLiteralAllScopeUnavailable(ILogger logger, string tenantId);
}
