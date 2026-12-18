using System.Globalization;

using Microsoft.Extensions.Configuration;

namespace Hexalith.EventStore.ServiceDefaults.Authentication;

/// <summary>Owns the fixed Admin sidecar target and the final outbound channel and workload credentials.</summary>
internal sealed class AdminInvocationHandler : DelegatingHandler
{
    private readonly Uri? _target;
    private readonly string? _token;
    private readonly IWorkloadAssertionIssuer _issuer;

    private AdminInvocationHandler(Uri? target, string? token, IWorkloadAssertionIssuer issuer, HttpMessageHandler transport)
        : base(transport)
    {
        _target = target;
        _token = token;
        _issuer = issuer;
    }

    /// <summary>Leaves the client unavailable when either injected sidecar setting is missing or invalid.</summary>
    internal static HttpClient CreateClient(IConfiguration configuration, IWorkloadAssertionIssuer issuer, HttpMessageHandler transport)
    {
        if (configuration["DAPR_HTTP_PORT"] is not { Length: > 0 } rawPort || !rawPort.All(char.IsAsciiDigit)
            || !int.TryParse(rawPort, NumberStyles.None, CultureInfo.InvariantCulture, out int port)
            || port is < 1 or > 65535 || configuration["DAPR_API_TOKEN"] is not { Length: > 0 } token
            || token.Any(c => c is < '!' or > '~' or ','))
        {
            return new HttpClient(new AdminInvocationHandler(null, null, issuer, transport));
        }

        var target = new Uri($"http://127.0.0.1:{port}/v1.0/invoke/eventstore/method/internal/admin/v1/");
        return new HttpClient(new AdminInvocationHandler(target, token, issuer, transport)) { BaseAddress = target };
    }

    /// <inheritdoc/>
    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        Uri? uri = request.RequestUri;
        if (_target is null || _token is null || request.Method != HttpMethod.Get || uri is null || !_target.IsBaseOf(uri)
            || uri.UserInfo.Length != 0 || uri.Fragment.Length != 0 || request.Content is not null)
        {
            throw new InvalidOperationException("Invalid Admin invocation target.");
        }

        // The literal Dapr invocation URI owns the application id. Rebuild headers at the final send boundary.
        var bearer = request.Headers.Authorization;
        string? correlation = request.Headers.TryGetValues("X-Correlation-ID", out var ids) ? ids.Single() : null;
        request.Headers.Clear();
        request.Headers.Add("dapr-api-token", _token);
        if (uri.AbsolutePath == _target.AbsolutePath + "ready" && uri.Query.Length == 0)
        {
            string? assertion = await _issuer.IssueAsync(new("eventstore", EventStoreWorkloadOperations.AdminReady),
                cancellationToken).AsTask().WaitAsync(cancellationToken).ConfigureAwait(false);
            if (string.IsNullOrWhiteSpace(assertion))
            {
                throw new InvalidOperationException("Admin readiness credential unavailable.");
            }

            request.Headers.Add(EventStoreWorkloadAuthenticationDefaults.AssertionHeaderName, assertion);
        }
        else if (uri.AbsolutePath == _target.AbsolutePath + "streams/activity" && bearer is not null)
        {
            request.Headers.Authorization = bearer;
            if (correlation is not null)
            {
                request.Headers.Add("X-Correlation-ID", correlation);
            }
        }
        else
        {
            throw new InvalidOperationException("Invalid Admin invocation.");
        }

        return await base.SendAsync(request, cancellationToken).ConfigureAwait(false);
    }
}
