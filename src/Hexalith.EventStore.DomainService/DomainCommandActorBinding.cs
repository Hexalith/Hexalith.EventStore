using System.Security.Claims;

using Hexalith.EventStore.Contracts.Commands;
using Hexalith.EventStore.Contracts.Identity;
using Hexalith.EventStore.ServiceDefaults.Authentication;

using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace Hexalith.EventStore.DomainService;

/// <summary>
/// Enforces authenticated actor and scope bindings on domain-service command requests before administrator membership
/// lookups or domain processing run.
/// </summary>
internal static class DomainCommandActorBinding
{
    /// <summary>
    /// Validates any signed actor, tenant, or domain bindings explicitly carried by <paramref name="principal"/>
    /// against <paramref name="request"/>.
    /// </summary>
    /// <param name="principal">The authenticated caller principal, or <see langword="null"/> when no HTTP principal exists.</param>
    /// <param name="request">The domain-service command request.</param>
    /// <param name="denialReason">The bounded denial reason code when validation fails; otherwise <see langword="null"/>.</param>
    /// <returns>
    /// <see langword="true"/> when every supplied signed binding is unambiguous and matches <paramref name="request"/>;
    /// otherwise <see langword="false"/>.
    /// </returns>
    internal static bool TryValidateSuppliedBindings(
        ClaimsPrincipal? principal,
        DomainServiceRequest request,
        out string? denialReason)
    {
        ArgumentNullException.ThrowIfNull(request);
        denialReason = null;
        if (principal is null)
        {
            return true;
        }

        CommandEnvelope? command = request.Command;

        if (!TryReadOptionalSingleBinding(
            principal,
            EventStoreWorkloadAuthenticationDefaults.ActorBindingClaimType,
            out string? boundActor,
            out denialReason))
        {
            return false;
        }

        if (boundActor is not null
            && (command is null
                || string.IsNullOrWhiteSpace(command.UserId)
                || !string.Equals(boundActor, command.UserId, StringComparison.Ordinal)))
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

        if (boundTenant is not null
            && (command is null || !MatchesTenant(boundTenant, command.TenantId)))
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

        if (boundDomain is not null
            && (command is null || !string.Equals(boundDomain, command.Domain, StringComparison.Ordinal)))
        {
            denialReason = WorkloadAuthenticationReasons.BindingMismatch;
            return false;
        }

        return true;
    }

    /// <summary>
    /// Verifies that <paramref name="request"/> carries an authenticated actor binding to
    /// <see cref="CommandEnvelope.UserId"/> before administrator membership verification may run.
    /// </summary>
    /// <param name="serviceProvider">The request service provider.</param>
    /// <param name="principal">The authenticated HTTP caller principal, if any.</param>
    /// <param name="request">The inbound command request.</param>
    /// <param name="verifiedCompleteSource">
    /// The complete command source already admitted for this request, or <see langword="null"/> when complete-source
    /// admission did not run or was optional.
    /// </param>
    /// <param name="denialReason">The bounded denial reason code when actor binding fails; otherwise <see langword="null"/>.</param>
    /// <returns>
    /// <see langword="true"/> when the request is cryptographically bound to the named actor (via verified complete
    /// command source or a signed <c>eventstore:bound-actor</c> claim on an authenticated workload principal) and any
    /// delegated-command metadata is consistent; otherwise <see langword="false"/>.
    /// </returns>
    internal static bool TryVerifyAdministratorActor(
        IServiceProvider serviceProvider,
        ClaimsPrincipal? principal,
        DomainServiceRequest request,
        CompleteCommandSource? verifiedCompleteSource,
        out string? denialReason)
    {
        ArgumentNullException.ThrowIfNull(serviceProvider);
        ArgumentNullException.ThrowIfNull(request);
        denialReason = null;

        CommandEnvelope? command = request.Command;
        if (command is null || string.IsNullOrWhiteSpace(command.UserId))
        {
            denialReason = WorkloadAuthenticationReasons.BindingMissing;
            return false;
        }

        if (!TryValidateDelegatedExtensions(command, out denialReason))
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

        if (!workloadIdentity.HasClaim(EventStoreWorkloadAuthenticationDefaults.OperationClaimType, EventStoreWorkloadOperations.DomainServiceProcess))
        {
            denialReason = WorkloadAuthenticationReasons.OperationNotGranted;
            return false;
        }

        if (!TryValidateSuppliedBindings(principal, request, out denialReason))
        {
            return false;
        }

        // Complete-source admission cryptographically signs the full DomainServiceRequest (including Command.UserId
        // and Extensions) under CommandSourceAuthorityBinding.
        if (verifiedCompleteSource is not null)
        {
            if (verifiedCompleteSource.Identity != command.AggregateIdentity
                || !workloadIdentity.HasClaim(static claim => string.Equals(claim.Type, CommandSourceAuthorityBinding.DigestClaim, StringComparison.Ordinal)))
            {
                denialReason = WorkloadAuthenticationReasons.BindingMismatch;
                return false;
            }

            return true;
        }

        if (request.CompleteSource is not null)
        {
            CompleteCommandSourceVerificationOptions? options = serviceProvider.GetService<CompleteCommandSourceVerificationOptions>();
            string? platformWorkloadId = options?.PlatformWorkloadId
                ?? serviceProvider.GetService<IConfiguration>()?["EventStore:CompleteCommandSource:PlatformWorkloadId"];
            if (!string.IsNullOrWhiteSpace(platformWorkloadId)
                && CommandSourceAuthorityBinding.Verify(request, principal, platformWorkloadId))
            {
                return true;
            }

            denialReason = WorkloadAuthenticationReasons.BindingMismatch;
            return false;
        }

        // Unenrolled domains must carry an explicit, unambiguous signed actor binding on the workload identity.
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

        if (!string.Equals(boundActor, command.UserId, StringComparison.Ordinal))
        {
            denialReason = WorkloadAuthenticationReasons.BindingMismatch;
            return false;
        }

        return true;
    }

