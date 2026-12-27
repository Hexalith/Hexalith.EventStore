using System.Net;

using Hexalith.EventStore.Admin.Abstractions.Deferred;
using Hexalith.EventStore.Admin.Abstractions.Models.Common;
using Hexalith.EventStore.Admin.Abstractions.Models.Storage;
using Hexalith.EventStore.Admin.Cli.Client;
using Hexalith.EventStore.Admin.Cli.Commands.Backup;
using Hexalith.EventStore.Testing.Http;

namespace Hexalith.EventStore.Admin.Cli.Tests.Commands.Backup;

[Collection("ConsoleTests")]
public class BackupExportImportCommandTests : IDisposable {
    private readonly List<string> _tempFiles = [];

    private static GlobalOptions CreateOptions(string format = "table")
        => new("http://localhost:5002", null, format, null);

    private static GlobalOptions CreateOptionsWithOutputFile(string outputFile, string format = "table")
        => new("http://localhost:5002", null, format, outputFile);

    private static (AdminApiClient Client, AdminResponseHandler Handler) CreateMockClientWithHandler(
        object responseBody,
        HttpStatusCode statusCode = HttpStatusCode.OK) {
        AdminResponseHandler handler = AdminResponseHandler.Create(responseBody, statusCode);
        GlobalOptions options = CreateOptions();
        return (new AdminApiClient(options, handler), handler);
    }

    [Fact]
    public async Task BackupExportStreamCommand_Success_ReturnsSummary() {
        // Arrange
        StreamExportResult result = new(true, "acme", "counter", "order-123", 42, "[{\"type\":\"OrderCreated\"}]", "acme_counter_order-123.json", null);
        (AdminApiClient client, _) = CreateMockClientWithHandler(result);
        GlobalOptions options = CreateOptions("table");

        // Act
        int exitCode;
        using (client) {
            exitCode = await BackupExportStreamCommand.ExecuteAsync(client, options, "acme", "counter", "order-123", "JSON", CancellationToken.None);
        }

        // Assert
        exitCode.ShouldBe(ExitCodes.Success);
    }

    [Fact]
    public async Task BackupExportStreamCommand_Failed_ReturnsError() {
        // Arrange
        StreamExportResult result = new(false, "acme", "counter", "order-123", 0, null, null, "Aggregate not found");
        (AdminApiClient client, _) = CreateMockClientWithHandler(result);
        GlobalOptions options = CreateOptions("table");

        // Act
        int exitCode;
        using (client) {
            exitCode = await BackupExportStreamCommand.ExecuteAsync(client, options, "acme", "counter", "order-123", "JSON", CancellationToken.None);
        }

        // Assert
        exitCode.ShouldBe(ExitCodes.Error);
    }

    [Fact]
    public async Task BackupExportStreamCommand_ExportFormat_PassesInBody() {
        // Arrange
        StreamExportResult result = new(true, "acme", "counter", "order-123", 10, "content", "file.json", null);
        (AdminApiClient client, AdminResponseHandler handler) = CreateMockClientWithHandler(result);
        GlobalOptions options = CreateOptions("table");

        // Act
        using (client) {
            _ = await BackupExportStreamCommand.ExecuteAsync(client, options, "acme", "counter", "order-123", "CloudEvents", CancellationToken.None);
        }

        // Assert
        _ = handler.LastRequest.ShouldNotBeNull();
        _ = handler.LastRequest.Content.ShouldNotBeNull();
        string body = handler.Body.ShouldNotBeNull();
        body.ShouldContain("CloudEvents");
    }

    [Fact]
    public async Task BackupExportStreamCommand_OutputFile_WritesExportContent() {
        string exportContent = """{"tenantId":"acme","eventCount":1,"events":[{"type":"OrderCreated"}]}""";
        StreamExportResult result = new(true, "acme", "counter", "order-123", 1, exportContent, "file.json", null);
        (AdminApiClient client, _) = CreateMockClientWithHandler(result);
        string tempFile = Path.GetTempFileName();
        _tempFiles.Add(tempFile);
        GlobalOptions options = CreateOptionsWithOutputFile(tempFile);

        int exitCode;
        using (client) {
            exitCode = await BackupExportStreamCommand.ExecuteAsync(client, options, "acme", "counter", "order-123", "JSON", CancellationToken.None);
        }

        exitCode.ShouldBe(ExitCodes.Success);
        string written = await File.ReadAllTextAsync(tempFile);
        written.ShouldContain(exportContent);
    }

