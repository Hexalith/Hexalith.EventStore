using Hexalith.EventStore.Admin.Abstractions.Audit;
using Hexalith.EventStore.Admin.Abstractions.Services;
using Hexalith.EventStore.Admin.Server.Audit;
using Hexalith.EventStore.Admin.Server.Authorization;
using Hexalith.EventStore.Admin.Server.Controllers;
using Hexalith.EventStore.Admin.Server.OpenApi;
using Hexalith.EventStore.Admin.Server.Services;
using Hexalith.EventStore.Contracts.Routing;
using Hexalith.EventStore.ServiceDefaults.Authentication;

using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using Microsoft.OpenApi;

namespace Hexalith.EventStore.Admin.Server.Configuration;

/// <summary>
/// Extension methods for registering Admin.Server services in the DI container.
/// </summary>
public static class ServiceCollectionExtensions {
    private static readonly object HostAuthorizationHandlerKey = new();
    /// <summary>
    /// Adds the Admin API layer: authorization policies, claims transformation, tenant filter, and admin services.
    /// The host must register the shared HTTP host security policies and the default bearer scheme.
    /// Configure that scheme through <see cref="JwtBearerAuthenticationContract"/> and set its
    /// <c>Events.OnTokenValidated</c> to <see cref="HumanClaimsNormalization.OnHumanTokenValidatedAsync"/>.
    /// Also call <c>AddControllers().AddApplicationPart(typeof(AdminStreamsController).Assembly)</c>.
    /// Claims from a host that omits the validated-human callback do not confer Admin authority.
    /// </summary>
    /// <param name="services">The service collection.</param>
    /// <param name="configuration">The configuration root.</param>
    /// <returns>The service collection for chaining.</returns>
    public static IServiceCollection AddAdminApi(
        this IServiceCollection services,
        IConfiguration configuration) {
        ArgumentNullException.ThrowIfNull(services);
        // 1. Authorization policies (NFR46)
        _ = services.AddAuthorizationBuilder()
            .AddPolicy(AdminAuthorizationPolicies.ReadOnly, policy =>
                policy.AddAuthenticationSchemes("Bearer").RequireAuthenticatedUser()
                    .AddRequirements(new HumanAdminPolicyRequirement(AdminAuthorizationPolicies.ReadOnly)))
            .AddPolicy(AdminAuthorizationPolicies.Operator, policy =>
                policy.AddAuthenticationSchemes("Bearer").RequireAuthenticatedUser()
                    .AddRequirements(new HumanAdminPolicyRequirement(AdminAuthorizationPolicies.Operator)))
            .AddPolicy(AdminAuthorizationPolicies.Admin, policy =>
                policy.AddAuthenticationSchemes("Bearer").RequireAuthenticatedUser()
                    .AddRequirements(new HumanAdminPolicyRequirement(AdminAuthorizationPolicies.Admin)));

        // Retain the previous descriptor and lifetime, and resolve its implementation through
        // a private keyed registration so the normalizer can delegate without resolving itself.
        if (!services.Any(descriptor => descriptor.IsKeyedService && descriptor.ServiceKey == HostAuthorizationHandlerKey)) {
            ServiceDescriptor hostHandler = services.Last(descriptor =>
                descriptor.ServiceType == typeof(IAuthorizationMiddlewareResultHandler) && !descriptor.IsKeyedService);
            ServiceDescriptor preservedHandler = hostHandler.ImplementationInstance is not null
                ? ServiceDescriptor.KeyedSingleton(typeof(IAuthorizationMiddlewareResultHandler), HostAuthorizationHandlerKey, hostHandler.ImplementationInstance)
                : hostHandler.ImplementationFactory is not null
                    ? ServiceDescriptor.DescribeKeyed(typeof(IAuthorizationMiddlewareResultHandler), HostAuthorizationHandlerKey,
                        (provider, _) => hostHandler.ImplementationFactory(provider), hostHandler.Lifetime)
                    : ServiceDescriptor.DescribeKeyed(typeof(IAuthorizationMiddlewareResultHandler), HostAuthorizationHandlerKey,
                        hostHandler.ImplementationType!, hostHandler.Lifetime);
            services.Add(preservedHandler);
            services.Add(ServiceDescriptor.Describe(typeof(IAuthorizationMiddlewareResultHandler),
                provider => new AdminAuthorizationMiddlewareResultHandler(
                    provider.GetRequiredKeyedService<IAuthorizationMiddlewareResultHandler>(HostAuthorizationHandlerKey)),
                hostHandler.Lifetime));
        }

        // 2. Admin claims transformation (maps existing claims to admin roles)
        _ = services.AddTransient<IClaimsTransformation, AdminClaimsTransformation>();

        // 3. Tenant authorization filter
        _ = services.AddScoped<AdminTenantAuthorizationFilter>();

        // 4. Register admin services (from Story 14-2)
        _ = services.AddAdminServer(configuration);

        // 5. OpenAPI document generation (Story 14-5)
        _ = services.AddAdminOpenApi();

        // 6. Support-safe model-validation errors for deferred and state-mutating Admin boundary actions
        // (no caller-input echoing, ULID correlationId, bounded denial audit on mutations)
        // while preserving the host factory elsewhere.
        _ = services.PostConfigure<ApiBehaviorOptions>(options => {
            Func<ActionContext, IActionResult>? previousFactory = options.InvalidModelStateResponseFactory;
            options.InvalidModelStateResponseFactory = context => {
                if (IsDeferredBoundaryAction(context)) {
                    return AdminDeferredOperationResult.BadRequest(
                        context.HttpContext,
                        "Invalid Request",
                        "One or more request parameters are invalid.");
                }

                if (context.ActionDescriptor is ControllerActionDescriptor descriptor
                    && AdminMutationAuditCatalog.IsStateMutating(descriptor.ControllerTypeInfo.Name, descriptor.MethodInfo.Name)) {
                    string? validatedTenant = TryGetAuthorizedTenantFromContext(context);
                    return new AdminAuditDeniedBadRequestResult(
                        descriptor.ControllerTypeInfo.Name,
                        descriptor.MethodInfo.Name,
                        validatedTenant);
                }

                return previousFactory is not null
                    ? previousFactory(context)
                    : new BadRequestObjectResult(new ValidationProblemDetails(context.ModelState));
            };
        });

        return services;
    }

