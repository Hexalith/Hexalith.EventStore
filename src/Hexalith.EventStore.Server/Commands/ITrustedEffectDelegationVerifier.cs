using Hexalith.EventStore.Contracts.Effects;

namespace Hexalith.EventStore.Server.Commands;

/// <summary>Verifies the asymmetric signed workload delegation and attested caller identity.</summary>
public interface ITrustedEffectDelegationVerifier
{
    /// <summary>Rejects unless signature, audience, expiry, issuer, origin, purpose and every effect binding match.</summary>
    Task VerifyAsync(
        TrustedEffectSubmission submission,
        TrustedEffectContext context,
        string semanticDigest,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Verifies the canonical effect bindings and explicit signed authority for a different receipt address.
    /// </summary>
    Task VerifyAlternateReceiptKeyAsync(
        TrustedEffectSubmission submission,
        TrustedEffectContext context,
        string semanticDigest,
        CancellationToken cancellationToken = default)
        => throw new InvalidOperationException("Alternate trusted effect receipt authority is unavailable.");
}
