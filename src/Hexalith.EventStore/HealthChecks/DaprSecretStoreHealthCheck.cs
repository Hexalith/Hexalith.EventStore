using Hexalith.EventStore.Client.Secrets;
using Hexalith.EventStore.Contracts.Secrets;
using Hexalith.EventStore.Server.Commands;
using Hexalith.EventStore.Server.Configuration;
using Hexalith.EventStore.ServiceDefaults.Authentication;

using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Options;

namespace Hexalith.EventStore.HealthChecks;

/// <summary>
/// Readiness health check verifying all declared runtime-required OpenBao secrets through
/// <see cref="IApplicationSecretProvider"/> without disclosing secret values, token material, or provider details.
/// </summary>
public sealed class DaprSecretStoreHealthCheck : IHealthCheck
{
    private readonly IApplicationSecretProvider? _secretProvider;
    private readonly IOptions<DaprOpenBaoSecretProviderOptions>? _providerOptions;
    private readonly IOptions<IdempotencyAdmissionOptions>? _idempotencyOptions;
    private readonly IOptionsMonitor<WorkloadAssertionIssuerOptions>? _workloadIssuerOptions;

    /// <summary>
    /// Initializes a new instance of the <see cref="DaprSecretStoreHealthCheck"/> class.
    /// </summary>
    /// <param name="secretProvider">Optional EventStore-owned DAPR secret provider.</param>
    /// <param name="providerOptions">Optional secret provider options declaring required runtime secrets.</param>
    /// <param name="idempotencyOptions">Optional idempotency admission options.</param>
    /// <param name="workloadIssuerOptions">Optional OIDC workload issuer options.</param>
    public DaprSecretStoreHealthCheck(
        IApplicationSecretProvider? secretProvider = null,
        IOptions<DaprOpenBaoSecretProviderOptions>? providerOptions = null,
        IOptions<IdempotencyAdmissionOptions>? idempotencyOptions = null,
        IOptionsMonitor<WorkloadAssertionIssuerOptions>? workloadIssuerOptions = null)
    {
        _secretProvider = secretProvider;
        _providerOptions = providerOptions;
        _idempotencyOptions = idempotencyOptions;
        _workloadIssuerOptions = workloadIssuerOptions;
    }

    /// <inheritdoc/>
    public async Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context,
        CancellationToken cancellationToken = default)
    {
        List<SecretMapDescriptor> descriptors = CollectRequiredDescriptors();
        if (descriptors.Count == 0)
        {
            return HealthCheckResult.Healthy("No runtime-required OpenBao secrets are declared for this host.");
        }

        if (_secretProvider is null)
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
                snapshot = await _secretProvider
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

        if (_providerOptions?.Value.RequiredSecrets is { Count: > 0 } configured)
        {
            foreach (SecretMapDescriptor descriptor in configured)
            {
                if (seen.Add(descriptor.LogicalName))
                {
                    descriptors.Add(descriptor);
                }
            }
        }

        IdempotencyAdmissionOptions? admission = _idempotencyOptions?.Value;
        if (admission is { Enabled: true, DigestKeySource: IdempotencyDigestKeySource.DaprSecret }
            && !string.IsNullOrWhiteSpace(admission.DigestKeySecretName)
            && seen.Add(admission.DigestKeySecretName))
        {
            descriptors.Add(DaprSecretIdempotencyDigestKeyProvider.BuildDescriptor(admission));
        }

        WorkloadAssertionIssuerOptions? issuer = _workloadIssuerOptions?.CurrentValue;
        if (issuer is not null && issuer.HasDaprSecretCredentials()
            && seen.Add(issuer.ClientSecretName!))
        {
            descriptors.Add(JwtWorkloadAssertionIssuer.BuildClientSecretDescriptor(issuer));
        }

        return descriptors;
    }
}
