using Hexalith.EventStore.Server.Tests.TestUtilities;

namespace Hexalith.EventStore.Server.LiveSidecar.Tests.Integration;

/// <summary>Bridges the local invocation transport to the receiver TestServer. State uses the live Dapr fixture.</summary>
internal sealed class ActivityAppChannel(ActivityOwnerFactory factory) : DelegatingHandler(factory.Server.CreateHandler())
{
    /// <summary>Number of owner invocations.</summary>
    internal int Calls { get; private set; }

    /// <inheritdoc/>
    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        const string prefix = "/v1.0/invoke/eventstore/method";
        Uri uri = request.RequestUri!;
        if (uri.AbsolutePath != prefix + "/internal/admin/v1/streams/activity" || request.Method != HttpMethod.Get)
        {
            throw new InvalidOperationException("Unexpected service invocation.");
        }

        Calls++;
        request.RequestUri = new Uri("http://localhost" + uri.PathAndQuery[prefix.Length..]);
        request.Headers.Add("dapr-caller-app-id", "eventstore-admin");
        request.Headers.Add("dapr-api-token", factory.Channel);
        return base.SendAsync(request, cancellationToken);
    }
}
