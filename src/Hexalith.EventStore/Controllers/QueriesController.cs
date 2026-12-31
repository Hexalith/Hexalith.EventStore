
using System.Globalization;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text.Json;

using Hexalith.EventStore.Authorization;
using Hexalith.EventStore.Contracts.Queries;
using Hexalith.EventStore.Contracts.Identity;
using Hexalith.EventStore.Contracts.Security;
using Hexalith.EventStore.Client.Security;
using Hexalith.EventStore.Client.Gateway;
using Hexalith.EventStore.Authentication;
using Hexalith.EventStore.ServiceDefaults.Authentication;
using Hexalith.EventStore.Server.Identity;
using Hexalith.EventStore.ErrorHandling;
using Hexalith.EventStore.Middleware;
using Hexalith.EventStore.Pipeline;
using Hexalith.EventStore.Server.Pipeline;
using Hexalith.EventStore.Server.Pipeline.Queries;
using Hexalith.EventStore.Server.Queries;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Primitives;

namespace Hexalith.EventStore.Controllers;

[ApiController]
[Route("api/v1/queries")]
[Consumes("application/json")]
[Tags("Queries")]
public partial class QueriesController : ControllerBase {
    private static readonly object BoundOwnerCatalogAdmissionKey = new();

    /// <summary>Requires the additional owner proof throughout this action's in-flight dispatch, even if endpoint metadata or the path changes.</summary>
    internal static bool RequiresBoundOwnerCatalogAdmission(HttpContext context)
        => context.Items.ContainsKey(BoundOwnerCatalogAdmissionKey)
            || context.Request.Path == "/api/v1/queries/owner-authority/workload"
            || context.GetEndpoint()?.Metadata.GetMetadata<Microsoft.AspNetCore.Mvc.Controllers.ControllerActionDescriptor>()?.MethodInfo
                == typeof(QueriesController).GetMethod(nameof(SubmitBoundOwnerAuthorityAsync));

