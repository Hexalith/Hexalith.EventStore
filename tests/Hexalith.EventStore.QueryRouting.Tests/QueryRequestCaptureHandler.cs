using System.Net;
using System.Net.Http.Json;

using Hexalith.EventStore.Contracts.Queries;
using Hexalith.EventStore.ServiceDefaults.Authentication;

namespace Hexalith.EventStore.QueryRouting.Tests;

internal sealed class QueryRequestCaptureHandler : HttpMessageHandler {
    public string? Authorization { get; private set; }

    public Uri? RequestUri { get; private set; }

    public IReadOnlyDictionary<string, string>? QueryActorBindings { get; private set; }

    public IReadOnlyDictionary<string, string>? QueryCallerAuthorityBindings { get; private set; }

    protected override Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request,
        CancellationToken cancellationToken) {
        RequestUri = request.RequestUri;
        Authorization = request.Headers.TryGetValues("Authorization", out IEnumerable<string>? values)
            ? values.Single()
            : null;
        QueryActorBindings = request.Options.TryGetValue(QueryActorAuthorityBinding.RequestBindings, out IReadOnlyDictionary<string, string>? actorBindings)
            ? actorBindings
            : null;
        QueryCallerAuthorityBindings = request.Options.TryGetValue(QueryCallerAuthorityBinding.RequestBindings, out IReadOnlyDictionary<string, string>? callerBindings)
            ? callerBindings
            : null;
        return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) {
            Content = JsonContent.Create(QueryResult.Failure("test-response")),
        });
    }
}
