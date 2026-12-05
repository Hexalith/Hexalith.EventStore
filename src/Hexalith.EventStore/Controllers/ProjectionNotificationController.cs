using Dapr.Actors.Client;

using Hexalith.EventStore.Authentication;
using Hexalith.EventStore.Client.Projections;
using Hexalith.EventStore.Contracts.Projections;
using Hexalith.EventStore.ServiceDefaults.Authentication;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Hexalith.EventStore.Controllers;

/// <summary>Retains the former Dapr projection notification action as a closed compatibility endpoint.</summary>
[ApiController]
[Authorize(Policy = EventStoreWorkloadAuthenticationDefaults.SidecarChannelPolicy)]
[Route("projections")]
public class ProjectionNotificationController : ControllerBase
{
    /// <summary>Initializes the compatibility controller. It does not use any of the former receiver dependencies.</summary>
    /// <param name="actorProxyFactory">The former ETag actor proxy factory.</param>
    /// <param name="broadcaster">The former SignalR broadcaster.</param>
    /// <param name="provenanceVerifier">The former publisher provenance verifier.</param>
    /// <param name="logger">The former notification logger.</param>
    public ProjectionNotificationController(
        IActorProxyFactory actorProxyFactory,
        IProjectionChangedBroadcaster broadcaster,
        ProjectionNotificationProvenanceVerifier provenanceVerifier,
        ILogger<ProjectionNotificationController> logger)
    {
        _ = actorProxyFactory;
        _ = broadcaster;
        _ = provenanceVerifier;
        _ = logger;
    }

    /// <summary>Refuses stale subscription deliveries. The resource filter refuses HTTP requests before binding.</summary>
    /// <param name="notification">The former notification body, retained for compatibility.</param>
    /// <param name="cancellationToken">The former request cancellation token.</param>
    /// <returns>Not found, even when called directly.</returns>
    [HttpPost("changed")]
    [RetiredProjectionNotification]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public Task<IActionResult> OnProjectionChanged(
        [FromBody] ProjectionChangedNotification notification,
        CancellationToken cancellationToken) => Task.FromResult<IActionResult>(NotFound());
}