    /// <summary>Recognizes only this controller's verified, exact in-flight owner-query admission under the same captured generation.</summary>
    internal static bool HasVerifiedBoundOwnerCatalogAdmission(HttpContext context, SubmitQuery request,
        Hexalith.EventStore.ServiceDefaults.Routing.CommittedRouteCatalogSnapshot snapshot)
    {
        if (!context.Items.TryGetValue(BoundOwnerCatalogAdmissionKey, out var value)
            || value is not ValueTuple<HttpContext, SubmitQuery, ClaimsPrincipal, Endpoint?, byte[], string, long> admitted
            || !ReferenceEquals(admitted.Item1, context) || !ReferenceEquals(admitted.Item2, request)
            || !ReferenceEquals(admitted.Item3, context.User) || !ReferenceEquals(admitted.Item4, context.GetEndpoint())
            || admitted.Item6 != snapshot.RootDigest || admitted.Item7 != snapshot.Epoch
            || !CryptographicOperations.FixedTimeEquals(admitted.Item5, SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(request)))
            || RouteCatalogSurfacePolicy.Surface(context.User) != "service" || !request.IsDelegated
            || string.IsNullOrWhiteSpace(request.OriginalActorId) || request.AuthenticatedWorkloadId != context.User.FindFirst(EventStoreWorkloadAuthenticationDefaults.WorkloadClaimType)?.Value
            || context.Request.Method != "POST" || context.Request.Path != "/api/v1/queries/owner-authority/workload"
            || !context.User.HasClaim(EventStoreWorkloadAuthenticationDefaults.OperationClaimType, EventStoreWorkloadOperations.GatewayOwnerAuthorityQuery)) return false;
        var action = context.GetEndpoint()?.Metadata.GetMetadata<Microsoft.AspNetCore.Mvc.Controllers.ControllerActionDescriptor>();
        return action is not null && action.MethodInfo == typeof(QueriesController).GetMethod(nameof(SubmitBoundOwnerAuthorityAsync))
            && action.ControllerTypeInfo.AsType() == typeof(QueriesController);
    }

    private IRequestDispatcher requestDispatcher { get; }
    private ITenantValidator tenantValidator { get; }
    private IRbacValidator rbacValidator { get; }
    private ILogger<QueriesController> logger { get; }
    private IIdentityGatewayAdmission? identityAdmission { get; }
    private IConfiguration? configuration { get; }
    private WorkloadAssertionValidator? assertionValidator { get; }
    private IOptionsMonitor<WorkloadAuthenticationOptions>? workloadOptions { get; }
    private Hexalith.EventStore.ServiceDefaults.Routing.IRouteCatalogAuthority? catalogAuthority { get; }

    /// <summary>Creates a catalog-enforced runtime entry point.</summary>
    /// <remarks>The <c>eTagService</c> parameter is retained only for constructor compatibility and is not called during query submission.</remarks>
    public QueriesController(
        Hexalith.EventStore.ServiceDefaults.Routing.IRouteCatalogAuthority authority,
        IRequestDispatcher requestDispatcher,
        IETagService eTagService,
        ITenantValidator tenantValidator,
        IRbacValidator rbacValidator,
        ILogger<QueriesController> logger,
        IIdentityGatewayAdmission? identityAdmission = null,
        IConfiguration? configuration = null,
        WorkloadAssertionValidator? assertionValidator = null,
        IOptionsMonitor<WorkloadAuthenticationOptions>? workloadOptions = null)
        : this(requestDispatcher, eTagService, tenantValidator, rbacValidator, logger, identityAdmission, configuration, assertionValidator, workloadOptions, authority)
    {
        ArgumentNullException.ThrowIfNull(authority);
    }

    /// <summary>Explicit friend-only composition seam for existing isolated protocol tests.</summary>
    /// <remarks>The <c>eTagService</c> parameter is retained only for constructor compatibility and is not called during query submission.</remarks>
    internal QueriesController(
        IRequestDispatcher requestDispatcher,
        IETagService eTagService,
        ITenantValidator tenantValidator,
        IRbacValidator rbacValidator,
        ILogger<QueriesController> logger,
        IIdentityGatewayAdmission? identityAdmission = null,
        IConfiguration? configuration = null,
        WorkloadAssertionValidator? assertionValidator = null,
        IOptionsMonitor<WorkloadAuthenticationOptions>? workloadOptions = null,
        Hexalith.EventStore.ServiceDefaults.Routing.IRouteCatalogAuthority? catalogAuthority = null)
    {
        this.requestDispatcher = requestDispatcher;
        _ = eTagService; // Retained for constructor compatibility.
        this.tenantValidator = tenantValidator;
        this.rbacValidator = rbacValidator;
        this.logger = logger;
        this.identityAdmission = identityAdmission;
        this.configuration = configuration;
        this.assertionValidator = assertionValidator;
        this.workloadOptions = workloadOptions;
        this.catalogAuthority = catalogAuthority;

    }

    private const int MaxIfNoneMatchValues = 10;
    private const int MaxMetadataHeaderValueLength = 4096;
    private const int MaxWarningCodeCount = 16;

    /// <summary>Routes only configured owner evidence queries under an exact signed requester binding.</summary>
    [HttpPost("owner-authority/workload")]
    [Authorize(Policy = DaprInternalAuthenticationOptions.GatewayOwnerAuthorityQueryPolicy)]
    [RequestSizeLimit(1_048_576)]
    public async Task<IActionResult> SubmitBoundOwnerAuthorityAsync(
        [FromBody] BoundOwnerQueryRequest request, CancellationToken cancellationToken) {
        if (request?.Query is not { } query || CurrentBindingGuard.IsCurrentRead(query.QueryType)
            || query.Payload is null || query.AdditionalProperties is { Count: > 0 }
            || query.EntityId is not null || query.ProjectionType is not null || query.ProjectionActorType is not null
            || query.Paging is not null || query.Search is not null || query.Filters is not null || query.OrderBy is not null
            || query.Freshness is not null || string.IsNullOrWhiteSpace(request.PrincipalId)) {
            return Forbid();
        }

        string? caller = User.FindFirst(EventStoreWorkloadAuthenticationDefaults.WorkloadClaimType)?.Value;
        string? workloadSubject = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
        bool allowedQuery = BoundOwnerQueryAllowlist.IsAllowed(configuration, caller, query.Domain, query.QueryType);
        bool signed = Request.Headers.TryGetValue(BoundOwnerQueryProof.HeaderName, out var proof)
            && proof.Count == 1 && caller is not null
            && BoundOwnerQueryProof.Verify(request, proof[0], caller,
                configuration?[$"Authentication:BoundStreamRead:PublicKeys:{caller}"], DateTimeOffset.UtcNow);
        if (string.IsNullOrWhiteSpace(caller) || workloadSubject != "workload:" + caller
            || !allowedQuery || !signed) {
            return Forbid();
        }

        QueryCallerAuthority? ownerAuthority = null;
        string? forwardedScope = ForwardedOwnerQueryCaller.Scope(configuration, caller, query);
        if (request.OriginatingQuery is not null || request.OriginatingAssertion is not null)
        {
            if (forwardedScope is not null || Request.Headers.ContainsKey("Authorization")) return Forbid();
            if (request.OriginatingQuery is not { CallerAuthority.Origin: "authenticated-caller" or "delegated-owner-query" } original
                || original.TenantId != query.Tenant || original.UserId != request.PrincipalId || assertionValidator is null)
                return Forbid();
            string gatewayWorkload = configuration?["Authentication:QueryAuthority:GatewayWorkloadId"] ?? "eventstore";
            WorkloadAssertionEvaluation origin = await assertionValidator.ValidateForAudienceAsync(
                DaprInternalAuthenticationOptions.SchemeName, request.OriginatingAssertion,
                EventStoreWorkloadOperations.DomainServiceQuery, [gatewayWorkload], caller, cancellationToken).ConfigureAwait(false);
            if (!origin.Succeeded || origin.Principal is null || !QueryCallerAuthorityBinding.Verify(original, origin.Principal, gatewayWorkload)) return Forbid();
            if (original.CallerAuthority.Origin == "delegated-owner-query"
                && (original.CallerAuthority.OriginatingContext is not { } inherited
                    || inherited.OriginalActorId != request.PrincipalId || !original.IsDelegated
                    || inherited.IsDelegated && string.IsNullOrWhiteSpace(inherited.DelegationId)
                    || !inherited.IsDelegated && inherited.DelegationId is not null)) return Forbid();
            ownerAuthority = new("delegated-owner-query", [], original.CallerAuthority.Permissions)
            {
                OriginatingContext = original.CallerAuthority.Origin == "delegated-owner-query"
                    ? original.CallerAuthority.OriginatingContext
                    : new(original.OriginalActorId!, original.AuthenticatedWorkloadId,
                        original.IsDelegated, original.DelegationId, original.Scopes, original.Audience),
            };
        }

        else if (forwardedScope is not null || Request.Headers.ContainsKey("Authorization"))
        {
            if (catalogAuthority is null || forwardedScope is null ||
                string.IsNullOrWhiteSpace(configuration?[ForwardedOwnerQueryCaller.AudienceKey])) return Forbid();
            ForwardedOwnerQueryAuthenticationResult forwarded = await ForwardedOwnerQueryCaller
                .AuthenticateAsync(HttpContext, request, forwardedScope)
                .ConfigureAwait(false);
            if (forwarded.VerifierUnavailable) return StatusCode(StatusCodes.Status503ServiceUnavailable);
            if (forwarded.Authority is null) return Forbid();
            ownerAuthority = forwarded.Authority;
        }

        string correlationId = HttpContext.Items[CorrelationIdMiddleware.HttpContextKey]?.ToString()
            ?? Guid.NewGuid().ToString();
        byte[] payload = JsonSerializer.SerializeToUtf8Bytes(query.Payload.Value);
        HttpContext.Items[AuthorizationBehavior<SubmitQuery, SubmitQueryResult>.PrevalidatedAuthorizationContextKey]
            = new GatewayAuthorizationContext(query.Tenant, query.Domain, query.QueryType, "query", query.AggregateId, workloadSubject);
        var submitted = new SubmitQuery(query.Tenant, query.Domain, query.AggregateId, query.QueryType,
            payload, correlationId, request.PrincipalId, EntityId: query.AggregateId,
            ProjectionType: catalogAuthority is null ? query.Domain : null, AuthenticatedWorkloadId: caller,
            OriginalActorId: request.PrincipalId, IsDelegated: true,
            Audience: ownerAuthority is not null && workloadOptions?.Get(DaprInternalAuthenticationOptions.SchemeName).Audience is { Length: > 0 } audience
                ? [audience.Trim()] : null) { CallerAuthority = ownerAuthority };
        if (query.QueryType == Hexalith.EventStore.Contracts.Projections.InspectProjectionCurrentQuery.QueryType)
            return request.OriginatingQuery is null && ownerAuthority is not null
                ? Forbid()
                : await InspectProjectionCurrentAsync(request, ownerAuthority, correlationId, cancellationToken).ConfigureAwait(false);
        var catalogLease = catalogAuthority is null ? null : await catalogAuthority.AcquireAsync(cancellationToken).ConfigureAwait(false);
        await using var catalogRelease = new Hexalith.EventStore.ServiceDefaults.Routing.RouteCatalogLeaseReleaser(catalogLease).ConfigureAwait(false);
        if (request.OriginatingQuery is null && ownerAuthority is not null && catalogLease?.Snapshot.Envelope.SchemaVersion != 3)
            return Forbid();
        bool hadPriorAdmission = HttpContext.Items.TryGetValue(BoundOwnerCatalogAdmissionKey, out object? priorAdmission);
        if (catalogLease?.Snapshot.Envelope.SchemaVersion == 3)
        {
            if (RouteCatalogSurfacePolicy.Surface(User) != "service") return Forbid();
            var selected = catalogLease.Snapshot.Resolve("query", query.Tenant, query.Domain, query.QueryType);
            if (request.OriginatingQuery is null && ownerAuthority is not null &&
                (selected.Declaration.Execution?.RequiresDelegatedContext != true ||
                 !catalogLease.Snapshot.Envelope.Operations!.Any(operation => operation.RouteId == selected.Declaration.RouteId && operation.Ingress == "internal")))
                return Forbid();
            HttpContext.Items[BoundOwnerCatalogAdmissionKey] = (HttpContext, submitted, User, HttpContext.GetEndpoint(),
                SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(submitted)), catalogLease.Snapshot.RootDigest, catalogLease.Snapshot.Epoch);
        }
        SubmitQueryResult result;
        try { result = await requestDispatcher.SendAsync(submitted, cancellationToken).ConfigureAwait(false); }
        finally
        {
            if (hadPriorAdmission) HttpContext.Items[BoundOwnerCatalogAdmissionKey] = priorAdmission;
            else HttpContext.Items.Remove(BoundOwnerCatalogAdmissionKey);
        }
        Response.Headers.CacheControl = "no-store";
        return Ok(new SubmitQueryResponse(result.CorrelationId, result.Payload,
            Metadata: NormalizeProducerMetadata(result.Metadata) with { ETag = null }));
    }

    [HttpPost]
    [HttpPost("submit")]
    [Authorize(Policy = Hexalith.EventStore.ServiceDefaults.Authentication.EventStoreHttpHostSecurityExtensions.HumanPolicy)]
    [RequestSizeLimit(1_048_576)]
    [ProducesResponseType(typeof(SubmitQueryResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status304NotModified)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest, "application/problem+json")]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized, "application/problem+json")]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden, "application/problem+json")]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound, "application/problem+json")]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status429TooManyRequests, "application/problem+json")]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status500InternalServerError, "application/problem+json")]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status501NotImplemented, "application/problem+json")]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status503ServiceUnavailable, "application/problem+json")]
    public async Task<IActionResult> Submit(
        [FromBody] SubmitQueryRequest request,
        [FromHeader(Name = "If-None-Match")] string? ifNoneMatch,
        CancellationToken cancellationToken) {
        ArgumentNullException.ThrowIfNull(request);
        if (CurrentBindingGuard.IsCurrentRead(request.QueryType))
        {
            Response.Headers.CacheControl = "no-store";
            return StatusCode(StatusCodes.Status403Forbidden);
        }

        string correlationId = HttpContext.Items[CorrelationIdMiddleware.HttpContextKey]?.ToString()
            ?? Guid.NewGuid().ToString();

        // Extract UserId from JWT -- use 'sub' claim ONLY (F-RT2: 'name' may be user-controllable)
        string? userId = User.FindFirst("sub")?.Value;
        if (string.IsNullOrWhiteSpace(userId) || User.FindAll("sub").Count() != 1) {
            logger.LogWarning(
                "JWT 'sub' claim missing for query submission. Rejecting request as unauthorized. CorrelationId={CorrelationId}.",
                correlationId);

            return Unauthorized();
        }

        IServiceProvider? services = HttpContext.RequestServices;
        RealmAdmission? admission = services?.GetService<RealmAdmission>();
        if (admission?.Admitted(User) == false) return Forbid();
        bool runRead = RealmAdmission.IsSynthetic(User) && admission?.IsFixed(request.Tenant) != true;
        if (runRead && (admission is null || catalogAuthority is null
            || services?.GetService<Dapr.Actors.Client.IActorProxyFactory>() is not { } actors
            || !await admission.AdmitReadAsync(User, request, actors, cancellationToken).ConfigureAwait(false)))
            return Forbid();

        string explicitScope = request.Tenant;
        bool platformScope = TenantCanonicalizer.IsPlatformScope(explicitScope);
        bool legacyTenantRead = LegacyTenantStorageScopeAdapter.IsSingleTenantRead(request.Domain, request.QueryType);
        if (Request.Headers.ContainsKey("X-Hexalith-Scope") && (!platformScope
                || !string.Equals(Request.Headers["X-Hexalith-Scope"].ToString(), explicitScope, StringComparison.Ordinal))
            || Request.Headers.ContainsKey("X-Hexalith-Tenant"))
            return BadRequest("Mixed or conflicting request scopes are not allowed.");
        if (!TenantCanonicalizer.TryCanonicalizeGrants(User.FindAll("eventstore:tenant").Select(claim => claim.Value), out _))
            return Forbid();
        if (!platformScope)
        {
            if (!TenantCanonicalizer.TryCanonicalize(explicitScope, out string canonicalTenant))
                return Forbid();
            if (legacyTenantRead)
            {
                if (!TenantCanonicalizer.TryCanonicalize(request.AggregateId, out string canonicalAggregate)
                    || !string.Equals(canonicalTenant, canonicalAggregate, StringComparison.Ordinal))
                    return BadRequest("Single-tenant read scope must match the aggregate identifier.");
                request = request with { AggregateId = canonicalAggregate };
            }
            request = request with { Tenant = canonicalTenant };
            HttpContext.Items["RequestTenantId"] = canonicalTenant;
            await ValidateAuthorizationBeforeLookupAsync(request, userId, correlationId, cancellationToken, runRead)
                .ConfigureAwait(false);
        }
        else
        {
            HttpContext.Items["RequestTenantId"] = explicitScope;
        }

        if ((platformScope || legacyTenantRead) && catalogAuthority is null)
            return StatusCode(StatusCodes.Status503ServiceUnavailable);

        var catalogLease = catalogAuthority is null ? null
            : await catalogAuthority.AcquireAsync(cancellationToken).ConfigureAwait(false);
        await using var catalogRelease = new Hexalith.EventStore.ServiceDefaults.Routing.RouteCatalogLeaseReleaser(catalogLease).ConfigureAwait(false);
        bool protectedInternalIdentity = false;
        if (catalogLease is not null)
        {
            if (runRead && !RealmAdmission.Declared(catalogLease.Snapshot.Envelope)) return Forbid();
            var selected = catalogLease.Snapshot.Resolve("query",
                platformScope || legacyTenantRead ? TenantCanonicalizer.ReservedStorageTenant : request.Tenant,
                request.Domain, request.QueryType);
            if (platformScope)
            {
                if (!LegacyTenantStorageScopeAdapter.TryMapPlatform(selected.Declaration, explicitScope, User, out string storageTenant))
                    return Forbid();
                request = request with { Tenant = storageTenant };
                HttpContext.Items[AuthorizationBehavior<SubmitQuery, SubmitQueryResult>.PrevalidatedAuthorizationContextKey]
                    = new GatewayAuthorizationContext(storageTenant, request.Domain, request.QueryType,
                        "query", request.AggregateId, userId);
            }
            else if (legacyTenantRead)
            {
                if (selected.Declaration.PlatformAdmission is not null)
                    return Forbid();
                request = request with { Tenant = TenantCanonicalizer.ReservedStorageTenant };
                HttpContext.Items[AuthorizationBehavior<SubmitQuery, SubmitQueryResult>.PrevalidatedAuthorizationContextKey]
                    = new GatewayAuthorizationContext(request.Tenant, request.Domain, request.QueryType,
                        "query", request.AggregateId, userId);
            }
            if (catalogLease.Snapshot.Envelope.SchemaVersion == 3)
            {
                var operation = catalogLease.Snapshot.Envelope.Operations!.Single(o => o.RouteId == selected.Declaration.RouteId);
                // The existing exact-scope identity reader protocol has always used this wire.
                // This candidate is not admitted until the configured authority issues its bound proof below.
                protectedInternalIdentity = operation.Ingress == "internal"
                    && Hexalith.EventStore.ServiceDefaults.Authentication.RouteCatalogSurfacePolicy.Surface(User) == "service"
                    && IdentityOperationCatalog.RequiresAdmission(request.QueryType)
                    && identityAdmission?.RequiresAdmission(request.Domain, request.QueryType) == true;
                if (!protectedInternalIdentity && !Hexalith.EventStore.ServiceDefaults.Authentication.RouteCatalogSurfacePolicy.Allows(operation, User))
                    return Forbid();
            }
            bool legacyIdentityHint = protectedInternalIdentity && selected.Declaration.ProjectionType is null
                && request.ProjectionType == request.Domain && string.IsNullOrWhiteSpace(request.ProjectionActorType);
            if ((!legacyIdentityHint && !string.IsNullOrWhiteSpace(request.ProjectionType) && request.ProjectionType != selected.Declaration.ProjectionType)
                || !Hexalith.EventStore.Contracts.Routing.RouteCatalogQuerySelectorPolicy.Matches(selected.Declaration, request.ProjectionActorType))
                throw new Hexalith.EventStore.ServiceDefaults.Routing.RouteCatalogUnavailableException("The selected query target differs from committed authority.");
        }

        DualPrincipalIdentity dualPrincipal = DualPrincipalClaimsHelper.Extract(User, userId);

        byte[] payloadBytes = request.Payload.HasValue
            ? JsonSerializer.SerializeToUtf8Bytes(request.Payload.Value)
            : [];

        // Aggregate-scoped queries persist projection state under the aggregate identity.
        // If callers omit EntityId, route to AggregateId so read actor identity matches the
        // projection write path. Explicit EntityId still wins for sub-aggregate queries.
        string entityId = string.IsNullOrWhiteSpace(request.EntityId)
            ? request.AggregateId
            : request.EntityId;

        string? identityProof = null;
        bool isNoStore = runRead;
        if (runRead) Response.Headers.CacheControl = "no-store";
        if (IdentityOperationCatalog.RequiresAdmission(request.QueryType)
            || identityAdmission?.RequiresAdmission(request.Domain, request.QueryType) == true)
        {
            if (identityAdmission is null || !string.IsNullOrWhiteSpace(request.EntityId) && request.EntityId != request.AggregateId)
            {
                return StatusCode(StatusCodes.Status403Forbidden);
            }

            var scope = new IdentityAdmissionScope(request.Tenant, request.Domain, request.AggregateId,
                request.QueryType, correlationId, correlationId, IdentityAdmissionProof.Digest(payloadBytes));
            identityProof = await identityAdmission.AdmitAsync(User, scope, payloadBytes, cancellationToken).ConfigureAwait(false);
            if (string.IsNullOrWhiteSpace(identityProof))
            {
                return StatusCode(StatusCodes.Status403Forbidden);
            }

            Response.Headers.CacheControl = "no-store";
            isNoStore = true;
        }

        if (protectedInternalIdentity && string.IsNullOrWhiteSpace(identityProof)) return Forbid();

        QueryCallerAuthority? callerAuthority;
        try
        {
            callerAuthority = Hexalith.EventStore.Queries.GatewayQueryCallerAuthority.Capture(User, configuration, request.Domain, request.QueryType);
        }
        catch (InvalidOperationException)
        {
            return StatusCode(StatusCodes.Status403Forbidden);
        }

        var query = new SubmitQuery(
            Tenant: request.Tenant,
            Domain: request.Domain,
            AggregateId: request.AggregateId,
            QueryType: request.QueryType,
            Payload: payloadBytes,
            CorrelationId: correlationId,
            UserId: userId,
            EntityId: entityId,
            ProjectionType: protectedInternalIdentity ? null : string.IsNullOrWhiteSpace(request.ProjectionType)
                ? (catalogAuthority is null ? request.Domain : null)
                : request.ProjectionType,
            ProjectionActorType: request.ProjectionActorType,
            IsGlobalAdmin: GlobalAdministratorHelper.IsGlobalAdministrator(User),
            Paging: NormalizePaging(request.Paging),
            OriginalActorId: dualPrincipal.OriginalActorId,
            AuthenticatedWorkloadId: dualPrincipal.AuthenticatedWorkloadId,
            IsDelegated: dualPrincipal.IsDelegated,
            Scopes: dualPrincipal.Scopes,
            Audience: dualPrincipal.Audience,
            DelegationId: dualPrincipal.DelegationId) { IdentityAdmissionProof = identityProof, CallerAuthority = callerAuthority };

        SubmitQueryResult result = await requestDispatcher.SendAsync(query, cancellationToken).ConfigureAwait(false);

        QueryResponseMetadata producerMetadata = NormalizeProducerMetadata(result.Metadata);
        bool projectionBacked = producerMetadata.Provenance == QueryResponseProvenance.ProjectionBacked;
        string? producerETag = null;
        if (!isNoStore && projectionBacked && !string.IsNullOrWhiteSpace(result.ProjectionType)) {
            if (IsStrongETagToken(producerMetadata.ETag)) {
                producerETag = producerMetadata.ETag;
            }
            else if (producerMetadata.ETag is not null) {
                Log.InvalidProducerETagOmitted(logger, correlationId, result.ProjectionType);
            }
        }

        DateTimeOffset servedAt = DateTimeOffset.UtcNow;
        QueryResponseMetadata metadata = MergeQueryMetadata(
            producerMetadata,
            producerETag,
            isNotModified: false,
            servedAt);
        EnforceFreshnessPolicy(request, correlationId, producerMetadata, metadata, servedAt);

        string? projectionVersionHeader = GetLosslessProjectionVersionHeader(metadata.ProjectionVersion);
        string? warningCodes = FormatWarningCodes(metadata.WarningCodes);
        StringValues conditionalHeaders = Request.Headers.IfNoneMatch is { Count: > 0 } headerFields
            ? headerFields
            : ifNoneMatch is null
                ? StringValues.Empty
                : new StringValues(ifNoneMatch);

        bool conditionalMatch = producerETag is not null
            && metadata.Paging is null
            && (string.IsNullOrEmpty(metadata.ProjectionVersion) || projectionVersionHeader is not null)
            && (metadata.WarningCodes is not { Count: > 0 } || warningCodes is not null)
            && TryEvaluateConditionalValidators(request, conditionalHeaders, correlationId, out List<string> conditionalValidators)
            && conditionalValidators.Any(validator => string.Equals(validator.Trim('"'), producerETag, StringComparison.Ordinal));

        Response.Headers[QueryResponseProvenancePolicy.HeaderName] = QueryResponseProvenancePolicy.Format(metadata.Provenance);
        _ = Response.Headers.Remove(ProjectionLifecyclePolicy.HeaderName);
        if (metadata.Lifecycle != ProjectionLifecycleState.Unknown) {
            Response.Headers[ProjectionLifecyclePolicy.HeaderName] = metadata.Lifecycle.ToString();
        }

        if (projectionBacked && projectionVersionHeader is not null) {
            Response.Headers["X-Hexalith-Projection-Version"] = projectionVersionHeader;
        }

        if (metadata.ServedAt is { } metadataServedAt) {
            Response.Headers["X-Hexalith-Served-At"] = metadataServedAt.ToString("O", CultureInfo.InvariantCulture);
        }

        if (projectionBacked && metadata.IsStale is { } isStale) {
            Response.Headers["X-Hexalith-Is-Stale"] = isStale ? "true" : "false";
        }

        if (metadata.IsDegraded is { } isDegraded) {
            Response.Headers["X-Hexalith-Is-Degraded"] = isDegraded ? "true" : "false";
        }

        if (warningCodes is not null) {
            Response.Headers["X-Hexalith-Warning-Codes"] = warningCodes;
        }

        if (producerETag is not null) {
            Response.Headers.ETag = $"\"{producerETag}\"";

            if (conditionalMatch) {
                Log.ConditionalETagMatched(logger, correlationId, producerETag[..Math.Min(8, producerETag.Length)]);
                return StatusCode(StatusCodes.Status304NotModified);
            }
        }

        return Ok(new SubmitQueryResponse(result.CorrelationId, result.Payload, Metadata: metadata));
    }

    private bool TryEvaluateConditionalValidators(
        SubmitQueryRequest request,
        StringValues ifNoneMatchFields,
        string correlationId,
        out List<string> validators) {
        validators = [];
        if (ifNoneMatchFields.Count == 0) {
            return false;
        }

        if (ifNoneMatchFields.Count == 1) {
            string? singleField = ifNoneMatchFields[0];
            if (string.IsNullOrWhiteSpace(singleField)) {
                return false;
            }

            if (singleField.AsSpan().Trim(" \t").SequenceEqual("*".AsSpan())) {
                Log.WildcardIfNoneMatchSkipped(logger, correlationId);
                return false;
            }
        }
        else if (ifNoneMatchFields.All(string.IsNullOrWhiteSpace)) {
            return false;
        }

        if (HasExplicitPolicyInputs(request) || HasUnsafeQueryPayload(request)) {
            Log.ConditionalETagSkippedForPolicyInputs(logger, correlationId);
            return false;
        }

        if (!TryGetConditionalValidators(ifNoneMatchFields, out validators)) {
            return false;
        }

        if (HasMixedProjectionTypes(validators)) {
            Log.MixedProjectionTypesSkipped(logger, correlationId);
            return false;
        }

        return true;
    }

    private static QueryResponseMetadata NormalizeProducerMetadata(QueryResponseMetadata? metadata)
        => QueryResponseProvenancePolicy.NormalizeMetadata(
            metadata,
            metadata?.Provenance ?? QueryResponseProvenance.Unknown,
            metadata?.Lifecycle ?? ProjectionLifecycleState.Unknown);

    private static QueryResponseMetadata MergeQueryMetadata(
        QueryResponseMetadata? producerMetadata,
        string? producerETag,
        bool isNotModified,
        DateTimeOffset servedAt)
        => new(
            ETag: producerETag,
            IsNotModified: producerMetadata?.Provenance == QueryResponseProvenance.ProjectionBacked
                ? isNotModified
                : null,
            IsStale: producerMetadata?.IsStale,
            IsDegraded: producerMetadata?.IsDegraded,
            ProjectionVersion: producerMetadata?.ProjectionVersion,
            ServedAt: producerMetadata?.ServedAt ?? servedAt,
            Paging: producerMetadata?.Paging,
            WarningCodes: producerMetadata?.WarningCodes) {
            Provenance = producerMetadata?.Provenance ?? QueryResponseProvenance.Unknown,
            Lifecycle = producerMetadata?.Lifecycle ?? ProjectionLifecycleState.Unknown,
        };

    private static void EnforceFreshnessPolicy(
        SubmitQueryRequest request,
        string correlationId,
        QueryResponseMetadata? producerMetadata,
        QueryResponseMetadata metadata,
        DateTimeOffset servedAt) {
        if (!HasMeaningfulFreshness(request.Freshness)) {
            return;
        }

        if (metadata.Provenance != QueryResponseProvenance.ProjectionBacked) {
            throw new QueryExecutionFailedException(
                correlationId,
                request.Tenant,
                request.Domain,
                request.AggregateId,
                request.QueryType,
                StatusCodes.Status400BadRequest,
                "Projection freshness could not be verified for this query response.",
                QueryProblemReasonCodes.ProjectionStale);
        }

        bool isCurrent = metadata.Lifecycle switch {
            ProjectionLifecycleState.Current => true,
            ProjectionLifecycleState.Unknown => metadata.IsStale == false,
            _ => false,
        };

        if (isCurrent
            && request.Freshness?.MaxStaleness is null) {
            return;
        }

        if (isCurrent
            && request.Freshness?.MaxStaleness is { } maxStaleness
            && producerMetadata?.ServedAt is { } producerServedAt
            && servedAt - producerServedAt <= maxStaleness) {
            // Compare the age as a bounded TimeSpan difference rather than subtracting MaxStaleness
            // from the served-at timestamp: a caller-supplied MaxStaleness large enough to push the
            // timestamp below DateTimeOffset.MinValue would otherwise throw ArgumentOutOfRangeException
            // (an unhandled 500) instead of satisfying the policy.
            return;
        }

        throw new QueryExecutionFailedException(
            correlationId,
            request.Tenant,
            request.Domain,
            request.AggregateId,
            request.QueryType,
            StatusCodes.Status400BadRequest,
            "Projection freshness could not be verified for this query response.",
            QueryProblemReasonCodes.ProjectionStale);
    }

    private async Task ValidateAuthorizationBeforeLookupAsync(
        SubmitQueryRequest request,
        string subjectId,
        string correlationId,
        CancellationToken cancellationToken, bool runRead) {
        // Only a verified run read substitutes the one standing tenant grant. RBAC still checks
        // the addressed tenant and the domain handler still requires its concrete reader role.
        string grantTenant = runRead ? User.FindFirst("eventstore:tenant")!.Value : request.Tenant;
        TenantValidationResult tenantResult = await tenantValidator
            .ValidateAsync(User, grantTenant, cancellationToken, request.AggregateId)
            .ConfigureAwait(false)
            ?? throw new InvalidOperationException(
                "ITenantValidator.ValidateAsync returned null. This is a server bug, not a user authorization failure.");

        if (!tenantResult.IsAuthorized) {
            Log.QueryAuthorizationDenied(logger, correlationId, request.Tenant, request.Domain, request.QueryType, tenantResult.Reason ?? "Tenant access denied.");
            throw new CommandAuthorizationException(
                request.Tenant,
                request.Domain,
                request.QueryType,
                tenantResult.Reason ?? "Tenant access denied.",
                tenantResult.ReasonCode);
        }

        RbacValidationResult rbacResult = await rbacValidator
            .ValidateAsync(User, request.Tenant, request.Domain, request.QueryType, "query", cancellationToken, request.AggregateId)
            .ConfigureAwait(false)
            ?? throw new InvalidOperationException(
                "IRbacValidator.ValidateAsync returned null. This is a server bug, not a user authorization failure.");

        if (!rbacResult.IsAuthorized) {
            Log.QueryAuthorizationDenied(logger, correlationId, request.Tenant, request.Domain, request.QueryType, rbacResult.Reason ?? "RBAC check failed.");
            throw new CommandAuthorizationException(
                request.Tenant,
                request.Domain,
                request.QueryType,
                rbacResult.Reason ?? "RBAC check failed.",
                rbacResult.ReasonCode);
        }

        HttpContext.Items[AuthorizationBehavior<SubmitQuery, SubmitQueryResult>.PrevalidatedAuthorizationContextKey]
            = new GatewayAuthorizationContext(
                request.Tenant,
                request.Domain,
                request.QueryType,
                "query",
                request.AggregateId,
                subjectId);
    }

    /// <summary>
    /// Checks whether the parsed If-None-Match validators contain self-routing validators for different projection types.
    /// </summary>
    private static bool HasMixedProjectionTypes(List<string> validators) {
        string? firstProjectionType = null;
        foreach (string validator in validators) {
            if (SelfRoutingETag.TryDecode(validator.Trim('"'), out string? projectionType, out _)) {
                if (firstProjectionType is null) {
                    firstProjectionType = projectionType;
                }
                else if (!string.Equals(firstProjectionType, projectionType, StringComparison.Ordinal)) {
                    return true;
                }
            }
        }

        return false;
    }

    private static bool IsStrongETagToken(string? etag)
        => etag is { Length: > 0 and <= MaxMetadataHeaderValueLength }
            && etag != "*"
            && etag.All(IsOpaqueETagCharacter);

    private static bool IsOpaqueETagCharacter(char character)
        => character is '!' or (>= '#' and <= '~');

    private static bool TryGetConditionalValidators(StringValues ifNoneMatchFields, out List<string> validators) {
        validators = [];
        foreach (string? field in ifNoneMatchFields) {
            if (string.IsNullOrEmpty(field) || !TryAppendConditionalValidators(field, validators)) {
                validators = [];
                return false;
            }
        }

        // Validate the entire bounded list across all physical header fields before decoding or matching.
        if (validators.Count == 0 || !validators.All(static validator => validator.StartsWith('"')
            || SelfRoutingETag.TryDecode(validator, out _, out _))) {
            validators = [];
            return false;
        }

        return true;
    }

    private static bool TryAppendConditionalValidators(string ifNoneMatchField, List<string> validators) {
        ReadOnlySpan<char> header = ifNoneMatchField.AsSpan();
        int start = 0;
        bool inQuotes = false;
        for (int i = 0; i <= header.Length; i++) {
            if (i < header.Length) {
                if (header[i] == '"') {
                    inQuotes = !inQuotes;
                }

                if (header[i] != ',' || inQuotes) {
                    continue;
                }
            }

            string candidate = header[start..i].Trim(" \t").ToString();
            if (validators.Count == MaxIfNoneMatchValues || candidate.Length == 0 || inQuotes) {
                return false;
            }

            if (candidate.StartsWith('"')) {
                if (candidate.Length < 2 || !candidate.EndsWith('"')
                    || !IsStrongETagToken(candidate[1..^1])) {
                    return false;
                }
            }
            else if (!IsStrongETagToken(candidate) || candidate.StartsWith("W/", StringComparison.OrdinalIgnoreCase)) {
                return false;
            }

            validators.Add(candidate);
            start = i + 1;
        }

        return true;
    }

    private static string? GetLosslessProjectionVersionHeader(string? version)
        => !string.IsNullOrEmpty(version)
            && version.Length <= MaxMetadataHeaderValueLength
            && !char.IsWhiteSpace(version[0])
            && !char.IsWhiteSpace(version[^1])
            && !version.Any(static character => char.IsControl(character) || character > 0x7e)
                ? version
                : null;

    private static string? FormatWarningCodes(IReadOnlyList<string>? warningCodes) {
        if (warningCodes is null || warningCodes.Count == 0 || warningCodes.Count > MaxWarningCodeCount
            || warningCodes.Any(static code => string.IsNullOrWhiteSpace(code)
                || code.Length > MaxMetadataHeaderValueLength
                || code.Any(static character => !(character is >= 'A' and <= 'Z' or >= 'a' and <= 'z'
                    or >= '0' and <= '9' or '-' or '_' or '.')))) {
            return null;
        }

        string value = string.Join(",", warningCodes);
        return value.Length <= MaxMetadataHeaderValueLength ? value : null;
    }

    private static bool HasExplicitPolicyInputs(SubmitQueryRequest request)
        => HasMeaningfulPaging(request.Paging)
            || !string.IsNullOrWhiteSpace(request.Search)
            || request.Filters is { Count: > 0 }
            || request.OrderBy is { Count: > 0 }
            || HasMeaningfulFreshness(request.Freshness);

    private static bool HasMeaningfulPaging(QueryPagingOptions? paging)
        => paging is not null
            && (paging.PageSize.HasValue || paging.Offset.HasValue || !string.IsNullOrWhiteSpace(paging.Cursor));

    private static QueryPagingOptions? NormalizePaging(QueryPagingOptions? paging)
        => HasMeaningfulPaging(paging)
            ? paging! with {
                Cursor = string.IsNullOrWhiteSpace(paging.Cursor) ? null : paging.Cursor,
            }
            : null;

    private static bool HasMeaningfulFreshness(QueryFreshnessPolicy? freshness)
        => freshness is not null
            && (freshness.RequireFresh is true || freshness.MaxStaleness.HasValue);

    private static bool HasUnsafeQueryPayload(SubmitQueryRequest request) {
        if (request.Payload is null) {
            return false;
        }

        JsonElement value = request.Payload.Value;
        return value.ValueKind switch {
            JsonValueKind.Undefined or JsonValueKind.Null => false,
            JsonValueKind.Object => HasUnsafeObjectPayload(value, request),
            JsonValueKind.Array => value.GetArrayLength() > 0,
            _ => true,
        };
    }

    private static bool HasUnsafeObjectPayload(JsonElement payload, SubmitQueryRequest request) {
        using JsonElement.ObjectEnumerator properties = payload.EnumerateObject();
        if (!properties.MoveNext()) {
            return false;
        }

        JsonProperty property = properties.Current;
        if (properties.MoveNext()) {
            return true;
        }

        if (!string.Equals(property.Name, "id", StringComparison.OrdinalIgnoreCase)
            || property.Value.ValueKind != JsonValueKind.String) {
            return true;
        }

        string expectedId = string.IsNullOrWhiteSpace(request.EntityId)
            ? request.AggregateId
            : request.EntityId;

        return !string.Equals(property.Value.GetString(), expectedId, StringComparison.Ordinal);
    }

    private static partial class Log {
        [LoggerMessage(
            EventId = 1062,
            Level = LogLevel.Debug,
            Message = "Post-routing conditional ETag match. Returning HTTP 304: CorrelationId={CorrelationId}, ETag={ETagPrefix}, Stage=ConditionalETagMatch")]
        public static partial void ConditionalETagMatched(ILogger logger, string correlationId, string eTagPrefix);

        [LoggerMessage(
            EventId = 1077,
            Level = LogLevel.Debug,
            Message = "Post-routing conditional comparison skipped for wildcard validator: CorrelationId={CorrelationId}, Stage=ConditionalETagWildcardSkipped")]
        public static partial void WildcardIfNoneMatchSkipped(ILogger logger, string correlationId);

        [LoggerMessage(
            EventId = 1078,
            Level = LogLevel.Warning,
            Message = "Omitted non-strong producer ETag from projection-backed query response: CorrelationId={CorrelationId}, ProjectionType={ProjectionType}, Stage=InvalidProducerETagOmitted")]
        public static partial void InvalidProducerETagOmitted(ILogger logger, string correlationId, string projectionType);

        [LoggerMessage(
            EventId = 1067,
            Level = LogLevel.Debug,
            Message = "Post-routing conditional comparison skipped because If-None-Match contains decodable ETags for multiple projection types. CorrelationId={CorrelationId}.")]
        public static partial void MixedProjectionTypesSkipped(ILogger logger, string correlationId);

        [LoggerMessage(
            EventId = 1068,
            Level = LogLevel.Debug,
            Message = "Post-routing conditional comparison skipped because request carries explicit query policy inputs or non-empty payload. CorrelationId={CorrelationId}.")]
        public static partial void ConditionalETagSkippedForPolicyInputs(ILogger logger, string correlationId);

        [LoggerMessage(
            EventId = 1069,
            Level = LogLevel.Warning,
            Message = "Query authorization denied before lookup: SecurityEvent={SecurityEvent}, CorrelationId={CorrelationId}, Tenant={Tenant}, Domain={Domain}, QueryType={QueryType}, Reason={Reason}, Stage=QueryAuthorizationBeforeLookup")]
        public static partial void QueryAuthorizationDenied(
            ILogger logger,
            string correlationId,
            string tenant,
            string domain,
            string queryType,
            string reason,
            string securityEvent = "QueryAuthorizationDenied");
    }
}
