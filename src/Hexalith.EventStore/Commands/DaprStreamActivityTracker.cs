using System.Security.Cryptography;
using System.Text.Json;

using Dapr;
using Dapr.Client;

using Hexalith.EventStore.Admin.Abstractions.Models.Storage;
using Hexalith.EventStore.Admin.Abstractions.Models.Streams;
using Hexalith.EventStore.Contracts.Identity;
using Hexalith.EventStore.Server.Commands;

using Microsoft.Extensions.Options;

namespace Hexalith.EventStore.Commands;

/// <summary>Maintains bounded Admin activity indexes from verified committed stream positions.</summary>
public sealed partial class DaprStreamActivityTracker(
    DaprClient daprClient,
    IOptions<CommandStatusOptions> options,
    ILogger<DaprStreamActivityTracker> logger) : IStreamActivityTracker
{
    private const int MaxRecentEntries = 1000;
    private const int MaxHotEntries = 100;
    private const int MaxAttempts = 3;
    private static readonly StateOptions FirstWrite = new()
    {
        Concurrency = ConcurrencyMode.FirstWrite,
        Consistency = ConsistencyMode.Strong,
    };
    private readonly string _stateStoreName = options.Value.StateStoreName;

    /// <inheritdoc/>
    public Task TrackAsync(
        string tenantId,
        string domain,
        string aggregateId,
        long newEventsAppended,
        DateTimeOffset timestamp,
        CancellationToken ct = default)
        => Task.CompletedTask; // Delta-only notifications carry no committed position.

    /// <inheritdoc/>
    public async Task TrackCommittedAsync(
        AggregateIdentity identity,
        long committedSequence,
        long newEventsAppended,
        DateTimeOffset timestamp,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(identity);
        if (newEventsAppended <= 0 || committedSequence < newEventsAppended)
        {
            return;
        }

        for (int attempt = 1; attempt <= MaxAttempts; attempt++)
        {
            try
            {
                await UpdateIndexesAsync(identity, committedSequence, timestamp, ct).ConfigureAwait(false);
                return;
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception ex) when (attempt < MaxAttempts && IsRetryable(ex))
            {
                LogTransactionRetry(logger, ex, attempt);
                await Task.Delay(ComputeRetryDelay(attempt), ct).ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                LogTransactionFailure(logger, ex, identity.TenantId, identity.Domain, identity.AggregateId);
                return;
            }
        }
    }

    private async Task UpdateIndexesAsync(
        AggregateIdentity identity,
        long committedSequence,
        DateTimeOffset timestamp,
        CancellationToken ct)
    {
        if (!TenantCanonicalizer.TryCanonicalize(identity.TenantId, out _))
        {
            return;
        }

        string v2WatermarkKey = StorageIndexKeys.StreamActivityWatermark(identity.ActorId);
        (long? v2Watermark, string v2WatermarkETag) = await daprClient.GetStateAndETagAsync<long?>(
            _stateStoreName, v2WatermarkKey, ConsistencyMode.Strong, cancellationToken: ct).ConfigureAwait(false);

        string v3WatermarkKey = StorageIndexKeys.StorageActivityWatermark(identity.ActorId);
        (long? v3Watermark, string v3WatermarkETag) = await daprClient.GetStateAndETagAsync<long?>(
            _stateStoreName, v3WatermarkKey, ConsistencyMode.Strong, cancellationToken: ct).ConfigureAwait(false);

        bool advanceV2 = (v2Watermark ?? 0) < committedSequence;
        bool advanceV3 = (v3Watermark ?? 0) < committedSequence;
        if (!advanceV2 && !advanceV3)
        {
            return;
        }

        List<StateTransactionRequest> updates = [];

        if (advanceV2)
        {
            (List<StreamSummary>? recent, string recentETag) = await daprClient.GetStateAndETagAsync<List<StreamSummary>>(
                _stateStoreName, StreamActivityIndexKeys.VerifiedRecent, ConsistencyMode.Strong, cancellationToken: ct).ConfigureAwait(false);

            // Recent and watermark guard the transaction as a whole. Read dependent scope rows only
            // after capturing the recent ETag. Any competing writer must advance that ETag.
            var summary = new StreamSummary(identity.TenantId, identity.Domain, identity.AggregateId,
                committedSequence, timestamp, committedSequence, HasSnapshot: false, StreamStatus.Active);
            List<StreamSummary> updatedRecent = [.. (recent ?? [])
                .Where(s => s.TenantId != identity.TenantId || s.Domain != identity.Domain || s.AggregateId != identity.AggregateId)
                .Append(summary)
                .OrderByDescending(s => s.LastActivityUtc)
                .ThenBy(s => s.TenantId, StringComparer.Ordinal)
                .ThenBy(s => s.Domain, StringComparer.Ordinal)
                .ThenBy(s => s.AggregateId, StringComparer.Ordinal)
                .Take(MaxRecentEntries)];

            updates.Add(Upsert(v2WatermarkKey, committedSequence, RequireETag(v2Watermark, v2WatermarkETag)));
            updates.Add(Upsert(StreamActivityIndexKeys.VerifiedRecent, updatedRecent, RequireETag(recent, recentETag)));
        }

        if (advanceV3)
        {
            var info = new StreamStorageInfo(identity.TenantId, identity.Domain, identity.AggregateId,
                $"{char.ToUpperInvariant(identity.Domain[0])}{identity.Domain[1..]}Aggregate", committedSequence,
                SizeBytes: null, HasSnapshot: false, SnapshotAge: null);

            updates.Add(Upsert(v3WatermarkKey, committedSequence, RequireETag(v3Watermark, v3WatermarkETag)));
            updates.Add(Upsert(StorageIndexKeys.StreamStorageInfo(identity.ActorId), info));

            long v3Delta = committedSequence - (v3Watermark ?? 0);
            bool v3FirstObservation = v3Watermark is null;

            // Global and canonical tenant storage keys are disjoint under versioned namespaces,
            // so even a literal "all" tenant updates both its own tenant scope and the global union once.
            await AddScopeUpdatesAsync(updates, targetTenantId: null, info, v3Delta, v3FirstObservation, ct).ConfigureAwait(false);
            await AddScopeUpdatesAsync(updates, targetTenantId: identity.TenantId, info, v3Delta, v3FirstObservation, ct).ConfigureAwait(false);
        }

        await daprClient.ExecuteStateTransactionAsync(_stateStoreName, updates, cancellationToken: ct).ConfigureAwait(false);
    }

    private async Task AddScopeUpdatesAsync(
        List<StateTransactionRequest> updates,
        string? targetTenantId,
        StreamStorageInfo info,
        long delta,
        bool firstObservation,
        CancellationToken ct)
    {
        string scopeKey = StorageIndexKeys.VerifiedStorageScope(targetTenantId);
        (VerifiedStreamStorageScope? existing, string scopeETag) = await daprClient.GetStateAndETagAsync<VerifiedStreamStorageScope>(
            _stateStoreName, scopeKey, ConsistencyMode.Strong, cancellationToken: ct).ConfigureAwait(false);
        if (existing is not null
            && !StorageIndexScopeValidator.TryValidateStorageScope(existing, targetTenantId, out string? failureReason))
        {
            throw new InvalidOperationException(
                $"Existing verified storage scope '{scopeKey}' failed scope verification: {failureReason}");
        }

        StorageOverview? overview = existing?.Overview;

        var tenantTotals = (overview?.TenantBreakdown ?? []).ToDictionary(t => t.TenantId, StringComparer.Ordinal);
        long tenantEvents = (tenantTotals.GetValueOrDefault(info.TenantId)?.EventCount ?? 0) + delta;
        tenantTotals[info.TenantId] = new TenantStorageInfo(info.TenantId, tenantEvents, SizeBytes: null, GrowthRatePerDay: null);
        long streamCount = (overview?.TotalStreamCount ?? 0) + (firstObservation ? 1 : 0);
        var updatedOverview = new StorageOverview((overview?.TotalEventCount ?? 0) + delta, TotalSizeBytes: null,
            [.. tenantTotals.Values.OrderBy(t => t.TenantId, StringComparer.Ordinal)], streamCount, StorageIndexStatus.Populated);
        List<StreamStorageInfo> updatedHot = [.. (existing?.HotStreams ?? [])
            .Where(s => s.TenantId != info.TenantId || s.Domain != info.Domain || s.AggregateId != info.AggregateId)
            .Append(info)
            .OrderByDescending(s => s.EventCount)
            .ThenBy(s => s.TenantId, StringComparer.Ordinal)
            .ThenBy(s => s.Domain, StringComparer.Ordinal)
            .ThenBy(s => s.AggregateId, StringComparer.Ordinal)
            .Take(MaxHotEntries)];

        var updatedScope = new VerifiedStreamStorageScope(updatedOverview, updatedHot)
        {
            ScopeKind = targetTenantId is null ? StorageIndexKeys.GlobalScopeKind : StorageIndexKeys.TenantScopeKind,
            ScopeTenantId = targetTenantId,
        };

        if (!StorageIndexScopeValidator.TryValidateStorageScope(updatedScope, targetTenantId, out string? updatedFailureReason))
        {
            throw new InvalidOperationException(
                $"Computed verified storage scope '{scopeKey}' failed scope verification: {updatedFailureReason}");
        }

        updates.Add(Upsert(scopeKey, updatedScope, RequireETag(existing, scopeETag)));
        updates.Add(Upsert(StorageIndexKeys.StorageOverview(targetTenantId), updatedOverview));
        updates.Add(Upsert(StorageIndexKeys.HotStreams(targetTenantId), updatedHot));
        updates.Add(Upsert(StorageIndexKeys.StreamCount(targetTenantId), streamCount));
    }

    private StateTransactionRequest Upsert<T>(string key, T value, string? etag = null)
        => new(key, JsonSerializer.SerializeToUtf8Bytes(value, daprClient.JsonSerializerOptions),
            StateOperationType.Upsert, etag, options: etag is null ? null : FirstWrite);

    private static bool IsRetryable(Exception exception)
        => exception is DaprException
            or IOException
            or HttpRequestException
            or TimeoutException
            or OperationCanceledException;

    private static TimeSpan ComputeRetryDelay(int attempt)
    {
        int baseMs = 10 * (1 << (attempt - 1));
        int jitterMs = RandomNumberGenerator.GetInt32(0, baseMs + 1);
        return TimeSpan.FromMilliseconds(baseMs + jitterMs);
    }

    private static string RequireETag(object? value, string? etag)
        => !string.IsNullOrEmpty(etag) ? etag
            : value is null ? string.Empty
            : throw new InvalidOperationException("A verified activity row is missing its ETag.");

    [LoggerMessage(Level = LogLevel.Debug, Message = "Retrying stream activity transaction after attempt {Attempt}.")]
    private static partial void LogTransactionRetry(ILogger logger, Exception exception, int attempt);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Stream activity update failed: TenantId={TenantId}, Domain={Domain}, AggregateId={AggregateId}.")]
    private static partial void LogTransactionFailure(ILogger logger, Exception exception, string tenantId, string domain, string aggregateId);
}