    [Fact]
    public async Task BackupImportStreamCommand_SpoofedSuccess_ReturnsErrorAndUnavailableMessage() {
        AdminOperationResult result = new(true, "op-1", "Imported", null);
        GlobalOptions options = CreateOptions("table");
        MockHttpMessageHandler handler = new(new HttpResponseMessage(HttpStatusCode.OK) {
            Content = System.Net.Http.Json.JsonContent.Create(result),
        });
        using AdminApiClient client = new(options, handler);

        string tempFile = Path.GetTempFileName();
        _tempFiles.Add(tempFile);
        await File.WriteAllTextAsync(tempFile, "[{\"type\":\"OrderCreated\"}]");

        TextWriter original = Console.Error;
        using StringWriter stderr = new();
        try {
            Console.SetError(stderr);
            int exitCode = await BackupImportStreamCommand.ExecuteAsync(client, options, "acme", tempFile, CancellationToken.None);
            exitCode.ShouldBe(ExitCodes.Error);
            handler.CallCount.ShouldBe(1);
            stderr.ToString().ShouldContain(AdminDeferredOperationProblem.UnavailableDetail);
            stderr.ToString().ShouldNotContain("Imported");
        }
        finally {
            Console.SetError(original);
        }
    }

    [Fact]
    public async Task BackupImportStreamCommand_501_ReturnsError() {
        MockHttpMessageHandler handler = new(new HttpResponseMessage(HttpStatusCode.NotImplemented));
        GlobalOptions options = CreateOptions("table");

        string tempFile = Path.GetTempFileName();
        _tempFiles.Add(tempFile);
        await File.WriteAllTextAsync(tempFile, "[{\"type\":\"OrderCreated\"}]");

        using AdminApiClient client = new(options, handler);
        int exitCode = await BackupImportStreamCommand.ExecuteAsync(client, options, "acme", tempFile, CancellationToken.None);

        exitCode.ShouldBe(ExitCodes.Error);
    }

    [Fact]
    public async Task BackupImportStreamCommand_FileNotFound_ReturnsError() {
        AdminOperationResult result = new(true, "op-1", "OK", null);
        (AdminApiClient client, _) = CreateMockClientWithHandler(result);
        GlobalOptions options = CreateOptions("table");

        int exitCode;
        using (client) {
            exitCode = await BackupImportStreamCommand.ExecuteAsync(client, options, "acme", "/nonexistent/file.json", CancellationToken.None);
        }

        exitCode.ShouldBe(ExitCodes.Error);
    }

    [Fact]
    public async Task BackupImportStreamCommand_PassesTenantIdInQueryString() {
        AdminOperationResult result = new(true, "op-1", "Imported", null);
        (AdminApiClient client, AdminResponseHandler handler) = CreateMockClientWithHandler(result);
        GlobalOptions options = CreateOptions("table");

        string tempFile = Path.GetTempFileName();
        _tempFiles.Add(tempFile);
        await File.WriteAllTextAsync(tempFile, "[]");

        using (client) {
            int exitCode = await BackupImportStreamCommand.ExecuteAsync(client, options, "acme-corp", tempFile, CancellationToken.None);
            exitCode.ShouldBe(ExitCodes.Error);
        }

        _ = handler.LastRequest.ShouldNotBeNull();
        string requestUri = handler.LastRequest.RequestUri!.AbsoluteUri;
        requestUri.ShouldContain("tenantId=acme-corp");
    }

    public void Dispose() {
        foreach (string file in _tempFiles) {
            try {
                File.Delete(file);
            }
            catch {
                // Ignore cleanup failures in tests
            }
        }

        GC.SuppressFinalize(this);
    }
}
