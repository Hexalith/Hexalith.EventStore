using Hexalith.EventStore.Admin.Abstractions.Models.Commands;
using Hexalith.EventStore.Admin.Abstractions.Models.Common;
using Hexalith.EventStore.Authorization;
using Hexalith.EventStore.Commands;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Hexalith.EventStore.Controllers;

/// <summary>
/// Serves recent command activity for the admin UI Commands page.
/// The admin server queries this endpoint via DAPR service invocation.
/// </summary>
[Hexalith.EventStore.Contracts.Routing.EventStoreTechnicalHttpController]
[ApiController]
[Authorize(Policy = Hexalith.EventStore.ServiceDefaults.Authentication.EventStoreHttpHostSecurityExtensions.HumanPolicy)]
[ServiceFilter(typeof(AdminTenantAuthorizationFilter))]
[Route("api/v1/admin/streams")]
[Tags("Admin - Command Queries")]
public class AdminCommandsQueryController(
    ICommandActivityReader activityReader) : ControllerBase {
    /// <summary>
    /// Returns recent commands for an authorized explicit tenant or the declared platform read scope.
    /// </summary>
    [HttpGet("commands")]
    [ProducesResponseType(typeof(PagedResult<CommandSummary>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> GetRecentCommands(
        [FromQuery] string? tenantId,
        [FromQuery] string? status,
        [FromQuery] string? commandType,
        [FromQuery] int count = 1000,
        CancellationToken ct = default) {
        int safeCount = Math.Clamp(count, 1, 1000);
        PagedResult<CommandSummary> result = await activityReader
            .GetRecentCommandsAsync(tenantId, status, commandType, safeCount, ct)
            .ConfigureAwait(false);
        return Ok(result);
    }
}
