using Hexalith.EventStore.Contracts.Routing;

using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace Hexalith.EventStore.ServiceDefaults.Tests;

/// <summary>Synthetic controller used to verify deferred HTTP 501 response-metadata qualification.</summary>
internal sealed class DeferredObservationTestController : ControllerBase
{
    /// <summary>Unmarked action advertising only a string 501 response.</summary>
    [ProducesResponseType(typeof(string), StatusCodes.Status501NotImplemented)]
    public IActionResult UnmarkedString501() => StatusCode(StatusCodes.Status501NotImplemented);

    /// <summary>Unmarked action advertising only a ProblemDetails 501 response.</summary>
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status501NotImplemented)]
    public IActionResult UnmarkedProblem501() => StatusCode(StatusCodes.Status501NotImplemented);

    /// <summary>Deferred action advertising only a string 501 response.</summary>
    [EventStoreDeferredHttpAction]
    [ProducesResponseType(typeof(string), StatusCodes.Status501NotImplemented)]
    public IActionResult DeferredString501() => StatusCode(StatusCodes.Status501NotImplemented);

    /// <summary>Deferred action advertising typed ProblemDetails 501 response.</summary>
    [EventStoreDeferredHttpAction]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status501NotImplemented)]
    public IActionResult DeferredProblem501() => StatusCode(StatusCodes.Status501NotImplemented);

    /// <summary>Ordinary action advertising a typed 200 OK response.</summary>
    [ProducesResponseType(typeof(string), StatusCodes.Status200OK)]
    public IActionResult OrdinaryOk() => Ok("ok");
}
