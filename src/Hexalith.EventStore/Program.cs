using Hexalith.EventStore;
using Hexalith.EventStore.Extensions;
using Hexalith.EventStore.HealthChecks;
using Hexalith.EventStore.Middleware;
using Hexalith.EventStore.OpenApi;
using Hexalith.EventStore.Server.Configuration;
using Hexalith.EventStore.ServiceDefaults;
using Hexalith.EventStore.ServiceDefaults.Authentication;
using Hexalith.EventStore.SignalRHub;

using Microsoft.AspNetCore.Server.Kestrel.Core;

WebApplicationBuilder builder = WebApplication.CreateBuilder(args);

builder.AddServiceDefaults();
builder.Services.AddDaprClient();
static string ConfiguredStoreName(string? configured, string fallback)
    => string.IsNullOrWhiteSpace(configured) ? fallback : configured.Trim();

builder.Services.AddHealthChecks()
    .AddEventStoreDaprHealthChecks(
        stateStoreName: ConfiguredStoreName(builder.Configuration["EventStore:CommandStatus:StateStoreName"], "statestore"),
        pubSubName: ConfiguredStoreName(builder.Configuration["EventStore:Publisher:PubSubName"], "pubsub"),
        configStoreName: ConfiguredStoreName(builder.Configuration["EventStore:RateLimiting:ConfigurationStoreName"], "configstore"),
        actorStoreName: ConfiguredStoreName(builder.Configuration["EventStore:Actors:StateStoreName"], "statestore"))
    .AddEventStoreAppChannelTokenHealthCheck();
builder.Services.AddEventStore();
builder.Services.AddSingleton(new JwtResourceReceiver(Microsoft.AspNetCore.Authentication.JwtBearer.JwtBearerDefaults.AuthenticationScheme));
builder.Services.AddSingleton(new JwtResourceReceiver(Hexalith.EventStore.Authentication.DaprInternalAuthenticationOptions.SchemeName));
builder.Services.AddEventStoreJwtInventory();
builder.Services.AddEventStoreServer(builder.Configuration);
builder.Services.AddEventStoreDomainQueryRouting();
if (!string.IsNullOrEmpty(builder.Configuration["EventStore:RouteCatalog:DevelopmentBootstrap:CatalogPath"]))
    Hexalith.EventStore.Server.Routing.RunScopedRouteCatalogGateway.AddEventStoreRunScopedCatalogGateway(builder.Services, builder.Configuration);
builder.Services.AddEventStoreSignalR(builder.Configuration);
#if PRIVATE_CATALOG_INVOCATION_PROOF
Hexalith.EventStore.Testing.CatalogInvocation.CatalogInvocationServiceCollectionExtensions.AddPrivateCatalogInvocation(
    builder.Services, builder.Configuration, builder.Environment);
Hexalith.EventStore.Testing.OriginalSource.SyntheticOriginalSourceServiceCollectionExtensions.AddPrivateSyntheticOriginalSource(
    builder.Services, builder.Configuration, builder.Environment);
#else
if (builder.Configuration.GetValue<bool>("EventStore:Testing:CatalogInvocation:Enabled")
    || builder.Configuration.GetValue<bool>("EventStore:Testing:OriginalSource:Enabled"))
    throw new InvalidOperationException("Private catalog invocation requires an explicitly selected Debug proof build.");
#endif

bool workloadAuthorityEnabled = builder.Configuration.GetValue<bool>("Authentication:WorkloadAuthority:Enabled");
if (workloadAuthorityEnabled)
{
    builder.Services.AddEventStoreWorkloadBindingAuthority(builder.Configuration);
}

WebApplication app = builder.Build();

// Middleware order per architecture: CorrelationIdMiddleware FIRST (before everything)
app.UseMiddleware<CorrelationIdMiddleware>();
app.UseExceptionHandler();
app.MapDefaultEndpoints();
app.UseRouting();
app.UseAuthentication();
app.UseRateLimiter();

// OpenAPI/Swagger UI (gated by configuration, H13)
if (app.Configuration.GetValue("EventStore:OpenApi:Enabled", true)) {
    _ = app.MapOpenApi().RequireAuthorization(EventStoreHttpHostSecurityExtensions.HumanPolicy);
    _ = app.UseEventStoreHumanSurface("/swagger");
    _ = app.UseSwaggerUI(options => {
        options.SwaggerEndpoint("/openapi/v1.json", "Hexalith EventStore API v1");
        options.RoutePrefix = "swagger";
    });
}

app.UseEventStoreHttpHostSecurity();
app.UseAuthorization();
#if !PUBLISHED_GATEWAY_HOSTED_TESTS
app.UseRetiredProjectionNotificationRefusal();
#endif
if (!string.IsNullOrEmpty(app.Configuration["EventStore:RouteCatalog:DevelopmentBootstrap:CatalogPath"]))
{
    if (Hexalith.EventStore.ServiceDefaults.Routing.TechnicalHttpRouteCatalogReceiver.IsEnabled(app.Configuration))
        Hexalith.EventStore.ServiceDefaults.Routing.TechnicalHttpRouteCatalogReceiver.UseDevelopmentTechnicalHttpCatalogReceiver(app,
            Hexalith.EventStore.Server.Routing.RunScopedRouteCatalogGateway.Operation);
    else
        Hexalith.EventStore.ServiceDefaults.Routing.FiniteRouteCatalogReceiver.UseFiniteDevelopmentRouteCatalogReceiver(app,
            Hexalith.EventStore.Server.Routing.RunScopedRouteCatalogGateway.Operation);
}
app.UseCloudEvents();

bool declarativeSubscriptions = app.Configuration.GetValue<bool>("Dapr:DeclarativeSubscriptions");
app.MapControllers().WithEventStoreProjectionNotifications(app.Services, declarativeSubscriptions);
app.MapErrorReferences();
app.MapApiVersionFallback();
if (!declarativeSubscriptions)
{
    app.MapSubscribeHandler().RequireEventStoreChannel();
}
app.MapActorsHandlers()
    .WithMetadata(EventStoreActorCallbackEndpointMetadata.Instance)
    .RequireEventStoreChannel();
if (workloadAuthorityEnabled)
{
    app.MapEventStoreWorkloadBindingAuthority();
}
app.MapApplicationRuntimeProofEndpoints();

// SignalR hub for real-time projection change notifications (conditional)
SignalROptions? signalROptions = app.Configuration
    .GetSection("EventStore:SignalR")
    .Get<SignalROptions>();

if (signalROptions?.Enabled == true) {
    _ = app.MapHub<ProjectionChangedHub>(ProjectionChangedHub.HubPath)
        .RequireAuthorization(EventStoreHttpHostSecurityExtensions.HumanPolicy);
    _ = app.MapSignalRRuntimeProofEndpoints();
}

// Configure global request body size limit (1MB)
app.Lifetime.ApplicationStarted.Register(() => {
    KestrelServerOptions? kestrelOptions = app.Services.GetService<Microsoft.AspNetCore.Server.Kestrel.Core.KestrelServerOptions>();
    _ = kestrelOptions?.Limits.MaxRequestBodySize = 1_048_576;
});

app.Run();

/// <summary>
/// Entry point class, made partial for WebApplicationFactory test access.
/// </summary>
public partial class Program;
