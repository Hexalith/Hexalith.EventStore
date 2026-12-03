using System.Text.Json;

namespace Hexalith.EventStore.Server.Governed;

/// <summary>An event with a contract-qualified type and object payload. Address and lineage are owner-derived.</summary>
public sealed record GovernedDomainEvent(string Type, JsonElement Payload);
