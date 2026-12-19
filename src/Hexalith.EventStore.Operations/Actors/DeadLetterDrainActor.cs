using System.Text.Json;

using Hexalith.EventStore.Client.Subscriptions;

using System.Net;
using System.Security.Cryptography;

using Dapr.Actors.Runtime;

using Hexalith.EventStore.Operations.Configuration;
using Hexalith.EventStore.Operations.Models;
using Hexalith.EventStore.Operations.Replay;
using Hexalith.EventStore.Operations.Telemetry;

using Microsoft.Extensions.Options;

namespace Hexalith.EventStore.Operations.Actors;

/// <summary>
/// Provides the durable serialization point for one subscriber dead-letter topic.
/// </summary>
public sealed class DeadLetterDrainActor(
    ActorHost host,
    IDeadLetterReplayTransport replayTransport,
    EventStoreOperationsTelemetry telemetry,
    IOptions<EventStoreOperationsOptions> options)
    : Actor(host), IDeadLetterDrainActor, IRemindable
{
    /// <summary>Gets the registered Dapr actor type name.</summary>
    public const string ActorTypeName = "EventStoreDeadLetterDrainActor";

    internal const string IndexStateName = "index";
    internal const string ReplayExhaustedPrefix = "replay-exhausted:";
    internal const string ReplayReminderName = "replay-drain";

    private readonly EventStoreOperationsOptions _options = (options?.Value ?? throw new ArgumentNullException(nameof(options))).ForActor(host.Id.GetId());
    private readonly IDeadLetterReplayTransport _replayTransport = replayTransport ?? throw new ArgumentNullException(nameof(replayTransport));
    private readonly EventStoreOperationsTelemetry _telemetry = telemetry ?? throw new ArgumentNullException(nameof(telemetry));

    /// <inheritdoc/>
    public Task<DeadLetterCaptureResult> CaptureAsync(DeadLetterCaptureRequest request)
        => _options.IsAdditionalSubscriber
            ? Task.FromResult(new DeadLetterCaptureResult(DeadLetterCaptureOutcome.Unretainable))
            : CaptureCoreAsync(request);

    private async Task<DeadLetterCaptureResult> CaptureCoreAsync(DeadLetterCaptureRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(request.Identity);
        ArgumentNullException.ThrowIfNull(request.Body);

        if (string.IsNullOrWhiteSpace(request.Identity.MessageId)
            || string.IsNullOrWhiteSpace(request.BodySha256)
            || string.IsNullOrWhiteSpace(request.Topic)
            || (_options.SubscriberDomain is not null && request.Topic != _options.TopicName)
            || !request.Identity.HasBoundedRetainedValues()
            || !DeadLetterSafeIdentity.IsValidValue(request.Topic)
            || request.Body.Length is < 1
            || request.Body.Length > _options.MaxBodyBytes
            || request.BodySha256.Length != 64
            || !string.Equals(
                request.BodySha256,
                Convert.ToHexStringLower(SHA256.HashData(request.Body)),
                StringComparison.Ordinal))
        {
            _telemetry.Capture(_options.TopicName, "unretainable");
            return new DeadLetterCaptureResult(DeadLetterCaptureOutcome.Unretainable);
        }

        string itemStateName = ItemStateName(request.Identity.MessageId);
        await StateManager.ClearCacheAsync().ConfigureAwait(false);
        ConditionalValue<DeadLetterRecord> existing = await StateManager
            .TryGetStateAsync<DeadLetterRecord>(itemStateName)
            .ConfigureAwait(false);
        if (existing.HasValue)
        {
            DeadLetterCaptureOutcome outcome = string.Equals(
                existing.Value.BodySha256,
                request.BodySha256,
                StringComparison.Ordinal)
                && ValidStoredBody(existing.Value)
                && existing.Value.Identity == request.Identity
                && existing.Value.Topic == request.Topic
                && existing.Value.DeliveryFingerprint == request.DeliveryFingerprint
                && (await ReadIndexAsync().ConfigureAwait(false)).MessageIds.Contains(request.Identity.MessageId, StringComparer.Ordinal)
                ? DeadLetterCaptureOutcome.Duplicate
                : DeadLetterCaptureOutcome.HashConflict;
            _telemetry.Capture(request.Topic, OutcomeCode(outcome));
            return new DeadLetterCaptureResult(outcome);
        }

        DeadLetterIndex index = await ReadIndexAsync().ConfigureAwait(false);
        var record = new DeadLetterRecord(
            request.Identity,
            request.Topic,
            request.Body,
            request.BodySha256,
            request.CapturedAtUtc,
            DeadLetterReplayState.Pending,
            0,
            request.Identity.IsReplayable ? null : "identity-unavailable")
        {
            DeliveryFingerprint = request.DeliveryFingerprint,
            DeliveryFailure = request.DeliveryFailure,
        };

        DeadLetterIndex updatedIndex = await BuildUpdatedIndexAsync(
            index,
            updatedRecords: null,
            appendedRecord: record).ConfigureAwait(false);
        await StateManager.SetStateAsync(itemStateName, record).ConfigureAwait(false);
        await StateManager
            .SetStateAsync(IndexStateName, updatedIndex)
            .ConfigureAwait(false);
        if (request.DeliveryFailure is not null)
        {
            _ = await StateManager.TryRemoveStateAsync(AttemptStateName(request.Identity.MessageId)).ConfigureAwait(false);
        }

        // Dapr actors commit all staged item and index changes atomically through the actor state store.
        // The capture endpoint cannot acknowledge until this save completes.
        await StateManager.SaveStateAsync().ConfigureAwait(false);
        await StateManager.ClearCacheAsync().ConfigureAwait(false);
        ConditionalValue<DeadLetterRecord> saved = await StateManager.TryGetStateAsync<DeadLetterRecord>(itemStateName).ConfigureAwait(false);
        DeadLetterIndex savedIndex = await ReadIndexAsync().ConfigureAwait(false);
        if (!saved.HasValue || !ValidStoredBody(saved.Value) || saved.Value.Identity != request.Identity || saved.Value.Topic != request.Topic
            || saved.Value.BodySha256 != request.BodySha256 || saved.Value.DeliveryFingerprint != request.DeliveryFingerprint
            || !MatchesEvidence(saved.Value.DeliveryFailure, request.DeliveryFailure)
            || !savedIndex.MessageIds.Contains(request.Identity.MessageId, StringComparer.Ordinal)
            || (savedIndex.Entries is not null
                && (!TryGetValidEntries(savedIndex, out IReadOnlyList<DeadLetterIndexEntry> savedEntries)
                    || !string.Equals(savedEntries[^1].MessageId, request.Identity.MessageId, StringComparison.Ordinal))))
        {
            throw new InvalidOperationException("Durable subscriber poison capture could not be confirmed.");
        }

        _telemetry.Capture(request.Topic, "captured");
        await ObserveBacklogAsync().ConfigureAwait(false);
        return new DeadLetterCaptureResult(DeadLetterCaptureOutcome.Captured);
    }

    /// <inheritdoc/>
    public async Task<EventStoreSubscriberPoisonOutcome> ObserveSubscriberDeliveryAsync(SubscriberDeliveryObservation observation)
    {
        ArgumentNullException.ThrowIfNull(observation);
        EventStoreSubscriberDelivery delivery = observation.Delivery;
        string? mismatch = delivery is null || !delivery.IsValid() ? "identity"
            : delivery.SubscriberAppId != _options.ReplayAppId ? "app"
            : delivery.PubSubName != _options.PubSubName ? "pubsub"
            : _options.SubscriberDomain is { } domain && delivery.Envelope.Domain != domain ? "domain"
            : delivery.TopicName != _options.LiveTopicName ? "topic"
            : delivery.SubscriptionRoute != "/" + _options.ReplayMethodName.TrimStart('/') ? "route"
            : observation.Failure is { } invalid && !Enum.IsDefined(invalid.Reason) ? "failure-reason"
            : observation.Failure is { } limited && limited.AttemptLimit != _options.MaximumDeliveryAttempts ? "attempt-limit"
            : observation.Failure is { } observed && observed.ObservationId == Guid.Empty ? "observation-id"
            : null;
        if (delivery is null || mismatch is not null)
        {
            _telemetry.SubscriberMismatch(_options.TopicName, mismatch ?? "identity");
            return EventStoreSubscriberPoisonOutcome.Conflict;
        }

        EventStoreDomainEventEnvelope envelope = delivery.Envelope;
        string fingerprint = delivery.Fingerprint();
        string itemName = ItemStateName(envelope.MessageId);
        await StateManager.ClearCacheAsync().ConfigureAwait(false);
        var retained = await StateManager.TryGetStateAsync<DeadLetterRecord>(itemName).ConfigureAwait(false);
        if (retained.HasValue)
        {
            if (ValidStoredBody(retained.Value) && retained.Value.DeliveryFingerprint == fingerprint
                && retained.Value.Identity.TenantId == envelope.TenantId && retained.Value.Identity.Domain == envelope.Domain
                && retained.Value.Topic == _options.TopicName
                && (await ReadIndexAsync().ConfigureAwait(false)).MessageIds.Contains(envelope.MessageId, StringComparer.Ordinal))
            {
                return EventStoreSubscriberPoisonOutcome.Retained;
            }

            _telemetry.SubscriberMismatch(_options.TopicName, "retained-scope");
            return EventStoreSubscriberPoisonOutcome.Conflict;
        }

        if (observation.Failure is not { } failure)
        {
            return EventStoreSubscriberPoisonOutcome.Retryable;
        }

        string attemptName = AttemptStateName(envelope.MessageId);
        var previous = await StateManager.TryGetStateAsync<SubscriberFailureEvidence>(attemptName).ConfigureAwait(false);
        if (previous.HasValue && previous.Value.Fingerprint != fingerprint)
        {
            _telemetry.SubscriberMismatch(_options.TopicName, "attempt-content");
            return EventStoreSubscriberPoisonOutcome.Conflict;
        }

        if (previous.HasValue && previous.Value.ObservationIds.Contains(failure.ObservationId))
        {
            return EventStoreSubscriberPoisonOutcome.Retryable;
        }

        DateTimeOffset now = observation.ObservedAtUtc;
        var evidence = new SubscriberFailureEvidence(fingerprint,
            previous.HasValue ? Math.Min(previous.Value.Attempts + 1, 1000) : 1,
            previous.HasValue ? previous.Value.FirstFailure : now,
            previous.HasValue && previous.Value.LastFailure > now ? previous.Value.LastFailure : now,
            failure.Reason, failure.Retryable)
        {
            ObservationIds = [.. previous.HasValue ? previous.Value.ObservationIds : [], failure.ObservationId],
        };
        if (failure.Retryable && evidence.Attempts < failure.AttemptLimit)
        {
            await StateManager.SetStateAsync(attemptName, evidence).ConfigureAwait(false);
            await StateManager.SaveStateAsync().ConfigureAwait(false);
            await StateManager.ClearCacheAsync().ConfigureAwait(false);
            var confirmed = await StateManager.TryGetStateAsync<SubscriberFailureEvidence>(attemptName).ConfigureAwait(false);
            if (!confirmed.HasValue || !MatchesEvidence(confirmed.Value, evidence))
            {
                throw new InvalidOperationException("Durable subscriber failure evidence could not be confirmed.");
            }

            return EventStoreSubscriberPoisonOutcome.Retryable;
        }

        var identity = new DeadLetterSafeIdentity(envelope.MessageId, envelope.TenantId, envelope.Domain,
            envelope.AggregateId, envelope.CorrelationId, envelope.EventTypeName)
        {
            CausationId = envelope.CausationId,
            SequenceNumber = envelope.SequenceNumber,
            OriginalTimestamp = envelope.Timestamp,
            OriginalTopic = delivery.TopicName,
        };
        byte[] body = JsonSerializer.SerializeToUtf8Bytes(new
        {
            specversion = "1.0",
            id = delivery.Id,
            source = delivery.Source,
            type = envelope.EventTypeName,
            topic = delivery.TopicName,
            pubsubname = delivery.PubSubName,
            data = envelope,
        }, JsonSerializerOptions.Web);
        var capture = await CaptureCoreAsync(new DeadLetterCaptureRequest(identity, _options.TopicName,
            body, Convert.ToHexStringLower(SHA256.HashData(body)), now)
        {
            DeliveryFingerprint = fingerprint,
            DeliveryFailure = evidence,
        }).ConfigureAwait(false);
        return capture.Outcome is DeadLetterCaptureOutcome.Captured or DeadLetterCaptureOutcome.Duplicate
            ? EventStoreSubscriberPoisonOutcome.Retained
            : EventStoreSubscriberPoisonOutcome.Conflict;
    }

    /// <inheritdoc/>
    public async Task<DeadLetterCountResult> CountAsync(DeadLetterCountRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (request.TenantId is not null && !DeadLetterSafeIdentity.IsValidValue(request.TenantId))
        {
            throw new ArgumentException("The tenant scope is invalid.", nameof(request));
        }

        await StateManager.ClearCacheAsync().ConfigureAwait(false);
        DeadLetterIndex index = await ReadIndexAsync().ConfigureAwait(false);
        int totalCount = 0;
        DateTimeOffset? oldestFailureAt = null;
        if (TryGetValidEntries(index, out IReadOnlyList<DeadLetterIndexEntry> entries))
        {
            foreach (DeadLetterIndexEntry entry in entries)
            {
                if (request.TenantId is not null && !TenantMatches(entry.TenantId, request.TenantId))
                {
                    continue;
                }

                if (!IsOpenState(entry.State))
                {
                    continue;
                }

                totalCount++;
                oldestFailureAt = oldestFailureAt is null || entry.FirstFailureAtUtc < oldestFailureAt
                    ? entry.FirstFailureAtUtc
                    : oldestFailureAt;
            }

            return new DeadLetterCountResult(totalCount) { OldestFailureAt = oldestFailureAt };
        }

        foreach (string messageId in index.MessageIds)
        {
            ConditionalValue<DeadLetterRecord> item = await StateManager
                .TryGetStateAsync<DeadLetterRecord>(ItemStateName(messageId))
                .ConfigureAwait(false);
            if (!item.HasValue || item.Value.Identity?.MessageId != messageId
                || !item.Value.Identity.HasBoundedRetainedValues())
            {
                throw new InvalidOperationException("The indexed subscriber poison evidence is unavailable.");
            }

            if (request.TenantId is not null && !TenantMatches(item.Value.Identity, request.TenantId))
            {
                continue;
            }

            if (!Enum.IsDefined(item.Value.State))
            {
                throw new InvalidOperationException("The indexed subscriber poison evidence is unavailable.");
            }

            if (!IsOpenState(item.Value.State))
            {
                continue;
            }

            totalCount++;
            DateTimeOffset failureAt = item.Value.DeliveryFailure?.FirstFailure ?? item.Value.CapturedAtUtc;
            oldestFailureAt = oldestFailureAt is null || failureAt < oldestFailureAt ? failureAt : oldestFailureAt;
        }

        return new DeadLetterCountResult(totalCount) { OldestFailureAt = oldestFailureAt };
    }

    /// <inheritdoc/>
    public async Task<DeadLetterListResult> ListAsync(DeadLetterListRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentOutOfRangeException.ThrowIfNegative(request.Offset);
        ArgumentOutOfRangeException.ThrowIfLessThan(request.Count, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(request.Count, _options.MaxListItems);
        if (request.TenantId is not null && !DeadLetterSafeIdentity.IsValidValue(request.TenantId))
        {
            throw new ArgumentException("The tenant scope is invalid.", nameof(request));
        }

        await StateManager.ClearCacheAsync().ConfigureAwait(false);
        DeadLetterIndex index = await ReadIndexAsync().ConfigureAwait(false);
        var page = new List<DeadLetterListItem>(request.Count);
        int totalCount = 0;
        DateTimeOffset? oldestFailureAt = null;
        int? nextOffset = null;
        if (TryGetValidEntries(index, out IReadOnlyList<DeadLetterIndexEntry> entries))
        {
            for (int rawIndex = 0; rawIndex < entries.Count; rawIndex++)
            {
                DeadLetterIndexEntry entry = entries[rawIndex];
                if (request.TenantId is not null && !TenantMatches(entry.TenantId, request.TenantId))
                {
                    continue;
                }

                if (!IsOpenState(entry.State))
                {
                    continue;
                }

                totalCount++;
                oldestFailureAt = oldestFailureAt is null || entry.FirstFailureAtUtc < oldestFailureAt
                    ? entry.FirstFailureAtUtc
                    : oldestFailureAt;
                if (rawIndex < request.Offset)
                {
                    continue;
                }

                if (page.Count < request.Count)
                {
                    ConditionalValue<DeadLetterRecord> item = await StateManager
                        .TryGetStateAsync<DeadLetterRecord>(ItemStateName(entry.MessageId))
                        .ConfigureAwait(false);
                    if (!item.HasValue || item.Value.Identity?.MessageId != entry.MessageId
                        || !item.Value.Identity.HasBoundedRetainedValues()
                        || !Enum.IsDefined(item.Value.State)
                        || !string.Equals(item.Value.Identity.TenantId, entry.TenantId, StringComparison.Ordinal)
                        || !IsOpenState(item.Value.State))
                    {
                        throw new InvalidOperationException("The indexed subscriber poison evidence is unavailable.");
                    }

                    page.Add(ToListItem(item.Value));
                    continue;
                }

                // The cursor points at the next entry that actually satisfies this request, not merely at the next
                // raw index. Handing back a cursor derived from index position alone yields an empty page whenever
                // every later entry is terminal or belongs to another tenant.
                nextOffset ??= rawIndex;
            }

            return new DeadLetterListResult(page, totalCount, nextOffset) { OldestFailureAt = oldestFailureAt };
        }

        for (int rawIndex = 0; rawIndex < index.MessageIds.Count; rawIndex++)
        {
            string messageId = index.MessageIds[rawIndex];
            ConditionalValue<DeadLetterRecord> item = await StateManager
                .TryGetStateAsync<DeadLetterRecord>(ItemStateName(messageId))
                .ConfigureAwait(false);
            if (!item.HasValue || item.Value.Identity?.MessageId != messageId
                || !item.Value.Identity.HasBoundedRetainedValues())
            {
                throw new InvalidOperationException("The indexed subscriber poison evidence is unavailable.");
            }

            if (request.TenantId is not null && !TenantMatches(item.Value.Identity, request.TenantId))
            {
                continue;
            }

            if (!Enum.IsDefined(item.Value.State))
            {
                throw new InvalidOperationException("The indexed subscriber poison evidence is unavailable.");
            }

            if (!IsOpenState(item.Value.State))
            {
                continue;
            }

            totalCount++;
            DateTimeOffset failureAt = item.Value.DeliveryFailure?.FirstFailure ?? item.Value.CapturedAtUtc;
            oldestFailureAt = oldestFailureAt is null || failureAt < oldestFailureAt ? failureAt : oldestFailureAt;
            if (rawIndex < request.Offset)
            {
                continue;
            }

            if (page.Count < request.Count)
            {
                page.Add(ToListItem(item.Value));
                continue;
            }

            // The cursor points at the next entry that actually satisfies this request, not merely at the next
            // raw index. Handing back a cursor derived from index position alone yields an empty page whenever
            // every later entry is terminal or belongs to another tenant.
            nextOffset ??= rawIndex;
        }

        return new DeadLetterListResult(page, totalCount, nextOffset) { OldestFailureAt = oldestFailureAt };
    }

    /// <inheritdoc/>
    public async Task<DeadLetterActorActionResult> RetryAsync(DeadLetterActionRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        string? operationId = ActionOperationId(request, "retry");
        if (operationId is not null && await ReadActionAsync(operationId).ConfigureAwait(false) is { } existing)
        {
            if (!existing.MessageIds.SequenceEqual(ActionMessageIds(request), StringComparer.Ordinal))
            {
                return new DeadLetterActorActionResult(false, "action-conflict");
            }

            if (existing.Result.State == "pending")
            {
                await ArmReplayReminderAsync().ConfigureAwait(false);
            }

            return existing.Result;
        }

        IReadOnlyList<DeadLetterRecord>? records = await LoadAuthorizedRecordsAsync(request, allowExhausted: true)
            .ConfigureAwait(false);
        if (records is null)
        {
            return HiddenNotFound();
        }

        if (records.Any(static record => !record.Identity.IsReplayable))
        {
            _telemetry.Action(_options.TopicName, "rejected", "identity-unavailable");
            return new DeadLetterActorActionResult(false, "invalid-operation");
        }

        if (operationId is not null && await HasPendingActionAsync(records).ConfigureAwait(false))
        {
            return new DeadLetterActorActionResult(false, "action-pending");
        }

        var updatedRecords = new Dictionary<string, DeadLetterRecord>(records.Count, StringComparer.Ordinal);
        foreach (DeadLetterRecord record in records)
        {
            // The attempt counter is reset here on purpose. It bounds one operator-requested replay campaign, not
            // the item's lifetime: an operator who has fixed the target is asking for a fresh budget, and carrying
            // the previous outage's attempts forward would exhaust the item on its first delivery and archive it
            // beyond recovery.
            DeadLetterRecord updated = record with
            {
                State = DeadLetterReplayState.ReplayRequested,
                ReplayAttempts = 0,
                LastReasonCode = null,
                ActionOperationId = operationId,
            };
            updatedRecords[record.Identity.MessageId] = updated;
            await StateManager
                .SetStateAsync(ItemStateName(record.Identity.MessageId), updated)
                .ConfigureAwait(false);
        }

        DeadLetterIndex index = await ReadIndexAsync().ConfigureAwait(false);
        DeadLetterIndex updatedIndex = await BuildUpdatedIndexAsync(index, updatedRecords).ConfigureAwait(false);
        await StateManager.SetStateAsync(IndexStateName, updatedIndex).ConfigureAwait(false);

        var accepted = new DeadLetterActorActionResult(true, "replay-requested") { OperationId = operationId, State = operationId is null ? null : "pending" };
        if (operationId is not null)
        {
            await StageActionAsync(request, "retry", accepted).ConfigureAwait(false);
        }

        // Persist operator intent before reminder registration or delivery. A crash after this save is recovered
        // by actor activation and may repeat delivery, which the subscriber marker store tolerates.
        await StateManager.SaveStateAsync().ConfigureAwait(false);
        if (operationId is not null)
        {
            accepted = (await RequireActionAsync(operationId).ConfigureAwait(false)).Result;
        }

        await ArmReplayReminderAsync().ConfigureAwait(false);
        if (operationId is null)
        {
            // Preserve the direct actor compatibility path used by existing development consumers.
            await DrainReplayRequestsAsync().ConfigureAwait(false);
        }
        else
        {
            await ObserveBacklogAsync().ConfigureAwait(false);
        }

        _telemetry.Action(_options.TopicName, "accepted", "replay-requested");
        return accepted;
    }

    /// <inheritdoc/>
    public Task<DeadLetterActorActionResult> SkipAsync(DeadLetterActionRequest request)
        => ArchiveCoreAsync(request, "operator-skip");

    /// <inheritdoc/>
    public Task<DeadLetterActorActionResult> ArchiveAsync(DeadLetterActionRequest request)
        => ArchiveCoreAsync(request, "operator-archive");

    /// <inheritdoc/>
    public async Task ReceiveReminderAsync(
        string reminderName,
        byte[] state,
        TimeSpan dueTime,
        TimeSpan period)
    {
        _ = state;
        _ = dueTime;
        _ = period;
        if (!string.Equals(reminderName, ReplayReminderName, StringComparison.Ordinal))
        {
            return;
        }

        await NormalizeReplayingAsync().ConfigureAwait(false);
        await DrainReplayRequestsAsync().ConfigureAwait(false);
    }

    /// <inheritdoc/>
    protected override async Task OnActivateAsync()
    {
        DeadLetterIndex index = await ReadIndexAsync().ConfigureAwait(false);
        bool recoveryNeeded = false;
        Dictionary<string, DeadLetterRecord>? updatedRecords = null;
        foreach (string messageId in OpenCandidateMessageIds(index))
        {
            ConditionalValue<DeadLetterRecord> item = await StateManager
                .TryGetStateAsync<DeadLetterRecord>(ItemStateName(messageId))
                .ConfigureAwait(false);
            if (item.HasValue && item.Value.State is DeadLetterReplayState.ReplayRequested or DeadLetterReplayState.Replaying)
            {
                recoveryNeeded = true;
                if (item.Value.State == DeadLetterReplayState.Replaying)
                {
                    DeadLetterRecord normalized = item.Value with
                    {
                        State = DeadLetterReplayState.ReplayRequested,
                        LastReasonCode = "restart-recovery",
                    };
                    updatedRecords ??= new Dictionary<string, DeadLetterRecord>(StringComparer.Ordinal);
                    updatedRecords[messageId] = normalized;
                    await StateManager
                        .SetStateAsync(ItemStateName(messageId), normalized)
                        .ConfigureAwait(false);
                }
            }
        }

        if (recoveryNeeded)
        {
            if (updatedRecords is not null)
            {
                DeadLetterIndex updatedIndex = await BuildUpdatedIndexAsync(index, updatedRecords).ConfigureAwait(false);
                await StateManager.SetStateAsync(IndexStateName, updatedIndex).ConfigureAwait(false);
            }

            await StateManager.SaveStateAsync().ConfigureAwait(false);
            await ArmReplayReminderAsync().ConfigureAwait(false);
        }

        await ObserveBacklogAsync().ConfigureAwait(false);
    }

    private static string AttemptStateName(string messageId) => "subscriber-attempt:" + Uri.EscapeDataString(messageId);

    internal static string ItemStateName(string messageId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(messageId);
        if (!DeadLetterSafeIdentity.IsValidValue(messageId))
        {
            throw new ArgumentOutOfRangeException(nameof(messageId));
        }

        return "item:" + Uri.EscapeDataString(messageId);
    }

    private async Task<DeadLetterActorActionResult> ArchiveCoreAsync(DeadLetterActionRequest request, string reasonCode)
    {
        ArgumentNullException.ThrowIfNull(request);
        string? operationId = ActionOperationId(request, reasonCode);
        if (operationId is not null && await ReadActionAsync(operationId).ConfigureAwait(false) is { } existing)
        {
            return existing.MessageIds.SequenceEqual(ActionMessageIds(request), StringComparer.Ordinal)
                ? existing.Result
                : new DeadLetterActorActionResult(false, "action-conflict");
        }

        IReadOnlyList<DeadLetterRecord>? records = await LoadAuthorizedRecordsAsync(request).ConfigureAwait(false);
        if (records is null)
        {
            return HiddenNotFound();
        }

        if (operationId is not null && await HasPendingActionAsync(records).ConfigureAwait(false))
        {
            return new DeadLetterActorActionResult(false, "action-pending");
        }

        var updatedRecords = new Dictionary<string, DeadLetterRecord>(records.Count, StringComparer.Ordinal);
        foreach (DeadLetterRecord record in records)
        {
            DeadLetterRecord updated = record with
            {
                State = DeadLetterReplayState.Archived,
                LastReasonCode = reasonCode,
                ActionOperationId = operationId,
            };
            updatedRecords[record.Identity.MessageId] = updated;
            await StateManager
                .SetStateAsync(ItemStateName(record.Identity.MessageId), updated)
                .ConfigureAwait(false);
        }

        DeadLetterIndex index = await ReadIndexAsync().ConfigureAwait(false);
        DeadLetterIndex updatedIndex = await BuildUpdatedIndexAsync(index, updatedRecords).ConfigureAwait(false);
        await StateManager.SetStateAsync(IndexStateName, updatedIndex).ConfigureAwait(false);

        var completed = new DeadLetterActorActionResult(true, reasonCode) { OperationId = operationId, State = operationId is null ? null : "completed" };
        if (operationId is not null)
        {
            await StageActionAsync(request, reasonCode, completed).ConfigureAwait(false);
        }

        await StateManager.SaveStateAsync().ConfigureAwait(false);
        if (operationId is not null)
        {
            completed = (await RequireActionAsync(operationId).ConfigureAwait(false)).Result;
        }
        _telemetry.Action(_options.TopicName, "archived", reasonCode);
        await ObserveBacklogAsync().ConfigureAwait(false);
        return completed;
    }

    private static string? ActionOperationId(DeadLetterActionRequest request, string operation)
    {
        if (request.RequestedBy is null)
        {
            return null;
        }

        return EventStorePayloadFingerprint.Compute(JsonSerializer.SerializeToUtf8Bytes(new
        {
            request.TenantId,
            Actor = request.RequestedBy,
            operation,
            Identity = request.ActionId,
            Messages = request.ActionId is null ? ActionMessageIds(request) : null,
        }));
    }

    private static IOrderedEnumerable<string> ActionMessageIds(DeadLetterActionRequest request)
        => request.MessageIds.Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal);

    private static string ActionStateName(string operationId) => "action:" + operationId;

    private async Task<bool> HasPendingActionAsync(IReadOnlyList<DeadLetterRecord> records)
    {
        foreach (DeadLetterRecord record in records)
        {
            if (record.State is DeadLetterReplayState.ReplayRequested or DeadLetterReplayState.Replaying
                || record.ActionOperationId is { } operationId
                    && (await RequireActionAsync(operationId).ConfigureAwait(false)).Result.State == "pending")
            {
                return true;
            }
        }

        return false;
    }

    private async Task<DeadLetterActionEvidence?> ReadActionAsync(string operationId)
    {
        await StateManager.ClearCacheAsync().ConfigureAwait(false);
        var evidence = await StateManager.TryGetStateAsync<DeadLetterActionEvidence>(ActionStateName(operationId)).ConfigureAwait(false);
        return evidence.HasValue ? evidence.Value : null;
    }

    private async Task<DeadLetterActionEvidence> RequireActionAsync(string operationId)
        => await ReadActionAsync(operationId).ConfigureAwait(false)
            ?? throw new InvalidOperationException("The subscriber recovery action could not be confirmed.");

    private Task StageActionAsync(DeadLetterActionRequest request, string operation, DeadLetterActorActionResult result)
        => StateManager.SetStateAsync(ActionStateName(result.OperationId!), new DeadLetterActionEvidence(
            result, request.TenantId, [.. ActionMessageIds(request)],
            request.RequestedBy!, operation));

    private async Task StageReplayActionOutcomeAsync(string? operationId)
    {
        if (operationId is null)
        {
            return;
        }

        var evidence = await StateManager.TryGetStateAsync<DeadLetterActionEvidence>(ActionStateName(operationId)).ConfigureAwait(false);
        if (!evidence.HasValue || evidence.Value.Result.State != "pending")
        {
            throw new InvalidOperationException("The subscriber replay action evidence is unavailable.");
        }

        bool failed = false;
        foreach (string messageId in evidence.Value.MessageIds)
        {
            var item = await StateManager.TryGetStateAsync<DeadLetterRecord>(ItemStateName(messageId)).ConfigureAwait(false);
            if (!item.HasValue || item.Value.ActionOperationId != operationId || item.Value.Identity.TenantId != evidence.Value.TenantId)
            {
                throw new InvalidOperationException("The subscriber replay item evidence is unavailable.");
            }

            if (item.Value.State is DeadLetterReplayState.ReplayRequested or DeadLetterReplayState.Replaying)
            {
                return;
            }

            failed |= item.Value.State != DeadLetterReplayState.Replayed;
        }

        DeadLetterActorActionResult result = evidence.Value.Result with
        {
            Success = !failed,
            State = failed ? "failed" : "completed",
            ReasonCode = failed ? "replay-failed" : "target-acknowledged",
        };
        await StateManager.SetStateAsync(ActionStateName(operationId), evidence.Value with { Result = result }).ConfigureAwait(false);
    }

    private async Task ArmReplayReminderAsync()
    {
        try
        {
            TimeSpan period = TimeSpan.FromSeconds(_options.ReplayReminderPeriodSeconds);
            _ = await RegisterReminderAsync(ReplayReminderName, null, TimeSpan.Zero, period).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // ReplayRequested is already durable. Activation will retry reminder registration; no payload or
            // identifier is logged here, and the bounded metric communicates the degraded recovery path.
            _telemetry.Action(_options.TopicName, "degraded", "reminder-registration");
            throw;
        }
    }

    private async Task DrainReplayRequestsAsync()
    {
        DeadLetterIndex index = await ReadIndexAsync().ConfigureAwait(false);
        IReadOnlyList<string> candidates = [.. OpenCandidateMessageIds(index)];
        foreach (string messageId in candidates)
        {
            ConditionalValue<DeadLetterRecord> item = await StateManager
                .TryGetStateAsync<DeadLetterRecord>(ItemStateName(messageId))
                .ConfigureAwait(false);
            if (!item.HasValue || item.Value.State != DeadLetterReplayState.ReplayRequested)
            {
                continue;
            }

            DeadLetterRecord replaying = item.Value with
            {
                State = DeadLetterReplayState.Replaying,
                ReplayAttempts = item.Value.ReplayAttempts == int.MaxValue
                    ? int.MaxValue
                    : item.Value.ReplayAttempts + 1,
                LastReasonCode = null,
            };
            index = await BuildUpdatedIndexAsync(
                index,
                new Dictionary<string, DeadLetterRecord>(StringComparer.Ordinal) { [messageId] = replaying })
                .ConfigureAwait(false);
            await StateManager.SetStateAsync(ItemStateName(messageId), replaying).ConfigureAwait(false);
            await StateManager.SetStateAsync(IndexStateName, index).ConfigureAwait(false);
            await StateManager.SaveStateAsync().ConfigureAwait(false);

            string? failure = null;
            try
            {
                if (!_options.IsAdditionalSubscriber)
                {
                    await _replayTransport.DeliverAsync(replaying.Body).ConfigureAwait(false);
                }
                else
                {
                    await _replayTransport.DeliverScopedAsync(_options.TopicName, replaying.Body).ConfigureAwait(false);
                }
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                failure = ReplayFailureReason(ex);
            }

            bool exhausted = failure is not null && replaying.ReplayAttempts >= _options.MaxReplayAttempts;
            string reason = failure ?? "target-acknowledged";
            DeadLetterRecord completed = replaying with
            {
                State = failure is null ? DeadLetterReplayState.Replayed
                    : exhausted ? DeadLetterReplayState.Archived : DeadLetterReplayState.ReplayRequested,
                LastReasonCode = exhausted ? ReplayExhaustedPrefix + reason : reason,
            };
            index = await BuildUpdatedIndexAsync(
                index,
                new Dictionary<string, DeadLetterRecord>(StringComparer.Ordinal) { [messageId] = completed })
                .ConfigureAwait(false);
            await StateManager.SetStateAsync(ItemStateName(messageId), completed).ConfigureAwait(false);
            await StateManager.SetStateAsync(IndexStateName, index).ConfigureAwait(false);
            await StageReplayActionOutcomeAsync(replaying.ActionOperationId).ConfigureAwait(false);
            await StateManager.SaveStateAsync().ConfigureAwait(false);
            _telemetry.Action(_options.TopicName, failure is null ? "replayed" : exhausted ? "exhausted" : "retryable", reason);
        }

        await ObserveBacklogAsync().ConfigureAwait(false);

        if (!await HasReplayRequestsAsync().ConfigureAwait(false))
        {
            try
            {
                await UnregisterReminderAsync(ReplayReminderName).ConfigureAwait(false);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                _telemetry.Action(_options.TopicName, "degraded", "reminder-unregistration");
            }
        }
    }

    private async Task<bool> HasReplayRequestsAsync()
    {
        DeadLetterIndex index = await ReadIndexAsync().ConfigureAwait(false);
        if (TryGetValidEntries(index, out IReadOnlyList<DeadLetterIndexEntry> entries))
        {
            return entries.Any(static entry => entry.State == DeadLetterReplayState.ReplayRequested);
        }

        foreach (string messageId in index.MessageIds)
        {
            ConditionalValue<DeadLetterRecord> item = await StateManager
                .TryGetStateAsync<DeadLetterRecord>(ItemStateName(messageId))
                .ConfigureAwait(false);
            if (item.HasValue && item.Value.State == DeadLetterReplayState.ReplayRequested)
            {
                return true;
            }
        }

        return false;
    }

    private async Task NormalizeReplayingAsync()
    {
        DeadLetterIndex index = await ReadIndexAsync().ConfigureAwait(false);
        Dictionary<string, DeadLetterRecord>? updatedRecords = null;
        foreach (string messageId in OpenCandidateMessageIds(index))
        {
            ConditionalValue<DeadLetterRecord> item = await StateManager
                .TryGetStateAsync<DeadLetterRecord>(ItemStateName(messageId))
                .ConfigureAwait(false);
            if (item.HasValue && item.Value.State == DeadLetterReplayState.Replaying)
            {
                DeadLetterRecord normalized = item.Value with
                {
                    State = DeadLetterReplayState.ReplayRequested,
                    LastReasonCode = "restart-recovery",
                };
                updatedRecords ??= new Dictionary<string, DeadLetterRecord>(StringComparer.Ordinal);
                updatedRecords[messageId] = normalized;
                await StateManager
                    .SetStateAsync(ItemStateName(messageId), normalized)
                    .ConfigureAwait(false);
            }
        }

        if (updatedRecords is not null)
        {
            DeadLetterIndex updatedIndex = await BuildUpdatedIndexAsync(index, updatedRecords).ConfigureAwait(false);
            await StateManager.SetStateAsync(IndexStateName, updatedIndex).ConfigureAwait(false);
            await StateManager.SaveStateAsync().ConfigureAwait(false);
        }
    }

    private async Task ObserveBacklogAsync()
    {
        DeadLetterIndex index = await ReadIndexAsync().ConfigureAwait(false);
        int count = 0;
        DateTimeOffset? oldest = null;
        if (TryGetValidEntries(index, out IReadOnlyList<DeadLetterIndexEntry> entries))
        {
            foreach (DeadLetterIndexEntry entry in entries)
            {
                if (!IsOpenState(entry.State))
                {
                    continue;
                }

                count++;
                oldest = oldest is null || entry.CapturedAtUtc < oldest.Value
                    ? entry.CapturedAtUtc
                    : oldest;
            }

            _telemetry.SetBacklog(_options.TopicName, count, oldest);
            return;
        }

        foreach (string messageId in index.MessageIds)
        {
            ConditionalValue<DeadLetterRecord> item = await StateManager
                .TryGetStateAsync<DeadLetterRecord>(ItemStateName(messageId))
                .ConfigureAwait(false);
            if (!item.HasValue || !IsOpenState(item.Value.State))
            {
                continue;
            }

            count++;
            oldest = oldest is null || item.Value.CapturedAtUtc < oldest.Value
                ? item.Value.CapturedAtUtc
                : oldest;
        }

        _telemetry.SetBacklog(_options.TopicName, count, oldest);
    }

    private DeadLetterActorActionResult HiddenNotFound()
    {
        _telemetry.Action(_options.TopicName, "rejected", "not-found");
        return new DeadLetterActorActionResult(false, "not-found");
    }

    private async Task<IReadOnlyList<DeadLetterRecord>?> LoadAuthorizedRecordsAsync(
        DeadLetterActionRequest request,
        bool allowExhausted = false)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(request.TenantId);
        ArgumentNullException.ThrowIfNull(request.MessageIds);
        if (!DeadLetterSafeIdentity.IsValidValue(request.TenantId)
            || request.MessageIds.Count == 0
            || request.MessageIds.Count > _options.MaxActionItems)
        {
            return null;
        }

        var records = new List<DeadLetterRecord>(request.MessageIds.Count);
        foreach (string messageId in request.MessageIds.Distinct(StringComparer.Ordinal))
        {
            if (!DeadLetterSafeIdentity.IsValidValue(messageId))
            {
                return null;
            }

            ConditionalValue<DeadLetterRecord> item = await StateManager
                .TryGetStateAsync<DeadLetterRecord>(ItemStateName(messageId))
                .ConfigureAwait(false);
            if (!item.HasValue
                || !(IsOpenState(item.Value.State) || (allowExhausted && IsReplayExhausted(item.Value)))
                || !TenantMatches(item.Value.Identity, request.TenantId))
            {
                return null;
            }

            records.Add(item.Value);
        }

        return records;
    }

    private async Task<DeadLetterIndex> ReadIndexAsync()
    {
        ConditionalValue<DeadLetterIndex> index = await StateManager
            .TryGetStateAsync<DeadLetterIndex>(IndexStateName)
            .ConfigureAwait(false);
        return index.HasValue ? index.Value : DeadLetterIndex.Empty;
    }

    private async Task<DeadLetterIndex> BuildUpdatedIndexAsync(
        DeadLetterIndex index,
        IReadOnlyDictionary<string, DeadLetterRecord>? updatedRecords,
        DeadLetterRecord? appendedRecord = null)
    {
        string[] messageIds = appendedRecord is null
            ? [.. index.MessageIds]
            : [.. index.MessageIds, appendedRecord.Identity.MessageId];

        if (TryGetValidEntries(index, out IReadOnlyList<DeadLetterIndexEntry> existingEntries))
        {
            var entries = new DeadLetterIndexEntry[messageIds.Length];
            for (int i = 0; i < existingEntries.Count; i++)
            {
                DeadLetterIndexEntry current = existingEntries[i];
                entries[i] = updatedRecords is not null && updatedRecords.TryGetValue(current.MessageId, out DeadLetterRecord? updated)
                    ? ToIndexEntry(updated)
                    : current;
            }

            if (appendedRecord is not null)
            {
                entries[^1] = ToIndexEntry(appendedRecord);
            }

            return new DeadLetterIndex(messageIds) { Entries = entries };
        }

        // Upgrade legacy persisted indexes on mutation when every existing item is readable and valid.
        // If any legacy item is missing or corrupted, preserve Entries = null so read paths stay fail-closed.
        var rebuilt = new DeadLetterIndexEntry[messageIds.Length];
        for (int i = 0; i < index.MessageIds.Count; i++)
        {
            string messageId = index.MessageIds[i];
            if (updatedRecords is not null && updatedRecords.TryGetValue(messageId, out DeadLetterRecord? updated))
            {
                rebuilt[i] = ToIndexEntry(updated);
                continue;
            }

            ConditionalValue<DeadLetterRecord> item = await StateManager
                .TryGetStateAsync<DeadLetterRecord>(ItemStateName(messageId))
                .ConfigureAwait(false);
            if (!item.HasValue
                || item.Value.Identity?.MessageId != messageId
                || !item.Value.Identity.HasBoundedRetainedValues()
                || !Enum.IsDefined(item.Value.State))
            {
                return new DeadLetterIndex(messageIds);
            }

            rebuilt[i] = ToIndexEntry(item.Value);
        }

        if (appendedRecord is not null)
        {
            rebuilt[^1] = ToIndexEntry(appendedRecord);
        }

        return new DeadLetterIndex(messageIds) { Entries = rebuilt };
    }

    private static IEnumerable<string> OpenCandidateMessageIds(DeadLetterIndex index)
    {
        if (TryGetValidEntries(index, out IReadOnlyList<DeadLetterIndexEntry> entries))
        {
            foreach (DeadLetterIndexEntry entry in entries)
            {
                if (IsOpenState(entry.State))
                {
                    yield return entry.MessageId;
                }
            }

            yield break;
        }

        foreach (string messageId in index.MessageIds)
        {
            yield return messageId;
        }
    }

    private static bool TryGetValidEntries(
        DeadLetterIndex index,
        out IReadOnlyList<DeadLetterIndexEntry> entries)
    {
        if (index.MessageIds.Count == 0)
        {
            entries = [];
            return true;
        }

        if (index.Entries is not { } candidate || candidate.Count != index.MessageIds.Count)
        {
            entries = [];
            return false;
        }

        for (int i = 0; i < candidate.Count; i++)
        {
            DeadLetterIndexEntry? entry = candidate[i];
            if (entry is null
                || !string.Equals(entry.MessageId, index.MessageIds[i], StringComparison.Ordinal)
                || !DeadLetterSafeIdentity.IsValidValue(entry.MessageId)
                || (entry.TenantId is not null && !DeadLetterSafeIdentity.IsValidValue(entry.TenantId))
                || !Enum.IsDefined(entry.State))
            {
                entries = [];
                return false;
            }
        }

        entries = candidate;
        return true;
    }

    private static DeadLetterIndexEntry ToIndexEntry(DeadLetterRecord record)
        => new(
            record.Identity.MessageId,
            record.Identity.TenantId,
            record.CapturedAtUtc,
            record.DeliveryFailure?.FirstFailure ?? record.CapturedAtUtc,
            record.State);

    private static bool TenantMatches(DeadLetterSafeIdentity identity, string tenantId)
        => TenantMatches(identity.TenantId, tenantId);

    private static bool TenantMatches(string? recordTenantId, string tenantId)
        => string.Equals(
            recordTenantId ?? DeadLetterSafeIdentity.UnidentifiedTenantId,
            tenantId,
            StringComparison.Ordinal);

    /// <summary>
    /// Identifies an item the drain archived because its replay budget ran out, as opposed to one an operator
    /// deliberately skipped or archived. Only the former may be re-opened by an explicit retry.
    /// </summary>
    private static bool IsReplayExhausted(DeadLetterRecord record)
        => record.State == DeadLetterReplayState.Archived
            && record.LastReasonCode is not null
            && record.LastReasonCode.StartsWith(ReplayExhaustedPrefix, StringComparison.Ordinal);

    private static bool IsOpenState(DeadLetterReplayState state)
        => state is DeadLetterReplayState.Pending
            or DeadLetterReplayState.ReplayRequested
            or DeadLetterReplayState.Replaying;

    private static DeadLetterListItem ToListItem(DeadLetterRecord record)
        => new(
            record.Identity,
            record.CapturedAtUtc,
            record.ReplayAttempts,
            record.State,
            record.LastReasonCode)
        {
            DeliveryFailure = record.DeliveryFailure,
        };

    private bool ValidStoredBody(DeadLetterRecord record)
        => record.Body is { Length: > 0 } && record.Body.Length <= _options.MaxBodyBytes
            && record.BodySha256 == Convert.ToHexStringLower(SHA256.HashData(record.Body));

    private static bool MatchesEvidence(SubscriberFailureEvidence? stored, SubscriberFailureEvidence? expected)
        => (stored is null && expected is null) || (stored is not null && expected is not null
            && stored.Fingerprint == expected.Fingerprint && stored.Attempts == expected.Attempts
            && stored.FirstFailure == expected.FirstFailure && stored.LastFailure == expected.LastFailure
            && stored.Reason == expected.Reason && stored.Retryable == expected.Retryable
            && stored.ObservationIds.SequenceEqual(expected.ObservationIds));

    private static string OutcomeCode(DeadLetterCaptureOutcome outcome)
        => outcome switch
        {
            DeadLetterCaptureOutcome.Captured => "captured",
            DeadLetterCaptureOutcome.Duplicate => "duplicate",
            DeadLetterCaptureOutcome.HashConflict => "hash-conflict",
            DeadLetterCaptureOutcome.Unretainable => "unretainable",
            _ => "unknown",
        };

    private static string ReplayFailureReason(Exception exception)
    {
        Exception current = exception;
        while (current.InnerException is not null)
        {
            current = current.InnerException;
        }

        return current switch
        {
            TimeoutException => "timeout",
            HttpRequestException { StatusCode: HttpStatusCode.BadRequest } => "target-invalid",
            HttpRequestException { StatusCode: HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden } => "target-forbidden",
            HttpRequestException { StatusCode: HttpStatusCode.NotFound } => "target-not-found",
            HttpRequestException => "target-unavailable",
            _ => "delivery-failed",
        };
    }
}
