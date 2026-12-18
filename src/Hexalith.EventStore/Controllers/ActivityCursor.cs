using Hexalith.EventStore.Admin.Abstractions.Models.Streams;

namespace Hexalith.EventStore.Controllers;

/// <summary>Protected ordinal position and absolute expiry for an activity traversal.</summary>
/// <param name="Last">Last position returned by the prior page.</param>
/// <param name="ExpiresAtUtc">Expiry inherited by subsequent pages.</param>
internal sealed record ActivityCursor(StreamActivity Last, DateTimeOffset ExpiresAtUtc);
