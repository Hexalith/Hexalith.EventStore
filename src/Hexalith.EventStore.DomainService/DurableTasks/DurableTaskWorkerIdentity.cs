using System.Security.Claims;

using Hexalith.EventStore.ServiceDefaults.Authentication;

namespace Hexalith.EventStore.DomainService.DurableTasks;

/// <summary>Identifies an authenticated worker instance bound to a Durable Task lease during acquisition.</summary>
/// <remarks>A client-supplied lease owner string never establishes worker identity. Construct this value only from an authenticated worker principal or host-verified worker credential.</remarks>
public sealed record DurableTaskWorkerIdentity
{
    private const int MaxWorkerIdLength = 256;

    private DurableTaskWorkerIdentity(string workerId) => WorkerId = workerId;

    /// <summary>Gets the canonical, bounded authenticated worker identifier.</summary>
    public string WorkerId { get; }

    /// <summary>Creates a verified worker identity from an already-authenticated worker identifier.</summary>
    /// <param name="workerId">The canonical authenticated worker identifier (non-empty, trimmed, at most 256 characters).</param>
    /// <returns>The validated worker identity.</returns>
    /// <exception cref="ArgumentException"><paramref name="workerId"/> is null, whitespace, untrimmed, or exceeds 256 characters.</exception>
    public static DurableTaskWorkerIdentity CreateVerified(string workerId)
    {
        ValidateWorkerId(workerId, nameof(workerId));
        return new DurableTaskWorkerIdentity(workerId);
    }

    /// <summary>Derives an authenticated worker identity from a verified workload <see cref="ClaimsPrincipal"/>.</summary>
    /// <param name="principal">The authenticated worker principal.</param>
    /// <param name="instanceClaimType">Optional claim type carrying a unique worker-instance discriminator combined with the workload identity.</param>
    /// <returns>The verified worker identity.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="principal"/> is null.</exception>
    /// <exception cref="InvalidOperationException">The principal is unauthenticated or lacks a unique, valid workload/instance claim.</exception>
    public static DurableTaskWorkerIdentity FromAuthenticatedPrincipal(
        ClaimsPrincipal principal,
        string? instanceClaimType = null)
    {
        ArgumentNullException.ThrowIfNull(principal);
        if (principal.Identity?.IsAuthenticated != true)
        {
            throw new InvalidOperationException("An authenticated worker principal is required to acquire a worker-bound Durable Task lease.");
        }

        string workload = ReadSingleRequiredClaim(principal, EventStoreWorkloadAuthenticationDefaults.WorkloadClaimType);
        string workerId;
        if (instanceClaimType is not null)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(instanceClaimType);
            string instance = ReadSingleRequiredClaim(principal, instanceClaimType);
            workerId = $"{workload}:{instance}";
        }
        else
        {
            workerId = workload;
        }

        if (!IsValidWorkerId(workerId))
        {
            throw new InvalidOperationException("The authenticated worker identity exceeds the 256-character bound or is not canonical.");
        }

        return new DurableTaskWorkerIdentity(workerId);
    }

    /// <summary>Checks whether a worker identifier satisfies the canonical non-empty 256-character contract.</summary>
    /// <param name="workerId">The candidate worker identifier.</param>
    /// <returns><see langword="true"/> when valid; otherwise <see langword="false"/>.</returns>
    internal static bool IsValidWorkerId(string? workerId)
        => !string.IsNullOrWhiteSpace(workerId)
            && workerId.Length <= MaxWorkerIdLength
            && string.Equals(workerId, workerId.Trim(), StringComparison.Ordinal);

    /// <summary>Validates a worker identifier argument.</summary>
    /// <param name="workerId">The worker identifier to validate.</param>
    /// <param name="paramName">The parameter name reported on failure.</param>
    internal static void ValidateWorkerId(string? workerId, string paramName)
    {
        if (!IsValidWorkerId(workerId))
        {
            throw new ArgumentException(
                "The authenticated Durable Task worker identifier must be non-empty, trimmed, and at most 256 characters.",
                paramName);
        }
    }

    private static string ReadSingleRequiredClaim(ClaimsPrincipal principal, string claimType)
    {
        string? found = null;
        foreach (Claim claim in principal.FindAll(claimType))
        {
            if (found is not null || string.IsNullOrWhiteSpace(claim.Value) || !string.Equals(claim.Value, claim.Value.Trim(), StringComparison.Ordinal))
            {
                throw new InvalidOperationException($"The authenticated worker principal must carry exactly one canonical '{claimType}' claim.");
            }

            found = claim.Value;
        }

        return found ?? throw new InvalidOperationException($"The authenticated worker principal is missing the required '{claimType}' claim.");
    }
}
