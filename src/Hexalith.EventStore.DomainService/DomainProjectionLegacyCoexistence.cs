namespace Hexalith.EventStore.DomainService;

/// <summary>
/// Declares one full-replay or verified shared-epoch owner alongside one response-only legacy handler
/// and explicitly declared named siblings. The owner must verify
/// that the legacy handler never writes its persisted selection or generation. This local source
/// declaration does not certify installation-wide writer coverage or enroll a source guard.
/// </summary>
/// <param name="OwnerHandlerType">The exact writer implementation for the enrolled named route.</param>
/// <param name="ResponseOnlyLegacyHandlerType">The exact, sole legacy response handler implementation.</param>
public sealed record DomainProjectionLegacyCoexistence(Type OwnerHandlerType, Type ResponseOnlyLegacyHandlerType)
{
    /// <summary>Gets the exact remaining named routes and their implementations. Each sibling must write
    /// independently of the enrolled route; this declaration does not enroll any sibling.</summary>
    public IReadOnlyDictionary<string, Type> NamedSiblings { get; init; } = new Dictionary<string, Type>(StringComparer.Ordinal);
}
