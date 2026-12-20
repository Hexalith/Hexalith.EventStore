using System.Net;
using System.Text;
using System.Text.Json;

using Hexalith.EventStore.Admin.Abstractions.Deferred;
using Hexalith.EventStore.Admin.Abstractions.Models.Storage;
using Hexalith.EventStore.Admin.UI.Services.Exceptions;
using Hexalith.EventStore.Contracts.Identity;
using Hexalith.EventStore.Testing.Http;

using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

using NSubstitute;

using Polly.CircuitBreaker;
using Polly.Timeout;

namespace Hexalith.EventStore.Admin.UI.Tests.Services;

public class AdminBackupApiClientTests {
    [Fact]
    public async Task BackupFailure_LogsOnlyCatalogOperationWithoutUrlDescriptionOrExceptionDetails() {
        using HttpClient http = MockHttpMessageHandler.CreateThrowingClient(new IOException("SENTINEL_EXCEPTION"));
        IHttpClientFactory factory = Substitute.For<IHttpClientFactory>();
        _ = factory.CreateClient("AdminApi").Returns(http);
        ILogger<AdminBackupApiClient> logger = Substitute.For<ILogger<AdminBackupApiClient>>();
        AdminBackupApiClient client = new(factory, logger);

        _ = await Should.ThrowAsync<ServiceUnavailableException>(() => client.TriggerBackupAsync("tenant-a", "SENTINEL_DESCRIPTION"));
        string log = string.Join(" ", logger.ReceivedCalls().SelectMany(call => call.GetArguments()));
        log.ShouldContain(DeferredCapabilityCatalog.BackupCreate);
        log.ShouldNotContain("SENTINEL");
        log.ShouldNotContain("tenant-a");
    }

    private const string ValidUlid = "01J8Z9Y0X1W2V3T4S5R6Q7P8N9";

    private const string DeferredProblemJson = """
        {
          "type": "https://hexalith.io/problems/not-implemented",
          "title": "Not Implemented",
          "status": 501,
          "detail": "Unavailable in this release.",
          "correlationId": "01J8Z9Y0X1W2V3T4S5R6Q7P8N9",
          "reasonCode": "operation-deferred",
          "capabilityId": "backup-create",
          "trackingArtifact": "NFR15",
          "trackingStory": "7.22"
        }
        """;

    private static AdminBackupApiClient CreateClient(HttpClient httpClient) {
        IHttpClientFactory factory = Substitute.For<IHttpClientFactory>();
        _ = factory.CreateClient("AdminApi").Returns(httpClient);
        return new AdminBackupApiClient(factory, NullLogger<AdminBackupApiClient>.Instance);
    }

    [Theory]
    [InlineData("missingStatus")]
    [InlineData("missingId")]
    [InlineData("nullId")]
    [InlineData("blankId")]
    [InlineData("undefinedStatus")]
    public async Task InvalidHistoryRow_ThrowsJsonException(string invalidField) {
        string json = """[{"backupId":"bk-1","tenantId":"t1","streamId":null,"description":"Daily backup","jobType":0,"status":2,"includeSnapshots":true,"createdAtUtc":"2026-01-01T00:00:00Z","completedAtUtc":"2026-01-01T01:00:00Z","eventCount":1000,"sizeBytes":50000,"isValidated":true,"errorMessage":null}]""";
        json = invalidField switch {
            "missingStatus" => json.Replace("\"status\":2,", string.Empty, StringComparison.Ordinal),
            "missingId" => json.Replace("\"backupId\":\"bk-1\",", string.Empty, StringComparison.Ordinal),
            "nullId" => json.Replace("\"bk-1\"", "null", StringComparison.Ordinal),
            "blankId" => json.Replace("bk-1", " ", StringComparison.Ordinal),
            _ => json.Replace("\"status\":2", "\"status\":99", StringComparison.Ordinal),
        };
        using HttpClient http = MockHttpMessageHandler.CreateJsonClient(HttpStatusCode.OK, json);
        _ = await Should.ThrowAsync<JsonException>(() => CreateClient(http).GetBackupJobsAsync("t1"));
    }

    [Fact]
    public async Task GetBackupJobsAsync_ReturnsJobs_WhenApiResponds() {
        string json = """[{"backupId":"bk-1","tenantId":"t1","streamId":null,"description":"Daily backup","jobType":0,"status":2,"includeSnapshots":true,"createdAtUtc":"2026-01-01T00:00:00Z","completedAtUtc":"2026-01-01T01:00:00Z","eventCount":1000,"sizeBytes":50000,"isValidated":true,"errorMessage":null}]""";
        using HttpClient httpClient = MockHttpMessageHandler.CreateJsonClient(HttpStatusCode.OK, json);

        AdminBackupApiClient client = CreateClient(httpClient);

        IReadOnlyList<BackupJob> result = await client.GetBackupJobsAsync("t1");

        result.Count.ShouldBe(1);
        result[0].BackupId.ShouldBe("bk-1");
        result[0].TenantId.ShouldBe("t1");
        result[0].Status.ShouldBe(BackupJobStatus.Completed);
        result[0].IsValidated.ShouldBeTrue();
    }

