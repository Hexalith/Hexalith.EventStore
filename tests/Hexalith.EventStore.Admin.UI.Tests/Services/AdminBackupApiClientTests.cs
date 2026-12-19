using System.Net;
using System.Text;
using System.Text.Json;

using Hexalith.EventStore.Admin.Abstractions.Deferred;
using Hexalith.EventStore.Admin.Abstractions.Models.Storage;
using Hexalith.EventStore.Admin.UI.Services.Exceptions;
using Hexalith.EventStore.Testing.Http;

using Microsoft.Extensions.Logging.Abstractions;

using NSubstitute;

namespace Hexalith.EventStore.Admin.UI.Tests.Services;

public class AdminBackupApiClientTests {
    private const string DeferredProblemJson = """
        {
          "type": "https://hexalith.io/problems/not-implemented",
          "title": "Not Implemented",
          "status": 501,
          "detail": "Unavailable in this release.",
          "correlationId": "01J8Z9Y0X1W2V3U4T5S6R7Q8P9",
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

    [Fact]
    public async Task GetBackupJobsAsync_ReturnsJobs_WhenApiResponds() {
        string json = """[{"backupId":"bk-1","tenantId":"t1","streamId":null,"description":"Daily backup","jobType":0,"status":2,"includeSnapshots":true,"createdAtUtc":"2026-01-01T00:00:00Z","completedAtUtc":"2026-01-01T01:00:00Z","eventCount":1000,"sizeBytes":50000,"isValidated":true,"errorMessage":null}]""";
        using HttpClient httpClient = MockHttpMessageHandler.CreateJsonClient(HttpStatusCode.OK, json);

        AdminBackupApiClient client = CreateClient(httpClient);

        IReadOnlyList<BackupJob> result = await client.GetBackupJobsAsync();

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

        _ = await Should.ThrowAsync<ServiceUnavailableException>(() => client.GetBackupJobsAsync());
    }

    [Fact]
    public async Task GetBackupJobsAsync_DoesNotSwallow400Or404OrJsonOrTimeoutOrCancellation() {
        using (HttpClient badRequest = MockHttpMessageHandler.CreateJsonClient(HttpStatusCode.BadRequest, """{"title":"Bad Request","detail":"Invalid tenant."}""")) {
            AdminApiProblemException ex = await Should.ThrowAsync<AdminApiProblemException>(() => CreateClient(badRequest).GetBackupJobsAsync());
            ex.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        }

        using (HttpClient notFound = MockHttpMessageHandler.CreateJsonClient(HttpStatusCode.NotFound, """{"title":"Not Found","detail":"Not found."}""")) {
            AdminApiProblemException ex = await Should.ThrowAsync<AdminApiProblemException>(() => CreateClient(notFound).GetBackupJobsAsync());
            ex.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        }

        using (HttpClient malformed = new(new MockHttpMessageHandler((_, _) => Task.FromResult(
            new HttpResponseMessage(HttpStatusCode.OK) {
                Content = new StringContent("{not-json", Encoding.UTF8, "application/json"),
            }))) { BaseAddress = new Uri("https://localhost") }) {
            _ = await Should.ThrowAsync<JsonException>(() => CreateClient(malformed).GetBackupJobsAsync());
        }

        using (HttpClient timeoutClient = MockHttpMessageHandler.CreateThrowingClient(new TaskCanceledException("Timed out"))) {
            _ = await Should.ThrowAsync<TimeoutException>(() => CreateClient(timeoutClient).GetBackupJobsAsync());
        }

        using CancellationTokenSource cts = new();
        cts.Cancel();
        using (HttpClient cancelClient = MockHttpMessageHandler.CreateThrowingClient(new OperationCanceledException(cts.Token))) {
            _ = await Should.ThrowAsync<OperationCanceledException>(() => CreateClient(cancelClient).GetBackupJobsAsync(ct: cts.Token));
        }
    }

    [Fact]
    public async Task TriggerBackupAsync_SurfacesTyped501ProblemWithoutSwallowing() {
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
        ex.CorrelationId.ShouldBe("01J8Z9Y0X1W2V3U4T5S6R7Q8P9");
    }

    [Theory]
    [InlineData("create")]
    [InlineData("validate")]
    [InlineData("restore")]
    [InlineData("import")]
    public async Task MatrixDeferredMethods_RejectSpoofed200SuccessTrueResponse(string operation) {
        string spoofed = """{"success":true,"operationId":"spoofed-op-1","message":"Accepted","errorCode":null}""";
        using HttpClient httpClient = MockHttpMessageHandler.CreateJsonClient(HttpStatusCode.OK, spoofed);
        AdminBackupApiClient client = CreateClient(httpClient);

        AdminApiProblemException ex = operation switch {
            "create" => await Should.ThrowAsync<AdminApiProblemException>(() => client.TriggerBackupAsync("tenant-a")),
            "validate" => await Should.ThrowAsync<AdminApiProblemException>(() => client.ValidateBackupAsync("bk-1")),
            "restore" => await Should.ThrowAsync<AdminApiProblemException>(() => client.TriggerRestoreAsync("bk-1", dryRun: true)),
            _ => await Should.ThrowAsync<AdminApiProblemException>(() => client.ImportStreamAsync("tenant-a", """{"events":[]}""")),
        };

        ex.StatusCode.ShouldBe(HttpStatusCode.NotImplemented);
        ex.Detail.ShouldBe(AdminDeferredOperationProblem.UnavailableDetail);
        ex.TrackingArtifact.ShouldBe("NFR15");
        ex.TrackingStory.ShouldBe("7.22");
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
