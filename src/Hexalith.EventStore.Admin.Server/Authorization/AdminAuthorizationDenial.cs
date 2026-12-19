using Hexalith.Commons.UniqueIds;
using Hexalith.EventStore.Contracts.Identity;

using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace Hexalith.EventStore.Admin.Server.Authorization;

/// <summary>Creates the same bounded denial at either the policy or scope boundary.</summary>
internal static class AdminAuthorizationDenial
{
    private const string CorrelationHeader = "X-Correlation-ID";

    /// <summary>Creates a forbidden MVC result without request or grant details.</summary>
    internal static ObjectResult Forbidden(HttpContext context)
    {
        ProblemDetails problem = Create(context, StatusCodes.Status403Forbidden);
        return new ObjectResult(problem)
        {
            StatusCode = problem.Status,
            ContentTypes = { "application/problem+json" },
        };
    }

    /// <summary>Ensures a valid diagnostic correlation identifier (or new ULID) is bound to the response.</summary>
    internal static string EnsureCorrelationId(HttpContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        if (context.Items["CorrelationId"] is not string correlation || !CorrelationIdGrammar.IsValid(correlation))
        {
            correlation = UniqueIdHelper.GenerateSortableUniqueStringId();
            context.Items["CorrelationId"] = correlation;
        }

        context.Response.Headers[CorrelationHeader] = correlation;
        return correlation;
    }

    /// <summary>Creates a policy denial with a safe response correlation identifier.</summary>
    internal static ProblemDetails Create(HttpContext context, int status)
    {
        string correlation = EnsureCorrelationId(context);
        bool challenge = status == StatusCodes.Status401Unauthorized;
        return new ProblemDetails
        {
            Status = status,
            Title = challenge ? "Unauthorized" : "Forbidden",
            Detail = challenge ? "Authentication is required to access this resource."
                : "The request is not authorized for this resource.",
            Extensions = { ["correlationId"] = correlation },
        };
    }
}
