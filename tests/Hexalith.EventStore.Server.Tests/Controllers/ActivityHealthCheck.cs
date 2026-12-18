using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace Hexalith.EventStore.Server.Tests.Controllers;

/// <summary>Counts actual local readiness executions in the gateway test host.</summary>
internal sealed class ActivityHealthCheck(Func<bool> probe) : IHealthCheck
{
    /// <inheritdoc/>
    public Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken = default)
        => Task.FromResult(probe() ? HealthCheckResult.Healthy() : HealthCheckResult.Unhealthy());
}
