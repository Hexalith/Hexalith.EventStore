using System.Security.Claims;

using Hexalith.EventStore.Contracts.Identity;
using Hexalith.EventStore.Contracts.Queries;
using Hexalith.EventStore.ServiceDefaults.Authentication;

using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace Hexalith.EventStore.DomainService;

/// <summary>
/// Enforces authenticated actor and scope bindings on domain-service query requests before administrator membership
/// lookups or query dispatch run.
/// </summary>
internal static class DomainQueryActorBinding
{
    /// <summary>
    /// Validates any signed actor, tenant, or domain bindings explicitly carried by <paramref name="principal"/>
    /// against <paramref name="query"/>.
    /// </summary>
    /// <param name="principal">The authenticated caller principal, or <see langword="null"/> when no HTTP principal exists.</param>
    /// <param name="query">The domain-service query envelope.</param>
    /// <param name="denialReason">The bounded denial reason code when validation fails; otherwise <see langword="null"/>.</param>
    /// <returns>
    /// <see langword="true"/> when every supplied signed binding is unambiguous and matches <paramref name="query"/>;
    /// otherwise <see langword="false"/>.
    /// </returns>
    internal static bool TryValidateSuppliedBindings(
        ClaimsPrincipal? principal,
        QueryEnvelope query,
        out string? denialReason)
    {
        ArgumentNullException.ThrowIfNull(query);
        denialReason = null;
        if (principal is null)
        {
            return true;
        }

        if (!TryReadOptionalSingleBinding(
            principal,
            EventStoreWorkloadAuthenticationDefaults.ActorBindingClaimType,
            out string? boundActor,
            out denialReason))
        {
            return false;
        }

        if (boundActor is not null
            && (string.IsNullOrWhiteSpace(query.UserId)
                || !string.Equals(boundActor, query.UserId, StringComparison.Ordinal)
                || (query.OriginalActorId is not null
                    && !string.Equals(boundActor, query.OriginalActorId, StringComparison.Ordinal))))
        {
            denialReason = WorkloadAuthenticationReasons.BindingMismatch;
            return false;
        }

        if (!TryReadOptionalSingleBinding(
            principal,
            EventStoreWorkloadAuthenticationDefaults.TenantBindingClaimType,
            out string? boundTenant,
            out denialReason))
        {
            return false;
        }

        if (boundTenant is not null && !MatchesTenant(boundTenant, query.TenantId))
        {
            denialReason = WorkloadAuthenticationReasons.BindingMismatch;
            return false;
        }

        if (!TryReadOptionalSingleBinding(
            principal,
            EventStoreWorkloadAuthenticationDefaults.DomainBindingClaimType,
            out string? boundDomain,
            out denialReason))
        {
            return false;
        }

        if (boundDomain is not null && !string.Equals(boundDomain, query.Domain, StringComparison.Ordinal))
        {
            denialReason = WorkloadAuthenticationReasons.BindingMismatch;
            return false;
        }

        return true;
    }

    /// <summary>
    /// Verifies that <paramref name="query"/> carries an authenticated actor binding to
    /// <see cref="QueryEnvelope.UserId"/> before administrator membership verification may run.
    /// </summary>
    /// <param name="serviceProvider">The request service provider.</param>
    /// <param name="principal">The authenticated HTTP caller principal, if any.</param>
    /// <param name="query">The inbound query envelope.</param>
    /// <param name="denialReason">The bounded denial reason code when actor binding fails; otherwise <see langword="null"/>.</param>
    /// <returns>
    /// <see langword="true"/> when the request is cryptographically bound to the named actor (via verified
    /// <see cref="QueryCallerAuthorityBinding"/> or a signed <c>eventstore:bound-actor</c> claim on an authenticated
    /// workload principal) and any delegation metadata is consistent; otherwise <see langword="false"/>.
    /// </returns>
    internal static bool TryVerifyAdministratorActor(
        IServiceProvider serviceProvider,
        ClaimsPrincipal? principal,
        QueryEnvelope query,
        out string? denialReason)
    {
        ArgumentNullException.ThrowIfNull(serviceProvider);
        ArgumentNullException.ThrowIfNull(query);
        denialReason = null;

        if (string.IsNullOrWhiteSpace(query.UserId))
        {
            denialReason = WorkloadAuthenticationReasons.BindingMissing;
            return false;
        }

        if (!TryValidateActorConsistency(query, out denialReason))
        {
            return false;
        }

        if (principal is null)
        {
            denialReason = WorkloadAuthenticationReasons.CallerMissing;
            return false;
        }

        ClaimsIdentity[] workloadIdentities = [.. principal.Identities.Where(static identity =>
            identity.IsAuthenticated
            && string.Equals(identity.AuthenticationType, EventStoreWorkloadAuthenticationDefaults.WorkloadScheme, StringComparison.Ordinal))];
        if (workloadIdentities.Length != 1)
        {
            denialReason = WorkloadAuthenticationReasons.CallerMissing;
            return false;
        }

        ClaimsIdentity workloadIdentity = workloadIdentities[0];
        if (!HasSingleNonEmptyClaim(
            workloadIdentity,
            EventStoreWorkloadAuthenticationDefaults.WorkloadClaimType,
            WorkloadAuthenticationReasons.CallerMissing,
            WorkloadAuthenticationReasons.CallerMissing,
            WorkloadAuthenticationReasons.CallerAmbiguous,
            out _,
            out denialReason))
        {
            return false;
        }

        if (!workloadIdentity.HasClaim(EventStoreWorkloadAuthenticationDefaults.OperationClaimType, EventStoreWorkloadOperations.DomainServiceQuery))
        {
            denialReason = WorkloadAuthenticationReasons.OperationNotGranted;
            return false;
        }

        if (!TryValidateSuppliedBindings(principal, query, out denialReason))
        {
            return false;
        }

        bool hasAuthorityBinding = query.CallerAuthority is not null
            || principal.HasClaim(static claim => string.Equals(claim.Type, QueryCallerAuthorityBinding.DigestClaim, StringComparison.Ordinal));
        if (hasAuthorityBinding)
        {
            string gateway = serviceProvider.GetService<IConfiguration>()?["Authentication:QueryAuthority:GatewayWorkloadId"] ?? "eventstore";
            if (QueryCallerAuthorityBinding.Verify(query, principal, gateway))
            {
                return true;
            }

            denialReason = WorkloadAuthenticationReasons.BindingMismatch;
            return false;
        }

        // Legacy queries without QueryCallerAuthorityBinding must carry an explicit, unambiguous signed actor
        // binding on the authenticated workload identity before any administrator verifier is invoked.
        if (!HasSingleNonEmptyClaim(
            workloadIdentity,
            EventStoreWorkloadAuthenticationDefaults.ActorBindingClaimType,
            WorkloadAuthenticationReasons.BindingMissing,
            WorkloadAuthenticationReasons.BindingAmbiguous,
            WorkloadAuthenticationReasons.BindingAmbiguous,
            out string? boundActor,
            out denialReason))
        {
            return false;
        }

        if (!string.Equals(boundActor, query.UserId, StringComparison.Ordinal))
        {
            denialReason = WorkloadAuthenticationReasons.BindingMismatch;
            return false;
        }

        return true;
    }

