namespace Hexalith.EventStore.Contracts.Secrets;

/// <summary>
/// Represents one logical secret entry in <c>deploy/dapr/openbao-secret-contract.yaml</c>.
/// </summary>
/// <param name="LogicalName">The store-relative logical secret name.</param>
/// <param name="ConsumerAppIds">The exact consuming DAPR app IDs.</param>
/// <param name="DependentTarget">The dependent DAPR component or host service.</param>
/// <param name="Lifecycle">The lifecycle token (<c>startup-only</c> or <c>runtime-required</c>).</param>
/// <param name="PolicyPath">The exact OpenBao KV v2 policy path.</param>
/// <param name="RotationUnit">The rotation execution unit.</param>
/// <param name="MapKeys">The exact map key definitions.</param>
/// <param name="CacheMaxAgeSeconds">Bounded in-memory cache TTL in seconds for <c>runtime-required</c> entries.</param>
/// <param name="RotationOverlapSeconds">Planned credential overlap window in seconds for <c>runtime-required</c> entries.</param>
/// <param name="AcknowledgementRequired">Whether consumers must acknowledge a new generation before revocation.</param>
public sealed record OpenBaoSecretContractEntry(
    string LogicalName,
    IReadOnlyList<string> ConsumerAppIds,
    string DependentTarget,
    string Lifecycle,
    string PolicyPath,
    string RotationUnit,
    IReadOnlyList<OpenBaoSecretContractKeyDefinition> MapKeys,
    int? CacheMaxAgeSeconds = null,
    int? RotationOverlapSeconds = null,
    bool AcknowledgementRequired = false);
