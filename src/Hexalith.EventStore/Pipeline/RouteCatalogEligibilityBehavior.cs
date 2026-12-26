using Hexalith.EventStore.Contracts.Commands;
using Hexalith.EventStore.ErrorHandling;
using Hexalith.EventStore.Server.Pipeline;
using Hexalith.EventStore.Server.Pipeline.Commands;
using Hexalith.EventStore.Server.Pipeline.Queries;
using Hexalith.EventStore.ServiceDefaults.Authentication;
using Hexalith.EventStore.ServiceDefaults.Routing;

namespace Hexalith.EventStore.Pipeline;

/// <summary>Enforces owner eligibility after tenant/RBAC authorization, holding the generation lease through all gateway effects.</summary>
public sealed class RouteCatalogEligibilityBehavior<TRequest, TResponse>(IHttpContextAccessor contexts,
    IServiceProvider services) : IPipelineBehavior<TRequest, TResponse> where TRequest : notnull
{
    /// <inheritdoc/>
    public async Task<TResponse> Handle(TRequest request, RequestHandlerDelegate<TResponse> next, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(next);
        if (services.GetService<IRouteCatalogAuthority>() is not { } authority
            || request is not SubmitCommand && request is not SubmitQuery) return await next(cancellationToken).ConfigureAwait(false);
        var (kind, tenant, domain, discriminator) = request switch
        {
            SubmitCommand command => ("command", command.Tenant, command.Domain, command.CommandType),
            SubmitQuery query => ("query", query.Tenant, query.Domain, query.QueryType),
            _ => throw new InvalidOperationException(),
        };
        var lease = request is SubmitCommand
            ? await RouteCatalogAuthority.AcquireActiveGenerationOrBorrowScopeAsync(authority, cancellationToken).ConfigureAwait(false)
            : await RouteCatalogAuthority.AcquireOrBorrowScopeAsync(authority, cancellationToken).ConfigureAwait(false);
        await using var release = new RouteCatalogLeaseReleaser(lease).ConfigureAwait(false);
        if (lease.Snapshot.Envelope.SchemaVersion == 3)
        {
            if (contexts.HttpContext is not { } context)
                throw new CommandAuthorizationException(tenant, domain, discriminator, "An authenticated surface is required for schema-three submission.");
            var selected = lease.Snapshot.Resolve(kind, tenant, domain, discriminator);
            var operation = lease.Snapshot.Envelope.Operations!.Single(o => o.RouteId == selected.Declaration.RouteId);
            bool workload = context.User.HasClaim(c => c.Type == EventStoreWorkloadAuthenticationDefaults.WorkloadClaimType)
                && RouteCatalogSurfacePolicy.Surface(context.User) == "service" && operation.Eligibility != "step-up"
                && context.User.Identity?.IsAuthenticated == true;
            bool verifiedOrigin = request is SubmitCommand c && c.Extensions?.ContainsKey(EventStoreGatewayVerifiedOrigin.ActorExtensionKey) == true
                || request is SubmitQuery { IsDelegated: true, OriginalActorId: not null, AuthenticatedWorkloadId: not null };
            if (request is SubmitQuery ownerQuery
                && Hexalith.EventStore.Controllers.QueriesController.RequiresBoundOwnerCatalogAdmission(context)
                && !Hexalith.EventStore.Controllers.QueriesController.HasVerifiedBoundOwnerCatalogAdmission(context, ownerQuery, lease.Snapshot))
                throw new CommandAuthorizationException(tenant, domain, discriminator, "The owner-query admission does not bind this exact in-flight request.");
            if (!(operation.Ingress == "internal" && workload) && !RouteCatalogSurfacePolicy.Allows(operation, context.User, verifiedOrigin))
                throw new CommandAuthorizationException(tenant, domain, discriminator, "The authenticated surface cannot invoke this operation.");
        }
        return await next(cancellationToken).ConfigureAwait(false);
    }
}
