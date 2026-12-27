using Dapr.Actors.Client;
using Dapr.Actors.Runtime;
using Dapr.Client;

using Hexalith.EventStore.Client.Registration;
using Hexalith.EventStore.HealthChecks;
using Hexalith.EventStore.Operations.Actors;
using Hexalith.EventStore.Operations.Configuration;
using Hexalith.EventStore.Operations.Endpoints;
using Hexalith.EventStore.Operations.Replay;
using Hexalith.EventStore.Operations.Routing;
using Hexalith.EventStore.Operations.Security;
using Hexalith.EventStore.Operations.Telemetry;
using Hexalith.EventStore.ServiceDefaults.Authentication;
using Hexalith.EventStore.ServiceDefaults;

using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Options;

WebApplicationBuilder builder = WebApplication.CreateBuilder(args);
if (!builder.Environment.IsDevelopment()
    && builder.Configuration.GetValue<bool>($"{EventStoreOperationsOptions.SectionName}:IsolatedSubscriberRecovery"))
{
    throw new InvalidOperationException("Subscriber recovery requires a qualified Operations profile.");
}
_ = DaprAppChannelSecurity.ValidateConfiguration(
    builder.Environment,
    builder.Configuration[DaprAppChannelSecurity.ConfigurationKey]);

builder.AddServiceDefaults();
builder.Services.AddEventStoreDaprReadiness();
builder.Services.AddDaprClient();
builder.Services.AddKeyedSingleton(
    DaprActorPlacementProbe.HttpClientKey,
    static (_, _) => DaprActorPlacementProbe.CreateHttpClient());
builder.Services.AddSingleton<IDaprActorPlacementProbe>(static sp => new DaprActorPlacementProbe(
    sp.GetRequiredKeyedService<HttpClient>(DaprActorPlacementProbe.HttpClientKey),
    sp.GetRequiredService<IConfiguration>()));
string operationsActorStore = builder.Configuration["EventStore:Actors:StateStoreName"] is { } configuredActorStore
    && !string.IsNullOrWhiteSpace(configuredActorStore)
    ? configuredActorStore.Trim()
    : "operations-statestore";
builder.Services.AddHealthChecks()
    .AddCheck<DaprActorPlacementHealthCheck>("dapr-actor-placement", tags: ["ready"], timeout: TimeSpan.FromSeconds(3))
    .Add(new HealthCheckRegistration("dapr-actor-store",
        sp => new DaprStateStoreHealthCheck(sp.GetRequiredService<DaprClient>(), operationsActorStore),
        HealthStatus.Unhealthy, ["ready"], TimeSpan.FromSeconds(3)));
builder.Services.AddOperationsHttpSecurity();
builder.Services.AddDevelopmentOperationsCatalog(builder.Configuration);
builder.Services.AddHttpClient();
builder.Services.AddDataProtection();
builder.Services.AddEventStoreQueryCursorCodec("eventstore-operations/dead-letters");
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton<EventStoreOperationsTelemetry>();
builder.Services.AddSingleton<IDeadLetterReplayTransport, DaprDeadLetterReplayTransport>();
builder.Services.AddSingleton<IValidateOptions<EventStoreOperationsOptions>, EventStoreOperationsOptionsValidator>();
_ = builder.Services
    .AddOptions<EventStoreOperationsOptions>()
    .Bind(builder.Configuration.GetSection(EventStoreOperationsOptions.SectionName))
    .ValidateOnStart();
builder.Services.AddActors(actorOptions =>
{
    actorOptions.UseJsonSerialization = true;
    actorOptions.Actors.RegisterActor<DeadLetterDrainActor>(DeadLetterDrainActor.ActorTypeName);
});
// Operations records are JSON contracts. The default typed proxy uses DataContract
// serialization and cannot carry the actor's positional records and read-only lists.
builder.Services.AddSingleton<IActorProxyFactory>(_ => new ActorProxyFactory(new ActorProxyOptions { UseJsonSerialization = true }));
builder.Services.AddHostedService<DeadLetterBacklogReconciler>();

WebApplication app = builder.Build();
app.UseRouting();
app.UseEventStoreHttpHostSecurity();
app.UseAuthentication();
app.UseAuthorization();
app.UseOperationsHumanRelayScope();
app.UseDevelopmentOperationsCatalog();

app.MapDefaultEndpoints();
app.MapDeadLetterOperations();
app.MapSubscribeHandler().RequireEventStoreChannel();
app.MapActorsHandlers().RequireEventStoreChannel();

await app.RunAsync().ConfigureAwait(false);

/// <summary>
/// Entry point exposed for focused host tests.
/// </summary>
public partial class Program;