    /// <summary>
    /// Records the bounded denial telemetry for a rejected command actor or scope binding.
    /// </summary>
    /// <param name="context">The denied HTTP context.</param>
    /// <param name="denialReason">The bounded denial reason code.</param>
    /// <param name="statusCode">The HTTP status code returned for the denial.</param>
    internal static void RecordDenial(HttpContext context, string denialReason, int statusCode)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentException.ThrowIfNullOrWhiteSpace(denialReason);
        ILogger logger = context.RequestServices?.GetService<ILoggerFactory>()
            ?.CreateLogger(typeof(DomainCommandActorBinding))
            ?? NullLogger.Instance;
        WorkloadAuthenticationTelemetry.RecordDenial(
            logger,
            context,
            EventStoreWorkloadAuthenticationDefaults.WorkloadScheme,
            denialReason,
            statusCode);
    }

    private static bool TryValidateDelegatedExtensions(CommandEnvelope command, out string? denialReason)
    {
        denialReason = null;
        if (command.Extensions is null || command.Extensions.Count == 0)
        {
            return true;
        }

        string? originValue = null;
        int originCount = 0;
        string? actorValue = null;
        int actorCount = 0;
        foreach (KeyValuePair<string, string> extension in command.Extensions)
        {
            if (string.Equals(extension.Key, EventStoreGatewayVerifiedOrigin.ExtensionKey, StringComparison.OrdinalIgnoreCase))
            {
                originCount++;
                originValue = extension.Value;
            }
            else if (string.Equals(extension.Key, EventStoreGatewayVerifiedOrigin.ActorExtensionKey, StringComparison.OrdinalIgnoreCase))
            {
                actorCount++;
                actorValue = extension.Value;
            }
        }

        if (originCount > 1 || actorCount > 1)
        {
            denialReason = WorkloadAuthenticationReasons.BindingAmbiguous;
            return false;
        }

        if (originCount == 1)
        {
            if (string.IsNullOrWhiteSpace(originValue))
            {
                denialReason = WorkloadAuthenticationReasons.BindingAmbiguous;
                return false;
            }

            // A workload-originated command may restore administrator context only when it carries an
            // authenticated delegated actor matching CommandEnvelope.UserId.
            if (actorCount == 0)
            {
                denialReason = WorkloadAuthenticationReasons.BindingMissing;
                return false;
            }

            if (string.IsNullOrWhiteSpace(actorValue))
            {
                denialReason = WorkloadAuthenticationReasons.BindingAmbiguous;
                return false;
            }

            if (!string.Equals(actorValue, command.UserId, StringComparison.Ordinal))
            {
                denialReason = WorkloadAuthenticationReasons.BindingMismatch;
                return false;
            }

            return true;
        }

        if (actorCount == 1)
        {
            denialReason = WorkloadAuthenticationReasons.BindingMismatch;
            return false;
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

    private static bool MatchesTenant(string boundTenant, string commandTenantId)
    {
        if (string.Equals(commandTenantId, TenantCanonicalizer.ReservedStorageTenant, StringComparison.Ordinal))
        {
            return string.Equals(boundTenant, TenantCanonicalizer.ReservedStorageTenant, StringComparison.Ordinal);
        }

        return TenantCanonicalizer.TryCanonicalize(commandTenantId, out string canonicalTenant)
            && string.Equals(boundTenant, canonicalTenant, StringComparison.Ordinal);
    }
}
