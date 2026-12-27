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
public class BackupValidateCommandTests {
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
    public async Task BackupValidateCommand_501_WritesCanonicalMessageAndReturnsError() {
        MockHttpMessageHandler handler = new(new HttpResponseMessage(HttpStatusCode.NotImplemented));
        GlobalOptions options = CreateOptions("table");
        TextWriter originalError = Console.Error;
        StringWriter stderr = new();
        Console.SetError(stderr);

        try {
            using AdminApiClient client = new(options, handler);
            int exitCode = await BackupValidateCommand.ExecuteAsync(client, options, "bkp-abc123", "tenant-a", CancellationToken.None);

            exitCode.ShouldBe(ExitCodes.Error);
            stderr.ToString().ShouldContain(AdminDeferredOperationProblem.UnavailableDetail);
            handler.LastRequest.ShouldNotBeNull();
            handler.LastRequest.RequestUri!.AbsoluteUri.ShouldContain("tenantId=tenant-a");
        }
        finally {
            Console.SetError(originalError);
        }
    }

    [Fact]
    public async Task BackupValidateCommand_SpoofedSuccess_ReturnsError() {
        AdminOperationResult result = new(true, "op-1", "Validation started", null);
        (AdminApiClient client, _) = CreateMockClientWithHandler(result);
        GlobalOptions options = CreateOptions("table");
        TextWriter originalError = Console.Error;
        StringWriter stderr = new();
        Console.SetError(stderr);

        try {
            int exitCode;
            using (client) {
                exitCode = await BackupValidateCommand.ExecuteAsync(client, options, "bkp-abc123", "tenant-a", CancellationToken.None);
            }

            exitCode.ShouldBe(ExitCodes.Error);
            stderr.ToString().ShouldContain(AdminDeferredOperationProblem.UnavailableDetail);
            stderr.ToString().ShouldNotContain("Backup validation started.");
        }
        finally {
            Console.SetError(originalError);
        }
    }

    [Fact]
    public async Task BackupValidateCommand_404_ReturnsError() {
        MockHttpMessageHandler handler = new(new HttpResponseMessage(HttpStatusCode.NotFound));
        GlobalOptions options = CreateOptions("table");
        using AdminApiClient client = new(options, handler);

        TextWriter original = Console.Error;
        using StringWriter stderr = new();
        try {
            Console.SetError(stderr);
            int exitCode = await BackupValidateCommand.ExecuteAsync(client, options, "bkp-notfound", "tenant-a", CancellationToken.None);
            exitCode.ShouldBe(ExitCodes.Error);
            handler.CallCount.ShouldBe(1);
            stderr.ToString().ShouldContain("Backup 'bkp-notfound' not found.");
        }
        finally {
            Console.SetError(original);
        }
    }
}
