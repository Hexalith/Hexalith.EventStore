
using System.Diagnostics;
using System.Security.Claims;

using Hexalith.EventStore.Authentication;
using Hexalith.EventStore.Authorization;
using Hexalith.EventStore.Client.Gateway;
using Hexalith.EventStore.Contracts.Commands;
using Hexalith.EventStore.Contracts.Identity;
using Hexalith.EventStore.ErrorHandling;
using Hexalith.EventStore.Middleware;
using Hexalith.EventStore.Models;
using Hexalith.EventStore.Server.Commands;
using Hexalith.EventStore.Server.Diagnostics;
using Hexalith.EventStore.Server.Telemetry;
using Hexalith.EventStore.ServiceDefaults.Authentication;
using Hexalith.EventStore.Telemetry;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Hexalith.EventStore.Controllers;
/// <summary>
/// Controller for querying command processing status.
/// Route matches the Location header set by <see cref="CommandsController"/> (H5).
/// </summary>
[ApiController]
[Route("api/v1/commands/status")]
[Tags("Commands")]
public class CommandStatusController : ControllerBase {
    private readonly ICommandStatusStore _statusStore;
    private readonly ILogger<CommandStatusController> _logger;
    private readonly IConfiguration? _configuration;

    /// <summary>
    /// Initializes a new instance of the <see cref="CommandStatusController"/> class.
    /// </summary>
    /// <param name="statusStore">The command status store.</param>
    /// <param name="logger">The controller logger.</param>
    public CommandStatusController(
        ICommandStatusStore statusStore,
        ILogger<CommandStatusController> logger)
        : this(statusStore, logger, configuration: null)
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="CommandStatusController"/> class with host configuration for bound workload proof verification.
    /// </summary>
    /// <param name="statusStore">The command status store.</param>
    /// <param name="logger">The controller logger.</param>
    /// <param name="configuration">Optional host configuration providing bound workload public keys and domain allowlists.</param>
    [Microsoft.Extensions.DependencyInjection.ActivatorUtilitiesConstructor]
    public CommandStatusController(
        ICommandStatusStore statusStore,
        ILogger<CommandStatusController> logger,
        IConfiguration? configuration = null)
    {
        _statusStore = statusStore;
        _logger = logger;
        _configuration = configuration;
    }

    /// <summary>Preserves the original packaged constructor for existing clients.</summary>
    /// <param name="statusStore">The command status store.</param>
    /// <param name="logger">The controller logger.</param>
    /// <param name="correlationIndex">An unused compatibility parameter. Status does not resolve correlation IDs.</param>
    public CommandStatusController(
        ICommandStatusStore statusStore,
        ILogger<CommandStatusController> logger,
        ICommandCorrelationIndex? correlationIndex = null)
        : this(statusStore, logger, configuration: null)
    {
        _ = correlationIndex;
    }

