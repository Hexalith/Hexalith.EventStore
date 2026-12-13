using System.Net;

namespace Hexalith.EventStore.Server.Tests.Authentication;

/// <summary>
/// Programmable HTTP message handler for deterministic multi-stage authority discovery, JWKS, and token-endpoint tests.
/// </summary>
/// <param name="handler">The asynchronous handler invoked for each HTTP request.</param>
internal sealed class StagedAuthorityTestHandler(
    Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> handler) : HttpMessageHandler
{
    private int _discoveryCalls;
    private int _jwksCalls;
    private int _tokenCalls;

    /// <summary>Gets the number of discovery document requests received.</summary>
    public int DiscoveryCalls => Volatile.Read(ref _discoveryCalls);

    /// <summary>Gets the number of JWKS signing-key requests received.</summary>
    public int JwksCalls => Volatile.Read(ref _jwksCalls);

    /// <summary>Gets the number of token endpoint requests received.</summary>
    public int TokenCalls => Volatile.Read(ref _tokenCalls);

    /// <inheritdoc />
    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        string path = request.RequestUri?.AbsolutePath ?? string.Empty;
        if (path.EndsWith("/.well-known/openid-configuration", StringComparison.Ordinal))
        {
            _ = Interlocked.Increment(ref _discoveryCalls);
        }
        else if (path.EndsWith("/jwks", StringComparison.Ordinal))
        {
            _ = Interlocked.Increment(ref _jwksCalls);
        }
        else
        {
            _ = Interlocked.Increment(ref _tokenCalls);
        }

        return handler(request, cancellationToken);
    }

    /// <summary>Creates a JSON HTTP 200 OK response.</summary>
    /// <param name="json">The JSON payload.</param>
    /// <returns>The HTTP response message.</returns>
    public static HttpResponseMessage JsonOk(string json)
        => new(HttpStatusCode.OK) { Content = new StringContent(json, System.Text.Encoding.UTF8, "application/json") };
}
