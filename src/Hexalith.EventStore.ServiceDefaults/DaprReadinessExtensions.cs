using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace Hexalith.EventStore.ServiceDefaults;

/// <summary>Registers a bounded, read-only dependency check through the host's own Dapr sidecar.</summary>
public static class DaprReadinessExtensions
{
    private const string ClientName = "EventStore.Readiness";

    /// <summary>Checks outbound sidecar initialization or an explicit downstream readiness dependency.</summary>
    /// <param name="services">The host service collection.</param>
    /// <param name="target">The configured destination app ID, or null for a receiver without a downstream dependency.</param>
    /// <returns>The same service collection.</returns>
    public static IServiceCollection AddEventStoreDaprReadiness(this IServiceCollection services, string? target = null)
    {
        ArgumentNullException.ThrowIfNull(services);
        if (target is not null && (target is "" or "." or ".."
            || target.Any(static character => !char.IsAsciiLetterOrDigit(character) && character is not '-' and not '.' and not '_')))
        {
            throw new ArgumentOutOfRangeException(nameof(target));
        }

        // A probe is a single sample. Keep it independent of application retry and circuit policies.
        services.AddKeyedSingleton(ClientName, static (_, _) => new HttpClient(new SocketsHttpHandler
        {
            AllowAutoRedirect = false,
            UseCookies = false,
            UseProxy = false,
            PooledConnectionLifetime = TimeSpan.FromMinutes(2),
        }) { MaxResponseContentBufferSize = 16384 });
        services.AddHealthChecks().Add(new HealthCheckRegistration(
            target is null ? "dapr-sidecar" : "dapr-downstream",
            provider => new DaprReadinessCheck(provider.GetRequiredKeyedService<HttpClient>(ClientName),
                provider.GetRequiredService<IConfiguration>(), target),
            HealthStatus.Unhealthy, ["ready"], TimeSpan.FromSeconds(3)));
        return services;
    }
}
