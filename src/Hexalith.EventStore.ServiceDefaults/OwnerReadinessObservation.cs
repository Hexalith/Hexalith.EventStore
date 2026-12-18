using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace Hexalith.EventStore.ServiceDefaults;

/// <summary>Latest local ready probe outcome. Reading it never executes a dependency check.</summary>
public sealed class OwnerReadinessObservation(TimeProvider time)
{
    private long _healthyAt;

    /// <summary>Captures only status and observation time, never individual check details.</summary>
    public void Capture(HealthReport report)
    {
        ArgumentNullException.ThrowIfNull(report);
        Interlocked.Exchange(ref _healthyAt, report.Entries.Count > 0 && report.Status == HealthStatus.Healthy
            ? time.GetUtcNow().UtcTicks : 0L);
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
