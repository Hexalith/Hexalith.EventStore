namespace Hexalith.EventStore.Server.Tests.DomainServices;

/// <summary>Delegate-backed <see cref="HttpMessageHandler"/> for replay transport unit tests.</summary>
internal sealed class DelegateReplayHttpHandler(
    Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> handler) : HttpMessageHandler
{
    /// <inheritdoc/>
    protected override Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request,
        CancellationToken cancellationToken)
        => handler(request, cancellationToken);
}