    private static string? TryGetAuthorizedTenantFromContext(ActionContext context) {
        if (context.RouteData.Values.TryGetValue("tenantId", out object? routeTenant)
            && routeTenant is string tenantFromRoute
            && AdminRequestScope.TryAuthorizeTenant(context.HttpContext, tenantFromRoute, out string canonicalRoute)) {
            return canonicalRoute;
        }

        if (context.HttpContext.Request.Query.TryGetValue("tenantId", out var queryTenant)
            && queryTenant.Count == 1
            && AdminRequestScope.TryAuthorizeTenant(context.HttpContext, queryTenant[0], out string canonicalQuery)) {
            return canonicalQuery;
        }

        return null;
    }

    private static bool IsDeferredBoundaryAction(ActionContext context)
        => context.ActionDescriptor is ControllerActionDescriptor descriptor
            && (descriptor.MethodInfo.IsDefined(typeof(EventStoreDeferredHttpActionAttribute), inherit: false)
                || (descriptor.ControllerTypeInfo.AsType() == typeof(AdminHealthController)
                    && string.Equals(
                        descriptor.MethodInfo.Name,
                        nameof(AdminHealthController.GetComponentHealthHistoryAsync),
                        StringComparison.Ordinal)));

    /// <summary>
    /// Registers OpenAPI document generation for the Admin API.
    /// The host must call <c>MapOpenApi()</c> and <c>UseSwaggerUI()</c> to enable endpoints.
    /// </summary>
    /// <param name="services">The service collection.</param>
    /// <returns>The service collection for chaining.</returns>
    public static IServiceCollection AddAdminOpenApi(
        this IServiceCollection services) {
        _ = services.AddOpenApi(options => {
            // Keep the published Admin document contract while NET11 defaults to OpenAPI3.2.
            options.OpenApiVersion = OpenApiSpecVersion.OpenApi3_1;
            // Document metadata and JWT security scheme
            _ = options.AddDocumentTransformer((document, context, ct) => {
                document.Info = new OpenApiInfo {
                    Title = "Hexalith EventStore Admin API",
                    Version = "v1",
                    Description = "Administration API for Hexalith EventStore — stream browsing, projection management, type catalog, health monitoring, storage operations, dead-letter management, and tenant administration. Requires JWT Bearer authentication with role-based access control (ReadOnly, Operator, Admin). Error reference documentation is available at /api/v1/admin/problems/{error-type} on this server.",
                };

                // Add JWT Bearer security scheme (same pattern as EventStore)
                OpenApiComponents components = document.Components ??= new OpenApiComponents();
                components.SecuritySchemes ??= new Dictionary<string, IOpenApiSecurityScheme>();
                components.SecuritySchemes["Bearer"] = new OpenApiSecurityScheme {
                    Type = SecuritySchemeType.Http,
                    Scheme = "bearer",
                    BearerFormat = "JWT",
                    Description = "JWT Bearer token with tenant grants and exact permissions or a native boolean global_admin claim. Roles: ReadOnly (stream browsing, health), Operator (projection controls, snapshots), Admin (tenant management). Obtain from your identity provider.",
                };

                var schemeReference = new OpenApiSecuritySchemeReference("Bearer", document);
                document.Security ??= [];
                document.Security.Add(new OpenApiSecurityRequirement
                {
                    { schemeReference, new List<string>() },
                });

                return Task.CompletedTask;
            });

            // Common response codes on all admin operations
            _ = options.AddOperationTransformer<AdminOperationTransformer>();

            // Role descriptions per endpoint
            _ = options.AddOperationTransformer<AdminRoleDescriptionTransformer>();
        });

        return services;
    }

