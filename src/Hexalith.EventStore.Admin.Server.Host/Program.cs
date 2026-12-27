using Hexalith.EventStore.Admin.Server.Host;
using Hexalith.EventStore.Admin.Server.Authorization;
using Microsoft.AspNetCore.Authorization;

using Hexalith.EventStore.ServiceDefaults.Authentication;

using Hexalith.EventStore.Admin.Server.Configuration;
using Hexalith.EventStore.Admin.Server.Controllers;
using Hexalith.EventStore.Admin.Server.Host.Authentication;
using Hexalith.EventStore.Admin.Server.Host.Middleware;
using Hexalith.EventStore.Admin.Server.Services;
using Hexalith.EventStore.ServiceDefaults;
using Hexalith.EventStore.ServiceDefaults.Routing;

using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.Extensions.Options;

WebApplicationBuilder builder = WebApplication.CreateBuilder(args);

builder.AddServiceDefaults();
bool compatibility = builder.Configuration["AdminServer:Profile"] switch
{
    "Compatibility" => true,
    null or "InvocationOnly" => false,
    _ => throw new InvalidOperationException("Unknown AdminServer profile."),
};
bool technicalAdmin = compatibility && builder.Configuration["EventStore:RouteCatalog:DevelopmentBootstrap:Role"] == "admin-receiver";
builder.Services.AddProblemDetails();
if (compatibility)
{
    builder.Services.AddDaprClient();
    builder.Services.AddAdminApi(builder.Configuration);
    builder.Services.AddHealthChecks().AddCheck<AdminStoreReadinessCheck>(
        "dapr-statestore", tags: ["ready"], timeout: TimeSpan.FromSeconds(3));
    if (technicalAdmin) builder.Services.AddEventStoreDevelopmentAdminCatalog(builder.Configuration);
    else builder.Services.AddEventStoreDevelopmentCallerCatalog(builder.Configuration, "eventstore-admin");
    builder.Services.AddHttpContextAccessor();
    builder.Services.AddScoped<IAdminAuthContext, HttpContextAdminAuthContext>();
    builder.Services.AddControllers().AddApplicationPart(typeof(AdminStreamsController).Assembly);
}
else
{
    builder.Services.AddEventStoreWorkloadAssertionIssuer(options =>
    {
        options.Workload = "eventstore-admin";
        options.LifetimeSeconds = 120;
    });
    builder.Services.AddKeyedSingleton<HttpMessageHandler>(ActivityInvocation.ClientKey, (_, _) =>
        new SocketsHttpHandler
        {
            AllowAutoRedirect = false,
            UseCookies = false,
            UseProxy = false,
            MaxResponseDrainSize = 0,
        });
    builder.Services.AddKeyedSingleton<HttpClient>(ActivityInvocation.ClientKey, (provider, key) =>
        AdminInvocationHandler.CreateClient(provider.GetRequiredService<IConfiguration>(),
            provider.GetRequiredService<IWorkloadAssertionIssuer>(),
            provider.GetRequiredKeyedService<HttpMessageHandler>(key)));
    builder.Services.AddSingleton<ActivityInvocation>();
    builder.Services.AddHealthChecks().AddCheck<ActivityInvocation>("eventstore-owner", tags: ["ready"]);
}

builder.Services
    .AddOptions<AdminServerAuthenticationOptions>()
    .BindConfiguration("Authentication:JwtBearer")
    .ValidateOnStart();
builder.Services.AddSingleton<IValidateOptions<AdminServerAuthenticationOptions>, ValidateAdminServerAuthenticationOptions>();
builder.Services.AddSingleton<IConfigureOptions<JwtBearerOptions>, ConfigureJwtBearerOptions>();
builder.Services
    .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer();

builder.Services.AddEventStoreHttpHostSecurity();
builder.Services.AddEventStoreJwtInventory();
if (compatibility)
{
    builder.Services.PostConfigure<AuthorizationOptions>(options =>
    {
        foreach (string name in new[] { AdminAuthorizationPolicies.ReadOnly, AdminAuthorizationPolicies.Operator, AdminAuthorizationPolicies.Admin })
        {
            options.AddPolicy(name, new AuthorizationPolicyBuilder(options.GetPolicy(name)!)
                .Combine(EventStoreHttpHostSecurityExtensions.CreateHumanPolicy()).Build());
        }
    });
}

WebApplication app = builder.Build();

app.UseMiddleware<CorrelationIdMiddleware>();
app.UseExceptionHandler();
app.MapDefaultEndpoints();
app.UseRouting();
app.UseAuthentication();
if (compatibility)
{
    app.UseMiddleware<AdminRequestBodySizeMiddleware>();
}
else
{
    if (app.Configuration.GetSection("AdminServer").GetChildren().Any(section =>
        section.Key.Equals("StateStoreName", StringComparison.OrdinalIgnoreCase)
        || section.Key.Equals("EventStoreDaprHttpEndpoint", StringComparison.OrdinalIgnoreCase)))
    {
        throw new InvalidOperationException("InvocationOnly forbids state-store and owner-sidecar settings.");
    }

    app.Use(async (context, next) =>
    {
        context.Response.Headers.CacheControl = "no-store";
        await next(context).ConfigureAwait(false);
        if (!context.Response.HasStarted && context.Response.StatusCode is 401 or 403)
        {
            await ActivityInvocation.Failure(context, context.Response.StatusCode).ExecuteAsync(context).ConfigureAwait(false);
        }
    });
}

// Admin API discovery is a local-development aid. Configuration cannot expose it outside Development.
if (compatibility && app.Environment.IsDevelopment()
    && bool.TryParse(app.Configuration["EventStore:Admin:OpenApi:Enabled"], out bool openApiEnabled)
    && openApiEnabled) {
    _ = app.MapOpenApi().RequireAuthorization(EventStoreHttpHostSecurityExtensions.HumanPolicy);
    _ = app.UseEventStoreHumanSurface("/swagger");
    _ = app.UseSwaggerUI(options => {
        options.SwaggerEndpoint("/openapi/v1.json", "Hexalith EventStore Admin API v1");
        options.RoutePrefix = "swagger";
    });
}

app.UseEventStoreHttpHostSecurity();
app.UseAuthorization();
if (compatibility)
{
    app.MapControllers();
    if (technicalAdmin) app.UseEventStoreDevelopmentAdminCatalog();
    else app.UseEventStoreDevelopmentCallerCatalog();
}
else
{
    app.MapGet("/api/v1/admin/streams/GetRecentlyActiveStreams",
        (HttpContext context, ActivityInvocation owner) => owner.ReadAsync(context))
        .RequireAuthorization(EventStoreHttpHostSecurityExtensions.HumanPolicy);
}

app.Run();

/// <summary>
/// Entry point class, made partial for WebApplicationFactory test access.
/// </summary>
public partial class Program;
