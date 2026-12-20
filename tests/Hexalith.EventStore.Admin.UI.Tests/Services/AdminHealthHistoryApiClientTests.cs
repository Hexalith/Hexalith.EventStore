using System.Net;
using System.Text;
using System.Text.Json;

using Hexalith.EventStore.Admin.Abstractions.Deferred;
using Hexalith.EventStore.Admin.Abstractions.Models.Dapr;
using Hexalith.EventStore.Admin.UI.Services.Exceptions;
using Hexalith.EventStore.Testing.Http;

using Microsoft.Extensions.Logging.Abstractions;

using NSubstitute;

using Polly.CircuitBreaker;
using Polly.Timeout;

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
        using HttpClient httpClient = new(new MockHttpMessageHandler(request => {
            request.Headers.GetValues("X-Hexalith-Scope").ShouldBe(["platform:eventstore-admin"]);
            request.Headers.Contains("X-Hexalith-Tenant").ShouldBeFalse();
            request.RequestUri!.Query.ShouldNotContain("tenant");
            return new HttpResponseMessage(HttpStatusCode.OK) {
                Content = new StringContent(json, Encoding.UTF8, "application/json"),
            };
        })) { BaseAddress = new Uri("https://localhost") };

        AdminHealthHistoryApiClient client = CreateClient(httpClient);

        DaprComponentHealthTimeline? result = await client.GetHealthHistoryAsync(
            DateTimeOffset.UtcNow.AddHours(-1),
            DateTimeOffset.UtcNow);

        _ = result.ShouldNotBeNull();
        result.HasData.ShouldBeTrue();
        result.Entries.Count.ShouldBe(1);
        result.Entries[0].ComponentName.ShouldBe("statestore");
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task SlowOrBrokenBody_IsBoundedAfterHeaders(bool timeout) {
        System.IO.Pipelines.Pipe pipe = new();
        using HttpClient http = new(new MockHttpMessageHandler(new HttpResponseMessage(HttpStatusCode.OK) {
            Content = new StreamContent(pipe.Reader.AsStream()),
        })) { BaseAddress = new Uri("https://localhost"), Timeout = TimeSpan.FromMilliseconds(250) };
        if (!timeout) {
            await pipe.Writer.CompleteAsync(new IOException("SENTINEL"));
        }

        Task<DaprComponentHealthTimeline?> read = CreateClient(http).GetHealthHistoryAsync(
            DateTimeOffset.UtcNow.AddHours(-1), DateTimeOffset.UtcNow);
        if (timeout) {
            try {
                _ = await Should.ThrowAsync<TimeoutException>(() => read.WaitAsync(TimeSpan.FromSeconds(4)));
                read.IsCompleted.ShouldBeTrue();
            }
            finally {
                await pipe.Writer.CompleteAsync();
            }
        }
        else {
            ServiceUnavailableException failure = await Should.ThrowAsync<ServiceUnavailableException>(() => read);
            failure.Message.ShouldNotContain("SENTINEL");
        }
    }

    [Theory]
    [InlineData("""{"reasonCode":"health-history-disabled","capabilityId":"health-history"}""")]
    [InlineData("""{"type":"https://hexalith.io/problems/not-implemented","status":400,"reasonCode":"health-history-disabled","capabilityId":"health-history"}""")]
    public async Task MissingTypeOrConflictingStatus_DoesNotSynthesizeDisabledContract(string json) {
        using HttpClient http = MockHttpMessageHandler.CreateJsonClient(HttpStatusCode.NotImplemented, json);
        AdminApiProblemException failure = await Should.ThrowAsync<AdminApiProblemException>(() =>
            CreateClient(http).GetHealthHistoryAsync(DateTimeOffset.UtcNow.AddHours(-1), DateTimeOffset.UtcNow));
        failure.ProblemType.ShouldBeNull();
    }

    [Fact]
    public async Task GetHealthHistoryAsync_ThrowsOnUnexpected202Accepted() {
        string json = """{"entries":[],"hasData":false,"isTruncated":false}""";
        using HttpClient httpClient = MockHttpMessageHandler.CreateJsonClient(HttpStatusCode.Accepted, json);

        AdminHealthHistoryApiClient client = CreateClient(httpClient);

        _ = await Should.ThrowAsync<ServiceUnavailableException>(() => client.GetHealthHistoryAsync(
            DateTimeOffset.UtcNow.AddHours(-1),
            DateTimeOffset.UtcNow));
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
              "trackingArtifact": "FR34 / NFR15",
              "trackingStory": "7.19"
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
        ex.TrackingArtifact.ShouldBe("FR34 / NFR15");
        ex.TrackingStory.ShouldBe("7.19");
    }

    [Fact]
    public async Task GetHealthHistoryAsync_Distinguishes400TimeoutPollyCancellationAndMalformedJson() {
        using (HttpClient badRequest = MockHttpMessageHandler.CreateJsonClient(HttpStatusCode.BadRequest, """{"title":"Time range too large","detail":"Maximum queryable range is 7 days."}""")) {
            AdminApiProblemException ex = await Should.ThrowAsync<AdminApiProblemException>(() =>
                CreateClient(badRequest).GetHealthHistoryAsync(DateTimeOffset.UtcNow.AddDays(-10), DateTimeOffset.UtcNow));
            ex.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
            ex.Detail.ShouldNotContain("Maximum queryable");
            ex.Title.ShouldNotContain("Time range");
        }

        using (HttpClient timeoutClient = MockHttpMessageHandler.CreateThrowingClient(new TaskCanceledException("Timed out"))) {
            _ = await Should.ThrowAsync<TimeoutException>(() =>
                CreateClient(timeoutClient).GetHealthHistoryAsync(DateTimeOffset.UtcNow.AddHours(-1), DateTimeOffset.UtcNow));
        }

        using (HttpClient pollyTimeout = MockHttpMessageHandler.CreateThrowingClient(new TimeoutRejectedException("Polly timeout"))) {
            _ = await Should.ThrowAsync<TimeoutException>(() =>
                CreateClient(pollyTimeout).GetHealthHistoryAsync(DateTimeOffset.UtcNow.AddHours(-1), DateTimeOffset.UtcNow));
        }

        using (HttpClient brokenCircuit = MockHttpMessageHandler.CreateThrowingClient(new BrokenCircuitException("Circuit open"))) {
            _ = await Should.ThrowAsync<ServiceUnavailableException>(() =>
                CreateClient(brokenCircuit).GetHealthHistoryAsync(DateTimeOffset.UtcNow.AddHours(-1), DateTimeOffset.UtcNow));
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