    /// <summary>
    /// Adds all Admin.Server DAPR-backed service implementations to the service collection.
    /// </summary>
    /// <param name="services">The service collection.</param>
    /// <param name="configuration">The configuration root.</param>
    /// <returns>The service collection for chaining.</returns>
    public static IServiceCollection AddAdminServer(
        this IServiceCollection services,
        IConfiguration configuration) {
        ArgumentNullException.ThrowIfNull(configuration);
        // Round 5 P10: AddOptions + ValidateOnStart so AdminServerOptionsValidator runs at host
        // startup. Without ValidateOnStart, validation fires lazily on first IOptions resolution
        // and a misconfigured deployment (e.g., StateStoreName whitespace) only surfaces when
        // /health is called — at which point the truth-contract still requires a coherent
        // partial report. Hard-failing at startup means /health never enters that ambiguous state.
        services.TryAddSingleton<IValidateOptions<AdminServerOptions>, AdminServerOptionsValidator>();
        _ = services
            .AddOptions<AdminServerOptions>()
            .Bind(configuration.GetSection(AdminServerOptions.SectionName))
            .ValidateOnStart();

        // Host-agnostic default auth context.
        // ASP.NET Core hosts can override this with an IHttpContextAccessor-based implementation.
        services.TryAddScoped<IAdminAuthContext, NullAdminAuthContext>();

        // Register all 10 service implementations as scoped
        services.TryAddScoped<IStreamQueryService, DaprStreamQueryService>();
        services.TryAddScoped<IProjectionQueryService, DaprProjectionQueryService>();
        services.TryAddScoped<IProjectionCommandService, DaprProjectionCommandService>();
        services.TryAddScoped<ITypeCatalogService, DaprTypeCatalogService>();
        services.TryAddScoped<IHealthQueryService, DaprHealthQueryService>();
        services.TryAddScoped<IStorageQueryService, DaprStorageQueryService>();
        services.TryAddScoped<IStorageCommandService, DaprStorageCommandService>();
        services.TryAddScoped<IDeadLetterQueryService, DaprDeadLetterQueryService>();
        services.TryAddScoped<IDeadLetterCommandService, DaprDeadLetterCommandService>();
        services.TryAddScoped<ITenantQueryService, DaprTenantQueryService>();
        services.TryAddScoped<ITenantCommandService, DaprTenantCommandService>();
        services.TryAddScoped<IBackupQueryService, DaprBackupQueryService>();
        services.TryAddScoped<IBackupCommandService, DaprBackupCommandService>();
        services.TryAddScoped<IConsistencyQueryService, DaprConsistencyQueryService>();
        services.TryAddScoped<IConsistencyCommandService, DaprConsistencyCommandService>();
        services.TryAddScoped<IDaprInfrastructureQueryService, DaprInfrastructureQueryService>();

        // Durable Admin mutation audit infrastructure (Story 7.3)
        _ = services.AddDataProtection();
        services.TryAddSingleton<AdminAuditCursorCodec>();
        services.TryAddScoped<IAdminAuditStore, DaprAdminAuditStore>();
        services.TryAddScoped<IAdminAuditEvidenceResolver, DaprAdminAuditEvidenceResolver>();
        services.TryAddScoped<AdminMutationAuditCoordinator>();
        services.TryAddScoped<IAdminMutationAuditCoordinator>(sp => sp.GetRequiredService<AdminMutationAuditCoordinator>());
        services.TryAddScoped<IAdminMutationAuditExecutor>(sp => sp.GetRequiredService<AdminMutationAuditCoordinator>());
        services.TryAddScoped<IAdminAuditQueryService, DaprAdminAuditQueryService>();

        // Named HttpClient for remote DAPR sidecar metadata queries (story 19-2)
        _ = services.AddHttpClient("DaprSidecar", client => client.Timeout = TimeSpan.FromSeconds(5));

        // Background health history collector (story 19-5) and audit reconciliation (story 7.3)
        _ = services.AddHostedService<DaprHealthHistoryCollector>();
        _ = services.AddHostedService<AdminAuditReconciliationService>();

        return services;
    }
}
