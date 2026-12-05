using Hexalith.EventStore.Contracts.Projections;

namespace Hexalith.EventStore.Server.Configuration;

/// <summary>
/// Configuration options for projection change notifications.
/// </summary>
public class ProjectionChangeNotifierOptions {
    /// <summary>
    /// The former DAPR pub/sub component name for projection change notifications.
    /// </summary>
    public const string DefaultPubSubName = "pubsub";

    /// <summary>
    /// The default maximum number of metadata entries in a detail notification.
    /// </summary>
    public const int DefaultMaxDetailMetadataEntries = ProjectionChangedMetadataLimits.MaximumEntries;

    /// <summary>
    /// The default maximum serialized UTF-8 byte size of detail notification metadata.
    /// </summary>
    public const int DefaultMaxDetailMetadataBytes = ProjectionChangedMetadataLimits.MaximumSerializedUtf8Bytes;

    /// <summary>
    /// Gets or sets the former DAPR pub/sub component name. Retained for compatibility and unused by Direct.
    /// </summary>
    public string PubSubName { get; init; } = DefaultPubSubName;

    /// <summary>
    /// Gets or sets the projection notification transport. Only <see cref="ProjectionChangeTransport.Direct"/>
    /// is supported. The host refuses <see cref="ProjectionChangeTransport.PubSub"/> at startup.
    /// </summary>
    public ProjectionChangeTransport Transport { get; init; } = ProjectionChangeTransport.Direct;

    /// <summary>
    /// Gets or sets the maximum number of metadata entries carried by a detail notification, at most 16.
    /// </summary>
    public int MaxDetailMetadataEntries { get; init; } = DefaultMaxDetailMetadataEntries;

    /// <summary>
    /// Gets or sets the maximum compact JSON UTF-8 size of detail metadata, including punctuation
    /// and escaping. The supported range is 2 through 2,048 bytes; options may only lower the ceiling.
    /// </summary>
    public int MaxDetailMetadataBytes { get; init; } = DefaultMaxDetailMetadataBytes;

    /// <summary>
    /// Gets or sets the former audience for signed pub/sub provenance. Unused by Direct.
    /// </summary>
    public string ProvenanceAudience { get; init; } = DefaultProvenanceAudience;

    /// <summary>
    /// Gets or sets the formerly allowed pub/sub publishers. Unused by Direct. An empty list represents
    /// <see cref="DefaultProvenanceAudience"/> (EventStore itself).
    /// </summary>
    public IList<string> AllowedPublishers { get; init; } = [];

    /// <summary>
    /// Gets the default provenance audience and publisher: EventStore's own workload identity.
    /// </summary>
    public const string DefaultProvenanceAudience = "eventstore";

    /// <summary>
    /// Gets the effective publisher allow-list.
    /// </summary>
    /// <returns>The configured publishers, or EventStore itself when none is configured.</returns>
    public IReadOnlyCollection<string> GetEffectiveAllowedPublishers()
        => AllowedPublishers is { Count: > 0 }
            ? [.. AllowedPublishers.Where(static publisher => !string.IsNullOrWhiteSpace(publisher)).Select(static publisher => publisher.Trim())]
            : [DefaultProvenanceAudience];
}
