using Hexalith.EventStore.Contracts.Projections;

namespace Hexalith.EventStore.Contracts.Effects;

/// <summary>Works-owned decoding and Registry reduction for authenticated child creation.</summary>
public interface IRegistryChildCreationEvidenceAdapter
{
    /// <summary>
    /// Decodes the exact submitted command bytes and computes the reserved-payload digest from the
    /// child payload using the owner codec. Verifies that any digest in the command agrees with
    /// the computed value. Returns null for invalid or unsupported commands.
    /// </summary>
    RegistryChildCreation? ReadCommand(ReadOnlyMemory<byte> commandPayload);

    /// <summary>
    /// Decodes the six fields from one readable ChildCreateAuthorized event.
    /// Returns null for invalid or unsupported authorization evidence.
    /// </summary>
    RegistryChildCreation? ReadAuthorization(ProjectionEventDto authorization);

    /// <summary>
    /// Folds the complete readable Registry history in sequence order. Returns the child's six fields
    /// and authorizing envelope sequence only while its current reservation is Creating.
    /// Rejects invalid or unsupported history.
    /// </summary>
    (RegistryChildCreation Creation, long AuthorizationSequence)? FoldCreating(IReadOnlyList<ProjectionEventDto> history, string child);
}
