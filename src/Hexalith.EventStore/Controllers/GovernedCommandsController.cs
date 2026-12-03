using System.Globalization;
using System.Security.Claims;

using Hexalith.EventStore.Authentication;
using Hexalith.EventStore.Client.Gateway;
using Hexalith.EventStore.Contracts.Commands;
using Hexalith.EventStore.Contracts.Identity;
using Hexalith.EventStore.Server.Governed;
using Hexalith.EventStore.Server.Configuration;
using Hexalith.EventStore.ServiceDefaults.Authentication;
using Hexalith.EventStore.ServiceDefaults.Routing;
using Hexalith.EventStore.Validation;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;

namespace Hexalith.EventStore.Controllers;

/// <summary>The only gateway ingress to the opt-in governed command owner and its read-only receipts.</summary>
[ApiController]
[Route("api/v1/commands/bound/workload/governed")]
[Consumes("application/json")]
[Authorize(Policy = DaprInternalAuthenticationOptions.GatewayCommandSubmitPolicy)]
[RequestSizeLimit(1_048_576)]
public sealed class GovernedCommandsController(IConfiguration configuration, IServiceProvider services,
    ExtensionMetadataSanitizer sanitizer, IRouteCatalogAuthority? catalogAuthority = null) : ControllerBase
{
    /// <summary>Submits an exact signed governed command without ordinary command dispatch.</summary>
    [HttpPost]
    public Task<IActionResult> SubmitAsync([FromBody] GovernedCommandRequest request, CancellationToken cancellationToken)
        => ExecuteAsync(request, false, cancellationToken);

    /// <summary>Looks up an exact signed lifetime receipt. This endpoint cannot execute a command.</summary>
    [HttpPost("receipt")]
    public Task<IActionResult> LookupAsync([FromBody] GovernedCommandRequest request, CancellationToken cancellationToken)
        => ExecuteAsync(request, true, cancellationToken);

    private async Task<IActionResult> ExecuteAsync(GovernedCommandRequest request, bool lookup, CancellationToken token)
    {
        Response.Headers.CacheControl = "no-store";
        if (request?.Command is not { } command ||
            !TenantCanonicalizer.TryCanonicalize(command.Tenant, out string tenant) || tenant != command.Tenant
            || Request.Headers.ContainsKey("X-Hexalith-Scope") || Request.Headers.ContainsKey("X-Hexalith-Tenant")
            || command.Extensions?.Any(item => item.Value is null) == true
            || !sanitizer.Sanitize(command.Extensions).IsSuccess)
            return StatusCode(StatusCodes.Status403Forbidden, new GovernedCommandResponse(GovernedCommandStatus.Refused));

        string? origin = User.FindFirst(EventStoreWorkloadAuthenticationDefaults.WorkloadClaimType)?.Value;
        bool CurrentIngress()
        {
            DateTimeOffset now = TimeProvider.System.GetUtcNow();
            return !string.IsNullOrWhiteSpace(origin)
                && User.Identity?.IsAuthenticated == true
                && DaprAppChannelToken.IsAdmitted(DaprAppChannelToken.Verify(Request,
                    configuration[DaprAppChannelToken.ConfigurationKey], isDevelopment: false))
                && OnlyClaim(User, ClaimTypes.NameIdentifier, "workload:" + origin)
                && OnlyClaim(User, EventStoreWorkloadAuthenticationDefaults.WorkloadClaimType, origin)
                && OnlyClaim(User, EventStoreWorkloadAuthenticationDefaults.TenantBindingClaimType, command.Tenant)
                && OnlyClaim(User, EventStoreWorkloadAuthenticationDefaults.DomainBindingClaimType, command.Domain)
                && User.FindAll(EventStoreWorkloadAuthenticationDefaults.ActorBindingClaimType)
                    .All(claim => claim.Value == request.PrincipalId)
                && RouteCatalogSurfacePolicy.Surface(User) == "service"
                && long.TryParse(User.FindFirst(EventStoreWorkloadAuthenticationDefaults.VerifiedExpirationClaimType)?.Value,
                    NumberStyles.None, CultureInfo.InvariantCulture, out long expiry) && expiry > now.ToUnixTimeSeconds()
                && configuration[$"Authentication:BoundCommand:AllowedDomains:{origin}"]?
                    .Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
                    .Contains(command.Domain, StringComparer.Ordinal) == true
                && Request.Headers.TryGetValue(BoundGovernedCommandProof.HeaderName, out var proof) && proof.Count == 1
                && BoundGovernedCommandProof.Verify(request, proof[0], origin,
                    configuration[$"Authentication:BoundStreamRead:PublicKeys:{origin}"], now, lookup);
        }

        if (!CurrentIngress() || catalogAuthority is null)
            return StatusCode(StatusCodes.Status403Forbidden, new GovernedCommandResponse(GovernedCommandStatus.Refused));
        if (services.GetService<GovernedCommandOwner>() is not { } owner)
            return StatusCode(StatusCodes.Status503ServiceUnavailable, new GovernedCommandResponse(GovernedCommandStatus.Refused));

        if (services.GetService<IOptionsMonitor<OwnerCommandRefusalOptions>>()?.CurrentValue.Domains.ContainsKey(command.Domain) == true)
            return StatusCode(StatusCodes.Status403Forbidden, new GovernedCommandResponse(GovernedCommandStatus.Refused));

        RouteCatalogDispatchLease lease;
        try
        {
            lease = await RouteCatalogAuthority.AcquireActiveGenerationOrBorrowScopeAsync(catalogAuthority, token).ConfigureAwait(false);
        }
        catch (RouteCatalogUnavailableException)
        {
            return StatusCode(StatusCodes.Status503ServiceUnavailable, new GovernedCommandResponse(GovernedCommandStatus.Refused));
        }
        await using var release = new RouteCatalogLeaseReleaser(lease).ConfigureAwait(false);
        Hexalith.EventStore.Contracts.Routing.RouteContractDeclaration declaration;
        try
        {
            (declaration, _) = lease.Snapshot.Resolve("command", tenant, command.Domain, command.CommandType);
        }
        catch (RouteCatalogUnavailableException)
        {
            return StatusCode(StatusCodes.Status403Forbidden, new GovernedCommandResponse(GovernedCommandStatus.Refused));
        }
        // The catalog must declare the exact route. Governed commands never consume ordinary admission.
        if (declaration.Domain != command.Domain || declaration.MessageType != command.CommandType)
            return StatusCode(StatusCodes.Status403Forbidden, new GovernedCommandResponse(GovernedCommandStatus.Refused));
        if (lease.Snapshot.Envelope.SchemaVersion == 3)
        {
            var operation = lease.Snapshot.Envelope.Operations!.Single(operation => operation.RouteId == declaration.RouteId);
            if (!(operation.Ingress == "internal" && operation.Eligibility != "step-up")
                && !RouteCatalogSurfacePolicy.Allows(operation, User, verifiedOriginatingProof: true))
                return StatusCode(StatusCodes.Status403Forbidden, new GovernedCommandResponse(GovernedCommandStatus.Refused));
        }

        var result = await owner.ExecuteAsync(new GovernedCommandContext(request, origin!, lease.Snapshot.RootDigest), lookup, CurrentIngress, token)
            .ConfigureAwait(false);
        return StatusCode(result.Status switch
        {
            GovernedCommandStatus.Committed => StatusCodes.Status200OK,
            GovernedCommandStatus.Conflict => StatusCodes.Status409Conflict,
            GovernedCommandStatus.NotFound => StatusCodes.Status404NotFound,
            GovernedCommandStatus.Refused => StatusCodes.Status403Forbidden,
            _ => StatusCodes.Status503ServiceUnavailable,
        }, result);
    }

    private static bool OnlyClaim(ClaimsPrincipal principal, string claim, string value)
        => principal.FindAll(claim).Select(item => item.Value).SequenceEqual([value], StringComparer.Ordinal);
}
