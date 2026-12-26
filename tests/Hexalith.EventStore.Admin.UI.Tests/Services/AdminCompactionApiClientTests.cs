using System.Net;
using System.Text;
using System.Text.Json;

using Hexalith.EventStore.Admin.Abstractions.Deferred;
using Hexalith.EventStore.Admin.Abstractions.Models.Storage;
using Hexalith.EventStore.Admin.UI.Services.Exceptions;
using Hexalith.EventStore.Contracts.Routing;
using Hexalith.EventStore.Testing.Http;

using Microsoft.Extensions.Logging.Abstractions;

using NSubstitute;

using Polly.CircuitBreaker;
using Polly.Timeout;

namespace Hexalith.EventStore.Admin.UI.Tests.Services;

public class AdminCompactionApiClientTests {
    private static AdminCompactionApiClient CreateClient(HttpClient httpClient) {
        IHttpClientFactory factory = Substitute.For<IHttpClientFactory>();
        _ = factory.CreateClient("AdminApi").Returns(httpClient);
        return new AdminCompactionApiClient(factory, NullLogger<AdminCompactionApiClient>.Instance);
    }

    [Theory]
    [InlineData("missingStatus")]
    [InlineData("missingId")]
    [InlineData("nullId")]
    [InlineData("blankId")]
    [InlineData("undefinedStatus")]
    public async Task InvalidHistoryRow_ThrowsJsonException(string invalidField) {
        string json = """[{"operationId":"op-1","tenantId":"t1","domain":null,"status":2,"startedAtUtc":"2026-01-01T00:00:00Z","completedAtUtc":"2026-01-01T01:00:00Z","eventsCompacted":500,"spaceReclaimedBytes":1024,"errorMessage":null}]""";
        json = invalidField switch {
            "missingStatus" => json.Replace("\"status\":2,", string.Empty, StringComparison.Ordinal),
            "missingId" => json.Replace("\"operationId\":\"op-1\",", string.Empty, StringComparison.Ordinal),
            "nullId" => json.Replace("\"op-1\"", "null", StringComparison.Ordinal),
            "blankId" => json.Replace("op-1", " ", StringComparison.Ordinal),
            _ => json.Replace("\"status\":2", "\"status\":99", StringComparison.Ordinal),
        };
        using HttpClient http = MockHttpMessageHandler.CreateJsonClient(HttpStatusCode.OK, json);
        _ = await Should.ThrowAsync<JsonException>(() => CreateClient(http).GetCompactionJobsAsync("t1"));
    }

    [Fact]
    public async Task GetCompactionJobsAsync_ReturnsJobs_WhenApiResponds() {
        string json = """[{"operationId":"op-1","tenantId":"t1","domain":null,"status":2,"startedAtUtc":"2026-01-01T00:00:00Z","completedAtUtc":"2026-01-01T01:00:00Z","eventsCompacted":500,"spaceReclaimedBytes":1024,"errorMessage":null}]""";
        using HttpClient httpClient = MockHttpMessageHandler.CreateJsonClient(HttpStatusCode.OK, json);

        AdminCompactionApiClient client = CreateClient(httpClient);

        IReadOnlyList<CompactionJob> result = await client.GetCompactionJobsAsync("t1");

        result.Count.ShouldBe(1);
        result[0].OperationId.ShouldBe("op-1");
        result[0].TenantId.ShouldBe("t1");
        result[0].Status.ShouldBe(CompactionJobStatus.Completed);
    }