    [Fact]
    public async Task GetBackupJobsAsync_ThrowsServiceUnavailable_WhenApiReturns500() {
        using HttpClient httpClient = MockHttpMessageHandler.CreateJsonClient(HttpStatusCode.InternalServerError, "{}");

        AdminBackupApiClient client = CreateClient(httpClient);

        _ = await Should.ThrowAsync<ServiceUnavailableException>(() => client.GetBackupJobsAsync("t1"));
    }

    [Fact]
    public async Task GetBackupJobsAsync_ThrowsOnUnexpected202Accepted() {
        using HttpClient httpClient = MockHttpMessageHandler.CreateJsonClient(HttpStatusCode.Accepted, "[]");

        AdminBackupApiClient client = CreateClient(httpClient);

        _ = await Should.ThrowAsync<ServiceUnavailableException>(() => client.GetBackupJobsAsync("t1"));
    }

    [Fact]
    public async Task GetBackupJobsAsync_ThrowsJsonException_WhenApiReturnsJsonNull() {
        using HttpClient httpClient = MockHttpMessageHandler.CreateJsonClient(HttpStatusCode.OK, "null");

        AdminBackupApiClient client = CreateClient(httpClient);

        _ = await Should.ThrowAsync<JsonException>(() => client.GetBackupJobsAsync("t1"));
    }

    [Fact]
    public async Task GetBackupJobsAsync_DoesNotSwallow400Or404OrJsonOrTimeoutOrPollyOrCancellation() {
        using (HttpClient badRequest = MockHttpMessageHandler.CreateJsonClient(HttpStatusCode.BadRequest, """{"title":"Bad Request","detail":"Invalid tenant."}""")) {
            AdminApiProblemException ex = await Should.ThrowAsync<AdminApiProblemException>(() => CreateClient(badRequest).GetBackupJobsAsync("t1"));
            ex.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        }

        using (HttpClient notFoundWithDeferredType = MockHttpMessageHandler.CreateJsonClient(
            HttpStatusCode.NotFound,
            """{"type":"https://hexalith.io/problems/not-implemented","title":"Not Found","detail":"Not found."}""")) {
            AdminApiProblemException ex = await Should.ThrowAsync<AdminApiProblemException>(() => CreateClient(notFoundWithDeferredType).GetBackupJobsAsync("t1"));
            ex.StatusCode.ShouldBe(HttpStatusCode.NotFound);
            ex.IsNotImplemented.ShouldBeFalse();
        }

        using (HttpClient unpairedSurrogate = MockHttpMessageHandler.CreateJsonClient(
            HttpStatusCode.BadRequest,
            """{"detail":"\uD800"}""")) {
            AdminApiProblemException ex = await Should.ThrowAsync<AdminApiProblemException>(() => CreateClient(unpairedSurrogate).GetBackupJobsAsync("t1"));
            ex.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
            ex.Detail.ShouldBe("The request was rejected because its parameters are invalid.");
        }

        using (HttpClient malformed = new(new MockHttpMessageHandler((_, _) => Task.FromResult(
            new HttpResponseMessage(HttpStatusCode.OK) {
                Content = new StringContent("{not-json", Encoding.UTF8, "application/json"),
            }))) { BaseAddress = new Uri("https://localhost") }) {
            _ = await Should.ThrowAsync<JsonException>(() => CreateClient(malformed).GetBackupJobsAsync("t1"));
        }

        using (HttpClient timeoutClient = MockHttpMessageHandler.CreateThrowingClient(new TaskCanceledException("Timed out"))) {
            _ = await Should.ThrowAsync<TimeoutException>(() => CreateClient(timeoutClient).GetBackupJobsAsync("t1"));
        }

        using (HttpClient pollyTimeout = MockHttpMessageHandler.CreateThrowingClient(new TimeoutRejectedException("Polly timeout"))) {
            _ = await Should.ThrowAsync<TimeoutException>(() => CreateClient(pollyTimeout).GetBackupJobsAsync("t1"));
        }

        using (HttpClient brokenCircuit = MockHttpMessageHandler.CreateThrowingClient(new BrokenCircuitException("Circuit open"))) {
            _ = await Should.ThrowAsync<ServiceUnavailableException>(() => CreateClient(brokenCircuit).GetBackupJobsAsync("t1"));
        }

        using CancellationTokenSource cts = new();
        cts.Cancel();
        using (HttpClient cancelClient = MockHttpMessageHandler.CreateThrowingClient(new OperationCanceledException(cts.Token))) {
            _ = await Should.ThrowAsync<OperationCanceledException>(() => CreateClient(cancelClient).GetBackupJobsAsync("t1", ct: cts.Token));
        }
    }

