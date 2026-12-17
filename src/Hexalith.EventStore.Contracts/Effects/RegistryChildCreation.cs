namespace Hexalith.EventStore.Contracts.Effects;

/// <summary>The six fields that bind a child command to its current Registry authorization.</summary>
/// <param name="Tenant">The tenant that owns both streams.</param>
/// <param name="Parent">The reserved parent item ID.</param>
/// <param name="Child">The reserved child item ID.</param>
/// <param name="ReservationId">The stable Registry reservation ID.</param>
/// <param name="FencingToken">The positive Registry creation fence.</param>
/// <param name="ReservedPayloadDigest">The versioned digest of the reserved child payload.</param>
public sealed record RegistryChildCreation(
    string Tenant,
    string Parent,
    string Child,
    string ReservationId,
    long FencingToken,
    string ReservedPayloadDigest);
