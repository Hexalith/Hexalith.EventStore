using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace Hexalith.EventStore.ServiceDefaults.Authentication;

/// <summary>Shared JWT receiver registration for application and SDK hosts.</summary>
public static class JwtHostServiceExtensions
{
    /// <summary>Registers a validated human bearer and its startup and readiness inventory.</summary>
    public static IServiceCollection AddEventStoreHumanBearer(this IServiceCollection services,
        string section = EventStoreWorkloadAuthenticationDefaults.JwtContractSection, bool setDefault = true)
    {
        ArgumentNullException.ThrowIfNull(services);
        services.AddOptions<JwtBearerAuthenticationOptions>().BindConfiguration(section).ValidateOnStart();
        services.AddSingleton<IValidateOptions<JwtBearerAuthenticationOptions>, ValidateJwtBearerAuthenticationOptions>();
        services.AddSingleton<IConfigureOptions<JwtBearerOptions>, ConfigureJwtBearerAuthenticationOptions>();
        (setDefault ? services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme) : services.AddAuthentication()).AddJwtBearer();
        return services.AddEventStoreJwtInventory();
    }

    /// <summary>Leaves anonymous UI navigation available but rejects invalid or mixed inbound credentials.</summary>
    public static WebApplication UseEventStoreUiBearer(this WebApplication app)
    {
        ArgumentNullException.ThrowIfNull(app);
        app.UseAuthentication();
        app.Use(async (http, next) =>
        {
            if (http.GetEndpoint()?.Metadata.GetMetadata<Routing.RouteCatalogControlEndpointMetadata>() is not null)
            {
                // SDK control endpoints enforce their named workload policy, including the sidecar proof.
                await next(http).ConfigureAwait(false);
                return;
            }

            if (http.Request.Headers.ContainsKey(EventStoreWorkloadAuthenticationDefaults.AssertionHeaderName)
                || (http.Request.Headers.ContainsKey("Authorization")
                    && (http.Request.Headers.Authorization.Count != 1
                        || (await http.AuthenticateAsync(JwtBearerDefaults.AuthenticationScheme).ConfigureAwait(false)).Principal is not { } principal
                        || !EventStoreHttpHostSecurityExtensions.IsHuman(principal))))
            {
                http.Response.StatusCode = StatusCodes.Status401Unauthorized;
                return;
            }

            await next(http).ConfigureAwait(false);
        });
        return app;
    }

    /// <summary>Registers an inventory for hosts with custom named or workload schemes.</summary>
    public static IServiceCollection AddEventStoreJwtInventory(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);
        if (services.Any(descriptor => descriptor.ServiceType == typeof(JwtHostInventory))) return services;

        services.AddSingleton<JwtHostInventory>();
        services.AddSingleton<IHostedService>(provider => provider.GetRequiredService<JwtHostInventory>());
        services.AddHealthChecks().AddCheck<JwtHostInventory>("jwt-contract", tags: ["ready"]);
        return services;
    }
}