    [Fact]
    public async Task TriggerBackupAsync_SurfacesTyped501ProblemWithCanonicalCopyAndValidUlid() {
        MessageIdGrammar.IsValid(ValidUlid, 2).ShouldBeTrue();
        using HttpClient httpClient = new(new MockHttpMessageHandler((_, _) => Task.FromResult(
            new HttpResponseMessage(HttpStatusCode.NotImplemented) {
                Content = new StringContent(DeferredProblemJson, Encoding.UTF8, "application/problem+json"),
            }))) { BaseAddress = new Uri("https://localhost") };

        AdminApiProblemException ex = await Should.ThrowAsync<AdminApiProblemException>(
            () => CreateClient(httpClient).TriggerBackupAsync("tenant-a"));

        ex.StatusCode.ShouldBe(HttpStatusCode.NotImplemented);
        ex.IsNotImplemented.ShouldBeTrue();
        ex.Detail.ShouldBe(AdminDeferredOperationProblem.UnavailableDetail);
        ex.CapabilityId.ShouldBe(DeferredCapabilityCatalog.BackupCreate);
        ex.TrackingArtifact.ShouldBe("NFR15");
        ex.TrackingStory.ShouldBe("7.22");
        ex.CorrelationId.ShouldBe(ValidUlid);
    }

    [Fact]
    public async Task TriggerBackupAsync_IgnoresContradictoryUpstream501Detail() {
        const string contradictory = """
            {
              "type": "https://hexalith.io/problems/not-implemented",
              "title": "Backup Started",
              "status": 501,
              "detail": "Backup completed successfully.",
              "reasonCode": "operation-deferred"
            }
            """;
        using HttpClient httpClient = new(new MockHttpMessageHandler((_, _) => Task.FromResult(
            new HttpResponseMessage(HttpStatusCode.NotImplemented) {
                Content = new StringContent(contradictory, Encoding.UTF8, "application/problem+json"),
            }))) { BaseAddress = new Uri("https://localhost") };

        AdminApiProblemException ex = await Should.ThrowAsync<AdminApiProblemException>(
            () => CreateClient(httpClient).TriggerBackupAsync("tenant-a"));

        ex.Detail.ShouldBe(AdminDeferredOperationProblem.UnavailableDetail);
        ex.Message.ShouldBe(AdminDeferredOperationProblem.UnavailableDetail);
        ex.Title.ShouldBe(AdminDeferredOperationProblem.DefaultTitle);
    }

    [Theory]
    [InlineData("create")]
    [InlineData("validate")]
    [InlineData("restore")]
    [InlineData("import")]
    public async Task MatrixDeferredMethods_RejectSpoofed200SuccessTrueResponseAndSendTenantQuery(string operation) {
        string spoofed = """{"success":true,"operationId":"spoofed-op-1","message":"Accepted","errorCode":null}""";
        Uri? requestedUri = null;
        using HttpClient httpClient = new(new MockHttpMessageHandler((req, _) => {
            requestedUri = req.RequestUri;
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) {
                Content = new StringContent(spoofed, Encoding.UTF8, "application/json"),
            });
        })) { BaseAddress = new Uri("https://localhost") };
        AdminBackupApiClient client = CreateClient(httpClient);

        AdminApiProblemException ex = operation switch {
            "create" => await Should.ThrowAsync<AdminApiProblemException>(() => client.TriggerBackupAsync("tenant-a")),
            "validate" => await Should.ThrowAsync<AdminApiProblemException>(() => client.ValidateBackupAsync("bk-1", "tenant-a")),
            "restore" => await Should.ThrowAsync<AdminApiProblemException>(() => client.TriggerRestoreAsync("bk-1", dryRun: true, tenantId: "tenant-a")),
            _ => await Should.ThrowAsync<AdminApiProblemException>(() => client.ImportStreamAsync("tenant-a", """{"events":[]}""")),
        };

        ex.StatusCode.ShouldBe(HttpStatusCode.NotImplemented);
        ex.Detail.ShouldBe(AdminDeferredOperationProblem.UnavailableDetail);
        ex.TrackingArtifact.ShouldBe("NFR15");
        ex.TrackingStory.ShouldBe("7.22");
        if (operation is "validate" or "restore") {
            requestedUri.ShouldNotBeNull();
            requestedUri.Query.ShouldContain("tenantId=tenant-a");
        }
    }

    [Fact]
    public async Task ExportStreamAsync_ReturnsExportResult_WhenImplementedEndpointResponds200() {
        string json = """{"success":true,"tenantId":"tenant-a","domain":"Counter","aggregateId":"counter-1","eventCount":2,"content":"{}","fileName":"export.json","errorMessage":null}""";
        using HttpClient httpClient = MockHttpMessageHandler.CreateJsonClient(HttpStatusCode.OK, json);

        AdminBackupApiClient client = CreateClient(httpClient);

        StreamExportResult? result = await client.ExportStreamAsync(new StreamExportRequest("tenant-a", "Counter", "counter-1"));

        _ = result.ShouldNotBeNull();
        result.Success.ShouldBeTrue();
        result.EventCount.ShouldBe(2);
    }
}
