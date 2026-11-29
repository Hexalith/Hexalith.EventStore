using Hexalith.EventStore.Contracts.Authorization;
using Hexalith.EventStore.Contracts.Queries;

using Microsoft.AspNetCore.Http;

namespace Hexalith.EventStore.Server.Queries;

/// <summary>Classifies query adapter failures into safe HTTP outcomes and diagnostic tokens.</summary>
internal static class QueryAdapterFailureClassifier
{
    private static readonly HashSet<string> _legacyNotFound = new(StringComparer.OrdinalIgnoreCase)
    {
        "Tenant not found",
        "No projection state available",
        "Not found",
    };

    private static readonly HashSet<string> _legacyNotImplemented = new(StringComparer.OrdinalIgnoreCase)
    {
        "Not implemented",
        "Not yet implemented",
    };

    /// <summary>Classifies a router failure without retaining the original adapter text.</summary>
    internal static (bool IsNotFound, int StatusCode, string ReasonCode, string? AdapterFailureReason, string SafeDetail, string SafeLogToken) Classify(
        string? errorMessage,
        bool notFound = false)
    {
        string? sentinel = GetSentinel(errorMessage);
        (int statusCode, string reasonCode, string? adapterFailureReason, string safeLogToken) = (notFound, sentinel) switch
        {
            (true, _) => (StatusCodes.Status404NotFound, QueryProblemReasonCodes.ProjectionMissing, null, QueryAdapterFailureReason.MissingProjectionState),
            (_, QueryAdapterFailureReason.Forbidden) => (StatusCodes.Status403Forbidden, AuthorizationFailureReasonExtensions.InsufficientPermission, sentinel, sentinel),
            (_, QueryAdapterFailureReason.InvalidPage or QueryAdapterFailureReason.InvalidCursor) => (StatusCodes.Status400BadRequest, QueryProblemReasonCodes.InvalidPage, sentinel, sentinel),
            (_, QueryAdapterFailureReason.InvalidEnvelope) => (StatusCodes.Status400BadRequest, QueryProblemReasonCodes.MalformedRequest, sentinel, sentinel),
            (_, QueryAdapterFailureReason.MissingProjectionState) => (StatusCodes.Status404NotFound, QueryProblemReasonCodes.ProjectionMissing, sentinel, sentinel),
            (_, QueryAdapterFailureReason.UnsupportedQueryType or QueryAdapterFailureReason.UnknownQueryType) => (StatusCodes.Status501NotImplemented, QueryProblemReasonCodes.NotImplemented, sentinel, sentinel),
            (_, QueryAdapterFailureReason.SafeDenialForbidden or QueryAdapterFailureReason.SafeDenialMissingProjectionState) => (StatusCodes.Status500InternalServerError, QueryProblemReasonCodes.InternalError, null, sentinel),
            (_, not null) => (StatusCodes.Status500InternalServerError, QueryProblemReasonCodes.InternalError, sentinel, sentinel),
            _ when errorMessage is not null && _legacyNotFound.Contains(errorMessage) => (StatusCodes.Status404NotFound, QueryProblemReasonCodes.ProjectionMissing, null, "legacy-not-found"),
            _ when errorMessage is not null && _legacyNotImplemented.Contains(errorMessage) => (StatusCodes.Status501NotImplemented, QueryProblemReasonCodes.NotImplemented, null, "legacy-not-implemented"),
            _ => (StatusCodes.Status500InternalServerError, QueryProblemReasonCodes.InternalError, null, "unknown-adapter-failure"),
        };

        return (statusCode == StatusCodes.Status404NotFound, statusCode, reasonCode, adapterFailureReason,
            GetSafeDetail(statusCode, reasonCode, adapterFailureReason), safeLogToken);
    }

    /// <summary>Gets the canonical log token for an adapter failure.</summary>
    internal static string GetSafeLogToken(string? errorMessage) => Classify(errorMessage).SafeLogToken;

    /// <summary>Gets a fixed detail for the HTTP response, including failures created outside query routing.</summary>
    internal static string GetSafeDetail(int statusCode, string? reasonCode, string? adapterFailureReason)
        => (statusCode, reasonCode, adapterFailureReason) switch
        {
            (StatusCodes.Status400BadRequest, QueryProblemReasonCodes.InvalidPage, QueryAdapterFailureReason.InvalidPage) => "The supplied page is invalid.",
            (StatusCodes.Status400BadRequest, QueryProblemReasonCodes.InvalidPage, _) => "The supplied cursor is invalid.",
            (StatusCodes.Status400BadRequest, QueryProblemReasonCodes.ProjectionStale, _) => "Projection freshness could not be verified for this query response.",
            (StatusCodes.Status400BadRequest, _, _) => "The supplied query request is invalid.",
            (StatusCodes.Status403Forbidden, _, _) => QueryAdapterFailureReason.Forbidden,
            (StatusCodes.Status404NotFound, _, _) => "The requested resource was not found.",
            (StatusCodes.Status501NotImplemented, _, _) => "The requested operation is not yet implemented.",
            _ => "Projection query execution failed.",
        };

    private static string? GetSentinel(string? errorMessage)
    {
        if (string.Equals(errorMessage, QueryAdapterFailureReason.Forbidden, StringComparison.OrdinalIgnoreCase))
        {
            return QueryAdapterFailureReason.Forbidden;
        }

        ReadOnlySpan<char> sentinel = errorMessage.AsSpan();
        int suffixStart = sentinel.IndexOf(':');
        if (suffixStart >= 0)
        {
            sentinel = sentinel[..suffixStart];
        }

        return sentinel switch
        {
            QueryAdapterFailureReason.InvalidPage => QueryAdapterFailureReason.InvalidPage,
            QueryAdapterFailureReason.InvalidCursor => QueryAdapterFailureReason.InvalidCursor,
            QueryAdapterFailureReason.InvalidEnvelope => QueryAdapterFailureReason.InvalidEnvelope,
            QueryAdapterFailureReason.MissingProjectionState => QueryAdapterFailureReason.MissingProjectionState,
            QueryAdapterFailureReason.UnsupportedQueryType => QueryAdapterFailureReason.UnsupportedQueryType,
            QueryAdapterFailureReason.UnknownQueryType => QueryAdapterFailureReason.UnknownQueryType,
            QueryAdapterFailureReason.MissingPayload => QueryAdapterFailureReason.MissingPayload,
            QueryAdapterFailureReason.ResponseMismatch => QueryAdapterFailureReason.ResponseMismatch,
            QueryAdapterFailureReason.SerializationFailure => QueryAdapterFailureReason.SerializationFailure,
            QueryAdapterFailureReason.QueryExecutionFailure => QueryAdapterFailureReason.QueryExecutionFailure,
            QueryAdapterFailureReason.ReadModelUnavailable => QueryAdapterFailureReason.ReadModelUnavailable,
            QueryAdapterFailureReason.SafeDenialForbidden => QueryAdapterFailureReason.SafeDenialForbidden,
            QueryAdapterFailureReason.SafeDenialMissingProjectionState => QueryAdapterFailureReason.SafeDenialMissingProjectionState,
            _ => null,
        };
    }
}
