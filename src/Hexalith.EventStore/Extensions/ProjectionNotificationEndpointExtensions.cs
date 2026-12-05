using System.Reflection;

using Hexalith.EventStore.Controllers;
using Hexalith.EventStore.ServiceDefaults.Authentication;
using Hexalith.EventStore.ServiceDefaults.Routing;

using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Mvc.Controllers;

namespace Hexalith.EventStore.Extensions;

/// <summary>Supports the retired projection notification endpoint in package-composed gateway hosts.</summary>
public static class ProjectionNotificationEndpointExtensions
{
    private static readonly MethodInfo? _retiredMethod =
        typeof(ProjectionNotificationController).GetMethod(nameof(ProjectionNotificationController.OnProjectionChanged));

    /// <summary>Determines whether the routed HTTP request targets the exact retired projection notification action.</summary>
    /// <param name="context">The routed HTTP request context.</param>
    /// <returns><see langword="true"/> when the request targets <see cref="ProjectionNotificationController.OnProjectionChanged"/>; otherwise, <see langword="false"/>.</returns>
    internal static bool IsRetiredProjectionNotificationRequest(HttpContext context) =>
        HttpMethods.IsPost(context.Request.Method)
        && context.GetEndpoint() is RouteEndpoint endpoint
        && endpoint.RoutePattern.RawText == "projections/changed"
        && endpoint.Metadata.GetMetadata<ControllerActionDescriptor>() is { } action
        && action.ControllerTypeInfo.AsType() == typeof(ProjectionNotificationController)
        && action.MethodInfo == _retiredMethod
        && DevelopmentTechnicalHttpTransport.ExecutesAction(endpoint.RequestDelegate, action);

    /// <summary>Refuses authorized deliveries to the retired projection notification action without reading the request body.</summary>
    /// <param name="app">The gateway application.</param>
    /// <remarks>Call after routing, authentication, and authorization, and before CloudEvents or other body-processing middleware.</remarks>
    public static void UseRetiredProjectionNotificationRefusal(this WebApplication app)
    {
        ArgumentNullException.ThrowIfNull(app);
        app.Use(async (context, next) =>
        {
            if (IsRetiredProjectionNotificationRequest(context)
                && (await context.AuthenticateAsync(EventStoreWorkloadAuthenticationDefaults.SidecarChannelScheme).ConfigureAwait(false)).Succeeded)
            {
                context.Response.StatusCode = StatusCodes.Status404NotFound;
                return;
            }

            await next(context).ConfigureAwait(false);
        });
    }

    /// <summary>Returns the controller mapping unchanged. The retired callback no longer advertises a Dapr topic.</summary>
    /// <param name="endpoints">The mapped gateway controllers.</param>
    /// <param name="services">The actual gateway service provider.</param>
    /// <param name="declarativeSubscriptions">The former subscription-mode option, retained for compatibility.</param>
    /// <returns>The same controller endpoint builder.</returns>
    public static ControllerActionEndpointConventionBuilder WithEventStoreProjectionNotifications(
        this ControllerActionEndpointConventionBuilder endpoints, IServiceProvider services, bool declarativeSubscriptions)
    {
        ArgumentNullException.ThrowIfNull(endpoints);
        ArgumentNullException.ThrowIfNull(services);
        return endpoints;
    }
}
