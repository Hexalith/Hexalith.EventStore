using Hexalith.EventStore.Authentication;
using Hexalith.EventStore.Contracts.Effects;
using Hexalith.EventStore.Contracts.Routing;
using Hexalith.EventStore.Server.Commands;
using Hexalith.EventStore.ServiceDefaults.Authentication;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.IdentityModel.Tokens;

namespace Hexalith.EventStore.Controllers;

/// <summary>Authenticated ingress for target-receipted effects.</summary>
[ApiController]
[EventStoreTechnicalHttpController]
[Authorize(Policy = DaprInternalAuthenticationOptions.TrustedEffectPolicy)]
[Route("api/v1/trusted-effects")]
public sealed class TrustedEffectsController(
    ITrustedEffectAdmissionPolicy admissionPolicy,
    ITrustedEffectGatewayProof gatewayProof,
    ITrustedEffectRouter router) : ControllerBase
{
    /// <summary>Submits or replays a delegated effect without using gateway status authority.</summary>
    [HttpPost]
    [RequestSizeLimit(TrustedEffectSubmitRequest.MaximumBodyBytes)]
    [ProducesResponseType(typeof(TrustedEffectResult), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    [ProducesResponseType(StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> SubmitAsync(
        [FromBody] TrustedEffectSubmitRequest request,
        CancellationToken cancellationToken)
    {
        if (request?.Submission is null)
        {
            return BadRequest();
        }

        // The workload is the caller named by the verified assertion, never a plaintext header.
        string? workload = User.FindFirst(EventStoreWorkloadAuthenticationDefaults.WorkloadClaimType)?.Value;
        if (string.IsNullOrWhiteSpace(workload))
        {
            return Forbid();
        }

        var context = new TrustedEffectContext(
            workload,
            request.Purpose,
            request.CausationId,
            request.DelegationToken);
        TrustedEffectAdmission admission;
        try
        {
            admission = await admissionPolicy.AdmitAsync(request.Submission, context, cancellationToken)
                .ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (InvalidOperationException)
        {
            return Forbid();
        }
        catch (ArgumentException)
        {
            return Forbid();
        }
        catch (SecurityTokenException)
        {
            // Expired, badly signed, or wrong-audience delegations are denials, not server faults.
            return Forbid();
        }

        string proof = await gatewayProof.SignAsync(admission, cancellationToken).ConfigureAwait(false);
        TrustedEffectResult result = await router
            .RouteAsync(request.Submission, context, proof, cancellationToken).ConfigureAwait(false);
        return result.Disposition switch
        {
            TrustedEffectDisposition.Conflict => Conflict(),
            TrustedEffectDisposition.Unavailable => StatusCode(StatusCodes.Status503ServiceUnavailable),
            _ => Ok(result),
        };
    }
}
