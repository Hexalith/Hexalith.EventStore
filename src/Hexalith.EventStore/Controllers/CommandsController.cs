using System.Security.Claims;
using System.Text.Json;

using Hexalith.Commons.UniqueIds;
using Hexalith.EventStore.Authorization;
using Hexalith.EventStore.Contracts.Commands;
using Hexalith.EventStore.Contracts.Identity;
using Hexalith.EventStore.Client.Gateway;
using Hexalith.EventStore.Contracts.Security;
using Hexalith.EventStore.Client.Security;
using Hexalith.EventStore.ServiceDefaults.Authentication;
using Hexalith.EventStore.Authentication;
using Hexalith.EventStore.Server.Identity;
using Hexalith.EventStore.Server.Commands;
using Hexalith.EventStore.ErrorHandling;
using Hexalith.EventStore.Middleware;
using Hexalith.EventStore.Pipeline;
using Hexalith.EventStore.Server.Pipeline;
using Hexalith.EventStore.Server.Pipeline.Commands;
using Hexalith.EventStore.Validation;
using Hexalith.EventStore.ServiceDefaults.Routing;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Mvc;

namespace Hexalith.EventStore.Controllers;

[ApiController]
[Route("api/v1/commands")]
[Consumes("application/json")]
[JsonCommandBody]
[Tags("Commands")]
public class CommandsController(
    IRequestDispatcher requestDispatcher,
    ExtensionMetadataSanitizer extensionSanitizer,
    ILogger<CommandsController> logger,
    IEnumerable<ITrustedCommandExtensionPolicy>? trustedExtensionPolicies = null,
    IIdentityGatewayAdmission? identityAdmission = null,
    IIdentityAdmissionProof? identityVerifier = null,
    IConfiguration? configuration = null,
    IRouteCatalogAuthority? catalogAuthority = null) : ControllerBase {
    private const string GlobalAdminExtensionKey = "actor:globalAdmin";
    private static readonly OrdinaryCommandIdentifierValidator _ordinaryIdentifiers = new();

    // ES-1 DoS guard for the optional domain-service result payload.
    // The length cap is the real protection: the result string comes from the domain-service
    // round-trip (SubmitCommandResult.ResultPayload), NOT the inbound HTTP body, so the
    // [RequestSizeLimit(1_048_576)] on Submit does not bound it. The cap matches the
    // DaprInfrastructureQueryService 64 KiB precedent. MaxDepth = 64 surfaces JsonDocument's
    // implicit default depth in source (mirroring AdminStreamQueryController._payloadParseOptions);
    // over-depth input still throws JsonException and is handled by the existing catch below.
    private const int MaxResultPayloadCharacters = 64 * 1024;
    private static readonly JsonDocumentOptions _payloadParseOptions = new() { MaxDepth = 64 };

    /// <summary>
    /// Submits a command for asynchronous processing.
    /// </summary>
    /// <remarks>
    /// The command is validated and routed to the appropriate domain aggregate for processing.
    /// On success, returns 202 Accepted with a Location header pointing to the status polling endpoint.
    /// The consumer should poll the status endpoint using the returned message ID until a terminal status is reached.
    /// </remarks>
    /// <response code="202">Command accepted for processing. Check status at the Location header URL.</response>
    /// <response code="400">Validation failed. See errors object for field-level details.</response>
    /// <response code="401">Authentication required. Provide a valid JWT Bearer token.</response>
    /// <response code="403">Forbidden. Valid JWT but not authorized for the requested tenant.</response>
    /// <response code="404">Not found. The specified domain or aggregate does not exist.</response>
    /// <response code="409">Concurrency conflict. Retry after the interval in the Retry-After header.</response>
    /// <response code="422">Unprocessable entity. The command was rejected by domain business rules.</response>
    /// <response code="429">Rate limit exceeded. Retry after the Retry-After interval.</response>
    /// <response code="503">Service unavailable or a nonretryable owner command refusal. Check the problem type and retryable field before retrying.</response>
    [HttpPost]
    [HttpPost("submit")]
    [Authorize(Policy = Hexalith.EventStore.ServiceDefaults.Authentication.EventStoreHttpHostSecurityExtensions.HumanPolicy)]
    [RequestSizeLimit(1_048_576)]
    [ProducesResponseType(typeof(SubmitCommandResponse), StatusCodes.Status202Accepted)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest, "application/problem+json")]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized, "application/problem+json")]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden, "application/problem+json")]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound, "application/problem+json")]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict, "application/problem+json")]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity, "application/problem+json")]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status429TooManyRequests, "application/problem+json")]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status503ServiceUnavailable, "application/problem+json")]
    public Task<IActionResult> Submit([FromBody] SubmitCommandRequest request, CancellationToken cancellationToken)
        => SubmitCoreAsync(request, workloadOnly: false, cancellationToken);

    /// <summary>Submits a command authenticated by a workload assertion with a tenant binding.</summary>
    [HttpPost("workload")]
    [Authorize(Policy = DaprInternalAuthenticationOptions.GatewayCommandSubmitPolicy)]
    [RequestSizeLimit(1_048_576)]
    public Task<IActionResult> SubmitWorkload([FromBody] SubmitCommandRequest request, CancellationToken cancellationToken)
        => SubmitCoreAsync(request, workloadOnly: true, cancellationToken);

    /// <summary>Submits an exact signed workload command while retaining its bound requester.</summary>
    [HttpPost("bound/workload")]
    [Authorize(Policy = DaprInternalAuthenticationOptions.GatewayCommandSubmitPolicy)]
    [RequestSizeLimit(1_048_576)]
    public async Task<IActionResult> SubmitBoundWorkload(
        [FromBody] BoundWorkloadCommandRequest request, CancellationToken cancellationToken) {
        if (request?.Command is not { } command || string.IsNullOrWhiteSpace(request.PrincipalId)) {
            return Forbid();
        }

        string? caller = User.FindFirst(EventStoreWorkloadAuthenticationDefaults.WorkloadClaimType)?.Value;
        string? workloadSubject = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
        string? allowed = caller is null ? null : configuration?[$"Authentication:BoundCommand:AllowedDomains:{caller}"];
        string[] domains = allowed?.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries) ?? [];
        bool signed = Request.Headers.TryGetValue(BoundWorkloadCommandProof.HeaderName, out var proof)
            && proof.Count == 1 && caller is not null
            && BoundWorkloadCommandProof.Verify(request, proof[0], caller,
                configuration?[$"Authentication:BoundStreamRead:PublicKeys:{caller}"], DateTimeOffset.UtcNow);
        if (string.IsNullOrWhiteSpace(caller) || workloadSubject != "workload:" + caller ||
            !domains.Contains(command.Domain, StringComparer.Ordinal) || !signed) {
            return Forbid();
        }

        ClaimsPrincipal? platformPrincipal = null;
        if (TenantCanonicalizer.IsPlatformScope(command.Tenant))
        {
            AuthenticateResult human = await HttpContext.AuthenticateAsync(JwtBearerDefaults.AuthenticationScheme).ConfigureAwait(false);
            platformPrincipal = human.Succeeded ? human.Principal : null;
            if (platformPrincipal is null || platformPrincipal.FindAll("sub").Count() != 1
                || !string.Equals(platformPrincipal.FindFirst("sub")?.Value, request.PrincipalId, StringComparison.Ordinal))
                return Forbid();
        }

        return await SubmitCoreAsync(command, workloadOnly: true, cancellationToken, request.PrincipalId, platformPrincipal)
            .ConfigureAwait(false);
    }

    private async Task<IActionResult> SubmitCoreAsync(SubmitCommandRequest request, bool workloadOnly,
        CancellationToken cancellationToken, string? boundPrincipalId = null, ClaimsPrincipal? platformPrincipal = null) {
        ArgumentNullException.ThrowIfNull(request);

        RestrictedHumanGateway? restriction = HttpContext.Features.Get<RestrictedHumanGateway>();
        if (restriction is not null && (workloadOnly || !restriction.Allows(request))) return Forbid();

        bool platformScope = TenantCanonicalizer.IsPlatformScope(request.Tenant);
        if (Request.Headers.ContainsKey("X-Hexalith-Scope") && (!platformScope
                || !string.Equals(Request.Headers["X-Hexalith-Scope"].ToString(), request.Tenant, StringComparison.Ordinal))
            || Request.Headers.ContainsKey("X-Hexalith-Tenant") && (!workloadOnly || platformScope))
            return BadRequest("Mixed or conflicting request scopes are not allowed.");
        if (!platformScope)
        {
            if (!TenantCanonicalizer.TryCanonicalize(request.Tenant, out string canonicalTenant))
                return Forbid();
            request = request with { Tenant = canonicalTenant };
        }
        ClaimsPrincipal scopePrincipal = platformPrincipal ?? User;
        IServiceProvider? services = HttpContext.RequestServices;
        RealmAdmission? admission = services?.GetService<RealmAdmission>();
        string? runGrant = null;
        if ((!workloadOnly || platformPrincipal is not null) && admission?.Admitted(scopePrincipal) == false)
            return Forbid();
        if (RunTenantAdmission.Operation(request.Domain, request.CommandType) is not null)
        {
            if (workloadOnly || admission is null || !platformScope || catalogAuthority is null
                || services?.GetService<Dapr.Actors.Client.IActorProxyFactory>() is not { } actors)
                return Forbid();
            runGrant = await admission.AdmitCommandAsync(User, request, actors, cancellationToken).ConfigureAwait(false);
            if (runGrant is null) return Forbid();
        }
        else if (RealmAdmission.IsSynthetic(scopePrincipal)
            && (workloadOnly || admission?.IsFixed(request.Tenant) != true || request.Domain is "tenants" or "global-administrators"))
            return Forbid();
        if ((!workloadOnly || platformScope) &&
            (!TenantCanonicalizer.TryCanonicalizeGrants(scopePrincipal.FindAll("eventstore:tenant").Select(claim => claim.Value), out IReadOnlySet<string> grants)
             || !platformScope && !grants.Contains(request.Tenant)))
            return Forbid();

        if (TenantProvisioningGuard.ValidateCommand(request) is string failure)
        {
            return TenantProvisioningProblem.Create(failure);
        }

        RouteCatalogDispatchLease? platformLease = null;
        if (platformScope)
        {
            if (workloadOnly && platformPrincipal is null || catalogAuthority is null)
                return Forbid();
            platformLease = await catalogAuthority.AcquireAsync(cancellationToken).ConfigureAwait(false);
        }
        await using var platformRelease = new RouteCatalogLeaseReleaser(platformLease).ConfigureAwait(false);
        if (platformScope)
        {
            if (runGrant is not null && !RealmAdmission.Declared(platformLease!.Snapshot.Envelope)) return Forbid();
            var selected = platformLease!.Snapshot.Resolve("command", TenantCanonicalizer.ReservedStorageTenant,
                request.Domain, request.CommandType);
            if (!LegacyTenantStorageScopeAdapter.TryMapPlatform(selected.Declaration, request.Tenant,
                    platformPrincipal ?? User, out string storageTenant))
                return Forbid();
            request = request with { Tenant = storageTenant };
        }

        if (request.Extensions?.Keys.Any(key => key.StartsWith("eventstore:run-tenant-", StringComparison.OrdinalIgnoreCase)
            || key.StartsWith("identity:", StringComparison.OrdinalIgnoreCase)
            || string.Equals(key, EventStoreGatewayVerifiedOrigin.ExtensionKey, StringComparison.OrdinalIgnoreCase)
            || string.Equals(key, EventStoreGatewayVerifiedOrigin.ActorExtensionKey, StringComparison.OrdinalIgnoreCase)) == true)
        {
            return BadRequest("Gateway identity evidence is reserved.");
        }

        bool retry = request.Extensions?.Keys.Any(key =>
            string.Equals(key, WorkloadRetry.ExtensionKey, StringComparison.OrdinalIgnoreCase)) == true;
        if (retry && (!workloadOnly || platformScope || boundPrincipalId is not null
            || request.Extensions is not { Count: 1 } || request.Extensions.Single() is not
                { Key: WorkloadRetry.ExtensionKey, Value: WorkloadRetry.Retry }
            || request.IdempotencyKey is not null || request.CorrelationId is not null && request.CorrelationId != request.MessageId
            || string.IsNullOrWhiteSpace(User.FindFirst(EventStoreWorkloadAuthenticationDefaults.ActorBindingClaimType)?.Value)))
        {
            return Forbid();
        }

        string? workload = workloadOnly
            ? User.FindFirst(EventStoreWorkloadAuthenticationDefaults.WorkloadClaimType)?.Value
            : null;
        if (workloadOnly && (string.IsNullOrWhiteSpace(workload)
            || boundPrincipalId is null && !retry && request.Extensions is { Count: > 0 }
            || boundPrincipalId is null && !string.Equals(
                User.FindFirst(EventStoreWorkloadAuthenticationDefaults.TenantBindingClaimType)?.Value,
                request.Tenant,
                StringComparison.Ordinal)
            || boundPrincipalId is null && !string.Equals(
                User.FindFirst(EventStoreWorkloadAuthenticationDefaults.DomainBindingClaimType)?.Value,
                request.Domain,
                StringComparison.Ordinal)))
        {
            return Forbid();
        }

        string correlationId = HttpContext.Items[CorrelationIdMiddleware.HttpContextKey]?.ToString()
            ?? UniqueIdHelper.GenerateSortableUniqueStringId();

        // Store tenant in HttpContext for error handlers and rate limiter OnRejected callback
        if (!string.IsNullOrEmpty(request.Tenant)) {
            HttpContext.Items["RequestTenantId"] = request.Tenant;
        }

        // Extract UserId from JWT -- use 'sub' claim ONLY (F-RT2: 'name' may be user-controllable)
        string? userId = workloadOnly
            ? boundPrincipalId ?? User.FindFirst(EventStoreWorkloadAuthenticationDefaults.ActorBindingClaimType)?.Value ?? workload
            : User.FindFirst("sub")?.Value;
        if (string.IsNullOrWhiteSpace(userId)) {
            logger.LogWarning(
                "JWT 'sub' claim missing for command submission. Rejecting request as unauthorized. CorrelationId={CorrelationId}.",
                correlationId);

            return Unauthorized();
        }

        // Bound workload requests wrap the command and do not necessarily run the DTO validator.
        if (!_ordinaryIdentifiers.Validate(request).IsValid) {
            return BadRequest(OrdinaryCommandIdentifierValidator.ReservedNamespaceMessage);
        }

        string messageId = request.MessageId ?? string.Empty;
        // SEC-4: Extension metadata sanitization at API gateway
        SanitizeResult sanitizeResult = extensionSanitizer.Sanitize(request.Extensions);
        if (!sanitizeResult.IsSuccess) {
            logger.LogWarning(
                "Security event: SecurityEvent={SecurityEvent}, CorrelationId={CorrelationId}, Tenant={TenantId}, Domain={Domain}, Reason={Reason}",
                "ExtensionMetadataRejected",
                correlationId,
                request.Tenant,
                request.Domain,
                sanitizeResult.RejectionReason);

            ProblemDetails problemDetails = ValidationProblemDetailsFactory.Create(
                sanitizeResult.RejectionReason!,
                new Dictionary<string, string> { ["extensions"] = sanitizeResult.RejectionReason! },
                correlationId,
                request.Tenant);
            problemDetails.Instance = HttpContext?.Request.Path;

            var sanitizationResponse = new ObjectResult(problemDetails) { StatusCode = StatusCodes.Status400BadRequest };
            sanitizationResponse.ContentTypes.Add("application/problem+json");
            return sanitizationResponse;
        }

        (Dictionary<string, string>? extensions, string? rejectedExtensionKey) = workloadOnly && boundPrincipalId is null
            ? (null, null)
            : BuildTrustedExtensions(request);
        if (rejectedExtensionKey is not null) {
            logger.LogWarning(
                "Security event: SecurityEvent={SecurityEvent}, CorrelationId={CorrelationId}, Tenant={TenantId}, Domain={Domain}, ExtensionKey={ExtensionKey}",
                "ReservedExtensionMetadataRejected",
                correlationId,
                request.Tenant,
                request.Domain,
                rejectedExtensionKey);

            const string reason = "Reserved extension metadata is not trusted for this authenticated caller and command.";
            ProblemDetails problemDetails = ValidationProblemDetailsFactory.Create(
                reason,
                new Dictionary<string, string> { ["extensions"] = reason },
                correlationId,
                request.Tenant);
            problemDetails.Instance = HttpContext?.Request.Path;

            var trustResponse = new ObjectResult(problemDetails) { StatusCode = StatusCodes.Status400BadRequest };
            trustResponse.ContentTypes.Add("application/problem+json");
            return trustResponse;
        }

        if (IdentityOperationCatalog.RequiresAdmission(request.CommandType)
            || identityAdmission?.RequiresAdmission(request.Domain, request.CommandType) == true)
        {
            // The installed mediator archives payloads and permits cached replies. Until a
            // conditional provider is qualified, never route a current delivery through it.
            if (request.Payload.ValueKind == JsonValueKind.Object && request.Payload.EnumerateObject().Any(property =>
                property.Name.Equals("bindingPurpose", StringComparison.OrdinalIgnoreCase)
                || property.Name.Equals("policyId", StringComparison.OrdinalIgnoreCase)
                    && property.Value.ValueKind == JsonValueKind.String && property.Value.GetString() == "party-actor-current-v1"))
            {
                return StatusCode(StatusCodes.Status403Forbidden);
            }

            if (identityAdmission is null)
            {
                return StatusCode(StatusCodes.Status403Forbidden);
            }

            byte[] admittedPayload = JsonSerializer.SerializeToUtf8Bytes(request.Payload);
            string logicalId = request.Payload.TryGetProperty("logicalId", out JsonElement logical)
                && logical.ValueKind == JsonValueKind.String ? logical.GetString()! : string.Empty;
            var scope = new IdentityAdmissionScope(request.Tenant, request.Domain, request.AggregateId,
                request.CommandType, messageId, logicalId, IdentityAdmissionProof.Digest(admittedPayload));
            string? proof = await identityAdmission.AdmitAsync(User, scope, admittedPayload, cancellationToken).ConfigureAwait(false);
            IdentityAdmissionEvidence? admitted = identityVerifier?.Verify(proof, scope);
            if (proof is null || admitted is null)
            {
                return StatusCode(StatusCodes.Status403Forbidden);
            }

            userId = admitted.OperatorActorId ?? admitted.SourceId;
            extensions ??= new Dictionary<string, string>(StringComparer.Ordinal);
            extensions[IdentityAdmissionProof.ExtensionKey] = proof;
        }

        if (workloadOnly)
        {
            extensions ??= new Dictionary<string, string>(StringComparer.Ordinal);
            extensions[EventStoreGatewayVerifiedOrigin.ExtensionKey] = workload!;
            if (retry) extensions[WorkloadRetry.ExtensionKey] = WorkloadRetry.Retry;
            string? verifiedActor = boundPrincipalId ?? User.FindFirst(EventStoreWorkloadAuthenticationDefaults.ActorBindingClaimType)?.Value;
            if (!string.IsNullOrWhiteSpace(verifiedActor))
            {
                extensions[EventStoreGatewayVerifiedOrigin.ActorExtensionKey] = verifiedActor;
            }
        }

        if (runGrant is not null)
        {
            extensions = new(StringComparer.Ordinal)
            {
                [RunTenantAdmission.Origin] = RunTenantAdmission.Client,
                [RunTenantAdmission.Grant] = runGrant,
            };
        }

        var command = new SubmitCommand(
            MessageId: messageId,
            Tenant: request.Tenant,
            Domain: request.Domain,
            AggregateId: request.AggregateId,
            CommandType: request.CommandType,
            Payload: JsonSerializer.SerializeToUtf8Bytes(request.Payload),
            CorrelationId: string.IsNullOrWhiteSpace(request.CorrelationId) ? messageId : request.CorrelationId,
            UserId: userId,
            Extensions: extensions,
            IsGlobalAdmin: IsGlobalAdministrator(platformPrincipal ?? User),
            IdempotencyKey: request.IdempotencyKey)
        {
            StatusEnrollment = restriction?.Enrollment,
            AuthenticatedSubject = workloadOnly
                ? boundPrincipalId ?? User.FindFirst(EventStoreWorkloadAuthenticationDefaults.ActorBindingClaimType)?.Value
                : User.FindFirst("sub")?.Value,
        };

        if (!workloadOnly && string.Equals(request.Domain, HumanAuthorityReceiptCodec.Audience, StringComparison.OrdinalIgnoreCase))
        {
            // The request's tenant and user fields are not identity evidence. Capture only the
            // authenticated, normalized JWT claims for signing after idempotency admission.
            string? verifiedSubject = User.FindFirst("sub")?.Value;
            bool hasVerifiedTenant = User.HasClaim("eventstore:tenant", request.Tenant);
            if (!hasVerifiedTenant || !string.Equals(verifiedSubject, userId, StringComparison.Ordinal))
            {
                return Forbid();
            }

            command = command with
            {
                HumanAuthority = new HumanAuthoritySource(
                    request.Tenant,
                    verifiedSubject!,
                    [.. User.FindAll("eventstore:permission")
                        .Select(claim => claim.Value)
                        .Where(value => !string.IsNullOrWhiteSpace(value))
                        .Distinct(StringComparer.Ordinal)]),
            };
        }

        if (workloadOnly || platformScope)
        {
            // The workload binding or declared human platform operation was checked at this gateway.
            HttpContext.Items[AuthorizationBehavior<SubmitCommand, SubmitCommandResult>.PrevalidatedAuthorizationContextKey]
                = new GatewayAuthorizationContext(request.Tenant, request.Domain, request.CommandType,
                    "command", request.AggregateId, SubjectId: platformScope ? userId : null);
        }

        SubmitCommandResult result = await requestDispatcher.SendAsync(command, cancellationToken).ConfigureAwait(false);

        // RFC 7231: Location header should be absolute URI
        string statusKey = result.MessageId ?? command.MessageId;
        if (restriction is not null)
        {
            if (!result.AcceptanceConfirmed)
                return StatusCode(StatusCodes.Status503ServiceUnavailable, new { outcome = "outcome-unknown" });

            // Only the handler can confirm both the execution identity (including replay)
            // and its versioned status. Recheck that exact receipt before publishing a poll URL.
            var owner = result.Ownership;
            if (owner is null || owner.Domain != command.Domain || owner.AggregateId != command.AggregateId
                || owner.CommandType != command.CommandType || !owner.Authorizes(restriction.Enrollment, command.Tenant, statusKey)
                || command.IdempotencyKey is null && owner.CorrelationId != command.CorrelationId
                || owner != await restriction.CorrespondingAsync(HttpContext.RequestServices.GetRequiredService<ICommandArchiveStore>(),
                    command.Tenant, statusKey, cancellationToken, owner, command.Payload).ConfigureAwait(false))
                return Accepted(new { outcome = "accepted-status-unavailable" });
            if (RestrictedGatewayCounters.Current is { } counters) counters.AdvertisedVersion = owner.Version;
        }
        string statusPath = workloadOnly && !platformScope
            ? $"/api/v1/commands/status/workload/{Uri.EscapeDataString(request.Tenant)}/{Uri.EscapeDataString(statusKey)}"
            : $"/api/v1/commands/status/{Uri.EscapeDataString(statusKey)}";
        string absoluteLocationUri = $"{Request.Scheme}://{Request.Host}{statusPath}";
        Response.Headers["Location"] = absoluteLocationUri;
        Response.Headers["Retry-After"] = "1";

        return Accepted(new SubmitCommandResponse(
            result.CorrelationId,
            ParseOptionalResultPayload(result.ResultPayload, result.CorrelationId, logger),
            statusKey)
        {
            ResultPayloadOmissionReason = result.ResultPayloadOmissionReason,
        });
    }

    private static JsonElement? ParseOptionalResultPayload(string? resultPayload, string correlationId, ILogger logger) {
        if (string.IsNullOrWhiteSpace(resultPayload)) {
            return null;
        }

        // DoS guard: reject oversized result payloads before parsing so a hostile or buggy
        // domain service cannot stall the request thread / consume large memory in JsonDocument.Parse.
        // resultPayload.Length is a cheap O(1) UTF-16 char count; since UTF-8 byte length is always
        // >= the UTF-16 char count, this cap also bounds the byte size. Lengths are logged as numbers
        // only -- never the payload content (Rule 5 / NFR12).
        if (resultPayload.Length > MaxResultPayloadCharacters) {
            logger.LogWarning(
                "Result payload from domain service for correlation '{CorrelationId}' exceeds the {MaxLength}-character parse cap (observed {ObservedLength}); returning no resultPayload.",
                correlationId,
                MaxResultPayloadCharacters,
                resultPayload.Length);
            return null;
        }

        try {
            using var document = JsonDocument.Parse(resultPayload, _payloadParseOptions);
            JsonElement element = document.RootElement.Clone();
            return element.ValueKind == JsonValueKind.Undefined ? null : element;
        }
        catch (JsonException) {
            logger.LogWarning(
                "Malformed result payload from domain service for correlation '{CorrelationId}' could not be parsed as JSON; returning no resultPayload.",
                correlationId);
            return null;
        }
    }

    private (Dictionary<string, string>? Extensions, string? RejectedExtensionKey) BuildTrustedExtensions(SubmitCommandRequest request) {
        IDictionary<string, string>? requestExtensions = request.Extensions;
        if (requestExtensions is null || requestExtensions.Count == 0) {
            return (null, null);
        }

        var trustedExtensions = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (KeyValuePair<string, string> extension in requestExtensions) {
            if (string.Equals(extension.Key, GlobalAdminExtensionKey, StringComparison.OrdinalIgnoreCase)) {
                logger.LogWarning(
                    "Reserved extension metadata key '{ExtensionKey}' was ignored for command submission.",
                    extension.Key);
                continue;
            }

            if (extension.Key.Contains(':', StringComparison.Ordinal)) {
                ITrustedCommandExtensionPolicy[] claimingPolicies;
                try {
                    claimingPolicies = trustedExtensionPolicies?
                        .Where(policy => policy.Claims(request.Domain, request.CommandType, extension.Key))
                        .Take(2)
                        .ToArray() ?? [];
                }
                catch (Exception) {
                    return (null, extension.Key);
                }

                if (claimingPolicies.Length != 1) {
                    return (null, extension.Key);
                }

                try {
                    SubmitCommandRequest policyCommand = request with { Extensions = null };
                    if (!claimingPolicies[0].Accepts(User, policyCommand, extension.Key, extension.Value)) {
                        return (null, extension.Key);
                    }
                }
                catch (Exception) {
                    return (null, extension.Key);
                }
            }

            trustedExtensions[extension.Key] = extension.Value;
        }

        return (trustedExtensions.Count > 0 ? trustedExtensions : null, null);
    }

    private static bool IsGlobalAdministrator(ClaimsPrincipal principal)
        => GlobalAdministratorHelper.IsGlobalAdministrator(principal);

}