    /// <summary>
    /// Records the bounded denial telemetry for a rejected query actor or scope binding.
    /// </summary>
    /// <param name="context">The denied HTTP context.</param>
    /// <param name="denialReason">The bounded denial reason code.</param>
    /// <param name="statusCode">The HTTP status code returned for the denial.</param>
    internal static void RecordDenial(HttpContext context, string denialReason, int statusCode)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentException.ThrowIfNullOrWhiteSpace(denialReason);
        ILogger logger = context.RequestServices?.GetService<ILoggerFactory>()
            ?.CreateLogger(typeof(DomainQueryActorBinding))
            ?? NullLogger.Instance;
        WorkloadAuthenticationTelemetry.RecordDenial(
            logger,
            context,
            EventStoreWorkloadAuthenticationDefaults.WorkloadScheme,
            denialReason,
            statusCode);
    }

    private static bool TryValidateActorConsistency(QueryEnvelope query, out string? denialReason)
    {
        denialReason = null;
        if (query.OriginalActorId is not null)
        {
            if (string.IsNullOrWhiteSpace(query.OriginalActorId))
            {
                denialReason = WorkloadAuthenticationReasons.BindingAmbiguous;
                return false;
            }

            if (!string.Equals(query.OriginalActorId, query.UserId, StringComparison.Ordinal))
            {
                denialReason = WorkloadAuthenticationReasons.BindingMismatch;
                return false;
            }
        }
        else if (query.IsDelegated)
        {
            denialReason = WorkloadAuthenticationReasons.BindingMissing;
            return false;
        }

        if (query.DelegationId is not null)
        {
            if (string.IsNullOrWhiteSpace(query.DelegationId))
            {
                denialReason = WorkloadAuthenticationReasons.BindingAmbiguous;
                return false;
            }

            if (!query.IsDelegated)
            {
                denialReason = WorkloadAuthenticationReasons.BindingMismatch;
                return false;
            }
        }

        return true;
    }

    private static bool TryReadOptionalSingleBinding(
        ClaimsPrincipal principal,
        string claimType,
        out string? value,
        out string? denialReason)
    {
        value = null;
        denialReason = null;
        Claim? single = null;
        foreach (Claim claim in principal.FindAll(claimType))
        {
            if (single is not null)
            {
                denialReason = WorkloadAuthenticationReasons.BindingAmbiguous;
                return false;
            }

            single = claim;
        }

        if (single is null)
        {
            return true;
        }

        if (string.IsNullOrWhiteSpace(single.Value))
        {
            denialReason = WorkloadAuthenticationReasons.BindingAmbiguous;
            return false;
        }

        value = single.Value;
        return true;
    }

    private static bool HasSingleNonEmptyClaim(
        ClaimsIdentity identity,
        string claimType,
        string missingReason,
        string blankReason,
        string ambiguousReason,
        out string? value,
        out string? denialReason)
    {
        value = null;
        denialReason = null;
        Claim? single = null;
        foreach (Claim claim in identity.FindAll(claimType))
        {
            if (single is not null)
            {
                denialReason = ambiguousReason;
                return false;
            }

            single = claim;
        }

        if (single is null)
        {
            denialReason = missingReason;
            return false;
        }

        if (string.IsNullOrWhiteSpace(single.Value))
        {
            denialReason = blankReason;
            return false;
        }

        value = single.Value;
        return true;
    }

    private static bool MatchesTenant(string boundTenant, string queryTenantId)
    {
        if (string.Equals(queryTenantId, TenantCanonicalizer.ReservedStorageTenant, StringComparison.Ordinal))
        {
            return string.Equals(boundTenant, TenantCanonicalizer.ReservedStorageTenant, StringComparison.Ordinal);
        }

        return TenantCanonicalizer.TryCanonicalize(queryTenantId, out string canonicalTenant)
            && string.Equals(boundTenant, canonicalTenant, StringComparison.Ordinal);
    }
}
