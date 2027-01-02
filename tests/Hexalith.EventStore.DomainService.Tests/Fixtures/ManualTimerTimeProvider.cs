namespace Hexalith.EventStore.DomainService.Tests.Fixtures;

/// <summary>A deterministic test <see cref="TimeProvider"/> that fires scheduled <see cref="ITimer"/> callbacks when <see cref="Advance"/> crosses their due instant.</summary>
internal sealed class ManualTimerTimeProvider(DateTimeOffset start) : TimeProvider
{
    private readonly Lock _gate = new();
    private readonly List<ScheduledTimer> _timers = [];

    /// <summary>Gets or sets the current UTC instant.</summary>
    public DateTimeOffset Now { get; set; } = start;

    /// <inheritdoc/>
    public override DateTimeOffset GetUtcNow() => Now;

    /// <summary>Advances the clock and fires any timers whose due instant has been reached.</summary>
    /// <param name="delta">The elapsed time delta.</param>
    public void Advance(TimeSpan delta)
    {
        List<ScheduledTimer>? due = null;
        lock (_gate)
        {
            Now += delta;
            for (int i = _timers.Count - 1; i >= 0; i--)
            {
                ScheduledTimer timer = _timers[i];
                if (timer.DueAt <= Now)
                {
                    _timers.RemoveAt(i);
                    due ??= [];
                    due.Add(timer);
                }
            }
        }

        if (due is not null)
        {
            foreach (ScheduledTimer timer in due)
            {
                timer.Fire();
            }
        }
    }

    /// <inheritdoc/>
    public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
    {
        ArgumentNullException.ThrowIfNull(callback);
        var timer = new ScheduledTimer(this, callback, state);
        if (dueTime != Timeout.InfiniteTimeSpan)
        {
            _ = timer.Change(dueTime, period);
        }

        return timer;
    }

    private void Schedule(ScheduledTimer timer, TimeSpan dueTime)
    {
        bool fireNow;
        lock (_gate)
        {
            _ = _timers.Remove(timer);
            if (dueTime == Timeout.InfiniteTimeSpan)
            {
                return;
            }

            if (dueTime <= TimeSpan.Zero)
            {
                fireNow = true;
            }
            else
            {
                timer.DueAt = Now + dueTime;
                _timers.Add(timer);
                fireNow = false;
            }
        }

        if (fireNow)
        {
            timer.Fire();
        }
    }

    private void Remove(ScheduledTimer timer)
    {
        lock (_gate)
        {
            _ = _timers.Remove(timer);
        }
    }

    private sealed class ScheduledTimer(ManualTimerTimeProvider owner, TimerCallback callback, object? state) : ITimer
    {
        private bool _disposed;

        public DateTimeOffset DueAt { get; set; }

        public bool Change(TimeSpan dueTime, TimeSpan period)
        {
            if (_disposed)
            {
                return false;
            }

            owner.Schedule(this, dueTime);
            return true;
        }

        public void Fire()
        {
            if (!_disposed)
            {
                callback(state);
            }
        }

        public void Dispose()
        {
            _disposed = true;
            owner.Remove(this);
        }

        public ValueTask DisposeAsync()
        {
            Dispose();
            return ValueTask.CompletedTask;
        }
    }
}
