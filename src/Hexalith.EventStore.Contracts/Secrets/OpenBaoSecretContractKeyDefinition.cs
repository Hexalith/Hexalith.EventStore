namespace Hexalith.EventStore.Contracts.Secrets;

/// <summary>
/// Describes a single key declared inside an <see cref="OpenBaoSecretContractEntry"/>.
/// </summary>
/// <param name="Name">The map key name.</param>
/// <param name="ValueShape">The declared value shape token.</param>
/// <param name="Required">Whether the key is mandatory.</param>
/// <param name="Sensitive">Whether the key holds sensitive material.</param>
public sealed record OpenBaoSecretContractKeyDefinition(
    string Name,
    string ValueShape,
    bool Required,
    bool Sensitive);
