
using System.Net;
using System.Text;

using Hexalith.EventStore.HealthChecks;

using Microsoft.Extensions.Configuration;

using NSubstitute;

using Shouldly;

namespace Hexalith.EventStore.Server.Tests.HealthChecks;

public class DaprActorPlacementProbeTests {
    // Mirrors the real DAPR 1.17 /v1.0/metadata shape (actorRuntime section).
    private const string ConnectedMetadata =
        """{"id":"eventstore","actorRuntime":{"runtimeStatus":"RUNNING","hostReady":true,"placement":"placement: connected","activeActors":[{"type":"ProjectionActor","count":1}]}}""";

    private const string DisconnectedMetadata =
        """{"id":"eventstore","actorRuntime":{"runtimeStatus":"RUNNING","hostReady":false,"placement":"placement: disconnected"}}""";

    private const string NoActorRuntimeMetadata =
        """{"id":"eventstore","components":[]}""";

    private static IConfiguration EmptyConfiguration() => Substitute.For<IConfiguration>();

    private static DaprActorPlacementProbe CreateProbe(HttpStatusCode status, string json) {
        var httpClient = new HttpClient(new StubHandler(status, json));
        return new DaprActorPlacementProbe(httpClient, EmptyConfiguration());
    }

    [Fact]
    public async Task CheckAsync_HostReady_ParsesConnectedPlacement() {
        DaprActorPlacementProbe probe = CreateProbe(HttpStatusCode.OK, ConnectedMetadata);

        DaprActorPlacementStatus status = await probe.CheckAsync(CancellationToken.None);

        status.MetadataReachable.ShouldBeTrue();
        status.HostReady.ShouldBeTrue();
        status.Placement.ShouldBe("placement: connected");
        status.RuntimeStatus.ShouldBe("RUNNING");
    }

    [Fact]
    public async Task CheckAsync_HostNotReady_ParsesDisconnectedPlacement() {
        DaprActorPlacementProbe probe = CreateProbe(HttpStatusCode.OK, DisconnectedMetadata);

        DaprActorPlacementStatus status = await probe.CheckAsync(CancellationToken.None);

        status.MetadataReachable.ShouldBeTrue();
        status.HostReady.ShouldBeFalse();
        status.Placement.ShouldBe("placement: disconnected");
    }

    [Fact]
    public async Task CheckAsync_NoActorRuntimeSection_ReturnsHostNotReady() {
        DaprActorPlacementProbe probe = CreateProbe(HttpStatusCode.OK, NoActorRuntimeMetadata);

        DaprActorPlacementStatus status = await probe.CheckAsync(CancellationToken.None);

        status.MetadataReachable.ShouldBeTrue();
        status.HostReady.ShouldBeFalse();
        status.Placement.ShouldBeNull();
    }

    [Fact]
    public async Task CheckAsync_SidecarReturnsError_ThrowsHttpRequestException() {
        DaprActorPlacementProbe probe = CreateProbe(HttpStatusCode.ServiceUnavailable, "{}");

        _ = await Should.ThrowAsync<HttpRequestException>(() => probe.CheckAsync(CancellationToken.None));
    }

    [Fact]
    public void Constructor_NullHttpClient_ThrowsArgumentNullException()
        => Should.Throw<ArgumentNullException>(() => new DaprActorPlacementProbe(null!, EmptyConfiguration()));

    [Fact]
    public void Constructor_NullConfiguration_ThrowsArgumentNullException()
        => Should.Throw<ArgumentNullException>(() => new DaprActorPlacementProbe(new HttpClient(), null!));

    [Fact]
    public async Task CheckAsync_TrimsConfiguredPortAndRejectsMalformedEndpoint() {
        Uri? requestedUri = null;
        var handler = new CapturingHandler(HttpStatusCode.OK, ConnectedMetadata, uri => requestedUri = uri);
        IConfiguration paddedPort = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["DAPR_HTTP_PORT"] = " 4802 " })
            .Build();
        var paddedProbe = new DaprActorPlacementProbe(new HttpClient(handler), paddedPort);

        DaprActorPlacementStatus status = await paddedProbe.CheckAsync(CancellationToken.None);

        status.HostReady.ShouldBeTrue();
        requestedUri.ShouldBe(new Uri("http://localhost:4802/v1.0/metadata"));

        IConfiguration invalidEndpoint = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["DAPR_HTTP_ENDPOINT"] = "http://localhost:4802/extra" })
            .Build();
        var invalidProbe = new DaprActorPlacementProbe(new HttpClient(handler), invalidEndpoint);

        _ = await Should.ThrowAsync<InvalidOperationException>(() => invalidProbe.CheckAsync(CancellationToken.None));
    }

    [Fact]
    public async Task CheckAsync_OversizedMetadataPayload_ThrowsInvalidDataException() {
        string oversized = "{\"actorRuntime\":{\"hostReady\":true,\"padding\":\"" + new string('a', DaprActorPlacementProbe.MaxMetadataBytes + 128) + "\"}}";
        DaprActorPlacementProbe probe = CreateProbe(HttpStatusCode.OK, oversized);

        _ = await Should.ThrowAsync<InvalidDataException>(() => probe.CheckAsync(CancellationToken.None));
    }

    private sealed class CapturingHandler(HttpStatusCode status, string json, Action<Uri?> capture) : HttpMessageHandler {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) {
            capture(request.RequestUri);
            return Task.FromResult(new HttpResponseMessage(status) {
                Content = new StringContent(json, Encoding.UTF8, "application/json"),
            });
        }
    }

    private sealed class StubHandler(HttpStatusCode status, string json) : HttpMessageHandler {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            => Task.FromResult(new HttpResponseMessage(status) {
                Content = new StringContent(json, Encoding.UTF8, "application/json"),
            });
    }
}
