namespace Hexalith.EventStore.AppHost.Tests.TopologyDrift;

/// <summary>
/// Represents a single normalized Dapr state-store or pub/sub component definition.
/// </summary>
/// <param name="Name">The component <c>metadata.name</c>.</param>
/// <param name="Type">The Dapr component <c>spec.type</c> (for example <c>state.postgresql</c>, <c>state.redis</c>, <c>pubsub.kafka</c>).</param>
/// <param name="Version">The Dapr component <c>spec.version</c> (for example <c>v1</c>).</param>
/// <param name="ComponentPathKey">The configuration key that supplies the component YAML path, if applicable.</param>
/// <param name="SourceFileName">The canonical source file name (never a host-specific absolute path).</param>
/// <param name="ActorStateStore">Whether <c>actorStateStore</c> is enabled for state stores, or <see langword="null"/> for non-state components.</param>
/// <param name="KeyPrefix">The state-store <c>keyPrefix</c> strategy (for example <c>none</c>, <c>appid</c>), or <see langword="null"/> when omitted or not applicable.</param>
/// <param name="PhysicalTarget">The normalized physical backend target identifier (value-free).</param>
/// <param name="PrincipalRef">The value-free principal or secret reference used to authenticate to the backend.</param>
/// <param name="Scopes">The exact list of authorized Dapr app IDs in component <c>scopes</c>.</param>
/// <param name="EnableDeadLetter">Whether <c>enableDeadLetter</c> is enabled for pub/sub components, or <see langword="null"/> for state components.</param>
/// <param name="DeliveryDefaultAction">The effective default delivery action for pub/sub components, if applicable.</param>
/// <param name="PublishingScopes">Per-app publishing topic allowlists (an empty list denotes explicit deny).</param>
/// <param name="SubscriptionScopes">Per-app subscription topic allowlists (an empty list denotes explicit deny).</param>
/// <param name="ProviderOwnedMetadata">Explicit provider-owned metadata entries allowed to vary across backend implementations.</param>
/// <param name="AllowedTopics">Optional global pub/sub <c>allowedTopics</c> list (provider-neutral scoping metadata).</param>
/// <param name="ProtectedTopics">Optional global pub/sub <c>protectedTopics</c> list (provider-neutral scoping metadata).</param>
public sealed record ComponentTopologyEntry(
    string Name,
    string Type,
    string Version,
    string? ComponentPathKey,
    string? SourceFileName,
    bool? ActorStateStore,
    string? KeyPrefix,
    string PhysicalTarget,
    string PrincipalRef,
    IReadOnlyList<string> Scopes,
    bool? EnableDeadLetter,
    string? DeliveryDefaultAction,
    IReadOnlyDictionary<string, IReadOnlyList<string>> PublishingScopes,
    IReadOnlyDictionary<string, IReadOnlyList<string>> SubscriptionScopes,
    IReadOnlyDictionary<string, string> ProviderOwnedMetadata,
    IReadOnlyList<string>? AllowedTopics = null,
    IReadOnlyList<string>? ProtectedTopics = null);
