namespace Hexalith.EventStore.Operations.Configuration;

/// <summary>
/// Configures subscriber dead-letter capture and replay.
/// </summary>
public sealed class EventStoreOperationsOptions
{
    /// <summary>Gets the configuration section name.</summary>
    public const string SectionName = "EventStoreOperations";

    /// <summary>Gets or sets the Dapr pub/sub component name.</summary>
    public string PubSubName { get; set; } = "pubsub";

    /// <summary>Gets or sets the primary dead-letter topic drained by this workload instance.</summary>
    public string TopicName { get; set; } = "deadletter.work.events";

    /// <summary>Gets or sets the exact live topic admitted to an isolated subscriber poison sink.</summary>
    public string LiveTopicName { get; set; } = "work.events";

    /// <summary>Gets or sets the additional isolated Development subscriber domains on the same app.</summary>
    public string[] AdditionalSubscriberDomains { get; set; } = [];

    /// <summary>Gets the domain bound to this actor in a multi-subscription installation.</summary>
    internal string? SubscriberDomain { get; private set; }

    /// <summary>Gets whether only scoped observation and replay are available for this drain.</summary>
    internal bool IsAdditionalSubscriber { get; private set; }

    /// <summary>Enumerates the approved actor identities, topics and replay methods without trusting delivery data.</summary>
    internal IEnumerable<EventStoreOperationsOptions> SubscriberScopes()
    {
        ArgumentNullException.ThrowIfNull(AdditionalSubscriberDomains);
        if (AdditionalSubscriberDomains.Length == 0)
        {
            yield return this;
            yield break;
        }

        ArgumentException.ThrowIfNullOrWhiteSpace(LiveTopicName);
        foreach (string domain in AdditionalSubscriberDomains.Prepend(LiveTopicName.Split('.')[0]))
        {
            var scope = (EventStoreOperationsOptions)MemberwiseClone();
            scope.SubscriberDomain = domain;
            scope.AdditionalSubscriberDomains = [];
            scope.LiveTopicName = $"{domain}.events";
            scope.TopicName = $"deadletter.{domain}.events";
            scope.IsAdditionalSubscriber = scope.TopicName != TopicName;
            scope.ReplayMethodName = $"{domain}/events";
            yield return scope;
        }
    }

    /// <summary>Requires an exact, configured actor identity before any state access or replay.</summary>
    internal EventStoreOperationsOptions ForActor(string actorId)
        => SubscriberScopes().SingleOrDefault(scope => scope.TopicName == actorId)
            ?? throw new InvalidOperationException("The dead-letter drain actor identity is not configured.");

    /// <summary>Enables subscriber observation and replay only in a Development workload.</summary>
    public bool IsolatedSubscriberRecovery { get; set; }

    /// <summary>Gets or sets the failed-delivery budget agreed with the isolated live subscription.</summary>
    public int MaximumDeliveryAttempts { get; set; } = 10;

    /// <summary>Gets or sets the HTTP route that receives the raw dead-letter delivery.</summary>
    public string CaptureRoute { get; set; } = "/dead-letters/work/events";

    /// <summary>Gets or sets the Dapr app id that may call operator endpoints.</summary>
    public string AdminCallerAppId { get; set; } = "eventstore-admin";

    /// <summary>Gets or sets the Dapr app id that receives replayed deliveries.</summary>
    public string ReplayAppId { get; set; } = "works";

    /// <summary>Gets or sets the replay target method.</summary>
    public string ReplayMethodName { get; set; } = "work/events";

    /// <summary>Gets or sets the maximum accepted dead-letter body size.</summary>
    public int MaxBodyBytes { get; set; } = 1_048_576;

    /// <summary>Gets or sets the maximum number of items accepted in one operator action.</summary>
    public int MaxActionItems { get; set; } = 100;

    /// <summary>Gets or sets the maximum page size accepted by the operator list endpoint.</summary>
    /// <remarks>
    /// The endpoint clamps a caller-supplied page size to this bound and the actor rejects anything above it.
    /// Both ends read this one value so the clamp and the guard can never drift into a configuration where the
    /// endpoint forwards a page size the actor refuses.
    /// </remarks>
    public int MaxListItems { get; set; } = 500;

    /// <summary>Gets or sets the replay recovery reminder interval in seconds.</summary>
    public int ReplayReminderPeriodSeconds { get; set; } = 60;

    /// <summary>Gets or sets the number of delivery attempts before a retried item stops being retried.</summary>
    /// <remarks>
    /// A target that rejects an item permanently would otherwise be re-delivered every reminder period forever.
    /// On exhaustion the item becomes archived with a bounded reason code, so it leaves the backlog and its
    /// telemetry instead of consuming the drain indefinitely. The retained body is untouched and still
    /// inspectable through the operator surface.
    /// <para>
    /// The budget is per operator-requested replay, not per item lifetime: an explicit retry resets the counter,
    /// and an item archived by exhaustion can be retried again once the operator has fixed the target. Without
    /// both, a target outage longer than <see cref="MaxReplayAttempts"/> reminder periods would strand the item
    /// permanently -- which is the failure the operator surface exists to recover from.
    /// </para>
    /// </remarks>
    public int MaxReplayAttempts { get; set; } = 10;
}
