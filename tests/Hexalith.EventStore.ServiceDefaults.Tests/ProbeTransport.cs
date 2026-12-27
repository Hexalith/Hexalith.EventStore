using System.Net;
using System.Text;

namespace Hexalith.EventStore.ServiceDefaults.Tests;

/// <summary>Models a Dapr invocation response without network or credential dependencies.</summary>
internal sealed class ProbeTransport : HttpMessageHandler
{
    /// <summary>Gets or sets the next status.</summary>
    internal HttpStatusCode Status { get; set; } = HttpStatusCode.OK;

    /// <summary>Gets or sets the next body.</summary>
    internal string Body { get; set; } = "Healthy";

    /// <summary>Gets or sets the content type.</summary>
    internal string MediaType { get; set; } = "text/plain";

    /// <summary>Gets the last destination.</summary>
    internal Uri? Destination { get; private set; }

    /// <summary>Gets the last invocation path.</summary>
    internal string? Path { get; private set; }

    /// <summary>Gets the last <c>dapr-api-token</c> request header value, if sent.</summary>
    internal string? ApiToken { get; private set; }

    /// <inheritdoc />
    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        Destination = request.RequestUri;
        Path = request.RequestUri!.AbsolutePath;
        ApiToken = request.Headers.TryGetValues("dapr-api-token", out IEnumerable<string>? values)
            ? values.SingleOrDefault()
            : null;
        cancellationToken.ThrowIfCancellationRequested();
        return Task.FromResult(new HttpResponseMessage(Status) { Content = new StringContent(Body, Encoding.UTF8, MediaType) });
    }
}
