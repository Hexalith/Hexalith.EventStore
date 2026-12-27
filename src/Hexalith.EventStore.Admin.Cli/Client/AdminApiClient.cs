using System.Net.Http.Headers;

using Hexalith.EventStore.Admin.Abstractions.Client;
using Hexalith.EventStore.Admin.Abstractions.Deferred;
using Hexalith.EventStore.Contracts.Problems;

using Microsoft.Extensions.DependencyInjection;

namespace Hexalith.EventStore.Admin.Cli.Client;

/// <summary>Compatibility adapter for the CLI's public API and error contract.</summary>
public class AdminApiClient : IDisposable
{
    private readonly ServiceProvider? _host;

    /// <summary>Composes the Admin client for one CLI invocation.</summary>
    public AdminApiClient(GlobalOptions options) : this(options, null)
    {
    }

    /// <summary>Composes the same client with an optional host transport.</summary>
    internal AdminApiClient(GlobalOptions options, HttpMessageHandler? handler)
    {
        ArgumentNullException.ThrowIfNull(options);
        ServiceCollection services = new();
        IHttpClientBuilder builder = services.AddAdminClient(client =>
        {
            client.BaseAddress = new Uri(options.Url);
            client.Timeout = TimeSpan.FromSeconds(10);
            if (options.Token is not null)
            {
                client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", options.Token);
            }
        });
        if (handler is not null)
        {
            builder.ConfigurePrimaryHttpMessageHandler(() => handler);
        }

        _host = services.BuildServiceProvider();
        Admin = _host.GetRequiredService<AdminClient>();
    }

    /// <summary>Uses a caller-owned transport.</summary>
    internal AdminApiClient(HttpClient httpClient) => Admin = new(httpClient);

    /// <summary>Gets the typed operations used by commands.</summary>
    internal AdminClient Admin { get; }

    /// <summary>Reads a legacy relative path.</summary>
    public Task<T> GetAsync<T>(string path, CancellationToken cancellationToken)
        => RequireAsync(Admin.Transport.ExchangeAsync<T>(HttpMethod.Get, path, null, cancellationToken));

    /// <summary>Reads a legacy relative path, returning null when absent.</summary>
    public Task<T?> TryGetAsync<T>(string path, CancellationToken cancellationToken) where T : class
        => OptionalAsync(Admin.Transport.ExchangeAsync<T>(HttpMethod.Get, path, null, cancellationToken));

    /// <summary>Submits a legacy request.</summary>
    public Task<TResponse> PostAsync<TResponse>(string path, object? body, CancellationToken cancellationToken)
        => RequireAsync(Admin.Transport.ExchangeAsync<TResponse>(HttpMethod.Post, path, body, cancellationToken));

    /// <summary>Submits a legacy request with no body.</summary>
    public Task<TResponse> PostAsync<TResponse>(string path, CancellationToken cancellationToken)
        => PostAsync<TResponse>(path, null, cancellationToken);

    /// <summary>Updates a legacy resource.</summary>
    public Task<TResponse> PutAsync<TResponse>(string path, CancellationToken cancellationToken)
        => RequireAsync(Admin.Transport.ExchangeAsync<TResponse>(HttpMethod.Put, path, null, cancellationToken));

    /// <summary>Deletes a legacy resource.</summary>
    public Task<TResponse> DeleteAsync<TResponse>(string path, CancellationToken cancellationToken)
        => RequireAsync(Admin.Transport.ExchangeAsync<TResponse>(HttpMethod.Delete, path, null, cancellationToken));

    /// <inheritdoc/>
    public void Dispose()
    {
        _host?.Dispose();
        GC.SuppressFinalize(this);
    }

    /// <summary>Preserves the CLI's missing-resource convention.</summary>
    internal static async Task<T?> OptionalAsync<T>(Task<AdminResult<T>> call) where T : class
    {
        AdminResult<T> result = await call.ConfigureAwait(false);
        return result.Outcome == AdminOutcome.NotFound ? null : Unwrap(result);
    }

    /// <summary>Returns the typed data or raises a bounded CLI error.</summary>
    internal static async Task<T> RequireAsync<T>(Task<AdminResult<T>> call)
        => Unwrap(await call.ConfigureAwait(false));

    private static T Unwrap<T>(AdminResult<T> result)
    {
        if (result.Outcome is AdminOutcome.Read or AdminOutcome.Succeeded or AdminOutcome.Accepted
            or AdminOutcome.EvidencePending or AdminOutcome.Failed && result.Value is not null)
        {
            return result.Value;
        }

        string? type = result.Fields.GetValueOrDefault("type");
        string title = type == UnreadableProtectedDataProblem.TypeUri ? "Protected data is unreadable" : result.Outcome switch
        {
            AdminOutcome.Deferred => AdminDeferredOperationProblem.UnavailableDetail,
            AdminOutcome.Cancelled => "Request was canceled.",
            AdminOutcome.Timeout => "Request timed out.",
            AdminOutcome.Malformed => "Invalid response from Admin API. Possible version mismatch.",
            AdminOutcome.Denied when result.Status == 401 => "Authentication required. Use --token to provide a JWT token.",
            AdminOutcome.Denied => "Access denied.",
            AdminOutcome.NotFound => result.OperationId is null ? "Endpoint not found." : "Resource not found.",
            AdminOutcome.Unavailable when result.Status is null => "Cannot connect to Admin API.",
            AdminOutcome.Validation when result.Status is null => "Invalid Admin request.",
            _ => "Admin API request failed.",
        };

        string identity = result.OperationId is null ? string.Empty : $" Operation ID {result.OperationId}.";
        if (result.AuditId is not null)
        {
            identity += $" Audit ID {result.AuditId}.";
        }

        if (result.CorrelationId is not null)
        {
            identity += $" Correlation ID {result.CorrelationId}.";
        }

        if (result.Status is not int status)
        {
            throw new AdminApiException(title + identity);
        }

        if (result.Outcome == AdminOutcome.Deferred)
        {
            status = AdminDeferredOperationProblem.StatusCode;
        }

        string message = $"{title} HTTP {status}." + identity;
        if (result.ReasonCode is not null)
        {
            message += $" Reason: {result.ReasonCode}.";
        }

        if (result.Fields.Count == 0 && result.AuditId is null && result.OperationId is null)
        {
            throw new AdminApiException(message, status);
        }

        Dictionary<string, string> fields = new(result.Fields);
        if (result.OperationId is not null)
        {
            fields["operationId"] = result.OperationId;
        }

        if (result.AuditId is not null)
        {
            fields["auditId"] = result.AuditId;
        }

        if (result.CorrelationId is not null)
        {
            fields["correlationId"] = result.CorrelationId;
        }

        throw new AdminApiException(message, status, new AdminApiProblemDetails(type, title, result.Status, null, fields));
    }
}
