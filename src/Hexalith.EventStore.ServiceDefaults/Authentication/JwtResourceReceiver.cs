namespace Hexalith.EventStore.ServiceDefaults.Authentication;

/// <summary>Registers a resource-binding validator alongside its existing named JWT receiver.</summary>
/// <param name="SchemeName">The human issuer for trusted effects or a workload receiver enforcing signed resource bindings.</param>
public sealed record JwtResourceReceiver(string SchemeName);
