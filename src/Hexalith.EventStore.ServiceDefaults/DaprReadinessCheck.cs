using System.Net;
using System.Text.Json;

using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace Hexalith.EventStore.ServiceDefaults;

/// <summary>Refuses redirects, unexpected responses and unavailable or malformed dependencies.</summary>
internal sealed class DaprReadinessCheck(HttpClient client, IConfiguration configuration, string? target) : IHealthCheck
{
    /// <inheritdoc />
    public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken = default)
    {
        try
        {
            string endpoint = DaprHttpOrigin.Resolve(configuration);
            string path = target is null ? "/v1.0/healthz/outbound" : $"/v1.0/invoke/{target}/method/ready";
            using var request = new HttpRequestMessage(HttpMethod.Get, new Uri(new Uri(endpoint), path));
            if (configuration["DAPR_API_TOKEN"] is { } token && !string.IsNullOrWhiteSpace(token))
            {
                request.Headers.Add("dapr-api-token", token);
            }
            using var response = await client.SendAsync(request, cancellationToken).ConfigureAwait(false);
            if (target is null)
            {
                return response.StatusCode == HttpStatusCode.NoContent
                    ? HealthCheckResult.Healthy() : HealthCheckResult.Unhealthy();
            }
            if (response.StatusCode != HttpStatusCode.OK)
            {
                return HealthCheckResult.Unhealthy();
            }

            string body = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
            string? mediaType = response.Content.Headers.ContentType?.MediaType;
            if (string.Equals(mediaType, "application/json", StringComparison.OrdinalIgnoreCase))
            {
                using var document = JsonDocument.Parse(body, new JsonDocumentOptions { AllowDuplicateProperties = false });
                if (!document.RootElement.TryGetProperty("results", out var results)
                    || !results.EnumerateObject().Any()
                    || !document.RootElement.TryGetProperty("status", out var status))
                {
                    return HealthCheckResult.Unhealthy();
                }
                bool degraded = false;
                foreach (var result in results.EnumerateObject())
                {
                    if (!result.Value.TryGetProperty("status", out var state)
                        || state.GetString() is not ("Healthy" or "Degraded"))
                    {
                        return HealthCheckResult.Unhealthy();
                    }
                    degraded |= state.GetString() == "Degraded";
                }
                body = status.GetString() ?? string.Empty;
                if (body != (degraded ? "Degraded" : "Healthy"))
                {
                    return HealthCheckResult.Unhealthy();
                }
            }
            else if (!string.Equals(mediaType, "text/plain", StringComparison.OrdinalIgnoreCase))
            {
                return HealthCheckResult.Unhealthy();
            }

            return body switch
            {
                "Healthy" => HealthCheckResult.Healthy(),
                "Degraded" => HealthCheckResult.Degraded(),
                _ => HealthCheckResult.Unhealthy(),
            };
        }
        catch (Exception)
        {
            // Provider details, including transport errors, never enter the report or framework logs.
            return HealthCheckResult.Unhealthy();
        }
    }
}