    /// <summary>
    /// Gets the current processing status of a command by its exact message ID.
    /// </summary>
    /// <remarks>
    /// Returns status only in the authenticated user's explicitly selected, authorized tenant or platform scope.
    ///
    /// **Command Lifecycle States:**
    ///
    /// *In-flight states* (continue polling with the Retry-After interval from the 202 response):
    /// - **Received**: Command accepted, queued for processing
    /// - **Processing**: Domain service invocation in progress
    /// - **EventsStored**: Events persisted to state store
    /// - **EventsPublished**: Events published to pub/sub topics
    ///
    /// *Terminal states* (polling should stop):
    /// - **Completed**: Full pipeline completed successfully
    /// - **Rejected**: Domain business rule rejection
    /// - **PublishFailed** with Retryable false or null: no polling interval is advertised
    /// - **TimedOut**: Processing exceeded timeout threshold
    ///
    /// PublishFailed with Retryable true also advertises Retry-After while recovery is armed.
    /// Null recovery metadata is unknown. These fields do not imply success, a retry deadline,
    /// or permission to resubmit. Enum terminal and replay classifications remain compatible.
    /// </remarks>
    /// <response code="200">Command status found. See response body for current state.</response>
    /// <response code="400">Bad request. Invalid message ID format.</response>
    /// <response code="401">Authentication required.</response>
    /// <response code="403">Forbidden. An authorized explicit scope is required.</response>
    /// <response code="404">No command status found for the given message ID in the selected scope.</response>
    /// <response code="429">Rate limit exceeded. Retry after the Retry-After interval.</response>
    [Hexalith.EventStore.Contracts.Routing.EventStoreTechnicalHttpController]
    [HttpGet("{messageId}")]
    [Authorize(Policy = Hexalith.EventStore.ServiceDefaults.Authentication.EventStoreHttpHostSecurityExtensions.HumanPolicy)]
    [ProducesResponseType(typeof(CommandStatusResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status429TooManyRequests, "application/problem+json")]
    public async Task<IActionResult> GetStatus(string messageId, CancellationToken cancellationToken) {
        ArgumentNullException.ThrowIfNull(messageId);

        using Activity? activity = EventStoreActivitySources.EventStore.StartActivity(
            EventStoreActivitySources.QueryStatus, ActivityKind.Server);

        string requestCorrelationId = HttpContext.Items[CorrelationIdMiddleware.HttpContextKey]?.ToString()
            ?? messageId;
        if (CorrelationIdGrammar.IsValid(requestCorrelationId))
        {
            _ = activity?.SetTag(EventStoreActivitySource.TagCorrelationId, requestCorrelationId);
        }

        try {
            if (!MessageIdGrammar.IsValid(messageId, version: 1)) {
                _ = (activity?.SetStatus(ActivityStatusCode.Error, "InvalidMessageId"));
                return CreateProblemDetails(
                    StatusCodes.Status400BadRequest,
                    ProblemTypeUris.BadRequest,
                    "Bad Request",
                    "Message ID must be 1-128 characters of alphanumerics and hyphens (with alphanumeric anchors).",
                    requestCorrelationId);
            }

            if (!TryResolveExplicitStatusScope(out string storageTenant)) {
                _logger.LogWarning(
                    "Status query denied: invalid or unauthorized explicit scope. CorrelationId={CorrelationId}",
                    requestCorrelationId);

                _ = (activity?.SetStatus(ActivityStatusCode.Error, "NoTenantClaims"));
                return CreateProblemDetails(
                    StatusCodes.Status403Forbidden,
                    ProblemTypeUris.Forbidden,
                    "Forbidden",
                    "An authorized explicit scope is required.",
                    requestCorrelationId);
            }

            _ = activity?.SetTag(EventStoreActivitySource.TagTenantId, storageTenant);
            CommandStatusRecord? record;
            if (HttpContext.Features.Get<RestrictedHumanGateway>() is { } restriction)
            {
                var archive = HttpContext.RequestServices.GetRequiredService<ICommandArchiveStore>();
                var owner = await restriction.CorrespondingAsync(archive, storageTenant, messageId, cancellationToken).ConfigureAwait(false);
                if (owner is null) return Forbid();
                try
                {
                    var observation = await _statusStore.ObserveOwnedStatusAsync(owner, cancellationToken).ConfigureAwait(false);
                    if (observation is not { IsDefinitive: true } || !owner.Matches(observation.Record)
                        || !await owner.IsCurrentAsync(archive, cancellationToken).ConfigureAwait(false))
                        return Forbid();
                    if (RestrictedGatewayCounters.Current is { } counters) counters.PolledVersion = owner.Version;
                    record = observation.Record;
                }
                catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) { throw; }
                catch (Exception) { return Forbid(); }
            }
            else
            {
                record = await _statusStore.ReadStatusAsync(storageTenant, messageId, cancellationToken).ConfigureAwait(false);
            }
            if (record is not null
                && string.Equals(record.MessageId, messageId, StringComparison.Ordinal)
                && StatusDomainAllowed(record.Domain, Request.Headers["X-Hexalith-Scope"].ToString()))
            {
                return CreateStatusResult(storageTenant, messageId, record, activity);
            }

            _logger.LogDebug(
                "Status not found: MessageId={MessageId}, CorrelationId={CorrelationId}, Tenant={Tenant}",
                messageId,
                requestCorrelationId,
                storageTenant);

            _ = (activity?.SetStatus(ActivityStatusCode.Error, "NotFound"));
            return CreateProblemDetails(
                StatusCodes.Status404NotFound,
                ProblemTypeUris.CommandStatusNotFound,
                "Not Found",
                $"No command status found for message ID '{messageId}' in the selected scope.",
                requestCorrelationId);
        }
        catch (OperationCanceledException) {
            throw;
        }
        catch (Exception ex) {
            ProtectedDataDiagnosticRedactor.RecordActivityException(activity, ex, "command-status");
            throw;
        }
    }

