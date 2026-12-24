using System.Runtime.CompilerServices;
using System.Text.Json.Serialization;

namespace Hexalith.EventStore.Server.Actors;

/// <summary>
/// Tracks unpublished events for drain recovery after publication failure.
/// Stored in actor state with key prefix "drain:" for automatic recovery
/// via DAPR actor reminders (Story 4.2).
/// </summary>
/// <param name="CorrelationId">The correlation ID of the failed command.</param>
/// <param name="StartSequence">First event sequence number in the unpublished range.</param>
/// <param name="EndSequence">Last event sequence number in the unpublished range.</param>
/// <param name="EventCount">Number of events in the range.</param>
/// <param name="CommandType">The command type that produced the events.</param>
/// <param name="IsRejection">Whether the events are rejection events.</param>
/// <param name="FailedAt">When the publication failure occurred.</param>
/// <param name="RetryCount">Number of drain retry attempts.</param>
/// <param name="LastFailureReason">Reason for the most recent drain failure.</param>
/// <param name="MessageId">The command message identifier, or <c>null</c> for a legacy correlation-keyed record.</param>
/// <param name="DeadLettered">
/// Story 4.4: whether the exhausted range has already been published to the dead-letter sink.
/// Persisted before the post-publish mutations so a fault between them cannot dead-letter the same
/// range twice. Trailing-optional so older persisted records still deserialize.
/// </param>
/// <param name="ReminderArmedAt">
/// Story 4.4: when publication recovery last confirmed a registered drain reminder for this record,
/// or <c>null</c> when no activation has confirmed one yet. Activation re-registers a reminder ONLY
/// while this is null: registering an already-armed reminder resets its due time, so a frequently
/// activated aggregate would postpone its own drain indefinitely. Trailing-optional so older
/// persisted records still deserialize.
/// </param>
/// <param name="CausationId">
/// Normalized command causation for this committed range. Publication recovery verifies persisted
/// envelopes against it. Null on records written before the field existed; those fall back to a
/// recoverable idempotency record. Trailing-optional so older persisted records still deserialize.
/// </param>
[method: JsonConstructor]
public record UnpublishedEventsRecord(
    string CorrelationId,
    long StartSequence,
    long EndSequence,
    int EventCount,
    string CommandType,
    bool IsRejection,
    DateTimeOffset FailedAt,
    int RetryCount,
    string? LastFailureReason,
    string? MessageId = null,
    bool DeadLettered = false,
    DateTimeOffset? ReminderArmedAt = null,
    string? CausationId = null) {
    /// <summary>Opaque status address suffix for a restricted execution. Omitted on ordinary commands.</summary>
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public string? StatusVersion { get; init; }

    /// <summary>Preserves the twelve-member constructor used by already compiled publication-recovery callers.</summary>
    [OverloadResolutionPriority(1)]
    public UnpublishedEventsRecord(
        string CorrelationId,
        long StartSequence,
        long EndSequence,
        int EventCount,
        string CommandType,
        bool IsRejection,
        DateTimeOffset FailedAt,
        int RetryCount,
        string? LastFailureReason,
        string? MessageId = null,
        bool DeadLettered = false,
        DateTimeOffset? ReminderArmedAt = null)
        : this(CorrelationId, StartSequence, EndSequence, EventCount, CommandType, IsRejection,
            FailedAt, RetryCount, LastFailureReason, MessageId, DeadLettered, ReminderArmedAt, CausationId: null) {
    }

    /// <summary>Preserves the twelve-member deconstructor used by already compiled publication-recovery callers.</summary>
    public void Deconstruct(
        out string CorrelationId,
        out long StartSequence,
        out long EndSequence,
        out int EventCount,
        out string CommandType,
        out bool IsRejection,
        out DateTimeOffset FailedAt,
        out int RetryCount,
        out string? LastFailureReason,
        out string? MessageId,
        out bool DeadLettered,
        out DateTimeOffset? ReminderArmedAt) {
        CorrelationId = this.CorrelationId;
        StartSequence = this.StartSequence;
        EndSequence = this.EndSequence;
        EventCount = this.EventCount;
        CommandType = this.CommandType;
        IsRejection = this.IsRejection;
        FailedAt = this.FailedAt;
        RetryCount = this.RetryCount;
        LastFailureReason = this.LastFailureReason;
        MessageId = this.MessageId;
        DeadLettered = this.DeadLettered;
        ReminderArmedAt = this.ReminderArmedAt;
    }

    /// <summary>Gets the rejection event type name when <see cref="IsRejection"/> is <c>true</c>, or <c>null</c> for non-rejection ranges and legacy records persisted before this property existed.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? RejectionEventType { get; init; }

    /// <summary>State key prefix for unpublished event records.</summary>
    public const string StateKeyPrefix = "drain:";

    /// <summary>Gets the actor state key for the command tracking identity.</summary>
    /// <param name="trackingId">The message ID for new records, or correlation ID for legacy records.</param>
    /// <returns>The state key in format "drain:{trackingId}".</returns>
    public static string GetStateKey(string trackingId) => $"{StateKeyPrefix}{trackingId}";

    /// <summary>Gets the DAPR actor reminder name for the command tracking identity.</summary>
    /// <param name="trackingId">The message ID for new records, or correlation ID for legacy records.</param>
    /// <returns>The reminder name in format "drain-unpublished-{trackingId}".</returns>
    public static string GetReminderName(string trackingId) => $"drain-unpublished-{trackingId}";

    /// <summary>
    /// Normalizes a persisted drain retry count, failing closed to <see cref="int.MaxValue"/>
    /// when the persisted value is negative.
    /// </summary>
    /// <param name="retryCount">The persisted retry count.</param>
    /// <returns><paramref name="retryCount"/> when non-negative; otherwise <see cref="int.MaxValue"/>.</returns>
    public static int NormalizeRetryCount(int retryCount)
        => retryCount < 0 ? int.MaxValue : retryCount;

    /// <summary>
    /// Determines whether this record has exhausted the bounded drain attempt budget.
    /// Negative persisted retry counts fail closed and are treated as exhausted.
    /// </summary>
    /// <param name="maxDrainAttempts">The configured maximum number of drain attempts.</param>
    /// <returns>
    /// <c>true</c> when <see cref="RetryCount"/> is negative or has reached or exceeded
    /// <paramref name="maxDrainAttempts"/>; otherwise <c>false</c>.
    /// </returns>
    public bool IsDrainBudgetExhausted(int maxDrainAttempts)
        => RetryCount < 0 || RetryCount >= maxDrainAttempts;

    /// <summary>
    /// Returns the bounded drain attempt count after executing the current drain attempt.
    /// Saturates at <see cref="int.MaxValue"/> instead of overflowing, and fails closed to
    /// <see cref="int.MaxValue"/> when the persisted <see cref="RetryCount"/> is negative.
    /// </summary>
    /// <returns>The saturated attempt count including the current drain attempt.</returns>
    public int GetNextAttemptCount()
        => RetryCount is < 0 or int.MaxValue
            ? int.MaxValue
            : RetryCount + 1;

    /// <summary>
    /// Returns a new record with a bounded, incremented retry count and updated failure reason.
    /// Saturates at <see cref="int.MaxValue"/> instead of overflowing, and fails closed to
    /// <see cref="int.MaxValue"/> when the persisted <see cref="RetryCount"/> is negative.
    /// </summary>
    /// <param name="failureReason">The reason for the latest failure.</param>
    /// <returns>A new record with the bounded next retry count and updated <see cref="LastFailureReason"/>.</returns>
    public UnpublishedEventsRecord IncrementRetry(string? failureReason) => this with
    {
        RetryCount = GetNextAttemptCount(),
        LastFailureReason = failureReason,
    };

    /// <summary>Returns a new record durably marked as already published to the dead-letter sink.</summary>
    /// <param name="failureReason">The stable reason code recorded with the dead-letter.</param>
    /// <returns>A new record with <see cref="DeadLettered"/> set.</returns>
    public UnpublishedEventsRecord MarkDeadLettered(string? failureReason) => this with {
        DeadLettered = true,
        LastFailureReason = failureReason,
    };

    /// <summary>Returns a new record stamped with the moment its drain reminder was confirmed.</summary>
    /// <param name="armedAt">When the reminder registration succeeded.</param>
    /// <returns>A new record with <see cref="ReminderArmedAt"/> set.</returns>
    public UnpublishedEventsRecord MarkReminderArmed(DateTimeOffset armedAt) => this with {
        ReminderArmedAt = armedAt,
    };

    /// <summary>Gets the identifier used to key idempotency and status for this record.</summary>
    /// <param name="trackingId">The drain tracking identifier the reminder fired with.</param>
    /// <returns>The record's message id when present, otherwise the tracking id.</returns>
    public string GetTrackingIdentity(string trackingId)
        => string.IsNullOrWhiteSpace(MessageId) ? trackingId : MessageId;
}
