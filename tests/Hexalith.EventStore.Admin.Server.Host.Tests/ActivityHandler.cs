namespace Hexalith.EventStore.Admin.Server.Host.Tests;

/// <summary>Intercepts the dedicated local transport before a network connection is made.</summary>
internal sealed class ActivityHandler(Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> send) : HttpMessageHandler
{
    /// <inheritdoc/>
    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        => send(request, cancellationToken);
}
