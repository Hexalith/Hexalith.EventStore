
using System.Diagnostics;

using Hexalith.Commons.UniqueIds;
using Hexalith.EventStore.Contracts.Commands;
using Hexalith.EventStore.Contracts.Identity;
using Hexalith.EventStore.Authorization;
using Hexalith.EventStore.Pipeline;
using Hexalith.EventStore.ServiceDefaults.Routing;
using Hexalith.EventStore.ErrorHandling;
using Hexalith.EventStore.Middleware;
using Hexalith.EventStore.Models;
using Hexalith.EventStore.Server.Identity;
using Hexalith.EventStore.Server.Commands;
using Hexalith.EventStore.Server.Diagnostics;
using Hexalith.EventStore.Server.Pipeline;
using Hexalith.EventStore.Server.Pipeline.Commands;
using Hexalith.EventStore.Server.Telemetry;
using Hexalith.EventStore.Telemetry;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Hexalith.EventStore.Controllers;
/// <summary>
/// Controller for replaying previously failed commands.
/// Route: POST /api/v1/commands/replay/{correlationId}
/// </summary>
[ApiController]
[Authorize(Policy = Hexalith.EventStore.ServiceDefaults.Authentication.EventStoreHttpHostSecurityExtensions.HumanPolicy)]
[Route("api/v1/commands/replay")]
[Tags("Commands")]
public class ReplayController(
    ICommandArchiveStore archiveStore,
    ICommandStatusStore statusStore,
    IRequestDispatcher requestDispatcher,
    ILogger<ReplayController> logger,
    ICommandCorrelationIndex? correlationIndex = null,
    IRouteCatalogAuthority? catalogAuthority = null) : ControllerBase {
    private static readonly HashSet<CommandStatus> _replayableStatuses =
    [
        CommandStatus.Rejected,
        CommandStatus.PublishFailed,
        CommandStatus.TimedOut,
    ];

    /// <summary>
    /// Replays a previously failed command by correlation ID.
    /// </summary>
    /// <remarks>
    /// Retrieves the archived command and resubmits it through the full processing pipeline
    /// with a new correlation ID. Only commands in terminal failure states (Rejected,
    /// terminal PublishFailed where <see cref="CommandStatusRecord.Retryable"/> is not <see langword="true"/>,
    /// TimedOut) can be replayed. Commands in <see cref="CommandStatus.PublishFailed"/> with
    /// <see cref="CommandStatusRecord.Retryable"/> equal to <see langword="true"/> have an active
    /// publication recovery drain armed and return 409 Conflict until recovery completes or exhausts.
    /// </remarks>
    /// <response code="202">Replay accepted. Check status at the Location header URL.</response>
    /// <response code="400">Invalid correlation ID format.</response>
    /// <response code="401">Authentication required. Provide a valid JWT Bearer token.</response>
    /// <response code="403">Forbidden. No tenant authorization claims found.</response>
    /// <response code="404">No archived command found for the given correlation ID.</response>
    /// <response code="409">Conflict. Command is not in a replayable state.</response>
    /// <response code="429">Rate limit exceeded. Retry after the Retry-After interval.</response>
    /// <response code="500">Internal server error. Archived command data is corrupted.</response>
    [HttpPost("{correlationId}")]
    [RequestSizeLimit(1_048_576)]
    [ProducesResponseType(typeof(ReplayCommandResponse), StatusCodes.Status202Accepted)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest, "application/problem+json")]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden, "application/problem+json")]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound, "application/problem+json")]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict, "application/problem+json")]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status500InternalServerError, "application/problem+json")]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status429TooManyRequests, "application/problem+json")]
    public async Task<IActionResult> Replay(string correlationId, CancellationToken cancellationToken) {
        ArgumentNullException.ThrowIfNull(correlationId);

        using Activity? activity = EventStoreActivitySources.EventStore.StartActivity(
            EventStoreActivitySources.Replay, ActivityKind.Server);

        string requestCorrelationId = HttpContext.Items[CorrelationIdMiddleware.HttpContextKey]?.ToString()
            ?? correlationId;
        if (CorrelationIdGrammar.IsValid(requestCorrelationId))
        {
            _ = activity?.SetTag(EventStoreActivitySource.TagCorrelationId, requestCorrelationId);
        }

        try {
            if (!MessageIdGrammar.IsValid(correlationId, version: 1)) {
                _ = (activity?.SetStatus(ActivityStatusCode.Error, "InvalidCorrelationId"));
                return CreateProblemDetails(
                    StatusCodes.Status400BadRequest,
                    ProblemTypeUris.BadRequest,
                    "Bad Request",
                    $"Correlation ID must be 1-{CorrelationIdMiddleware.MaxIdentifierLength} characters of alphanumerics and hyphens (with alphanumeric anchors).",
                    requestCorrelationId);
            }

            // Store correlationId in HttpContext.Items for error handler access
            HttpContext.Items["ReplayCorrelationId"] = correlationId;

            if (!TryResolveExplicitReplayScope(out string storageTenant, out string requestScope)) {
                logger.LogWarning(
                    "Replay denied: invalid or unauthorized explicit scope. CorrelationId={CorrelationId}",
                    requestCorrelationId);

                _ = (activity?.SetStatus(ActivityStatusCode.Error, "NoTenantClaims"));
                return CreateProblemDetails(
                    StatusCodes.Status403Forbidden,
                    ProblemTypeUris.Forbidden,
                    "Forbidden",
                    "An authorized explicit scope is required.",
                    requestCorrelationId);
            }

            List<string> tenantClaims = [storageTenant];

            // Search only authorized tenants. New archive records are message-primary; the
            // bounded correlation index provides compatibility without a state-store scan.
            var matches = new List<(string Tenant, string MessageId, ArchivedCommand Command)>();
            var legacyMatches = new List<(string Tenant, ArchivedCommand Command)>();

            foreach (string tenant in tenantClaims) {
                _ = (activity?.SetTag(EventStoreActivitySource.TagTenantId, tenant));

                ArchivedCommand? directCommand = await archiveStore
                    .ReadCommandAsync(tenant, correlationId, cancellationToken)
                    .ConfigureAwait(false);
                if (directCommand is not null && !ReplayDomainAllowed(directCommand.Domain, requestScope))
                    directCommand = null;
                CurrentBindingGuard.RefuseIfCurrent(directCommand, requestCorrelationId);

                if (directCommand is not null
                    && string.Equals(directCommand.MessageId, correlationId, StringComparison.Ordinal)) {
                    matches.Add((tenant, correlationId, directCommand));
                    continue;
                }

                if (correlationIndex is not null) {
                    // A replay can still be refused. Do not prune or refresh a durable index during lookup.
                    CommandCorrelationResolution resolution = correlationIndex is DaprCommandCorrelationIndex daprIndex
                        ? await daprIndex.ResolveForReplayAsync(tenant, correlationId, cancellationToken).ConfigureAwait(false)
                        : await correlationIndex.ResolveAsync(tenant, correlationId, cancellationToken).ConfigureAwait(false);
                    if (resolution.Outcome == CommandCorrelationResolutionOutcome.Ambiguous) {
                        return CreateCorrelationAmbiguityProblemDetails(requestCorrelationId);
                    }

                    if (resolution is { Outcome: CommandCorrelationResolutionOutcome.Resolved, MessageId: not null }) {
                        ArchivedCommand? indexedCommand = await archiveStore
                            .ReadCommandAsync(tenant, resolution.MessageId, cancellationToken)
                            .ConfigureAwait(false);
                        if (indexedCommand is not null && !ReplayDomainAllowed(indexedCommand.Domain, requestScope))
                            indexedCommand = null;
                        CurrentBindingGuard.RefuseIfCurrent(indexedCommand, requestCorrelationId);
                        if (indexedCommand is not null) {
                            matches.Add((tenant, resolution.MessageId, indexedCommand));
                            continue;
                        }
                    }
                }

                if (directCommand is not null) {
                    legacyMatches.Add((tenant, directCommand));
                }
            }

            if (matches.Count > 1 || (matches.Count == 0 && legacyMatches.Count > 1)) {
                return CreateCorrelationAmbiguityProblemDetails(requestCorrelationId);
            }

            ArchivedCommand? archivedCommand = null;
            string? foundTenant = null;
            string? originalMessageId = null;
            if (matches.Count == 1) {
                (foundTenant, originalMessageId, archivedCommand) = matches[0];
            }
            else if (legacyMatches.Count == 1) {
                (foundTenant, archivedCommand) = legacyMatches[0];
                originalMessageId = correlationId;
            }

            // AC #4: 404 for non-existent or expired correlation ID
            if (archivedCommand is null || foundTenant is null) {
                logger.LogDebug(
                    "Archived command not found: CorrelationId={CorrelationId}, TenantsSearched={Tenants}",
                    correlationId,
                    string.Join(",", tenantClaims));

                _ = (activity?.SetStatus(ActivityStatusCode.Error, "NotFound"));
                return CreateProblemDetails(
                    StatusCodes.Status404NotFound,
                    ProblemTypeUris.NotFound,
                    "Not Found",
                    $"No command found for correlation ID '{correlationId}'.",
                    requestCorrelationId);
            }

            // Store tenantId in HttpContext.Items for error handler access
            HttpContext.Items["RequestTenantId"] = foundTenant;

            // AC #3: Read current status to validate replayability
            CommandStatusRecord? statusRecord = await statusStore
                .ReadStatusAsync(foundTenant, originalMessageId!, cancellationToken)
                .ConfigureAwait(false);

            // H5: Null status (expired or never written) -- cannot determine replayability
            if (statusRecord is null) {
                _ = (activity?.SetStatus(ActivityStatusCode.Error, "Conflict"));
                return CreateConflictProblemDetails(
                    "Unknown",
                    $"Status tracking for command '{correlationId}' has expired. Cannot determine replayability. Replay is permitted only for commands with terminal failure status (Rejected, PublishFailed, TimedOut).",
                    requestCorrelationId);
            }

            // Check if status is replayable
            bool isRetryablePublishFailed = statusRecord.Status == CommandStatus.PublishFailed
                && statusRecord.Retryable is true;

            if (!_replayableStatuses.Contains(statusRecord.Status) || isRetryablePublishFailed)
            {
                string detail = statusRecord.Status == CommandStatus.Completed
                    ? $"Command '{correlationId}' has already completed successfully. Replay is not permitted for completed commands. Replay is permitted only for commands with terminal failure status (Rejected, PublishFailed, TimedOut)."
                    : isRetryablePublishFailed
                        ? $"Command '{correlationId}' has publication recovery still in-flight and retryable (status: {statusRecord.Status}). Wait for automatic recovery to complete or exhaust before replaying. Replay is permitted only for commands with terminal failure status (Rejected, terminal PublishFailed, TimedOut)."
                        : $"Command '{correlationId}' is currently in-flight (status: {statusRecord.Status}). Wait for processing to complete or time out before replaying. Replay is permitted only for commands with terminal failure status (Rejected, PublishFailed, TimedOut).";

                _ = (activity?.SetStatus(ActivityStatusCode.Error, "Conflict"));
                return CreateConflictProblemDetails(
                    statusRecord.Status.ToString(),
                    detail,
                    requestCorrelationId);
            }

            string previousStatus = statusRecord.Status.ToString();

            // Archived membership and origin cannot authorize another execution.
            if (RunTenantAdmission.Operation(archivedCommand.Domain, archivedCommand.CommandType) is not null
                || archivedCommand.Extensions?.ContainsKey(RunTenantAdmission.Origin) == true)
                return Forbid();

            string? provisioningFailure = TenantProvisioningGuard.ValidateReplay(archivedCommand);
            RouteCatalogDispatchLease? platformLease = null;
            if (TenantCanonicalizer.IsPlatformScope(requestScope))
            {
                // Check the same catalog permission before disclosing a refusal. Even a released
                // dispatch lease permanently advances the catalog's sequence.
                if (provisioningFailure is not null && catalogAuthority is RouteCatalogAuthority authority)
                    platformLease = await authority.AcquireReadOnlyAsync(cancellationToken).ConfigureAwait(false);
                else if (provisioningFailure is null && catalogAuthority is not null)
                    platformLease = await catalogAuthority.AcquireAsync(cancellationToken).ConfigureAwait(false);
                else
                    return StatusCode(StatusCodes.Status503ServiceUnavailable);
            }
            await using var platformRelease = new RouteCatalogLeaseReleaser(platformLease).ConfigureAwait(false);
            if (platformLease is not null)
            {
                var declared = platformLease.Snapshot.Resolve("command", storageTenant,
                    archivedCommand.Domain, archivedCommand.CommandType);
                if (!LegacyTenantStorageScopeAdapter.TryMapPlatform(declared.Declaration, requestScope, User, out _))
                    return Forbid();
            }

            string replayCorrelationId;
            SubmitCommand command;
            try {
                if (provisioningFailure is not null)
                {
                    // A corrupt archive is a storage error, even when its payload fails tenant validation.
                    archivedCommand.ValidateForReplay(requestCorrelationId, foundTenant);
                    return TenantProvisioningProblem.Create(provisioningFailure);
                }

                replayCorrelationId = UniqueIdHelper.GenerateSortableUniqueStringId();
                command = archivedCommand.ToSubmitCommand(replayCorrelationId, foundTenant);
            }
            catch (InvalidOperationException ex) {
                logger.LogError(
                    ex,
                    "Corrupted archived command: CorrelationId={CorrelationId}, TenantId={TenantId}",
                    correlationId,
                    foundTenant);

                _ = (activity?.SetStatus(ActivityStatusCode.Error, "CorruptedArchive"));
                return CreateProblemDetails(
                    StatusCodes.Status500InternalServerError,
                    ProblemTypeUris.InternalServerError,
                    "Internal Server Error",
                    $"Stored command data for '{correlationId}' is invalid and cannot be replayed.",
                    requestCorrelationId);
            }

            logger.LogInformation(
                "Replay initiated: CorrelationId={CorrelationId}, OriginalCorrelationId={OriginalCorrelationId}, TenantId={TenantId}, PreviousStatus={PreviousStatus}, IsReplay={IsReplay}",
                replayCorrelationId,
                correlationId,
                foundTenant,
                previousStatus,
                true);

            if (platformLease is not null)
            {
                HttpContext.Items[AuthorizationBehavior<SubmitCommand, SubmitCommandResult>.PrevalidatedAuthorizationContextKey]
                    = new GatewayAuthorizationContext(storageTenant, command.Domain, command.CommandType,
                        "command", command.AggregateId, User.FindFirst("sub")?.Value);
            }

            _ = await requestDispatcher.SendAsync(command, cancellationToken).ConfigureAwait(false);

            // AC #1: Return 202 Accepted with replay response
            string absoluteLocationUri = $"{Request.Scheme}://{Request.Host}/api/v1/commands/status/{command.MessageId}";
            Response.Headers["Location"] = absoluteLocationUri;
            Response.Headers["Retry-After"] = "1";

            _ = (activity?.SetStatus(ActivityStatusCode.Ok));
            return Accepted(
                absoluteLocationUri,
                new ReplayCommandResponse(
                    replayCorrelationId,
                    IsReplay: true,
                    PreviousStatus: previousStatus,
                    OriginalCorrelationId: archivedCommand.CorrelationId ?? correlationId,
                    MessageId: command.MessageId,
                    OriginalMessageId: archivedCommand.MessageId));
        }
        catch (OwnerCommandRefusedException refusal) when (refusal.Code == CurrentBindingGuard.Refusal) {
            return Forbid();
        }
        catch (OperationCanceledException) {
            throw;
        }
        catch (Exception ex) {
            ProtectedDataDiagnosticRedactor.RecordActivityException(activity, ex, "replay");
            throw;
        }
    }

    private bool TryResolveExplicitReplayScope(out string storageTenant, out string requestScope)
    {
        storageTenant = string.Empty;
        requestScope = string.Empty;
        bool hasTenant = Request.Headers.TryGetValue("X-Hexalith-Tenant", out var tenantHeader);
        bool hasPlatform = Request.Headers.TryGetValue("X-Hexalith-Scope", out var platformHeader);
        if (hasTenant == hasPlatform || tenantHeader.Count > 1 || platformHeader.Count > 1
            || Request.Query.ContainsKey("tenant") || Request.Query.ContainsKey("tenantId")
            || User.Identity?.IsAuthenticated != true
            || !TenantCanonicalizer.TryCanonicalizeGrants(
                User.FindAll("eventstore:tenant").Select(claim => claim.Value), out IReadOnlySet<string> grants))
            return false;

        if (hasTenant)
        {
            if (!TenantCanonicalizer.TryCanonicalize(tenantHeader[0], out string canonicalTenant)
                || !grants.Contains(canonicalTenant))
                return false;
            requestScope = storageTenant = canonicalTenant;
            return true;
        }

        requestScope = platformHeader[0]!;
        string? permission = requestScope switch
        {
            "platform:tenants" => "tenants:read",
            "platform:global-administrators" => "global-administrators:read",
            _ => null,
        };
        if (permission is null || User.FindAll("eventstore:permission").Count(claim =>
                string.Equals(claim.Value, permission, StringComparison.Ordinal)) != 1)
            return false;
        storageTenant = TenantCanonicalizer.ReservedStorageTenant;
        return true;
    }

    private static bool ReplayDomainAllowed(string? domain, string requestScope)
        => requestScope switch
        {
            "platform:tenants" => domain == "tenants",
            "platform:global-administrators" => domain == "global-administrators",
            _ => true,
        };

    private ObjectResult CreateProblemDetails(int statusCode, string type, string title, string detail, string correlationId) {
        var problemDetails = new ProblemDetails {
            Status = statusCode,
            Title = title,
            Type = type,
            Detail = detail,
            Instance = HttpContext?.Request.Path,
            Extensions =
            {
                ["correlationId"] = correlationId,
                ["tenantId"] = HttpContext?.Items["RequestTenantId"]?.ToString(),
            },
        };

        if (HttpContext is not null) {
            Response.ContentType = "application/problem+json";
        }

        return new ObjectResult(problemDetails) { StatusCode = statusCode };
    }

    private ObjectResult CreateConflictProblemDetails(string currentStatus, string detail, string requestCorrelationId) {
        var problemDetails = new ProblemDetails {
            Status = StatusCodes.Status409Conflict,
            Title = "Conflict",
            Type = ProblemTypeUris.ConcurrencyConflict,
            Detail = detail,
            Instance = HttpContext?.Request.Path,
            Extensions =
            {
                ["correlationId"] = requestCorrelationId,
                ["tenantId"] = HttpContext?.Items["RequestTenantId"]?.ToString(),
                ["currentStatus"] = currentStatus,
            },
        };

        if (HttpContext is not null) {
            Response.ContentType = "application/problem+json";
        }

        return new ObjectResult(problemDetails) { StatusCode = StatusCodes.Status409Conflict };
    }

    private ObjectResult CreateCorrelationAmbiguityProblemDetails(string requestCorrelationId)
        => CreateProblemDetails(
            StatusCodes.Status409Conflict,
            ProblemTypeUris.CommandCorrelationAmbiguous,
            "Ambiguous Command Correlation",
            "The correlation identifier maps to multiple commands. Replay using the command MessageId.",
            requestCorrelationId);
}
