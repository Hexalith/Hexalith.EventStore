using Dapr.Client;

using Hexalith.EventStore.Admin.Server.Configuration;

using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Options;

namespace Hexalith.EventStore.Admin.Server.Host;

/// <summary>Checks only the configured operational store of the compatibility host.</summary>
internal sealed class AdminStoreReadinessCheck(DaprClient dapr, IOptions<AdminServerOptions> options) : IHealthCheck
{
    /// <inheritdoc />
    public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken = default)
    {
        try
        {
            _ = await dapr.GetStateAsync<string>(options.Value.StateStoreName, "__health_check__",
                cancellationToken: cancellationToken).ConfigureAwait(false);
            return HealthCheckResult.Healthy();
        }
        catch (Exception)
        {
            return HealthCheckResult.Unhealthy();
        }
    }
}
