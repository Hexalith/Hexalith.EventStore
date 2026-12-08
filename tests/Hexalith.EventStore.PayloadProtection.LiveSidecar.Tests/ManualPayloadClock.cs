namespace Hexalith.EventStore.PayloadProtection.LiveSidecar.Tests;

/// <summary>Deterministic monotonic and UTC clock for live-sidecar drain and claim-window tests while preserving real operation-budget timers.</summary>
internal sealed class ManualPayloadClock(DateTimeOffset origin) : TimeProvider
{
    private long _ticks;

    /// <inheritdoc/>
    public override long TimestampFrequency => TimeSpan.TicksPerSecond;

    /// <inheritdoc/>
    public override long GetTimestamp() => Interlocked.Read(ref _ticks);

    /// <inheritdoc/>
    public override DateTimeOffset GetUtcNow() => origin.AddTicks(GetTimestamp());

    /// <summary>Advances both monotonic and UTC clocks without wall-clock sleeping.</summary>
    internal void Advance(TimeSpan elapsed) => Interlocked.Add(ref _ticks, elapsed.Ticks);

    /// <summary>Creates a drain delay callback that records each requested wait and advances the clock by the full requested duration.</summary>
    internal Func<TimeSpan, CancellationToken, ValueTask> CreateDrainDelay(List<TimeSpan> recordedWaits) => (duration, cancellationToken) =>
    {
        cancellationToken.ThrowIfCancellationRequested();
        recordedWaits.Add(duration);
        Advance(duration);
        return ValueTask.CompletedTask;
    };
}
