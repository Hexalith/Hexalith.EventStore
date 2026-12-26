using System.Net;
using System.Text;
using System.Text.Json;

using Hexalith.Commons.UniqueIds;
using Hexalith.EventStore.Admin.Abstractions.Audit;
using Hexalith.EventStore.Admin.Abstractions.Models.Common;
using Hexalith.EventStore.Admin.Cli;
using Hexalith.EventStore.Admin.Cli.Client;

namespace Hexalith.EventStore.Admin.Cli.Tests.Client;

public sealed class AdminApiClientAuditContractTests {
    [Fact]
    public async Task PostAsync_DeserializesAuditIdAndIndeterminateState_FromAdminOperationResult() {
        string auditId = UniqueIdHelper.GenerateSortableUniqueStringId();
        string operationId = UniqueIdHelper.GenerateSortableUniqueStringId();
        string json = JsonSerializer.Serialize(new {
            success = false,
            operationId,
            message = AdminAuditProblem.IndeterminateDetail,
            errorCode = AdminAuditReasonCodes.AuditTerminalizationAmbiguous,
            state = "indeterminate",
            auditId,
        });

        using HttpResponseMessage response = new(HttpStatusCode.Accepted) {
            Content = new StringContent(json, Encoding.UTF8, "application/json"),
        };
        using AdminApiClient client = CreateClient(response);

        AdminOperationResult result = await client.PostAsync<AdminOperationResult>(
            "api/v1/admin/projections/tenant-a/orders/pause",
            CancellationToken.None);

        result.Success.ShouldBeFalse();
        result.AuditId.ShouldBe(auditId);
        result.OperationId.ShouldBe(operationId);
        result.State.ShouldBe("indeterminate");
        result.ErrorCode.ShouldBe(AdminAuditReasonCodes.AuditTerminalizationAmbiguous);
    }

    [Fact]
    public async Task PostAsync_PreservesSafeAuditProblemExtensions_AndDropsUnsafeExtensions() {
        string auditId = UniqueIdHelper.GenerateSortableUniqueStringId();
        string operationId = UniqueIdHelper.GenerateSortableUniqueStringId();
        string correlationId = UniqueIdHelper.GenerateSortableUniqueStringId();
        string storageField = string.Concat("storage", "Key");
        string problemJson = JsonSerializer.Serialize(new Dictionary<string, object?> {
            ["type"] = AdminAuditProblem.TypeUriConflict,
            ["title"] = "Operation Identity Conflict",
            ["status"] = 409,
            ["detail"] = AdminAuditProblem.ConflictDetail,
            ["auditId"] = auditId,
            ["operationId"] = operationId,
            ["auditState"] = "denied",
            ["action"] = AdminMutationAuditCatalog.ProjectionsPause,
            ["reasonCode"] = AdminAuditReasonCodes.OperationIdentityConflict,
            ["correlationId"] = correlationId,
            ["stackTrace"] = "System.InvalidOperationException: internal-probe",
            ["etag"] = "internal-etag-42",
            [storageField] = "admin:audit:v1:record:internal-probe",
        });

        using HttpResponseMessage response = new(HttpStatusCode.Conflict) {
            Content = new StringContent(problemJson, Encoding.UTF8, "application/problem+json"),
        };
        using AdminApiClient client = CreateClient(response);

        AdminApiException ex = await Should.ThrowAsync<AdminApiException>(
            () => client.PostAsync<AdminOperationResult>("api/v1/admin/projections/tenant-a/orders/pause", CancellationToken.None));

        ex.HttpStatusCode.ShouldBe(409);
        ex.Problem.ShouldNotBeNull();
        ex.Problem.Extensions[AdminAuditProblem.ExtensionAuditId].ShouldBe(auditId);
        ex.Problem.Extensions[AdminAuditProblem.ExtensionOperationId].ShouldBe(operationId);
        ex.Problem.Extensions[AdminAuditProblem.ExtensionAuditState].ShouldBe("denied");
        ex.Problem.Extensions[AdminAuditProblem.ExtensionAction].ShouldBe(AdminMutationAuditCatalog.ProjectionsPause);
        ex.Problem.Extensions[AdminAuditProblem.ExtensionReasonCode].ShouldBe(AdminAuditReasonCodes.OperationIdentityConflict);
        ex.Problem.Extensions[AdminAuditProblem.ExtensionCorrelationId].ShouldBe(correlationId);
        ex.Problem.Extensions.ContainsKey("stackTrace").ShouldBeFalse();
        ex.Problem.Extensions.ContainsKey("etag").ShouldBeFalse();
        ex.Problem.Extensions.ContainsKey("storageKey").ShouldBeFalse();
    }

