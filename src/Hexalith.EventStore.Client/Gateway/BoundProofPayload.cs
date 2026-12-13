namespace Hexalith.EventStore.Client.Gateway;

/// <summary>Represents the signed payload of a domain-separated bound gateway proof.</summary>
/// <param name="Version">The signed proof schema version.</param>
/// <param name="Purpose">The explicit cryptographic purpose discriminator.</param>
/// <param name="Caller">The authenticated workload caller identifier.</param>
/// <param name="Tenant">The bound tenant identifier.</param>
/// <param name="Domain">The bound domain identifier.</param>
/// <param name="AggregateId">The bound aggregate identifier or canonical request scope digest.</param>
/// <param name="IssuedAt">The UTC issuance timestamp in Unix seconds.</param>
/// <param name="ExpiresAt">The UTC exclusive expiry timestamp in Unix seconds.</param>
/// <param name="Nonce">The 32-character hexadecimal proof nonce.</param>
internal sealed record BoundProofPayload(
    int Version,
    string Purpose,
    string Caller,
    string Tenant,
    string Domain,
    string AggregateId,
    long IssuedAt,
    long ExpiresAt,
    string Nonce);
