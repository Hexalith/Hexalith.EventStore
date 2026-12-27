using System.Collections.Concurrent;
using System.Text.Json;

using Dapr.Client;

using Hexalith.EventStore.Client.Registration;
using Hexalith.EventStore.Contracts.Routing;
using Hexalith.EventStore.DomainService;
using Hexalith.EventStore.Sample.Counter.Events;
using Hexalith.EventStore.ServiceDefaults.Routing;
using Hexalith.EventStore.TestSubscriber;

const int MaxRetainedEvents = 256;

WebApplicationBuilder builder = WebApplication.CreateBuilder(args);
string topic = builder.Configuration["EVENTSTORE_TEST_SUBSCRIBER_TOPIC"]?.Trim()
    ?? "tenant-a.counter.events";
string route = "/events/" + topic.Replace('.', '-');
_ = builder.AddEventStoreDomainService();
builder.Services.AddHealthChecks().AddEventStoreDomainStateStoreHealthCheck(
    "subscriber", ProofCounterHandler.EffectStore, tags: ["ready"]);
_ = builder.Services.AddEventStoreDevelopmentRouteCatalogBootstrap(builder.Configuration, async (services, cancellationToken) =>
{
    var fence = services.GetRequiredService<FiniteRouteCatalogReceiver>();
    await fence.WaitForCaptureAsync(cancellationToken).ConfigureAwait(false);
    var observed = fence.Observe();
    var subscription = observed.Endpoints.Single(endpoint => endpoint.Admitted && endpoint.Sidecar is not null);
    string appId = builder.Configuration["EventStore:DomainService:AppId"]
        ?? throw new InvalidOperationException("The private runner must select the subscriber app identity.");
    var operation = new RouteCatalogAuxiliaryOperation(appId, subscription.Pattern.TrimStart('/'),
        subscription.Operation!, "eventstore-subscriber") { Sidecar = subscription.Sidecar };
    var actual = await DevelopmentRouteCatalogInputs.CaptureAsync(builder.Configuration, appId,
        [], [], [], [], [operation], cancellationToken).ConfigureAwait(false);
    return actual with { ReceiverSurface = observed };
});
_ = builder.Services.AddEventStoreDomainEvents(typeof(CounterIncremented).Assembly, options =>
{
    options.TopicName = topic;
    options.SubscriptionRoute = route;
    options.MarkerStateStoreName = ProofCounterHandler.EffectStore;
});
_ = builder.Services.AddDaprEventStoreDomainEventMarkerStore();
_ = builder.Services.AddEventStoreDomainEventHandler<CounterIncremented, ProofCounterHandler>();

WebApplication app = builder.Build();
var receivedEvents = new ConcurrentQueue<ReceivedPubSubEvent>();

// Observe the incoming wire identity and callback outcome. The actual acknowledgement
// and handler invocation belong exclusively to the SDK route below.
app.Use(async (context, next) =>
{
    if (!HttpMethods.IsPost(context.Request.Method) || context.Request.Path != route)
    {
        await next(context).ConfigureAwait(false);
        return;
    }

    context.Request.EnableBuffering();
    ReceivedPubSubEvent? observation = null;
    try
    {
        using JsonDocument document = await JsonDocument.ParseAsync(
            context.Request.Body, cancellationToken: context.RequestAborted).ConfigureAwait(false);
        observation = ReceivedPubSubEvent.Observe(document.RootElement);
    }
    catch (JsonException)
    {
        // Leave malformed delivery disposition to the production endpoint.
    }
    finally
    {
        context.Request.Body.Position = 0;
    }

    await next(context).ConfigureAwait(false);
    if (observation is not null)
    {
        receivedEvents.Enqueue(observation with { StatusCode = context.Response.StatusCode });
        while (receivedEvents.Count > MaxRetainedEvents && receivedEvents.TryDequeue(out _))
        {
        }
    }
});

_ = app.UseEventStoreDomainService();

_ = app.MapGet("/events", (string? correlationId) => Results.Ok(receivedEvents
        .Where(e => string.IsNullOrWhiteSpace(correlationId) || e.CorrelationId == correlationId)
        .OrderBy(e => e.ReceivedAt).ToArray())).RequireEventStoreSidecarChannel();

_ = app.MapGet("/effects", async (HttpRequest request, string source, string id, DaprClient dapr) =>
{
    PersistedSubscriberEffect? effect = await dapr.GetStateAsync<PersistedSubscriberEffect?>(
        ProofCounterHandler.EffectStore, ProofCounterHandler.BuildEffectKey(source, id),
        ConsistencyMode.Strong, cancellationToken: request.HttpContext.RequestAborted).ConfigureAwait(false);
    return effect is null ? Results.NotFound() : Results.Ok(effect);
}).RequireEventStoreSidecarChannel();

await app.RunAsync().ConfigureAwait(false);