    [Fact]
    public async Task GetCompactionJobsAsync_AttachesPlatformScopeHeaderOnlyWhenTenantIsOmitted() {
        List<HttpRequestMessage> captured = [];
        using HttpClient httpClient = new(new MockHttpMessageHandler((request, _) => {
            captured.Add(request);
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) {
                Content = new StringContent("[]", Encoding.UTF8, "application/json"),
            });
        })) { BaseAddress = new Uri("https://localhost") };

        AdminCompactionApiClient client = CreateClient(httpClient);
        _ = await client.GetCompactionJobsAsync();
        _ = await client.GetCompactionJobsAsync("all");

        captured[0].Headers.GetValues("X-Hexalith-Scope").ShouldBe([AdminPlatformScopeCatalog.Namespace]);
        captured[1].Headers.Contains("X-Hexalith-Scope").ShouldBeFalse();
        captured[1].RequestUri!.Query.ShouldBe("?tenantId=all");
    }

    [Fact]
    public async Task GetCompactionJobsAsync_ThrowsServiceUnavailable_WhenApiReturns500() {
        using HttpClient httpClient = MockHttpMessageHandler.CreateJsonClient(HttpStatusCode.InternalServerError, "{}");

        AdminCompactionApiClient client = CreateClient(httpClient);

        _ = await Should.ThrowAsync<ServiceUnavailableException>(
            () => client.GetCompactionJobsAsync("t1"));
    }

    [Fact]
    public async Task GetCompactionJobsAsync_ThrowsOnUnexpected202Accepted() {
        using HttpClient httpClient = MockHttpMessageHandler.CreateJsonClient(HttpStatusCode.Accepted, "[]");

        AdminCompactionApiClient client = CreateClient(httpClient);

        _ = await Should.ThrowAsync<ServiceUnavailableException>(
            () => client.GetCompactionJobsAsync("t1"));
    }

    [Fact]
    public async Task GetCompactionJobsAsync_ThrowsJsonException_WhenApiReturnsJsonNull() {
        using HttpClient httpClient = MockHttpMessageHandler.CreateJsonClient(HttpStatusCode.OK, "null");

        AdminCompactionApiClient client = CreateClient(httpClient);

        _ = await Should.ThrowAsync<JsonException>(
            () => client.GetCompactionJobsAsync("t1"));
    }

    [Fact]
    public async Task TriggerCompactionAsync_SurfacesTyped501Problem() {
        const string problemJson = """
            {
              "type": "https://hexalith.io/problems/not-implemented",
              "title": "Not Implemented",
              "status": 501,
              "detail": "Unavailable in this release.",
              "reasonCode": "operation-deferred",
              "capabilityId": "compaction-trigger",
              "trackingArtifact": "NFR15 / BACKLOG-COMPACTION",
              "trackingStory": "BACKLOG-COMPACTION"
            }
            """;
        using HttpClient httpClient = new(new MockHttpMessageHandler((_, _) => Task.FromResult(
            new HttpResponseMessage(HttpStatusCode.NotImplemented) {
                Content = new StringContent(problemJson, Encoding.UTF8, "application/problem+json"),
            }))) { BaseAddress = new Uri("https://localhost") };

        AdminApiProblemException ex = await Should.ThrowAsync<AdminApiProblemException>(
            () => CreateClient(httpClient).TriggerCompactionAsync("tenant-a"));

        ex.StatusCode.ShouldBe(HttpStatusCode.NotImplemented);
        ex.Detail.ShouldBe(AdminDeferredOperationProblem.UnavailableDetail);
        ex.CapabilityId.ShouldBe(DeferredCapabilityCatalog.CompactionTrigger);
    }

    [Fact]
    public async Task TriggerCompactionAsync_RejectsSpoofed200SuccessTrueResponse() {
        string spoofed = """{"success":true,"operationId":"spoofed-compaction","message":"Accepted","errorCode":null}""";
        using HttpClient httpClient = MockHttpMessageHandler.CreateJsonClient(HttpStatusCode.OK, spoofed);

        AdminApiProblemException ex = await Should.ThrowAsync<AdminApiProblemException>(
            () => CreateClient(httpClient).TriggerCompactionAsync("tenant-a"));

        ex.StatusCode.ShouldBe(HttpStatusCode.NotImplemented);
        ex.Detail.ShouldBe(AdminDeferredOperationProblem.UnavailableDetail);
        ex.CapabilityId.ShouldBe(DeferredCapabilityCatalog.CompactionTrigger);
    }

    [Fact]
    public async Task GetCompactionJobsAsync_DistinguishesMalformedJsonTimeoutAndPollyResilienceExceptions() {
        using (HttpClient malformed = new(new MockHttpMessageHandler((_, _) => Task.FromResult(
            new HttpResponseMessage(HttpStatusCode.OK) {
                Content = new StringContent("bad-json", Encoding.UTF8, "application/json"),
            }))) { BaseAddress = new Uri("https://localhost") }) {
            _ = await Should.ThrowAsync<JsonException>(() => CreateClient(malformed).GetCompactionJobsAsync("t1"));
        }

        using (HttpClient timeoutClient = MockHttpMessageHandler.CreateThrowingClient(new TaskCanceledException("Timed out"))) {
            _ = await Should.ThrowAsync<TimeoutException>(() => CreateClient(timeoutClient).GetCompactionJobsAsync("t1"));
        }

        using (HttpClient pollyTimeout = MockHttpMessageHandler.CreateThrowingClient(new TimeoutRejectedException("Polly timeout"))) {
            _ = await Should.ThrowAsync<TimeoutException>(() => CreateClient(pollyTimeout).GetCompactionJobsAsync("t1"));
        }

        using (HttpClient brokenCircuit = MockHttpMessageHandler.CreateThrowingClient(new BrokenCircuitException("Circuit open"))) {
            _ = await Should.ThrowAsync<ServiceUnavailableException>(() => CreateClient(brokenCircuit).GetCompactionJobsAsync("t1"));
        }
    }
}
