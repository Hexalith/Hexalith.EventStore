using System.Net;
using System.Text;
using System.Text.Json;

using Hexalith.EventStore.Admin.Abstractions.Deferred;
using Hexalith.EventStore.Admin.Abstractions.Models.Dapr;
using Hexalith.EventStore.Admin.UI.Services.Exceptions;
using Hexalith.EventStore.Testing.Http;

using Microsoft.Extensions.Logging.Abstractions;

using NSubstitute;

namespace Hexalith.EventStore.Admin.UI.Tests.Services;

public class AdminHealthHistoryApiClientTests {
    private static AdminHealthHistoryApiClient CreateClient(HttpClient httpClient) {
        IHttpClientFactory factory = Substitute.For<IHttpClientFactory>();
        _ = factory.CreateClient("AdminApi").Returns(httpClient);
        return new AdminHealthHistoryApiClient(factory, NullLogger<AdminHealthHistoryApiClient>.Instance);
    }

    [Fact]
    public async Task GetHealthHistoryAsync_ReturnsHistory_WhenApiResponds() {
        string json = """{"entries":[{"componentName":"statestore","componentType":"state.redis","status":0,"capturedAtUtc":"2026-01-01T00:00:00Z"}],"hasData":true,"isTruncated":false}""";
        using HttpClient httpClient = MockHttpMessageHandler.CreateJsonClient(HttpStatusCode.OK, json);

        AdminHealthHistoryApiClient client = CreateClient(httpClient);

        DaprComponentHealthTimeline? result = await client.GetHealthHistoryAsync(
            DateTimeOffset.UtcNow.AddHours(-1),
            DateTimeOffset.UtcNow);

        _ = result.ShouldNotBeNull();
        result.HasData.ShouldBeTrue();
        result.Entries.Count.ShouldBe(1);
        result.Entries[0].ComponentName.ShouldBe("statestore");
    }

    [Fact]
    public async Task GetHealthHistoryAsync_SurfacesTyped501Problem_WhenApiReturnsNotImplemented() {
        const string problemJson = """
            {
              "type": "https://hexalith.io/problems/not-implemented",
              "title": "Not Implemented",
              "status": 501,
              "detail": "Unavailable in this release.",
              "reasonCode": "health-history-disabled",
              "capabilityId": "health-history",
              "trackingArtifact": "FR34",
              "trackingStory": "7.4"
            }
            """;
        using HttpClient httpClient = new(new MockHttpMessageHandler((_, _) => Task.FromResult(
            new HttpResponseMessage(HttpStatusCode.NotImplemented) {
                Content = new StringContent(problemJson, Encoding.UTF8, "application/problem+json"),
            }))) { BaseAddress = new Uri("https://localhost") };

        AdminApiProblemException ex = await Should.ThrowAsync<AdminApiProblemException>(
            () => CreateClient(httpClient).GetHealthHistoryAsync(
                DateTimeOffset.UtcNow.AddHours(-1),
                DateTimeOffset.UtcNow));

        ex.StatusCode.ShouldBe(HttpStatusCode.NotImplemented);
        ex.IsNotImplemented.ShouldBeTrue();
        ex.Detail.ShouldBe(AdminDeferredOperationProblem.UnavailableDetail);
        ex.ErrorCode.ShouldBe(AdminDeferredOperationProblem.ReasonCodeHealthHistoryDisabled);
        ex.CapabilityId.ShouldBe(DeferredCapabilityCatalog.HealthHistory);
        ex.TrackingArtifact.ShouldBe("FR34");
        ex.TrackingStory.ShouldBe("7.4");
    }

    [Fact]
    public async Task GetHealthHistoryAsync_Distinguishes400TimeoutCancellationAndMalformedJson() {
        using (HttpClient badRequest = MockHttpMessageHandler.CreateJsonClient(HttpStatusCode.BadRequest, """{"title":"Time range too large","detail":"Maximum queryable range is 7 days."}""")) {
            AdminApiProblemException ex = await Should.ThrowAsync<AdminApiProblemException>(() =>
                CreateClient(badRequest).GetHealthHistoryAsync(DateTimeOffset.UtcNow.AddDays(-10), DateTimeOffset.UtcNow));
            ex.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        }

        using (HttpClient timeoutClient = MockHttpMessageHandler.CreateThrowingClient(new TaskCanceledException("Timed out"))) {
            _ = await Should.ThrowAsync<TimeoutException>(() =>
                CreateClient(timeoutClient).GetHealthHistoryAsync(DateTimeOffset.UtcNow.AddHours(-1), DateTimeOffset.UtcNow));
        }

        using CancellationTokenSource cts = new();
        cts.Cancel();
        using (HttpClient cancelClient = MockHttpMessageHandler.CreateThrowingClient(new OperationCanceledException(cts.Token))) {
            _ = await Should.ThrowAsync<OperationCanceledException>(() =>
                CreateClient(cancelClient).GetHealthHistoryAsync(DateTimeOffset.UtcNow.AddHours(-1), DateTimeOffset.UtcNow, ct: cts.Token));
        }

        using (HttpClient malformed = new(new MockHttpMessageHandler((_, _) => Task.FromResult(
            new HttpResponseMessage(HttpStatusCode.OK) {
                Content = new StringContent("invalid", Encoding.UTF8, "application/json"),
            }))) { BaseAddress = new Uri("https://localhost") }) {
            _ = await Should.ThrowAsync<JsonException>(() =>
                CreateClient(malformed).GetHealthHistoryAsync(DateTimeOffset.UtcNow.AddHours(-1), DateTimeOffset.UtcNow));
        }
    }
}
