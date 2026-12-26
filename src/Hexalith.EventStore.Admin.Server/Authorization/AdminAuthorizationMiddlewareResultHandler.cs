using System.Text.Json;

using Hexalith.EventStore.Admin.Abstractions.Audit;
using Hexalith.EventStore.Admin.Server.Audit;
using Hexalith.EventStore.Admin.Server.Controllers;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Authorization.Policy;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Primitives;
using Microsoft.Net.Http.Headers;

namespace Hexalith.EventStore.Admin.Server.Authorization;

/// <summary>
/// Normalizes Admin API authorization failures into bounded, identifier-free Problem Details.
/// </summary>
public sealed class AdminAuthorizationMiddlewareResultHandler : IAuthorizationMiddlewareResultHandler {
    private static readonly AuthorizationMiddlewareResultHandler DefaultHandler = new();
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    private readonly IAuthorizationMiddlewareResultHandler _hostHandler;

    /// <summary>
    /// Creates a normalizer with framework behavior for other endpoints.
    /// </summary>
    public AdminAuthorizationMiddlewareResultHandler() : this(DefaultHandler) {
    }

    /// <summary>
    /// Creates a normalizer preserving the host's existing authorization behavior.
    /// </summary>
    /// <param name="hostHandler">The previously effective host result handler.</param>
    public AdminAuthorizationMiddlewareResultHandler(IAuthorizationMiddlewareResultHandler hostHandler) {
        ArgumentNullException.ThrowIfNull(hostHandler);
        _hostHandler = hostHandler;
    }

    /// <inheritdoc/>
    public async Task HandleAsync(
        RequestDelegate next,
        HttpContext context,
        AuthorizationPolicy policy,
        PolicyAuthorizationResult authorizeResult) {
        ArgumentNullException.ThrowIfNull(next);
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(policy);
        ArgumentNullException.ThrowIfNull(authorizeResult);

        if (authorizeResult.Succeeded || !IsAdminEndpoint(context)) {
            await _hostHandler.HandleAsync(next, context, policy, authorizeResult).ConfigureAwait(false);
            return;
        }

        StringValues authenticateHeaders = await DiscardSchemeResponseAsync(
            next,
            context,
            policy,
            authorizeResult).ConfigureAwait(false);

        context.Response.Clear();
        context.Response.StatusCode = authorizeResult.Challenged
            ? StatusCodes.Status401Unauthorized
            : StatusCodes.Status403Forbidden;
        context.Response.ContentType = "application/problem+json";
        if (authenticateHeaders.Count > 0) {
            context.Response.Headers[HeaderNames.WWWAuthenticate] = authenticateHeaders;
        }

        ProblemDetails problem = AdminAuthorizationDenial.Create(context, context.Response.StatusCode);

        ControllerActionDescriptor? descriptor = context.GetEndpoint()?.Metadata.GetMetadata<ControllerActionDescriptor>();
        if (descriptor is not null) {
            IAdminMutationAuditCoordinator? coordinator = context.RequestServices?.GetService<IAdminMutationAuditCoordinator>();
            if (coordinator is not null) {
                string reasonCode = authorizeResult.Challenged
                    ? AdminAuditReasonCodes.Unauthenticated
                    : AdminAuditReasonCodes.ForbiddenPolicy;
                await coordinator.RecordDenialAsync(
                    context,
                    descriptor.ControllerTypeInfo.Name,
                    descriptor.MethodInfo.Name,
                    context.Response.StatusCode,
                    reasonCode,
                    validatedAuthorizedTenantId: null,
                    context.RequestAborted).ConfigureAwait(false);
            }
        }

        await JsonSerializer.SerializeAsync(
            context.Response.Body,
            problem,
            JsonOptions,
            context.RequestAborted).ConfigureAwait(false);
    }

    private static async Task<StringValues> DiscardSchemeResponseAsync(
        RequestDelegate next,
        HttpContext context,
        AuthorizationPolicy policy,
        PolicyAuthorizationResult authorizeResult) {
        Stream originalBody = context.Response.Body;
        context.Response.Body = Stream.Null;
        try {
            await DefaultHandler.HandleAsync(next, context, policy, authorizeResult).ConfigureAwait(false);
            return context.Response.Headers.WWWAuthenticate;
        }
        finally {
            context.Response.Body = originalBody;
        }
    }

    private static bool IsAdminEndpoint(HttpContext context) {
        ControllerActionDescriptor? descriptor = context.GetEndpoint()?.Metadata.GetMetadata<ControllerActionDescriptor>();
        return descriptor?.ControllerTypeInfo.Assembly == typeof(AdminStreamsController).Assembly;
    }
}
