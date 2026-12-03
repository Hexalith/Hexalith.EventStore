using Hexalith.EventStore.Contracts.Commands;

namespace Hexalith.EventStore.Server.Governed;

/// <summary>An exact governed request with origin obtained from authenticated gateway claims, never from request metadata.</summary>
public sealed record GovernedCommandContext(GovernedCommandRequest Request, string Origin, string? CatalogRoot = null);
