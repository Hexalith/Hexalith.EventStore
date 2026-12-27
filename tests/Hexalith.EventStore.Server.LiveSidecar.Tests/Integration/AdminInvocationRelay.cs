using Hexalith.EventStore.Contracts.Commands;

using Microsoft.AspNetCore.TestHost;

namespace Hexalith.EventStore.Server.LiveSidecar.Tests.Integration;

/// <summary>Routes the Admin service's Dapr invocation to the intended receiving test server, preserving its bearer and body.</summary>
internal sealed class AdminInvocationRelay(TestServer server, string appId, string channel) : DelegatingHandler(server.CreateHandler())
{
    /// <inheritdoc/>
    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        if (!request.Options.TryGetValue(GovernedCommandRequest.SingleAttempt, out bool once) || !once)
        {
            throw new InvalidOperationException("Admin mutations must disable automatic retries.");
        }

        string prefix = $"/v1.0/invoke/{appId}/method/";
        string path = request.RequestUri!.PathAndQuery;
        if (!path.StartsWith(prefix, StringComparison.Ordinal))
        {
            throw new InvalidOperationException($"Unexpected invocation path {path}.");
        }

        request.RequestUri = new Uri(server.BaseAddress, path[prefix.Length..]);
        request.Headers.Add("dapr-api-token", channel);
        return base.SendAsync(request, cancellationToken);
    }
}
