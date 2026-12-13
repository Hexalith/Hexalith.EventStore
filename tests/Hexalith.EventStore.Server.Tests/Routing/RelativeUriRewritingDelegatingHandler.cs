namespace Hexalith.EventStore.Server.Tests.Routing;

/// <summary>Rewrites outgoing requests to a relative <see cref="Uri"/> before delegating to the inner transport.</summary>
/// <param name="relativeUri">The relative URI assigned to each forwarded request.</param>
/// <param name="innerHandler">The inner transport handler.</param>
internal sealed class RelativeUriRewritingDelegatingHandler(Uri relativeUri, HttpMessageHandler innerHandler)
    : DelegatingHandler(innerHandler)
{
    private readonly Uri _relativeUri = relativeUri;

    /// <inheritdoc/>
    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        request.RequestUri = _relativeUri;
        return base.SendAsync(request, cancellationToken);
    }

    /// <inheritdoc/>
    protected override HttpResponseMessage Send(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        request.RequestUri = _relativeUri;
        return base.Send(request, cancellationToken);
    }
}
