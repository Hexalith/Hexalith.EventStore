using Hexalith.EventStore.Client.Subscriptions;
using Hexalith.EventStore.Contracts.Routing;
using Hexalith.EventStore.ServiceDefaults.Authentication;
using Hexalith.EventStore.ServiceDefaults.Routing;

using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace Hexalith.EventStore.DomainService;

/// <summary>
/// Maps the DAPR pub/sub subscription endpoint a service uses to consume a domain's published events. The route
/// requires the Dapr application-channel token (<see cref="EventStoreDomainServicePolicies.SidecarChannel"/>); it is
/// never anonymous.
/// </summary>
/// <remarks>
/// This is the platform generalization of the per-domain subscription endpoints domain modules previously
/// hand-wrote (e.g. <c>MapTenantEventSubscription</c>). Pair with <c>AddEventStoreDomainEvents</c> (registration).
/// <c>UseEventStoreDomainService()</c> configures <c>UseCloudEvents</c> with CloudEvent property forwarding, forwards
/// <c>pubsubname</c> itself, and maps <c>MapSubscribeHandler()</c>. Outside Development, and whenever a poison sink is
/// bound, a delivery is refused unless it carries exactly one of each forwarded header: <c>cloudevent.id</c>,
/// <c>cloudevent.source</c>, <c>cloudevent.topic</c>, <c>cloudevent.pubsubname</c>, <c>cloudevent.type</c> and
/// <c>cloudevent.specversion</c>. A custom pipeline must call <c>UseCloudEvents</c> with
/// <c>ForwardCloudEventPropertiesAsHeaders</c> enabled for <c>id</c>, <c>source</c>, <c>topic</c>, <c>type</c> and
/// <c>specversion</c>, and forward <c>pubsubname</c> from the body before it, because Dapr's middleware never forwards
/// that attribute. It must also map <c>MapSubscribeHandler()</c> unless subscriptions are declarative.
/// </remarks>
public static class EventStoreDomainEventsEndpointExtensions {
    /// <summary>
    /// Maps the configured DAPR pub/sub subscription endpoint (route, pub/sub component, and topic come
    /// from <see cref="EventStoreDomainEventsOptions"/>) that delivers consumed domain events to the
    /// registered <see cref="EventStoreDomainEventProcessor"/>.
    /// </summary>
    /// <param name="endpoints">The endpoint route builder.</param>
    /// <returns>The endpoint route builder for chaining.</returns>
    public static IEndpointRouteBuilder MapEventStoreDomainEvents(this IEndpointRouteBuilder endpoints) {
        ArgumentNullException.ThrowIfNull(endpoints);

        EventStoreDomainEventsOptions options = endpoints.ServiceProvider
            .GetRequiredService<IOptions<EventStoreDomainEventsOptions>>().Value;

        EventStoreSubscriptionSkipPolicy allSkips = EventStoreSubscriptionSkipPolicy.UnknownEventType
            | EventStoreSubscriptionSkipPolicy.NoHandlers | EventStoreSubscriptionSkipPolicy.AggregateMismatch;
        if (options.MaximumDeliveryAttempts is < 1 or > 1000)
        {
            throw new InvalidOperationException(
                "The subscription delivery policy is invalid: MaximumDeliveryAttempts must be between 1 and 1000.");
        }

        if (options.MaximumDeliveryAge is { } age && (age <= TimeSpan.Zero || age > TimeSpan.FromDays(365)))
        {
            throw new InvalidOperationException(
                "The subscription delivery policy is invalid: MaximumDeliveryAge must be positive and at most 365 days.");
        }

        if ((options.AcknowledgedSkips & ~allSkips) != 0)
        {
            throw new InvalidOperationException(
                "The subscription delivery policy is invalid: AcknowledgedSkips contains an unsupported skip policy.");
        }

        if (!options.HasAdditionalSubscriptions)
        {
            MapSubscription(endpoints, options, null);
            return endpoints;
        }

        EventStoreDomainEventsOptions[] subscriptions = [.. options.GetSubscriptions()];
        if (subscriptions.Length > 17
            && endpoints.ServiceProvider.GetService<IEventStoreSubscriberPoisonSink>() is DevelopmentSubscriberPoisonSink)
        {
            throw new InvalidOperationException("Isolated Operations recovery supports at most 16 additional subscriber domains.");
        }

        // Validate the entire set before changing the route table. A host may have explicitly
        // mapped this same SDK set before UseEventStoreDomainService activates the subscriber.
        if (AlreadyMapped(endpoints, subscriptions))
        {
            return endpoints;
        }

        var processor = endpoints.ServiceProvider.GetRequiredService<EventStoreDomainEventProcessor>();
        EventStoreDomainEventProcessor[] processors = [.. subscriptions.Select(subscription =>
            ReferenceEquals(options, subscription) ? processor : processor.ForSubscription(subscription))];
        foreach (var (subscription, scopedProcessor) in subscriptions.Zip(processors))
        {
            MapSubscription(endpoints, subscription, scopedProcessor);
        }

        return endpoints;
    }

