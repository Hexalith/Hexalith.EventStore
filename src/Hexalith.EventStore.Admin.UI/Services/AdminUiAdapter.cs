using System.Net;
using System.Text.Json;

using Hexalith.EventStore.Admin.Abstractions.Client;
using Hexalith.EventStore.Admin.Abstractions.Deferred;
using Hexalith.EventStore.Admin.UI.Services.Exceptions;
using Hexalith.EventStore.Contracts.Problems;

namespace Hexalith.EventStore.Admin.UI.Services;

/// <summary>Preserves the UI's existing exception and optional-result contracts.</summary>
internal sealed class AdminUiAdapter
{
    private readonly Lazy<AdminClient> _client;

    /// <summary>Preserves the existing UI constructor dependencies.</summary>
    internal AdminUiAdapter(IHttpClientFactory factory, ILogger logger)
    {
        ArgumentNullException.ThrowIfNull(logger);
        _client = new(() => new AdminClient(factory.CreateClient(AdminClientRegistration.Name)));
    }

    /// <summary>Gets the typed client on first use.</summary>
    internal AdminClient Client => _client.Value;

    /// <summary>Maps a required read.</summary>
    internal static async Task<T> RequireAsync<T>(Task<AdminResult<T>> call, CancellationToken ct, T? fallback = null) where T : class
    {
        AdminResult<T> result = await call.ConfigureAwait(false);
        if (result.Value is not null)
        {
            return result.Value;
        }

        if (fallback is not null && result.Status == 500)
        {
            return fallback;
        }

        throw Error(result, ct);
    }

    /// <summary>Maps a nullable read or command receipt.</summary>
    internal static async Task<T?> OptionalAsync<T>(Task<AdminResult<T>> call, CancellationToken ct,
        bool optional = false, bool recovery = false, bool tenantCommand = false) where T : class
    {
        AdminResult<T> result = await call.ConfigureAwait(false);
        if (result.Value is not null)
        {
            return result.Value;
        }

        if (optional && (result.Status == 404 || result.Status == 500 && !tenantCommand) && !result.Fields.ContainsKey("type"))
        {
            return null;
        }

        if (tenantCommand && result.Outcome == AdminOutcome.Timeout)
        {
            throw new ServiceUnavailableException($"Operation Timed Out. The operation may still be processing after timeout. Operation ID: {result.OperationId}");
        }

        throw Error(result, ct, recovery);
    }

    /// <summary>Maps the optional numeric backlog count.</summary>
    internal static async Task<int?> CountAsync(Task<AdminResult<int>> call, CancellationToken ct, bool optional)
    {
        AdminResult<int> result = await call.ConfigureAwait(false);
        return result.Outcome == AdminOutcome.Read ? result.Value : optional && result.Status == 500 ? null : throw Error(result, ct);
    }

    /// <summary>Maps a closed outcome to the existing UI exception contract.</summary>
    internal static Exception Error<T>(AdminResult<T> result, CancellationToken ct, bool recovery = false)
    {
        string? type = result.Fields.GetValueOrDefault("type");
        bool deferred = result.Outcome == AdminOutcome.Deferred;
        if (!recovery && type != UnreadableProtectedDataProblem.TypeUri
            && result.Outcome is AdminOutcome.Unavailable or AdminOutcome.Unknown)
        {
            return new ServiceUnavailableException();
        }

        switch (result.Outcome)
        {
            case AdminOutcome.Denied:
                return result.Status == 401 ? new UnauthorizedAccessException() : new ForbiddenAccessException();
            case AdminOutcome.Cancelled:
                return new OperationCanceledException(ct);
            case AdminOutcome.Timeout:
                return new TimeoutException("The Admin request timed out.");
            case AdminOutcome.Malformed:
                return new JsonException("Invalid Admin response.");
            case AdminOutcome.Validation when result.Status is null:
                return new ArgumentException("Invalid Admin request.");
        }

        string message = deferred ? AdminDeferredOperationProblem.UnavailableDetail : result.Status switch
        {
            400 => "The request was rejected because its parameters are invalid.",
            404 => "The requested resource was not found.",
            409 => "The request conflicted with the current state of the resource.",
            422 => "The operation was rejected by the server.",
            503 => "The admin backend service is temporarily unavailable.",
            _ => $"Admin API returned {result.Status}.",
        };
        return new AdminApiProblemException(message, deferred ? HttpStatusCode.NotImplemented : (HttpStatusCode?)result.Status,
            deferred ? AdminDeferredOperationProblem.DefaultTitle : message, message,
            result.ReasonCode ?? result.Fields.GetValueOrDefault("errorCode"),
            result.Fields.GetValueOrDefault("traceId") ?? result.CorrelationId, result.OperationId, type,
            result.Fields.ToDictionary(p => p.Key, p => (object?)p.Value));
    }
}
