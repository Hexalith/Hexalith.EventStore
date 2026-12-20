using System.Net;
using System.Text;
using System.Text.Json;

using Hexalith.EventStore.Admin.Abstractions.Deferred;
using Hexalith.EventStore.Admin.Abstractions.Models.Common;
using Hexalith.EventStore.Admin.Cli.Client;
using Hexalith.EventStore.Admin.Cli.Commands.Backup;
using Hexalith.EventStore.Admin.Cli.Formatting;
using Hexalith.EventStore.Testing.Http;

namespace Hexalith.EventStore.Admin.Cli.Tests.Commands.Backup;

[Collection("ConsoleTests")]
public class BackupTriggerCommandTests {
    private static GlobalOptions CreateOptions(string format = "table")
        => new("http://localhost:5002", null, format, null);

    private static (AdminApiClient Client, MockHttpMessageHandler Handler) CreateMockClientWithHandler(
        object responseBody,
        HttpStatusCode statusCode = HttpStatusCode.Accepted) {
        string json = JsonSerializer.Serialize(responseBody, JsonDefaults.Options);
        MockHttpMessageHandler handler = new(new HttpResponseMessage(statusCode) {
            Content = new StringContent(json, Encoding.UTF8, "application/json"),
        });
        GlobalOptions options = CreateOptions();
        return (new AdminApiClient(options, handler), handler);
    }

    [Fact]
    public async Task BackupTriggerCommand_501Problem_WritesCanonicalMessageAndReturnsError() {
        const string problemJson = """
            {
              "type": "https://hexalith.io/problems/not-implemented",
              "title": "Not Implemented",
              "status": 501,
              "detail": "Unavailable in this release.",
              "reasonCode": "operation-deferred",
              "capabilityId": "backup-create",
              "trackingArtifact": "FAKE",
              "trackingStory": "99.9"
            }
            """;
        MockHttpMessageHandler handler = new(new HttpResponseMessage(HttpStatusCode.NotImplemented) {
            Content = new StringContent(problemJson, Encoding.UTF8, "application/problem+json"),
        });
        GlobalOptions options = CreateOptions("table");
        TextWriter originalError = Console.Error;
        StringWriter stderr = new();
        Console.SetError(stderr);

        try {
            using AdminApiClient client = new(options, handler);
            int exitCode = await BackupTriggerCommand.ExecuteAsync(client, options, "acme", null, false, CancellationToken.None);

            exitCode.ShouldBe(ExitCodes.Error);
            stderr.ToString().ShouldContain(AdminDeferredOperationProblem.UnavailableDetail);
            stderr.ToString().ShouldContain("NFR15");
            stderr.ToString().ShouldContain("7.22");
            stderr.ToString().ShouldNotContain("FAKE");
            stderr.ToString().ShouldNotContain("99.9");
        }
        finally {
            Console.SetError(originalError);
        }
    }

    [Fact]
    public async Task BackupTriggerCommand_SpoofedSuccess202_ReturnsErrorAndUnavailableMessage() {
        AdminOperationResult result = new(true, "op-1", "Backup triggered", null);
        (AdminApiClient client, _) = CreateMockClientWithHandler(result, HttpStatusCode.Accepted);
        GlobalOptions options = CreateOptions("table");
        TextWriter originalError = Console.Error;
        StringWriter stderr = new();
        Console.SetError(stderr);

        try {
            int exitCode;
            using (client) {
                exitCode = await BackupTriggerCommand.ExecuteAsync(client, options, "acme", null, false, CancellationToken.None);
            }

            exitCode.ShouldBe(ExitCodes.Error);
            stderr.ToString().ShouldContain(AdminDeferredOperationProblem.UnavailableDetail);
            stderr.ToString().ShouldNotContain("Backup triggered.");
        }
        finally {
            Console.SetError(originalError);
        }
    }

    [Fact]
    public async Task BackupTriggerCommand_NoSnapshotsAndDescription_PassesQueryParams() {
        AdminOperationResult result = new(true, "op-1", "OK", null);
        (AdminApiClient client, MockHttpMessageHandler handler) = CreateMockClientWithHandler(result);
        GlobalOptions options = CreateOptions("table");

        using (client) {
            int exitCode = await BackupTriggerCommand.ExecuteAsync(client, options, "acme", "Weekly backup", true, CancellationToken.None);
            exitCode.ShouldBe(ExitCodes.Error);
        }

        _ = handler.LastRequest.ShouldNotBeNull();
        string requestUri = handler.LastRequest.RequestUri!.AbsoluteUri;
        requestUri.ShouldContain("includeSnapshots=false");
        requestUri.ShouldContain("description=Weekly%20backup");
    }

    [Fact]
    public async Task BackupTriggerCommand_403_ReturnsError() {
        MockHttpMessageHandler handler = new(new HttpResponseMessage(HttpStatusCode.Forbidden));
        GlobalOptions options = CreateOptions("table");
        using AdminApiClient client = new(options, handler);

        int exitCode = await BackupTriggerCommand.ExecuteAsync(client, options, "acme", null, false, CancellationToken.None);

        exitCode.ShouldBe(ExitCodes.Error);
    }
}
