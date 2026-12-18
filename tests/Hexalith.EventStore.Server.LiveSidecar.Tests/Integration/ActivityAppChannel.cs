using Hexalith.EventStore.Server.Tests.TestUtilities;

namespace Hexalith.EventStore.Server.LiveSidecar.Tests.Integration;

/// <summary>Bridges the local invocation transport to the receiver TestServer. State uses the live Dapr fixture.</summary>
internal sealed class ActivityAppChannel(ActivityOwnerFactory factory, int port, string apiToken) : DelegatingHandler(factory.Server.CreateHandler())
{
    /// <summary>Number of activity invocations.</summary>
    internal int Calls { get; private set; }

    /// <inheritdoc/>
    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        const string prefix = "/v1.0/invoke/eventstore/method";
        Uri uri = request.RequestUri!;
        if (uri.Scheme != "http" || uri.Host != "127.0.0.1" || uri.Port != port
            || !request.Headers.TryGetValues("dapr-api-token", out var tokens) || !tokens.SequenceEqual([apiToken])
            || request.Headers.Contains("dapr-app-id") || request.Method != HttpMethod.Get
            || uri.AbsolutePath is not (prefix + "/internal/admin/v1/streams/activity" or prefix + "/internal/admin/v1/ready"))
        {
            throw new InvalidOperationException("Unexpected service invocation.");
        }

        if (uri.AbsolutePath == prefix + "/internal/admin/v1/streams/activity")
        {
            Calls++;
        }

        request.Headers.Remove("dapr-api-token");
        request.RequestUri = new Uri("http://localhost" + uri.PathAndQuery[prefix.Length..]);
        request.Headers.Add("dapr-caller-app-id", "eventstore-admin");
        request.Headers.Add("dapr-api-token", factory.Channel);
        return base.SendAsync(request, cancellationToken);
    }
}
