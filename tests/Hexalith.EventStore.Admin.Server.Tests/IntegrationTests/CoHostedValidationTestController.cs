using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Hexalith.EventStore.Admin.Server.Tests.IntegrationTests;

/// <summary>
/// Internal co-hosted non-deferred controller explicitly added only by the scoped validation test
/// so it is never auto-discovered by unrelated routing hosts in the test assembly.
/// </summary>
[ApiController]
[AllowAnonymous]
[Route("api/test/cohosted")]
internal sealed class CoHostedValidationTestController : ControllerBase {
    /// <summary>Accepts a typed integer query parameter to trigger MVC model-binding errors.</summary>
    [HttpGet("echo")]
    public IActionResult Echo([FromQuery] int count) => Ok(count);
}
