using Hexalith.EventStore.Server.Actors;

using Shouldly;

namespace Hexalith.EventStore.Server.Tests.Actors;

/// <summary>
/// Verifies bounded, fail-closed retry count handling on <see cref="UnpublishedEventsRecord"/> (DW-276).
/// </summary>
public sealed class UnpublishedEventsRecordRetryBoundsTests
{
    private static UnpublishedEventsRecord CreateRecord(int retryCount)
        => new(
            CorrelationId: "corr-bounds",
            StartSequence: 1,
            EndSequence: 2,
            EventCount: 2,
            CommandType: "CreateOrder",
            IsRejection: false,
            FailedAt: DateTimeOffset.UnixEpoch,
            RetryCount: retryCount,
            LastFailureReason: "initial failure",
            MessageId: "msg-bounds",
            CausationId: "cause-bounds");

    /// <summary>Checks normal non-negative retry counts increment by one and record the new failure reason.</summary>
    [Theory]
    [InlineData(0, 1)]
    [InlineData(1, 2)]
    [InlineData(7, 8)]
    [InlineData(int.MaxValue - 1, int.MaxValue)]
    public void IncrementRetry_ValidRetryCount_IncrementsByOne(int initialCount, int expectedCount)
    {
        UnpublishedEventsRecord record = CreateRecord(initialCount);

        UnpublishedEventsRecord updated = record.IncrementRetry("pubsub unavailable");

        updated.RetryCount.ShouldBe(expectedCount);
        updated.LastFailureReason.ShouldBe("pubsub unavailable");
    }

    /// <summary>Checks retry counts already at <see cref="int.MaxValue"/> saturate instead of overflowing negative.</summary>
    [Fact]
    public void IncrementRetry_AtMaxValue_SaturatesAtMaxValue()
    {
        UnpublishedEventsRecord record = CreateRecord(int.MaxValue);

        UnpublishedEventsRecord updated = record.IncrementRetry("still failing");

        updated.RetryCount.ShouldBe(int.MaxValue);
        updated.LastFailureReason.ShouldBe("still failing");
    }

    /// <summary>Checks corrupted negative persisted retry counts fail closed to <see cref="int.MaxValue"/>.</summary>
    [Theory]
    [InlineData(-1)]
    [InlineData(-42)]
    [InlineData(int.MinValue)]
    public void IncrementRetry_NegativeRetryCount_FailsClosedToMaxValue(int corruptedCount)
    {
        UnpublishedEventsRecord record = CreateRecord(corruptedCount);

        UnpublishedEventsRecord updated = record.IncrementRetry("corrupted retry count");

        updated.RetryCount.ShouldBe(int.MaxValue);
        updated.LastFailureReason.ShouldBe("corrupted retry count");
    }

    /// <summary>Checks drain budget exhaustion fails closed for negative, saturated, and capped counts.</summary>
    [Theory]
    [InlineData(0, 8, false)]
    [InlineData(7, 8, false)]
    [InlineData(8, 8, true)]
    [InlineData(9, 8, true)]
    [InlineData(int.MaxValue, 8, true)]
    [InlineData(int.MaxValue, int.MaxValue, true)]
    [InlineData(int.MaxValue - 1, int.MaxValue, false)]
    [InlineData(-1, 8, true)]
    [InlineData(int.MinValue, 8, true)]
    [InlineData(-1, int.MaxValue, true)]
    [InlineData(0, 0, true)]
    [InlineData(0, -1, true)]
    public void IsDrainBudgetExhausted_EnforcesFailClosedBound(int retryCount, int maxDrainAttempts, bool expectedExhausted)
    {
        UnpublishedEventsRecord record = CreateRecord(retryCount);

        record.IsDrainBudgetExhausted(maxDrainAttempts).ShouldBe(expectedExhausted);
    }

    /// <summary>Checks retry count normalization preserves non-negative values and saturates corrupted negatives.</summary>
    [Theory]
    [InlineData(0, 0)]
    [InlineData(5, 5)]
    [InlineData(int.MaxValue, int.MaxValue)]
    [InlineData(-1, int.MaxValue)]
    [InlineData(int.MinValue, int.MaxValue)]
    public void NormalizeRetryCount_FailsClosedOnNegativeValues(int persistedCount, int expectedNormalized)
        => UnpublishedEventsRecord.NormalizeRetryCount(persistedCount).ShouldBe(expectedNormalized);

    /// <summary>Checks next drain attempt count includes the current attempt and saturates without overflow (DW-274).</summary>
    [Theory]
    [InlineData(0, 1)]
    [InlineData(1, 2)]
    [InlineData(2, 3)]
    [InlineData(int.MaxValue - 1, int.MaxValue)]
    [InlineData(int.MaxValue, int.MaxValue)]
    [InlineData(-1, int.MaxValue)]
    [InlineData(int.MinValue, int.MaxValue)]
    public void GetNextAttemptCount_IncludesCurrentAttemptAndSaturates(int retryCount, int expectedAttemptCount)
    {
        UnpublishedEventsRecord record = CreateRecord(retryCount);

        record.GetNextAttemptCount().ShouldBe(expectedAttemptCount);
    }
}
