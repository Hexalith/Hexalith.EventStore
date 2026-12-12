using System.Security.Claims;

using Hexalith.EventStore.Contracts.Identity;
using Hexalith.EventStore.Contracts.Replay;
using Hexalith.EventStore.ServiceDefaults.Authentication;

using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace Hexalith.EventStore.DomainService;

/// <summary>
/// Enforces a workload assertion's signed tenant binding against the canonical request tenant on domain replay.
/// </summary>
internal static class DomainReplayTenantBinding
{
    /// <summary>
    /// Validates any signed tenant binding carried by <paramref name="principal"/> against the canonical tenant of
    /// <paramref name="request"/>.
    /// </summary>
    /// <param name="principal">The authenticated caller principal, or <see langword="null"/> when no HTTP principal exists.</param>
    /// <param name="request">The aggregate reconstruction request.</param>
    /// <param name="denialReason">The bounded denial reason code when authorization fails; otherwise <see langword="null"/>.</param>
    /// <returns>
    /// <see langword="true"/> when no tenant binding is present or the single signed tenant binding matches the
    /// canonical request tenant; otherwise <see langword="false"/>.
    /// </returns>
    internal static bool TryMatchTenant(
        ClaimsPrincipal? principal,
        AggregateReconstructionRequest request,
        out string? denialReason)
    {
        ArgumentNullException.ThrowIfNull(request);
        denialReason = null;
        if (principal is null)
        {
            return true;
        }

        Claim? boundTenantClaim = null;
        foreach (Claim claim in principal.FindAll(EventStoreWorkloadAuthenticationDefaults.TenantBindingClaimType))
        {
            if (boundTenantClaim is not null)
            {
                denialReason = WorkloadAuthenticationReasons.BindingAmbiguous;
                return false;
            }

            boundTenantClaim = claim;
        }

        if (boundTenantClaim is null)
        {
            return true;
        }

        if (string.IsNullOrWhiteSpace(boundTenantClaim.Value))
        {
            denialReason = WorkloadAuthenticationReasons.BindingAmbiguous;
            return false;
        }

        if (!TenantCanonicalizer.TryCanonicalize(request.TenantId, out string canonicalRequestTenant)
            || !string.Equals(boundTenantClaim.Value, canonicalRequestTenant, StringComparison.Ordinal))
        {
            denialReason = WorkloadAuthenticationReasons.BindingMismatch;
            return false;
        }

        return true;
    }

    /// <summary>
    /// Records the bounded denial telemetry for a rejected replay tenant binding.
    /// </summary>
    /// <param name="context">The denied HTTP context.</param>
    /// <param name="denialReason">The bounded denial reason code.</param>
    internal static void RecordDenial(HttpContext context, string denialReason)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentException.ThrowIfNullOrWhiteSpace(denialReason);
        ILogger logger = context.RequestServices?.GetService<ILoggerFactory>()
            ?.CreateLogger(typeof(DomainReplayTenantBinding))
            ?? NullLogger.Instance;
        WorkloadAuthenticationTelemetry.RecordDenial(
            logger,
            context,
            EventStoreWorkloadAuthenticationDefaults.WorkloadScheme,
            denialReason,
            StatusCodes.Status403Forbidden);
    }
}
