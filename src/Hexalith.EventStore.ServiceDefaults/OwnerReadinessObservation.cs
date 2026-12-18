using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace Hexalith.EventStore.ServiceDefaults;

/// <summary>Latest local ready probe outcome. Reading it never executes a dependency check.</summary>
public sealed class OwnerReadinessObservation(TimeProvider time)
{
    private readonly Lock _gate = new();
    private long _sequence;
    private long _published;
    private long _healthyAt;

    /// <summary>Captures only status and observation time, never individual check details.</summary>
    public void Capture(HealthReport report)
    {
        ArgumentNullException.ThrowIfNull(report);
        long sequence = Interlocked.Increment(ref _sequence);
        long healthyAt = report.Entries.Count > 0 && report.Status == HealthStatus.Healthy
            ? time.GetUtcNow().UtcTicks : 0L;
        // Concurrent /ready writers can finish out of order, including during clock sampling.
        lock (_gate)
        {
            if (sequence > _published)
            {
                _published = sequence;
                Interlocked.Exchange(ref _healthyAt, healthyAt);
            }
        }
    }

    /// <summary>Allows up to three ten-second probe intervals before failing closed.</summary>
    public bool IsReady
    {
        get
        {
            long observed = Interlocked.Read(ref _healthyAt);
            long age = time.GetUtcNow().UtcTicks - observed;
            return observed != 0 && age >= 0 && age <= TimeSpan.FromSeconds(30).Ticks;
        }
    }
}