    [Fact]
    public async Task PostAsync_AuditUnavailable503_SurfacesReasonCodeWithoutSecrets() {
        string correlationId = UniqueIdHelper.GenerateSortableUniqueStringId();
        string problemJson = JsonSerializer.Serialize(new Dictionary<string, object?> {
            ["type"] = AdminAuditProblem.TypeUriUnavailable,
            ["title"] = "Service Unavailable",
            ["status"] = 503,
            ["detail"] = AdminAuditProblem.UnavailableDetail,
            ["reasonCode"] = AdminAuditReasonCodes.AuditUnavailable,
            ["correlationId"] = correlationId,
            ["action"] = AdminMutationAuditCatalog.StorageSnapshotCreate,
        });

        using HttpResponseMessage response = new(HttpStatusCode.ServiceUnavailable) {
            Content = new StringContent(problemJson, Encoding.UTF8, "application/problem+json"),
        };
        using AdminApiClient client = CreateClient(response);

        AdminApiException ex = await Should.ThrowAsync<AdminApiException>(
            () => client.PostAsync<AdminOperationResult>("api/v1/admin/storage/tenant-a/orders/order-1/snapshot", CancellationToken.None));

        ex.HttpStatusCode.ShouldBe(503);
        ex.Message.ShouldContain(AdminAuditReasonCodes.AuditUnavailable);
        ex.Problem.ShouldNotBeNull();
        ex.Problem.Extensions[AdminAuditProblem.ExtensionReasonCode].ShouldBe(AdminAuditReasonCodes.AuditUnavailable);
        ex.Problem.Extensions[AdminAuditProblem.ExtensionCorrelationId].ShouldBe(correlationId);
    }

    [Fact]
    public async Task SnapshotCreateCommand_Indeterminate202_ReturnsErrorWithoutClaimingSuccess() {
        string auditId = UniqueIdHelper.GenerateSortableUniqueStringId();
        string operationId = UniqueIdHelper.GenerateSortableUniqueStringId();
        string json = JsonSerializer.Serialize(new {
            success = false,
            operationId,
            message = AdminAuditProblem.IndeterminateDetail,
            errorCode = AdminAuditReasonCodes.AuditTerminalizationAmbiguous,
            state = "indeterminate",
            auditId,
        });

        using HttpResponseMessage response = new(HttpStatusCode.Accepted) {
            Content = new StringContent(json, Encoding.UTF8, "application/json"),
        };
        using AdminApiClient client = CreateClient(response);
        GlobalOptions options = new("http://localhost:5002", null, "json", null);

        int exitCode = await Hexalith.EventStore.Admin.Cli.Commands.Snapshot.SnapshotCreateCommand
            .ExecuteAsync(client, options, "tenant-a", "orders", "order-1", CancellationToken.None);

        exitCode.ShouldBe(ExitCodes.Error);
    }

    private static AdminApiClient CreateClient(HttpResponseMessage response) {
        GlobalOptions options = new("http://localhost:5002", null, "json", null);
        return new AdminApiClient(options, new StaticResponseHandler(response));
    }

    private sealed class StaticResponseHandler(HttpResponseMessage response) : HttpMessageHandler {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            => Task.FromResult(response);
    }
}
