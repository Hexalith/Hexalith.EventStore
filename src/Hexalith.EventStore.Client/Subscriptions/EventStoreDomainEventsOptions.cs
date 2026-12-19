using Hexalith.EventStore.Client.Conventions;
using Hexalith.EventStore.Contracts.Routing;

namespace Hexalith.EventStore.Client.Subscriptions;

/// <summary>
/// Options for consuming a domain's published events via DAPR pub/sub.
/// </summary>
/// <remarks>
/// Generalizes the per-domain consumer options domain modules previously hand-wrote (e.g.
/// <c>HexalithTenantsOptions</c>). The defaults are derived from a domain name via
/// <see cref="ForDomain(string)"/>.
/// </remarks>
public class EventStoreDomainEventsOptions {
    internal const int MaxAdditionalSubscriptions = 16;

    private HashSet<string> _additionalDomains = new(StringComparer.Ordinal);
    private bool _domainBound;

    /// <summary>
    /// Adds a domain on the same component, sharing the primary contracts, handlers and delivery
    /// policy. Each subscription has its own marker scope. All domains must use the topic and
    /// callback conventions of <see cref="ForDomain"/> and supply a matching CloudEvent and envelope.
    /// </summary>
    /// <param name="domain">An additional kebab-case domain name.</param>
    public void AddDomainSubscription(string domain)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(domain);
        ValidateDomain(domain);
        if (_additionalDomains.Contains(domain))
        {
            throw new InvalidOperationException("The domain subscription is already registered.");
        }

        if (_additionalDomains.Count >= MaxAdditionalSubscriptions)
        {
            throw new InvalidOperationException($"At most {MaxAdditionalSubscriptions} additional domain subscriptions may be configured.");
        }

        _ = _additionalDomains.Add(domain);
    }

    /// <summary>Gets whether this consumer requires domain-bound callbacks.</summary>
    internal bool HasAdditionalSubscriptions => _domainBound || _additionalDomains.Count != 0;

    /// <summary>Returns the effective subscriptions after all shared options have been configured.</summary>
    internal IEnumerable<EventStoreDomainEventsOptions> GetSubscriptions()
    {
        if (HasAdditionalSubscriptions)
        {
            string primary = (TopicName ?? string.Empty).Split('.')[0];
            if (!IsValidDomain(primary) || TopicName != $"{primary}.events" || SubscriptionRoute != $"/{primary}/events"
                || _additionalDomains.Contains(primary))
            {
                throw new InvalidOperationException("Multiple subscriptions require distinct conventional domain topics and routes.");
            }
        }

        string[] additional = [.. _additionalDomains];
        yield return this;
        foreach (string domain in additional)
        {
            var subscription = (EventStoreDomainEventsOptions)MemberwiseClone();
            subscription._additionalDomains = new HashSet<string>(StringComparer.Ordinal);
            subscription._domainBound = true;
            subscription.TopicName = $"{domain}.events";
            subscription.SubscriptionRoute = $"/{domain}/events";
            yield return subscription;
        }
    }

    private static bool IsValidDomain(string domain)
    {
        try
        {
            ValidateDomain(domain);
            return true;
        }
        catch (ArgumentException)
        {
            return false;
        }
    }

    private static void ValidateDomain(string domain)
    {
        NamingConventionEngine.ValidateKebabCase(domain, nameof(domain));
        if (domain.Contains('\n'))
        {
            throw new ArgumentException("The subscription domain cannot contain a newline.", nameof(domain));
        }
    }

    /// <summary>The DAPR pub/sub component name carrying the domain's events.</summary>
    public string PubSubName { get; set; } = "pubsub";

    /// <summary>The DAPR topic carrying the domain's events.</summary>
    public string TopicName { get; set; } = "domain.events";

    /// <summary>The HTTP route the subscription endpoint is mapped to.</summary>
    public string SubscriptionRoute { get; set; } = "/domain-events";

    /// <summary>The DAPR state-store component used when the durable consumed-message marker store is explicitly registered.</summary>
    public string MarkerStateStoreName { get; set; } = "statestore";

    /// <summary>The key prefix used by the DAPR marker store before the topic, route, and EventStore message ID scope.</summary>
    public string MarkerKeyPrefix { get; set; } = "eventstore:domain-events:markers:";

    /// <summary>The maximum number of development markers, including active and ambiguous attempts.</summary>
    public int DevelopmentMarkerCapacity { get; set; } = 10000;

    /// <summary>The maximum age of a completed development marker. Capacity pressure can evict it earlier.</summary>
    public TimeSpan DevelopmentMarkerRetention { get; set; } = TimeSpan.FromHours(24);

    /// <summary>Gets or sets the failed-delivery budget when a poison sink is bound.</summary>
    public int MaximumDeliveryAttempts { get; set; } = 10;

    /// <summary>Gets or sets the maximum age of a delivery before a handler may run.</summary>
    public TimeSpan? MaximumDeliveryAge { get; set; }

    /// <summary>Gets or sets skip outcomes eligible for acknowledgement only under an exact committed catalog.</summary>
    public EventStoreSubscriptionSkipPolicy AcknowledgedSkips { get; set; }

    /// <summary>
    /// When set, the processor reflects a payload property of this name and rejects the event when its
    /// value does not equal the envelope's <see cref="EventStoreDomainEventEnvelope.AggregateId"/>
    /// (Ordinal). Leave <see langword="null"/> to skip the integrity check. Domains whose events carry,
    /// for example, a <c>TenantId</c> that must match the aggregate set this to <c>"TenantId"</c>. The name is
    /// case-sensitive and must be a readable public instance property that can hold a string. Events whose type has
    /// no such property are rejected, and the processor logs a warning for each such event type (and
    /// at startup when no registered event type has the property).
    /// </summary>
    public string? PayloadAggregateIdPropertyName { get; set; }

    /// <summary>
    /// Returns options whose pub/sub topic and subscription route are derived from a domain name
    /// (topic <c>{domain}.events</c>, route <c>/{domain}/events</c>).
    /// </summary>
    /// <param name="domain">The kebab-case domain name.</param>
    /// <returns>The derived options.</returns>
    public static EventStoreDomainEventsOptions ForDomain(string domain) {
        ArgumentException.ThrowIfNullOrWhiteSpace(domain);
        return new EventStoreDomainEventsOptions {
            TopicName = $"{domain}.events",
            SubscriptionRoute = $"/{domain}/events",
        };
    }
}
