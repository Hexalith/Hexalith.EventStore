using System.Text.Json;

using Dapr.Client;

using Hexalith.EventStore.Admin.Abstractions.Models.Storage;
using Hexalith.EventStore.Admin.Abstractions.Services;
using Hexalith.EventStore.Admin.Server.Configuration;
using Hexalith.EventStore.Contracts.Identity;
using Hexalith.EventStore.Contracts.Routing;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Hexalith.EventStore.Admin.Server.Services;

/// <summary>
/// DAPR-backed implementation of <see cref="IStorageQueryService"/>.
/// Reads versioned, scope-isolated storage metrics, compaction jobs, and snapshot policies from DAPR state.
/// </summary>
public sealed partial class DaprStorageQueryService : IStorageQueryService
{
    private readonly IAdminAuthContext _authContext;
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
        ILogger<DaprStorageQueryService> logger)
        : this(daprClient, options, new NullAdminAuthContext(), logger)
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="DaprStorageQueryService"/> class with explicit authorization context.
    /// </summary>
    /// <param name="daprClient">The DAPR client.</param>
    /// <param name="options">The admin server options.</param>
    /// <param name="authContext">The admin authorization context supplying any validated platform read scope.</param>
    /// <param name="logger">The logger.</param>
    [ActivatorUtilitiesConstructor]
    public DaprStorageQueryService(
        DaprClient daprClient,
        IOptions<AdminServerOptions> options,
        IAdminAuthContext authContext,
        ILogger<DaprStorageQueryService> logger)
    {
        ArgumentNullException.ThrowIfNull(daprClient);
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(authContext);
        ArgumentNullException.ThrowIfNull(logger);
        _daprClient = daprClient;
        _options = options.Value;
        _authContext = authContext;
        _logger = logger;
    }

    /// <inheritdoc/>
    public async Task<StorageOverview> GetStorageOverviewAsync(
        string? tenantId,
        CancellationToken ct = default)
    {
        string? canonicalTenant = ResolveScope(tenantId);
        (VerifiedStreamStorageScope? state, bool invalidPayload) = await ReadVerifiedScopeAsync(canonicalTenant, ct).ConfigureAwait(false);
        if (invalidPayload)
        {
            return new StorageOverview(0, null, [], null, StorageIndexStatus.Unavailable);
        }

        return state?.Overview ?? new StorageOverview(0, null, [], null, StorageIndexStatus.MissingWriter);
    }

    /// <inheritdoc/>
    public async Task<IReadOnlyList<StreamStorageInfo>> GetHotStreamsAsync(
        string? tenantId,
        int count,
        CancellationToken ct = default)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(count);
        string? canonicalTenant = ResolveScope(tenantId);
        (VerifiedStreamStorageScope? state, bool invalidPayload) = await ReadVerifiedScopeAsync(canonicalTenant, ct).ConfigureAwait(false);
        if (invalidPayload)
        {
            throw new HttpRequestException("The storage index failed scope verification.");
        }

        return state?.HotStreams
            .OrderByDescending(s => s.EventCount)
            .ThenBy(s => s.TenantId, StringComparer.Ordinal)
            .ThenBy(s => s.Domain, StringComparer.Ordinal)
            .ThenBy(s => s.AggregateId, StringComparer.Ordinal)
            .Take(count)
            .ToList() ?? [];
    }

    /// <inheritdoc/>
    public async Task<IReadOnlyList<CompactionJob>> GetCompactionJobsAsync(
        string? tenantId,
        CancellationToken ct = default)
    {
        string? canonicalTenant = ResolveScope(tenantId);
        string indexKey = StorageIndexKeys.CompactionJobs(canonicalTenant);
        ScopedStorageIndex<CompactionJob>? envelope;
        try
        {
            envelope = await _daprClient
                .GetStateAsync<ScopedStorageIndex<CompactionJob>>(_options.StateStoreName, indexKey, ConsistencyMode.Strong, cancellationToken: ct)
                .ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is JsonException or ArgumentException)
        {
            LogUnreadablePayload(_logger, indexKey, ex);
            throw new HttpRequestException("The compaction job index payload is unreadable or invalid.", ex);
        }

        if (envelope is null)
        {
            LogMissingIndex(_logger, indexKey);
            throw new HttpRequestException("The versioned compaction job index is unavailable.");
        }

        if (!StorageIndexScopeValidator.TryValidateCompactionJobs(envelope, canonicalTenant, out string? failureReason))
        {
            LogInvalidScopePayload(_logger, indexKey, failureReason ?? "Unknown scope validation failure.");
            throw new HttpRequestException("The compaction job index failed scope verification.");
        }

        return envelope.Items;
    }

    /// <inheritdoc/>
    public async Task<IReadOnlyList<SnapshotPolicy>> GetSnapshotPoliciesAsync(
        string? tenantId,
        CancellationToken ct = default)
    {
        string? canonicalTenant = ResolveScope(tenantId);
        string indexKey = StorageIndexKeys.SnapshotPolicies(canonicalTenant);
        ScopedStorageIndex<SnapshotPolicy>? envelope;
        try
        {
            envelope = await _daprClient
                .GetStateAsync<ScopedStorageIndex<SnapshotPolicy>>(_options.StateStoreName, indexKey, ConsistencyMode.Strong, cancellationToken: ct)
                .ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is JsonException or ArgumentException)
        {
            LogUnreadablePayload(_logger, indexKey, ex);
            throw new HttpRequestException("The snapshot policy index payload is unreadable or invalid.", ex);
        }

        if (envelope is null)
        {
            LogMissingIndex(_logger, indexKey);
            throw new HttpRequestException("The versioned snapshot policy index is unavailable.");
        }

        if (!StorageIndexScopeValidator.TryValidateSnapshotPolicies(envelope, canonicalTenant, out string? failureReason))
        {
            LogInvalidScopePayload(_logger, indexKey, failureReason ?? "Unknown scope validation failure.");
            throw new HttpRequestException("The snapshot policy index failed scope verification.");
        }

        return envelope.Items;
    }

    private string? ResolveScope(string? tenantId)
    {
        string? platformScope = _authContext.GetValidatedPlatformScope();
        if (tenantId is null)
        {
            if (string.Equals(platformScope, AdminPlatformScopeCatalog.Namespace, StringComparison.Ordinal))
            {
                return null;
            }

            throw new UnauthorizedAccessException("An explicit tenant or validated Admin platform read scope is required.");
        }

        if (platformScope is not null)
        {
            throw new UnauthorizedAccessException("Cannot combine a tenant scope with a platform read scope.");
        }

        if (!TenantCanonicalizer.TryCanonicalize(tenantId, out string canonical))
        {
            throw new ArgumentException("Tenant scope is invalid or reserved.", nameof(tenantId));
        }

        return canonical;
    }

    private async Task<(VerifiedStreamStorageScope? State, bool InvalidPayload)> ReadVerifiedScopeAsync(
        string? canonicalTenant,
        CancellationToken ct)
    {
        string key = StorageIndexKeys.VerifiedStorageScope(canonicalTenant);
        VerifiedStreamStorageScope? state;
        try
        {
            state = await _daprClient.GetStateAsync<VerifiedStreamStorageScope>(
                _options.StateStoreName, key, ConsistencyMode.Strong, cancellationToken: ct).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is JsonException or ArgumentException)
        {
            LogUnreadablePayload(_logger, key, ex);
            return (null, true);
        }

        if (state is null)
        {
            LogMissingIndex(_logger, key);
            return (null, false);
        }

        if (!StorageIndexScopeValidator.TryValidateStorageScope(state, canonicalTenant, out string? failureReason))
        {
            LogInvalidScopePayload(_logger, key, failureReason ?? "Unknown scope validation failure.");
            return (null, true);
        }

        return (state, false);
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Admin storage index '{IndexKey}' not found. Index population or rebuild is required.")]
    private static partial void LogMissingIndex(ILogger logger, string indexKey);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Admin storage index '{IndexKey}' failed scope verification: {Reason}")]
    private static partial void LogInvalidScopePayload(ILogger logger, string indexKey, string reason);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Admin storage index '{IndexKey}' contains unreadable payload data.")]
    private static partial void LogUnreadablePayload(ILogger logger, string indexKey, Exception exception);
}
