
using Dapr.Client;

using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace Hexalith.EventStore.HealthChecks;
/// <summary>
/// Health check that verifies DAPR state store connectivity via a read-only sentinel key probe.
/// </summary>
public class DaprStateStoreHealthCheck(DaprClient daprClient, string storeName) : IHealthCheck {
    private readonly DaprClient _daprClient = daprClient
        ?? throw new ArgumentNullException(nameof(daprClient));
    private readonly string _storeName = storeName
        ?? throw new ArgumentNullException(nameof(storeName));
    private readonly string? _additionalStoreName;

    /// <summary>
    /// Initializes a new instance of the <see cref="DaprStateStoreHealthCheck"/> class that verifies
    /// two distinct DAPR state stores (for example operational and actor stores when split via options).
    /// </summary>
    /// <param name="daprClient">The DAPR client used to probe the stores.</param>
    /// <param name="storeName">The primary DAPR state-store component name.</param>
    /// <param name="additionalStoreName">The secondary DAPR state-store component name.</param>
    internal DaprStateStoreHealthCheck(DaprClient daprClient, string storeName, string additionalStoreName)
        : this(daprClient, storeName) {
        ArgumentException.ThrowIfNullOrWhiteSpace(additionalStoreName);
        _additionalStoreName = additionalStoreName;
    }

    /// <inheritdoc/>
    public async Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context,
        CancellationToken cancellationToken = default) {
        ArgumentNullException.ThrowIfNull(context);

        string activeStore = _storeName;
        try {
            // Read-only probe: sentinel key that should not exist. Null result = healthy.
            _ = await _daprClient.GetStateAsync<string>(_storeName, "__health_check__", cancellationToken: cancellationToken)
                .ConfigureAwait(false);

            if (_additionalStoreName is not null
                && !string.Equals(_additionalStoreName, _storeName, StringComparison.Ordinal)) {
                activeStore = _additionalStoreName;
                _ = await _daprClient.GetStateAsync<string>(_additionalStoreName, "__health_check__", cancellationToken: cancellationToken)
                    .ConfigureAwait(false);
            }

            return HealthCheckResult.Healthy($"Dapr state store '{_storeName}' is accessible.");
        }
        catch (Exception ex) {
            return new HealthCheckResult(
                context.Registration.FailureStatus,
                $"Dapr state store '{activeStore}' is not accessible: {ex.GetType().Name}",
                exception: ex);
        }
    }
}
