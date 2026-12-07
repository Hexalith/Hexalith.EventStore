using System.Net;
using System.Text;

namespace Hexalith.EventStore.Admin.Server.Tests.Services;

/// <summary>
/// Test <see cref="HttpMessageHandler"/> that routes DAPR owner-sidecar actor state requests
/// (<c>/v1.0/actors/{actorType}/{actorId}/state/{key}</c>) to canned JSON responses by decoded state key.
/// </summary>
/// <param name="keyResponses">Map of decoded actor state keys to JSON response bodies.</param>
internal sealed class ActorStateKeyRoutingHandler(IReadOnlyDictionary<string, string> keyResponses) : HttpMessageHandler {
    /// <inheritdoc />
    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) {
        string path = request.RequestUri!.AbsolutePath;
        int stateIndex = path.LastIndexOf("/state/", StringComparison.Ordinal);
        string encodedKey = stateIndex >= 0 ? path[(stateIndex + "/state/".Length)..] : string.Empty;
        string decodedKey = Uri.UnescapeDataString(encodedKey);
        if (keyResponses.TryGetValue(decodedKey, out string? body)) {
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) {
                Content = new StringContent(body, Encoding.UTF8, "application/json"),
            });
        }

        return Task.FromResult(new HttpResponseMessage(HttpStatusCode.NotFound));
    }
}
