namespace Hexalith.EventStore.Contracts.Secrets;

/// <summary>
/// Describes one key expected inside a logical DAPR secret map.
/// </summary>
/// <param name="Name">The exact map key name.</param>
/// <param name="Shape">The required structural value shape.</param>
/// <param name="Required">Whether the key must be present in the map.</param>
/// <param name="Sensitive">Whether the value must be stored in a zeroizable sensitive buffer and excluded from diagnostics.</param>
public sealed record SecretMapKeySpec(
    string Name,
    SecretValueShape Shape,
    bool Required = true,
    bool Sensitive = true);