    /// <summary>Reads one tenant-bound, message-primary status for an authenticated workload.</summary>
    [Hexalith.EventStore.Contracts.Routing.EventStoreTechnicalHttpController]
    [HttpGet("workload/{tenant}/{messageId}")]
    [Authorize(Policy = DaprInternalAuthenticationOptions.GatewayCommandStatusPolicy)]
    [ProducesResponseType(typeof(CommandStatusResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetWorkloadStatus(string tenant, string messageId, CancellationToken cancellationToken)
    {
        if (!TenantCanonicalizer.TryCanonicalize(tenant, out string canonicalTenant)
            || Request.Headers.ContainsKey("X-Hexalith-Tenant")
            || Request.Headers.ContainsKey("X-Hexalith-Scope")
            || Request.Query.ContainsKey("tenant") || Request.Query.ContainsKey("tenantId"))
        {
            return Forbid();
        }

        string[] callers = User.FindAll(EventStoreWorkloadAuthenticationDefaults.WorkloadClaimType)
            .Select(static claim => claim.Value)
            .ToArray();
        if (callers.Length != 1 || string.IsNullOrWhiteSpace(callers[0]))
        {
            return Forbid();
        }

        string caller = callers[0];
        string[] boundTenants = User.FindAll(EventStoreWorkloadAuthenticationDefaults.TenantBindingClaimType)
            .Select(static claim => claim.Value)
            .ToArray();
        string[] boundDomains = User.FindAll(EventStoreWorkloadAuthenticationDefaults.DomainBindingClaimType)
            .Select(static claim => claim.Value)
            .ToArray();
        bool hasAnyJwtBinding = boundTenants.Length > 0 || boundDomains.Length > 0;
        string? boundDomain = null;
        if (hasAnyJwtBinding)
        {
            if (boundTenants.Length != 1
                || !string.Equals(boundTenants[0], canonicalTenant, StringComparison.Ordinal)
                || boundDomains.Length != 1
                || string.IsNullOrWhiteSpace(boundDomains[0]))
            {
                return Forbid();
            }

            boundDomain = boundDomains[0];
        }

        bool hasProof = Request.Headers.TryGetValue(BoundWorkloadCommandProof.HeaderName, out var proofHeader);
        string[]? allowedDomains = null;
        if (hasProof)
        {
            string[] subjects = User.FindAll(ClaimTypes.NameIdentifier)
                .Select(static claim => claim.Value)
                .ToArray();
            string? allowed = _configuration?[$"Authentication:BoundCommand:AllowedDomains:{caller}"];
            allowedDomains = allowed?.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
                .Where(static domain => !domain.Contains('*', StringComparison.Ordinal))
                .ToArray() ?? [];
            bool proofValid = subjects.Length == 1
                && string.Equals(subjects[0], "workload:" + caller, StringComparison.Ordinal)
                && allowedDomains.Length > 0
                && proofHeader.Count == 1
                && BoundWorkloadCommandProof.VerifyStatusLookup(
                    canonicalTenant,
                    messageId,
                    proofHeader[0],
                    caller,
                    _configuration?[$"Authentication:BoundStreamRead:PublicKeys:{caller}"],
                    DateTimeOffset.UtcNow);
            if (!proofValid)
            {
                return Forbid();
            }
        }
        else if (!hasAnyJwtBinding)
        {
            return Forbid();
        }

        if (!MessageIdGrammar.IsValid(messageId, version: 1))
        {
            return BadRequest();
        }

        CommandStatusRecord? record = await _statusStore.ReadStatusAsync(canonicalTenant, messageId, cancellationToken)
            .ConfigureAwait(false);
        bool domainAuthorized = record is not null
            && !string.IsNullOrWhiteSpace(record.Domain)
            && (boundDomain is null || string.Equals(record.Domain, boundDomain, StringComparison.Ordinal))
            && (allowedDomains is null || allowedDomains.Contains(record.Domain, StringComparer.Ordinal));
        return record is not null
            && string.Equals(record.MessageId, messageId, StringComparison.Ordinal)
            && domainAuthorized
            ? CreateStatusResult(canonicalTenant, messageId, record, Activity.Current)
            : NotFound();
    }

    private bool TryResolveExplicitStatusScope(out string storageTenant)
    {
        storageTenant = string.Empty;
        bool hasTenant = Request.Headers.TryGetValue("X-Hexalith-Tenant", out var tenantHeader);
        bool hasPlatform = Request.Headers.TryGetValue("X-Hexalith-Scope", out var platformHeader);
        if (hasTenant == hasPlatform || Request.Query.ContainsKey("tenant") || Request.Query.ContainsKey("tenantId")
            || tenantHeader.Count > 1 || platformHeader.Count > 1 || User.Identity?.IsAuthenticated != true)
            return false;

        if (!TenantCanonicalizer.TryCanonicalizeGrants(
            User.FindAll("eventstore:tenant").Select(claim => claim.Value), out IReadOnlySet<string> grants))
            return false;

        if (hasTenant)
        {
            if (!TenantCanonicalizer.TryCanonicalize(tenantHeader[0], out string canonicalTenant)
                || !grants.Contains(canonicalTenant))
                return false;
            storageTenant = canonicalTenant;
            return true;
        }

        string? permission = platformHeader[0] switch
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

    private static bool StatusDomainAllowed(string? domain, string platformScope)
        => platformScope switch
        {
            "platform:tenants" => domain == "tenants",
            "platform:global-administrators" => domain == "global-administrators",
            _ => true,
        };

    private IActionResult CreateStatusResult(
        string tenant,
        string messageId,
        CommandStatusRecord record,
        Activity? activity) {
        _logger.LogDebug(
            "Status found: MessageId={MessageId}, CorrelationId={CorrelationId}, Tenant={Tenant}, Status={Status}",
            messageId,
            record.CorrelationId,
            tenant,
            record.Status);

        if (!record.Status.IsTerminal() || (record.Status == CommandStatus.PublishFailed && record.Retryable == true)) {
            Response.Headers["Retry-After"] = "1";
        }

        _ = (activity?.SetStatus(ActivityStatusCode.Ok));
        return Ok(CommandStatusResponse.FromRecord(messageId, record, tenant));
    }

    private ObjectResult CreateProblemDetails(int statusCode, string type, string title, string detail, string correlationId) {
        var problemDetails = new ProblemDetails {
            Status = statusCode,
            Title = title,
            Type = type,
            Detail = detail,
            Instance = HttpContext.Request.Path,
            Extensions =
            {
                ["correlationId"] = correlationId,
            },
        };

        Response.ContentType = "application/problem+json";

        return new ObjectResult(problemDetails) { StatusCode = statusCode };
    }
}