    private static bool AlreadyMapped(IEndpointRouteBuilder endpoints, EventStoreDomainEventsOptions[] subscriptions)
    {
        string? developmentReplayAppId = (endpoints.ServiceProvider.GetService<IEventStoreSubscriberPoisonSink>()
            as DevelopmentSubscriberPoisonSink)?.OperationsAppId;
        var callbacks = endpoints.DataSources.SelectMany(source => source.Endpoints).OfType<RouteEndpoint>()
            .Where(route => EventStoreDomainServiceExtensions.MatchesHttpMethod(route, HttpMethods.Post))
            .ToLookup(route => EventStoreDomainServiceRoutes.Normalize(route.RoutePattern.RawText), StringComparer.OrdinalIgnoreCase);
        int mapped = 0;
        foreach (var subscription in subscriptions)
        {
            var matches = callbacks[subscription.SubscriptionRoute].ToArray();
            if (matches.Length == 0)
            {
                continue;
            }

            if (matches.Length != 1 || DomainRouteCatalogSidecarMetadata.ObserveEndpoint(matches[0]) is not { } observed
                || observed.TopicName != subscription.TopicName || observed.PubSubName != subscription.PubSubName
                || observed.AcknowledgedSkips != subscription.AcknowledgedSkips
                || observed.DevelopmentReplayAppId != developmentReplayAppId)
            {
                throw new InvalidOperationException("An SDK subscription conflicts with an existing callback.");
            }
            mapped++;
        }

        if (mapped != 0 && mapped != subscriptions.Length)
        {
            throw new InvalidOperationException("The SDK subscription set is only partially mapped.");
        }
        return mapped != 0;
    }

    private static void MapSubscription(IEndpointRouteBuilder endpoints, EventStoreDomainEventsOptions options,
        EventStoreDomainEventProcessor? processor)
    {
        RouteHandlerBuilder endpoint = endpoints.MapPost(options.SubscriptionRoute, (
            HttpContext context,
            EventStoreDomainEventEnvelope envelope,
            CancellationToken cancellationToken) => HandleDeliveryAsync(context, envelope,
                processor ?? context.RequestServices.GetRequiredService<EventStoreDomainEventProcessor>(), options, cancellationToken))
            .RequireEventStoreSidecarChannel();

        string path = options.SubscriptionRoute;
        string pubsub = options.PubSubName;
        string topic = options.TopicName;
        bool declarative = endpoints.ServiceProvider.GetService<IConfiguration>()?.GetValue<bool>("Dapr:DeclarativeSubscriptions") == true;
        string? developmentReplayAppId = (endpoints.ServiceProvider.GetService<IEventStoreSubscriberPoisonSink>()
            as DevelopmentSubscriberPoisonSink)?.OperationsAppId;
        endpoint.Finally(builder => builder.Metadata.Add(new DomainRouteCatalogSidecarMetadata(
            builder.RequestDelegate, path, pubsub, topic, declarative, options.AcknowledgedSkips, developmentReplayAppId)));

        if (!declarative)
        {
            _ = endpoint.WithTopic(options.PubSubName, options.TopicName);
        }
    }

