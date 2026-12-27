using Microsoft.Extensions.Configuration;

namespace Hexalith.EventStore.Sample.BlazorUI.Services;

/// <summary>
/// Resolves the local DAPR HTTP sidecar endpoint for the sample Blazor UI host.
/// </summary>
public static class DaprHttpEndpointResolver
{
    /// <summary>
    /// Resolves the configured DAPR HTTP endpoint, falling back to the default local sidecar port.
    /// </summary>
    /// <param name="configuration">The application configuration.</param>
    /// <returns>The normalized DAPR HTTP origin URI.</returns>
    /// <exception cref="InvalidOperationException">
    /// Thrown when <c>DAPR_HTTP_ENDPOINT</c> or <c>DAPR_HTTP_PORT</c> is malformed.
    /// </exception>
    public static string Resolve(IConfiguration configuration)
        => Hexalith.EventStore.ServiceDefaults.DaprHttpOrigin.Resolve(configuration);
}
