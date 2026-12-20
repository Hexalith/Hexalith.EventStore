using Hexalith.Commons.UniqueIds;
using Hexalith.EventStore.Contracts.Identity;

namespace Hexalith.EventStore.Admin.Server.Host.Middleware;

/// <summary>Preserves a bounded diagnostic identifier or supplies a new ULID.</summary>
/// <param name="next">The next middleware delegate in the pipeline.</param>
public class CorrelationIdMiddleware(RequestDelegate next)
{
    /// <summary>The diagnostic correlation header.</summary>
    public const string HeaderName = "X-Correlation-ID";

    /// <summary>The request-local validated correlation key.</summary>
    public const string HttpContextKey = "CorrelationId";

    /// <summary>The maximum accepted diagnostic identifier length.</summary>
    public const int MaxIdentifierLength = 128;

    /// <summary>Attaches the safe diagnostic identifier to the request and response.</summary>
    /// <param name="context">The HTTP context for the current request.</param>
    /// <returns>A task representing the asynchronous middleware execution.</returns>
    public async Task InvokeAsync(HttpContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        string correlationId;

        if (context.Request.Headers.TryGetValue(HeaderName, out Microsoft.Extensions.Primitives.StringValues value)
            && value.Count == 1 && value[0] is string suppliedId && IsValidIdentifier(suppliedId))
        {
            correlationId = suppliedId;
        }
        else
        {
            correlationId = UniqueIdHelper.GenerateSortableUniqueStringId();
        }

        context.Items[HttpContextKey] = correlationId;
        context.Response.Headers[HeaderName] = correlationId;
        // Exception handlers may clear response headers after this middleware ran. Restore the
        // validated caller correlation at the final response boundary, including safe errors.
        context.Response.OnStarting(() =>
        {
            string effectiveCorrelationId = context.Items[HttpContextKey] is string current && IsValidIdentifier(current)
                ? current
                : correlationId;
            context.Response.Headers[HeaderName] = effectiveCorrelationId;
            return Task.CompletedTask;
        });

        await next(context).ConfigureAwait(false);
    }

    /// <summary>Checks the diagnostic identifier supplied in X-Correlation-ID.</summary>
    /// <param name="value">The identifier as supplied by the caller.</param>
    /// <returns><see langword="true"/> when the value satisfies <see cref="CorrelationIdGrammar"/>; otherwise, <see langword="false"/>.</returns>
    public static bool IsValidIdentifier(string? value)
        => CorrelationIdGrammar.IsValid(value);
}
