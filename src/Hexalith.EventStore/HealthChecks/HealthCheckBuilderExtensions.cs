
using Dapr.Client;

using Hexalith.EventStore.Client.Secrets;
using Hexalith.EventStore.Contracts.Secrets;
using Hexalith.EventStore.Server.Commands;
using Hexalith.EventStore.Server.Configuration;
using Hexalith.EventStore.ServiceDefaults.Authentication;

using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Options;

namespace Hexalith.EventStore.HealthChecks;
/// <summary>
/// Extension methods for registering DAPR health checks.
/// </summary>
public static class HealthCheckBuilderExtensions {
    /// <summary>Gets the registration name of the Dapr app-channel token readiness check.</summary>
    public const string AppChannelTokenHealthCheckName = "dapr-app-channel-token";

    /// <summary>Gets the registration name of the Dapr OpenBao secret-store readiness check.</summary>
    public const string SecretStoreHealthCheckName = "dapr-secretstore";

    /// <summary>
    /// Registers all DAPR infrastructure health checks for the EventStore EventStore.
    /// </summary>
    public static IHealthChecksBuilder AddEventStoreDaprHealthChecks(
        this IHealthChecksBuilder builder,
        string stateStoreName = "statestore",
        string pubSubName = "pubsub",
        string configStoreName = "configstore") {
        ArgumentNullException.ThrowIfNull(builder);

        // The placement probe reads the local sidecar's raw /v1.0/metadata over HTTP — the typed
        // DaprClient metadata does not expose actorRuntime.hostReady/placement. Endpoint is resolved
        // from the sidecar-injected DAPR_HTTP_ENDPOINT/DAPR_HTTP_PORT env vars inside the probe.
        _ = builder.Services.AddHttpClient<IDaprActorPlacementProbe, DaprActorPlacementProbe>();

        var healthCheckTimeout = TimeSpan.FromSeconds(3);
        _ = builder
            .AddCheck<DaprSidecarHealthCheck>(
                "dapr-sidecar",
                failureStatus: HealthStatus.Unhealthy,
                tags: ["ready"],
                timeout: healthCheckTimeout)
            .Add(new HealthCheckRegistration(
                "dapr-actor-placement",
                sp => new DaprActorPlacementHealthCheck(
                    sp.GetRequiredService<IDaprActorPlacementProbe>()),
                failureStatus: HealthStatus.Unhealthy,
                tags: ["ready"],
                timeout: healthCheckTimeout))
            .Add(new HealthCheckRegistration(
                "dapr-statestore",
                sp => {
                    string effectiveStateStoreName = stateStoreName;
                    if (string.Equals(stateStoreName, "statestore", StringComparison.Ordinal)) {
                        string? configuredStateStoreName = sp.GetService<IOptions<CommandStatusOptions>>()?.Value.StateStoreName;
                        if (!string.IsNullOrWhiteSpace(configuredStateStoreName)) {
                            effectiveStateStoreName = configuredStateStoreName;
                        }
                    }

                    return new DaprStateStoreHealthCheck(
                        sp.GetRequiredService<DaprClient>(), effectiveStateStoreName);
                },
                failureStatus: HealthStatus.Unhealthy,
                tags: ["ready"],
                timeout: healthCheckTimeout))
            .Add(new HealthCheckRegistration(
                "dapr-pubsub",
                sp => new DaprPubSubHealthCheck(
                    sp.GetRequiredService<DaprClient>(), pubSubName),
                failureStatus: HealthStatus.Degraded,
                tags: ["ready"],
                timeout: healthCheckTimeout))
            .Add(new HealthCheckRegistration(
                "dapr-configstore",
                sp => new DaprConfigStoreHealthCheck(
                    sp.GetRequiredService<DaprClient>(), configStoreName),
                failureStatus: HealthStatus.Degraded,
                tags: ["ready"],
                timeout: healthCheckTimeout))
            .Add(new HealthCheckRegistration(
                SecretStoreHealthCheckName,
                sp => new DaprSecretStoreHealthCheck(
                    sp.GetService<IApplicationSecretProvider>(),
                    sp.GetService<IOptions<DaprOpenBaoSecretProviderOptions>>(),
                    sp.GetService<IOptions<IdempotencyAdmissionOptions>>(),
                    sp.GetService<IOptionsMonitor<WorkloadAssertionIssuerOptions>>()),
                failureStatus: HealthStatus.Unhealthy,
                tags: ["ready"],
                timeout: healthCheckTimeout));

        return builder;
    }

    /// <summary>
    /// Registers the readiness check that fails when allow-listed internal callers exist outside
    /// Development without the Dapr app-channel token.
    /// </summary>
    public static IHealthChecksBuilder AddEventStoreAppChannelTokenHealthCheck(this IHealthChecksBuilder builder) {
        ArgumentNullException.ThrowIfNull(builder);
        return builder.AddCheck<DaprAppChannelTokenHealthCheck>(
            AppChannelTokenHealthCheckName,
            failureStatus: HealthStatus.Unhealthy,
            tags: ["ready"]);
    }
}
