using System.Collections.Concurrent;
using System.Threading.Channels;

using Hexalith.EventStore.Client.Registration;
using Hexalith.EventStore.Client.Subscriptions;
using Hexalith.EventStore.DomainService;
using Hexalith.EventStore.Sample.Counter.Events;
using Hexalith.EventStore.ServiceDefaults.Authentication;

using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.DependencyInjection;

namespace Hexalith.EventStore.Server.LiveSidecar.Tests.Fixtures;

/// <summary>Observes the SDK callbacks from the fixture's real sidecar across host restarts.</summary>
internal sealed class LiveDomainSubscriptions(string messageId) :
    IEventStoreDomainEventHandler<CounterIncremented>, IEventStoreDomainEventHandler<CounterReset>
{
    /// <summary>The unbounded inbound retry policy required for SDK subscriber delivery.</summary>
    internal const string InboundPolicy = """
        apiVersion: dapr.io/v1alpha1
        kind: Resiliency
        metadata:
          name: subscriber-retry
        spec:
          policies:
            retries:
              pubsubRetryInbound:
                policy: exponential
                maxInterval: 30s
                maxRetries: -1
            timeouts:
              subscriberTimeout: 30s
          targets:
            components:
              pubsub:
                inbound:
                  retry: pubsubRetryInbound
                  timeout: subscriberTimeout
        """;

    private readonly Channel<(string? Path, int Status)> _responses = Channel.CreateUnbounded<(string?, int)>();
    private readonly ConcurrentQueue<EventStoreSubscriptionProcessed> _completed = new();
    private int _work;
    private int _tree;

    /// <summary>Gets completed live deliveries excluding retries that failed and duplicate deliveries.</summary>
    internal EventStoreSubscriptionProcessed[] Completed => _completed.ToArray();

    /// <summary>Gets the number of handler attempts by domain.</summary>
    internal (int Work, int Tree) Attempts => (Volatile.Read(ref _work), Volatile.Read(ref _tree));

    /// <summary>Registers protected delivery, durable markers and the two sample handlers.</summary>
    internal void Register(IServiceCollection services)
    {
        services.AddAuthentication().AddEventStoreSidecarChannelScheme();
        services.AddEventStoreWorkloadPolicies(EventStoreWorkloadAuthenticationDefaults.WorkloadScheme, []);
        services.AddEventStoreDomainEvents(typeof(CounterIncremented).Assembly, options =>
        {
            options.TopicName = "work.events";
            options.SubscriptionRoute = "/work/events";
            options.AddDomainSubscription("work-tree");
        });
        services.AddDaprEventStoreDomainEventMarkerStore();
        services.AddSingleton<IEventStoreDomainEventHandler<CounterIncremented>>(this);
        services.AddSingleton<IEventStoreDomainEventHandler<CounterReset>>(this);
    }

    /// <summary>Maps the SDK subscriber surface alongside the fixture's actor endpoints.</summary>
    internal void Map(WebApplication app)
    {
        app.UseCloudEventPubSubNameForwarding();
        app.UseCloudEvents(new Dapr.CloudEventsMiddlewareOptions
        {
            ForwardCloudEventPropertiesAsHeaders = true,
            IncludedCloudEventPropertiesAsHeaders = ["id", "source", "topic", "pubsubname", "type", "specversion"],
        });
        app.Use(async (context, next) =>
        {
            await next(context);
            if (context.Request.Path.Value is "/work/events" or "/work-tree/events"
                && (context.Request.Headers["cloudevent.id"] == messageId || context.Response.StatusCode >= 400))
            {
                if (context.Features.Get<EventStoreSubscriptionProcessed>() is { } processed)
                {
                    _completed.Enqueue(processed);
                }
                _responses.Writer.TryWrite((context.Request.Path.Value, context.Response.StatusCode));
            }
        });
        app.MapEventStoreDomainEvents();
        app.MapSubscribeHandler().RequireEventStoreSidecarChannel();
    }

    /// <summary>Waits for the next observed callback status.</summary>
    internal async Task<(string? Path, int Status)> NextAsync()
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(60));
        return await _responses.Reader.ReadAsync(timeout.Token);
    }

    /// <inheritdoc/>
    public Task HandleAsync(CounterIncremented @event, EventStoreDomainEventContext context, CancellationToken cancellationToken)
    {
        if (context.MessageId != messageId) throw new InvalidOperationException("Unexpected delivery.");
        Interlocked.Increment(ref _work);
        return context.Domain == "work" ? Task.CompletedTask : throw new InvalidOperationException("Wrong work domain.");
    }

    /// <inheritdoc/>
    public Task HandleAsync(CounterReset @event, EventStoreDomainEventContext context, CancellationToken cancellationToken)
    {
        if (context.MessageId != messageId) throw new InvalidOperationException("Unexpected delivery.");
        if (Interlocked.Increment(ref _tree) == 1)
        {
            throw new ConfirmedNoEffectException();
        }
        return context.Domain == "work-tree" ? Task.CompletedTask : throw new InvalidOperationException("Wrong tree domain.");
    }

    private sealed class ConfirmedNoEffectException : Exception, IEventStoreNoEffectDeliveryException;
}
