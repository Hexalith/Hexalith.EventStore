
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
    /// Registers all DAPR infrastructure health checks for the EventStore gateway.
    /// </summary>
    public static IHealthChecksBuilder AddEventStoreDaprHealthChecks(
        this IHealthChecksBuilder builder,
        string stateStoreName = "statestore",
        string pubSubName = "pubsub",
        string configStoreName = "configstore")
        => builder.AddEventStoreDaprHealthChecks(stateStoreName, pubSubName, configStoreName, null);

    /// <summary>Checks both state stores when actors and operational state use distinct components.</summary>
    public static IHealthChecksBuilder AddEventStoreDaprHealthChecks(
        this IHealthChecksBuilder builder,
        string stateStoreName,
        string pubSubName,
        string configStoreName,
        string? actorStoreName) {
        ArgumentNullException.ThrowIfNull(builder);

        string normalizedStateStoreName = NormalizeStoreName(stateStoreName, "statestore");
        string normalizedPubSubName = NormalizeStoreName(pubSubName, "pubsub");
        string normalizedConfigStoreName = NormalizeStoreName(configStoreName, "configstore");
        string? normalizedActorStoreName = actorStoreName is null
            ? null
            : NormalizeStoreName(actorStoreName, "statestore");

        // The placement probe reads the local sidecar's raw /v1.0/metadata over HTTP — the typed
        // DaprClient metadata does not expose actorRuntime.hostReady/placement. Keep it independent
        // of application retry, redirect, and circuit-breaker defaults.
        _ = builder.Services.AddKeyedSingleton(
            DaprActorPlacementProbe.HttpClientKey,
            static (_, _) => DaprActorPlacementProbe.CreateHttpClient());
        _ = builder.Services.AddSingleton<IDaprActorPlacementProbe>(static sp => new DaprActorPlacementProbe(
            sp.GetRequiredKeyedService<HttpClient>(DaprActorPlacementProbe.HttpClientKey),
            sp.GetRequiredService<IConfiguration>()));

        var healthCheckTimeout = TimeSpan.FromSeconds(3);
        bool separateActorStoreRegistered = normalizedActorStoreName is not null
            && !string.Equals(normalizedActorStoreName, normalizedStateStoreName, StringComparison.Ordinal);
        if (separateActorStoreRegistered) {
            _ = builder.Add(new HealthCheckRegistration(
                "dapr-actor-store",
                sp => new DaprStateStoreHealthCheck(sp.GetRequiredService<DaprClient>(), normalizedActorStoreName!),
                HealthStatus.Unhealthy, ["ready"], healthCheckTimeout));
        }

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
                    string effectiveStateStoreName = normalizedStateStoreName;
                    if (string.Equals(normalizedStateStoreName, "statestore", StringComparison.Ordinal)) {
                        string? configuredStateStoreName = sp.GetService<IOptions<CommandStatusOptions>>()?.Value.StateStoreName;
                        if (!string.IsNullOrWhiteSpace(configuredStateStoreName)) {
                            effectiveStateStoreName = configuredStateStoreName.Trim();
                        }
                    }

                    DaprClient daprClient = sp.GetRequiredService<DaprClient>();
                    return !separateActorStoreRegistered
                        && normalizedActorStoreName is not null
                        && !string.Equals(normalizedActorStoreName, effectiveStateStoreName, StringComparison.Ordinal)
                        ? new DaprStateStoreHealthCheck(daprClient, effectiveStateStoreName, normalizedActorStoreName)
                        : new DaprStateStoreHealthCheck(daprClient, effectiveStateStoreName);
                },
                failureStatus: HealthStatus.Unhealthy,
                tags: ["ready"],
                timeout: healthCheckTimeout))
            .Add(new HealthCheckRegistration(
                "dapr-pubsub",
                sp => new DaprPubSubHealthCheck(
                    sp.GetRequiredService<DaprClient>(), normalizedPubSubName),
                failureStatus: HealthStatus.Degraded,
                tags: ["diagnostic"],
                timeout: healthCheckTimeout))
            .Add(new HealthCheckRegistration(
                "dapr-configstore",
                sp => new DaprConfigStoreHealthCheck(
                    sp.GetRequiredService<DaprClient>(), normalizedConfigStoreName),
                failureStatus: HealthStatus.Degraded,
                tags: ["diagnostic"],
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

    private static string NormalizeStoreName(string? configured, string fallback)
        => string.IsNullOrWhiteSpace(configured) ? fallback : configured.Trim();
}
