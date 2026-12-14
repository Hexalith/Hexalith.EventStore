namespace Hexalith.EventStore.AppHost.Tests.TopologyDrift;

/// <summary>
/// Represents a single normalized Dapr declarative or programmatic pub/sub subscription.
/// </summary>
/// <param name="Name">The subscription resource or logical name.</param>
/// <param name="PubSubName">The referenced Dapr pub/sub component name.</param>
/// <param name="Topic">The subscribed topic name.</param>
/// <param name="Route">The subscriber callback route path.</param>
/// <param name="DeadLetterTopic">The configured dead-letter topic name, or <see langword="null"/> if none.</param>
/// <param name="RawPayload">Whether raw payload delivery is enabled.</param>
/// <param name="Scopes">The exact list of subscriber app IDs scoped to this subscription.</param>
public sealed record SubscriptionTopologyEntry(
    string Name,
    string PubSubName,
    string Topic,
    string Route,
    string? DeadLetterTopic,
    bool RawPayload,
    IReadOnlyList<string> Scopes)
{
    /// <summary>
    /// Gets the canonical composite identity key for exact subscription matching and diagnostics.
    /// </summary>
    public string SubscriptionKey => $"{PubSubName}:{Topic}:{Route}";
}
