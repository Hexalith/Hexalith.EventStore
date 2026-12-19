namespace Hexalith.EventStore.Contracts.Secrets;

/// <summary>
/// Declares the structural shape of a value stored inside a logical OpenBao secret map.
/// </summary>
public enum SecretValueShape
{
    /// <summary>
    /// Non-empty opaque secret string (for example an OIDC client secret or password).
    /// </summary>
    OpaqueSecret,

    /// <summary>
    /// Non-empty provider connection string consumed by a DAPR component via <c>secretKeyRef</c>.
    /// </summary>
    ConnectionString,

    /// <summary>
    /// Base64-encoded cryptographic key with at least 32 decoded bytes.
    /// </summary>
    Base64Key32Bytes,

    /// <summary>
    /// PEM-encoded asymmetric private signing key.
    /// </summary>
    PemPrivateKey,

    /// <summary>
    /// PEM-encoded asymmetric public verification key containing no private material.
    /// </summary>
    PemPublicKey,

    /// <summary>
    /// Non-secret non-empty textual identifier (for example <c>clientId</c> or <c>keyId</c>).
    /// </summary>
    NonSecretText,

    /// <summary>
    /// Required non-secret rotation generation identifier (for example <c>gen-1</c>).
    /// </summary>
    GenerationMarker,
}
