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
        string watermarkKey = $"admin:stream-activity:v2:watermark:{identity.ActorId}";
        (long? watermark, string watermarkETag) = await daprClient.GetStateAndETagAsync<long?>(
            _stateStoreName, watermarkKey, ConsistencyMode.Strong, cancellationToken: ct).ConfigureAwait(false);
        if (watermark >= committedSequence)
        {
            return;
        }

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
        var info = new StreamStorageInfo(identity.TenantId, identity.Domain, identity.AggregateId,
            $"{char.ToUpperInvariant(identity.Domain[0])}{identity.Domain[1..]}Aggregate", committedSequence,
            SizeBytes: null, HasSnapshot: false, SnapshotAge: null);

        List<StateTransactionRequest> updates =
        [
            Upsert(watermarkKey, committedSequence, RequireETag(watermark, watermarkETag)),
            Upsert(StreamActivityIndexKeys.VerifiedRecent, updatedRecent, RequireETag(recent, recentETag)),
            Upsert($"admin:storage-stream-info:{identity.ActorId}", info),
        ];
        long delta = committedSequence - (watermark ?? 0);
        bool firstObservation = watermark is null;
        await AddScopeUpdatesAsync(updates, "all", info, delta, firstObservation, ct).ConfigureAwait(false);
        // The current scope naming reserves the same key for the global scope and a literal "all"
        // tenant. Update the global scope once. Scoped isolation is owned by 5.15.
        if (identity.TenantId != "all")
        {
            await AddScopeUpdatesAsync(updates, identity.TenantId, info, delta, firstObservation, ct).ConfigureAwait(false);
        }

        await daprClient.ExecuteStateTransactionAsync(_stateStoreName, updates, cancellationToken: ct).ConfigureAwait(false);
    }

    private async Task AddScopeUpdatesAsync(
        List<StateTransactionRequest> updates,
        string scope,
        StreamStorageInfo info,
        long delta,
        bool firstObservation,
        CancellationToken ct)
    {
        string scopeKey = StreamActivityIndexKeys.VerifiedStorageScope(scope);
        VerifiedStreamStorageScope? existing = await daprClient.GetStateAsync<VerifiedStreamStorageScope>(
            _stateStoreName, scopeKey, ConsistencyMode.Strong, cancellationToken: ct).ConfigureAwait(false);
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

        updates.Add(Upsert(scopeKey, new VerifiedStreamStorageScope(updatedOverview, updatedHot)));
        updates.Add(Upsert($"admin:storage-overview:{scope}", updatedOverview));
        updates.Add(Upsert($"admin:storage-hot-streams:{scope}", updatedHot));
        updates.Add(Upsert($"admin:storage-stream-count:{scope}", streamCount));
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
