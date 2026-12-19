using Hexalith.EventStore.Client.Secrets;
using Hexalith.EventStore.Contracts.Secrets;
using Hexalith.EventStore.ServiceDefaults.Authentication;

using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Options;

namespace Hexalith.EventStore.DomainService;

/// <summary>
/// Readiness health check verifying runtime-required OpenBao secrets declared for a domain service host
/// through <see cref="IApplicationSecretProvider"/> without disclosing secret values.
/// </summary>
/// <param name="secretProvider">Optional EventStore-owned DAPR secret provider.</param>
/// <param name="providerOptions">Optional secret provider options declaring required runtime secrets.</param>
/// <param name="workloadIssuerOptions">Optional OIDC workload issuer options.</param>
internal sealed class DomainServiceDaprSecretStoreHealthCheck(
    IApplicationSecretProvider? secretProvider = null,
    IOptions<DaprOpenBaoSecretProviderOptions>? providerOptions = null,
    IOptionsMonitor<WorkloadAssertionIssuerOptions>? workloadIssuerOptions = null) : IHealthCheck
{
    /// <summary>Gets the canonical readiness health check name for OpenBao secret-store validation.</summary>
    internal const string HealthCheckName = "dapr-secretstore";

    /// <inheritdoc/>
    public async Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context,
        CancellationToken cancellationToken = default)
    {
        List<SecretMapDescriptor> descriptors = CollectRequiredDescriptors();
        if (descriptors.Count == 0)
        {
            return HealthCheckResult.Healthy("No runtime-required OpenBao secrets are declared for this domain service.");
        }

        if (secretProvider is null)
        {
            return HealthCheckResult.Unhealthy(
                "Runtime-required OpenBao secrets are declared but no IApplicationSecretProvider is registered.",
                data: new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["requiredSecretCount"] = descriptors.Count,
                    ["failureCategory"] = "provider-unregistered",
                });
        }

        var diagnostics = new Dictionary<string, object>(StringComparer.Ordinal);
        bool allReady = true;
        foreach (SecretMapDescriptor descriptor in descriptors)
        {
            SecretReadinessSnapshot snapshot;
            try
            {
                snapshot = await secretProvider
                    .ValidateReadinessAsync(descriptor, cancellationToken)
                    .ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (SecretRetrievalException ex)
            {
                snapshot = new SecretReadinessSnapshot(
                    descriptor.LogicalName,
                    IsReady: false,
                    AcknowledgedGeneration: null,
                    LastSuccessfulRefreshUtc: null,
                    CacheExpiresAtUtc: null,
                    FailureCategory: ex.FailureCategory);
            }
            catch (Exception)
            {
                snapshot = new SecretReadinessSnapshot(
                    descriptor.LogicalName,
                    IsReady: false,
                    AcknowledgedGeneration: null,
                    LastSuccessfulRefreshUtc: null,
                    CacheExpiresAtUtc: null,
                    FailureCategory: "store-unavailable");
            }

            diagnostics[$"secret:{snapshot.LogicalName}:ready"] = snapshot.IsReady;
            if (snapshot.AcknowledgedGeneration is not null)
            {
                diagnostics[$"secret:{snapshot.LogicalName}:generation"] = snapshot.AcknowledgedGeneration;
            }

            if (snapshot.FailureCategory is not null)
            {
                diagnostics[$"secret:{snapshot.LogicalName}:failureCategory"] = snapshot.FailureCategory;
            }

            if (!snapshot.IsReady)
            {
                allReady = false;
            }
        }

        return allReady
            ? HealthCheckResult.Healthy("All declared OpenBao runtime secrets are validated and ready.", diagnostics)
            : HealthCheckResult.Unhealthy("One or more required OpenBao runtime secrets failed readiness validation.", data: diagnostics);
    }

    private List<SecretMapDescriptor> CollectRequiredDescriptors()
    {
        var descriptors = new List<SecretMapDescriptor>();
        var seen = new HashSet<string>(StringComparer.Ordinal);

        if (providerOptions?.Value.RequiredSecrets is { Count: > 0 } configured)
        {
            foreach (SecretMapDescriptor descriptor in configured)
            {
                if (seen.Add(descriptor.LogicalName))
                {
                    descriptors.Add(descriptor);
                }
            }
        }

        WorkloadAssertionIssuerOptions? issuer = workloadIssuerOptions?.CurrentValue;
        if (issuer is not null && issuer.HasDaprSecretCredentials()
            && seen.Add(issuer.ClientSecretName!))
        {
            descriptors.Add(JwtWorkloadAssertionIssuer.BuildClientSecretDescriptor(issuer));
        }

        return descriptors;
    }
}
