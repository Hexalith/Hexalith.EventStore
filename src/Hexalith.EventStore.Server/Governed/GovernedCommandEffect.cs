using System.Text.Json;

namespace Hexalith.EventStore.Server.Governed;

/// <summary>A proposed event-bearing success from a currently enrolled pure domain contract.</summary>
/// <param name="NewDomainRevision">The next domain concurrency revision, independent of event count and backend fence.</param>
/// <param name="Events">The exact authorized domain events.</param>
/// <param name="Result">The validated application result.</param>
public sealed record GovernedCommandEffect(long NewDomainRevision, GovernedDomainEvent[] Events, JsonElement Result);
