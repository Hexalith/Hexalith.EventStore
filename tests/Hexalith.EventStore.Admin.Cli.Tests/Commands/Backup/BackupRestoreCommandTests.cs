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
public class BackupRestoreCommandTests {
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
    public async Task BackupRestoreCommand_SpoofedSuccess_ReturnsErrorAndUnavailableMessage() {
        AdminOperationResult result = new(true, "op-1", "Restore initiated", null);
        (AdminApiClient client, _) = CreateMockClientWithHandler(result);
        GlobalOptions options = CreateOptions("table");
        TextWriter originalError = Console.Error;
        StringWriter stderr = new();
        Console.SetError(stderr);

        try {
            int exitCode;
            using (client) {
                exitCode = await BackupRestoreCommand.ExecuteAsync(client, options, "bkp-abc123", null, false, "tenant-a", CancellationToken.None);
            }

            exitCode.ShouldBe(ExitCodes.Error);
            stderr.ToString().ShouldContain(AdminDeferredOperationProblem.UnavailableDetail);
            stderr.ToString().ShouldNotContain("Restore initiated.");
        }
        finally {
            Console.SetError(originalError);
        }
    }

    [Fact]
    public async Task BackupRestoreCommand_DryRunAndPointInTime_PassesQueryParamsAndReturnsError() {
        AdminOperationResult result = new(true, "op-1", "OK", null);
        (AdminApiClient client, MockHttpMessageHandler handler) = CreateMockClientWithHandler(result);
        GlobalOptions options = CreateOptions("table");
        DateTimeOffset pointInTime = new(2026, 3, 20, 10, 0, 0, TimeSpan.Zero);

        using (client) {
            int exitCode = await BackupRestoreCommand.ExecuteAsync(client, options, "bkp-abc123", pointInTime, true, "tenant-a", CancellationToken.None);
            exitCode.ShouldBe(ExitCodes.Error);
        }

        _ = handler.LastRequest.ShouldNotBeNull();
        string requestUri = handler.LastRequest.RequestUri!.AbsoluteUri;
        requestUri.ShouldContain("tenantId=tenant-a");
        requestUri.ShouldContain("dryRun=true");
        requestUri.ShouldContain("pointInTime=");
        requestUri.ShouldContain("2026");
    }

    [Fact]
    public async Task BackupRestoreCommand_404_ReturnsError() {
        MockHttpMessageHandler handler = new(new HttpResponseMessage(HttpStatusCode.NotFound));
        GlobalOptions options = CreateOptions("table");
        using AdminApiClient client = new(options, handler);

        TextWriter original = Console.Error;
        using StringWriter stderr = new();
        try {
            Console.SetError(stderr);
            int exitCode = await BackupRestoreCommand.ExecuteAsync(client, options, "bkp-notfound", null, false, "tenant-a", CancellationToken.None);
            exitCode.ShouldBe(ExitCodes.Error);
            handler.CallCount.ShouldBe(1);
            stderr.ToString().ShouldContain("Backup 'bkp-notfound' not found.");
        }
        finally {
            Console.SetError(original);
        }
    }
}
