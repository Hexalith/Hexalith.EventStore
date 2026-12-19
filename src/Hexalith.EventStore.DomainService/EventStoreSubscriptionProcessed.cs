namespace Hexalith.EventStore.DomainService;

/// <summary>
/// Request feature present at most once after an admitted live CloudEvent callback has run its handlers
/// and completed its marker during the current request. Duplicate acknowledgements (including retries
/// that finish a previously dispatched marker after a crash), unwrapped Development deliveries, skips,
/// retained poison messages, failed deliveries and operator replays never set this feature.
/// </summary>
/// <param name="Topic">The admitted subscription topic.</param>
/// <param name="Route">The configured subscription callback route.</param>
/// <param name="Tenant">The tenant of the validated envelope.</param>
public sealed record EventStoreSubscriptionProcessed(string Topic, string Route, string Tenant);
