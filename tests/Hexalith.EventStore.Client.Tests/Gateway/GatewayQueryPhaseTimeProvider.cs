using Hexalith.EventStore.Client.Tests.Streams;

namespace Hexalith.EventStore.Client.Tests.Gateway;

/// <summary>Simulates crossing the query deadline after a checkpoint reads elapsed time.</summary>
internal sealed class GatewayQueryPhaseTimeProvider : TimeProvider
{
    private readonly AuthoritativeReadTimeProvider _clock = new();
    private long _advanceAfterNextTimestamp;

    internal void AdvanceAfterNextTimestamp(TimeSpan elapsed)
        => Interlocked.Exchange(ref _advanceAfterNextTimestamp, elapsed.Ticks);

    public override long TimestampFrequency => _clock.TimestampFrequency;

    public override long GetTimestamp()
    {
        long timestamp = _clock.GetTimestamp();
        long advance = Interlocked.Exchange(ref _advanceAfterNextTimestamp, 0);
        if (advance != 0)
        {
            _clock.Advance(TimeSpan.FromTicks(advance), fireTimers: false);
        }

        return timestamp;
    }

    public override DateTimeOffset GetUtcNow() => _clock.GetUtcNow();

    public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
        => _clock.CreateTimer(callback, state, dueTime, period);
}