    internal static async Task<IResult> HandleDeliveryAsync(HttpContext context, EventStoreDomainEventEnvelope envelope,
        EventStoreDomainEventProcessor processor, EventStoreDomainEventsOptions options, CancellationToken cancellationToken)
    {
        IServiceProvider services = context.RequestServices;
        bool development = services.GetRequiredService<IHostEnvironment>().IsDevelopment();
        IEventStoreSubscriberPoisonSink? sink = services.GetService<IEventStoreSubscriberPoisonSink>();
        ILogger logger = services.GetService<ILoggerFactory>()?.CreateLogger(EventStoreDomainEventsDeliveryLog.Category)
            ?? NullLogger.Instance;
        if (!development && !processor.HasDurableAdmission)
        {
            EventStoreDomainEventsDeliveryLog.Refused(logger, "durable-admission-unavailable");
            return MapProcessingResult(EventStoreDomainEventProcessingResult.RetryableInProgress);
        }

        string? id = Header(context, "cloudevent.id");
        string? source = Header(context, "cloudevent.source");
        bool replay = development && id is not null && sink is DevelopmentSubscriberPoisonSink developmentSink
            && Header(context, EventStoreWorkloadAuthenticationDefaults.DaprCallerHeaderName) == developmentSink.OperationsAppId
            && Header(context, DevelopmentSubscriberPoisonSink.ReplayHeader) == id;
        if (!replay && context.Request.Headers.ContainsKey(DevelopmentSubscriberPoisonSink.ReplayHeader))
        {
            EventStoreDomainEventsDeliveryLog.Refused(logger, "subscriber-replay-unbound");
            return Results.StatusCode(StatusCodes.Status403Forbidden);
        }
        bool metadataPresent = context.Request.Headers.Keys.Any(key => key.StartsWith("cloudevent.", StringComparison.OrdinalIgnoreCase));
        EventStoreSubscriberDelivery? delivery = null;
        if (options.HasAdditionalSubscriptions || metadataPresent || !development || sink is not null)
        {
            string? component = Header(context, "cloudevent.pubsubname");
            bool legacyReplay = !options.HasAdditionalSubscriptions && replay && !context.Request.Headers.ContainsKey("cloudevent.pubsubname");
            if (id is null || source is null || Header(context, "cloudevent.topic") != options.TopicName
                || (options.HasAdditionalSubscriptions && $"{envelope.Domain}.events" != options.TopicName)
                || (component != options.PubSubName && !legacyReplay)
                || Header(context, "cloudevent.type") != envelope.EventTypeName || Header(context, "cloudevent.specversion") != "1.0")
            {
                EventStoreDomainEventsDeliveryLog.Refused(logger, "cloudevent-metadata-mismatch");
                return MapProcessingResult(EventStoreDomainEventProcessingResult.RetryableContentConflict);
            }

            delivery = new EventStoreSubscriberDelivery(options.PubSubName, options.TopicName,
                "/" + options.SubscriptionRoute.TrimStart('/'), source, id, envelope);
            if (!delivery.IsValid())
            {
                EventStoreDomainEventsDeliveryLog.Refused(logger, "delivery-identity-invalid");
                return MapProcessingResult(EventStoreDomainEventProcessingResult.RetryableContentConflict);
            }
        }

        try
        {
            if (!replay && sink is not null && delivery is not null)
            {
                EventStoreSubscriberPoisonOutcome observation = await sink.ObserveAsync(delivery, null, cancellationToken)
                    .ConfigureAwait(false);
                if (observation == EventStoreSubscriberPoisonOutcome.Retained)
                {
                    return Results.Ok();
                }

                if (observation != EventStoreSubscriberPoisonOutcome.Retryable)
                {
                    EventStoreDomainEventsDeliveryLog.Retryable(logger, "poison-precheck-conflict", delivery.Id);
                    return MapProcessingResult(EventStoreDomainEventProcessingResult.RetryableContentConflict);
                }
            }

            TimeProvider clock = services.GetService<TimeProvider>() ?? TimeProvider.System;
            bool expired = !replay && options.MaximumDeliveryAge is { } maximumAge
                && clock.GetUtcNow() - envelope.Timestamp >= maximumAge;
            EventStoreDomainEventProcessingResult result;
            try
            {
                result = await processor.ProcessAsync(envelope, !expired, cancellationToken).ConfigureAwait(false);
            }
            catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
            {
                EventStoreDomainEventsDeliveryLog.Failed(logger, "processing-failed", delivery?.Id, ex.GetType().Name);
                if (sink is null)
                {
                    return Results.StatusCode(StatusCodes.Status500InternalServerError);
                }

                return await RecordFailureAsync(sink, delivery, options,
                    expired ? EventStoreSubscriberFailureReason.DeliveryAgeExceeded : EventStoreSubscriberFailureReason.ProcessingFailure,
                    retryable: !expired, replay, logger, cancellationToken).ConfigureAwait(false);
            }

            if (result is EventStoreDomainEventProcessingResult.Processed or EventStoreDomainEventProcessingResult.Duplicate)
            {
                if (replay)
                {
                    context.Response.Headers[DevelopmentSubscriberPoisonSink.OutcomeHeader] = "handled";
                }
                else if (result == EventStoreDomainEventProcessingResult.Processed && delivery is not null)
                {
                    context.Features.Set(new EventStoreSubscriptionProcessed(delivery.TopicName,
                        delivery.SubscriptionRoute, envelope.TenantId));
                }

                return Results.Ok();
            }

            if (!expired && !replay && await AllowsSkipAsync(context, options, result, cancellationToken).ConfigureAwait(false))
            {
                return Results.Ok();
            }

            // A conflicting delivery must not take over the Operations identity of an already
            // admitted envelope. Keep it retryable rather than poisoning exact redelivery.
            if (result == EventStoreDomainEventProcessingResult.RetryableContentConflict)
            {
                return MapProcessingResult(result);
            }

            // Another attempt may own the marker, so expiry never relabels a concurrent or conflicting attempt.
            (EventStoreSubscriberFailureReason reason, bool retryable) = expired
                && result is not EventStoreDomainEventProcessingResult.RetryableInProgress
                ? (EventStoreSubscriberFailureReason.DeliveryAgeExceeded, false) : result switch
            {
                EventStoreDomainEventProcessingResult.SkippedUnknownEventType => (EventStoreSubscriberFailureReason.UnknownEventType, false),
                EventStoreDomainEventProcessingResult.SkippedNoHandlers => (EventStoreSubscriberFailureReason.NoHandlers, false),
                EventStoreDomainEventProcessingResult.SkippedAggregateMismatch => (EventStoreSubscriberFailureReason.AggregateMismatch, false),
                EventStoreDomainEventProcessingResult.FailedInvalidPayload => (EventStoreSubscriberFailureReason.InvalidPayload, false),
                EventStoreDomainEventProcessingResult.DeliveryAgeExceeded => (EventStoreSubscriberFailureReason.DeliveryAgeExceeded, false),
                EventStoreDomainEventProcessingResult.RetryableCapabilityMismatch => (EventStoreSubscriberFailureReason.CapabilityUnavailable, true),
                _ => (EventStoreSubscriberFailureReason.MarkerPending, true),
            };
            return await RecordFailureAsync(sink, delivery, options, reason, retryable, replay, logger, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
        {
            EventStoreDomainEventsDeliveryLog.Failed(logger, "delivery-unavailable", delivery?.Id, ex.GetType().Name);
            return Results.StatusCode(StatusCodes.Status503ServiceUnavailable);
        }
    }

    private static async Task<IResult> RecordFailureAsync(IEventStoreSubscriberPoisonSink? sink, EventStoreSubscriberDelivery? delivery,
        EventStoreDomainEventsOptions options, EventStoreSubscriberFailureReason reason, bool retryable, bool replay, ILogger logger,
        CancellationToken cancellationToken)
    {
        EventStoreSubscriberPoisonOutcome? outcome = !replay && sink is not null && delivery is not null
            ? await sink.ObserveAsync(delivery, new EventStoreSubscriberFailure(reason, retryable, options.MaximumDeliveryAttempts),
                cancellationToken).ConfigureAwait(false)
            : null;
        if (outcome == EventStoreSubscriberPoisonOutcome.Retained)
        {
            return Results.Ok();
        }

        string reasonCode = outcome switch
        {
            EventStoreSubscriberPoisonOutcome.Retryable => "failure-retryable",
            null when replay => "replay-not-handled",
            null => "poison-sink-unavailable",
            _ => "poison-observation-conflict",
        };
        EventStoreDomainEventsDeliveryLog.NotRetained(logger, reasonCode, reason.ToString(), delivery?.Id ?? "unadmitted");
        return Results.StatusCode(StatusCodes.Status503ServiceUnavailable);
    }

    private static async Task<bool> AllowsSkipAsync(HttpContext context, EventStoreDomainEventsOptions options,
        EventStoreDomainEventProcessingResult result, CancellationToken cancellationToken)
    {
        EventStoreSubscriptionSkipPolicy skip = result switch
        {
            EventStoreDomainEventProcessingResult.SkippedUnknownEventType => EventStoreSubscriptionSkipPolicy.UnknownEventType,
            EventStoreDomainEventProcessingResult.SkippedNoHandlers => EventStoreSubscriptionSkipPolicy.NoHandlers,
            EventStoreDomainEventProcessingResult.SkippedAggregateMismatch => EventStoreSubscriptionSkipPolicy.AggregateMismatch,
            _ => EventStoreSubscriptionSkipPolicy.None,
        };
        if (skip == EventStoreSubscriptionSkipPolicy.None || (options.AcknowledgedSkips & skip) == 0
            || context.GetEndpoint() is not RouteEndpoint route
            || DomainRouteCatalogSidecarMetadata.ObserveEndpoint(route) is not { } observed
            || context.RequestServices.GetService<IRouteCatalogAuthority>() is not { } authority)
        {
            return false;
        }

        RouteCatalogDispatchLease lease = await authority.AcquireAsync(cancellationToken).ConfigureAwait(false);
        await using (lease.ConfigureAwait(false))
        {
            return lease.Snapshot.LocalAppId is { } localAppId && lease.Snapshot.AuxiliaryOperations.Any(operation =>
                operation.AppId == localAppId && operation.Method == options.SubscriptionRoute.TrimStart('/')
                && operation.Operation == DomainRouteCatalogSidecarMetadata.Operation && operation.Sidecar == observed);
        }
    }

    private static string? Header(HttpContext context, string name)
        => context.Request.Headers.TryGetValue(name, out var values) && values.Count == 1 ? values[0] : null;

    internal static IResult MapProcessingResult(EventStoreDomainEventProcessingResult result)
        => result switch
        {
            EventStoreDomainEventProcessingResult.Processed or EventStoreDomainEventProcessingResult.Duplicate => Results.Ok(),
            EventStoreDomainEventProcessingResult.RetryableInProgress => Results.StatusCode(StatusCodes.Status500InternalServerError),
            _ => Results.StatusCode(StatusCodes.Status503ServiceUnavailable),
        };
}
