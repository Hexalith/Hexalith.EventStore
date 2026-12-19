namespace Hexalith.EventStore.Contracts.Secrets;

/// <summary>
/// Declares the contract for a runtime logical secret map retrieved through the canonical DAPR <c>openbao</c> component.
/// </summary>
/// <param name="StoreName">The DAPR secret-store component name (must be <c>openbao</c> in production).</param>
/// <param name="LogicalName">The store-relative logical secret map name.</param>
/// <param name="ExpectedKeys">The exact map keys and value shapes required by the consumer.</param>
/// <param name="CacheMaxAge">The maximum in-memory cache lifetime, strictly shorter than <paramref name="RotationOverlap"/>.</param>
/// <param name="RotationOverlap">The planned credential rotation overlap window.</param>
/// <param name="ExpectedGeneration">Optional pinned generation marker; when supplied, retrieval fails closed on mismatch.</param>
/// <param name="AllowExactDeclaredKeysOnly">When <see langword="true"/>, any undeclared extra key in the secret map causes retrieval to fail closed.</param>
public sealed record SecretMapDescriptor(
    string StoreName,
    string LogicalName,
    IReadOnlyList<SecretMapKeySpec> ExpectedKeys,
    TimeSpan CacheMaxAge,
    TimeSpan RotationOverlap,
    string? ExpectedGeneration = null,
    bool AllowExactDeclaredKeysOnly = true)
{
    /// <summary>Gets the canonical DAPR secret store component name mandated by AD-24.</summary>
    public const string CanonicalOpenBaoStoreName = "openbao";

    /// <summary>Gets the canonical non-secret generation map key name.</summary>
    public const string GenerationKeyName = "generation";
}
