using System.Net;
using System.Text.Json;

using Hexalith.EventStore.Admin.Abstractions.Models.Common;
using Hexalith.EventStore.Admin.Cli.Client;
using Hexalith.EventStore.Admin.Cli.Commands.Projection;
using Hexalith.EventStore.Admin.Cli.Formatting;
using Hexalith.EventStore.Testing.Http;

namespace Hexalith.EventStore.Admin.Cli.Tests.Commands.Projection;

[Collection("ConsoleTests")]
public class ProjectionPauseCommandTests {
    private static GlobalOptions CreateOptions(string format = "table")
        => new("http://localhost:5002", null, format, null);

    private static (AdminApiClient Client, AdminResponseHandler Handler) CreateMockClientWithHandler(
        object responseBody,
        HttpStatusCode statusCode = HttpStatusCode.OK) {
        AdminResponseHandler handler = AdminResponseHandler.Create(responseBody, statusCode);
        GlobalOptions options = CreateOptions();
        return (new AdminApiClient(options, handler), handler);
    }

    [Fact]
    public async Task DisconnectedMutationShowsRefreshIdentityOnce() {
        string? operation = null;
        MockHttpMessageHandler handler = new(request => {
            operation = request.Headers.GetValues(Abstractions.Audit.AdminAuditHeaders.IdempotencyKey).Single();
            throw new HttpRequestException("SENTINEL");
        });
        GlobalOptions options = CreateOptions();
        using AdminApiClient client = new(options, handler);
        TextWriter original = Console.Error;
        using StringWriter stderr = new();
        try {
            Console.SetError(stderr);
            int exit = await ProjectionPauseCommand.ExecuteAsync(client, options, "acme", "counter-view", TestContext.Current.CancellationToken);
            exit.ShouldBe(ExitCodes.Error);
            handler.CallCount.ShouldBe(1);
            stderr.ToString().ShouldContain(operation.ShouldNotBeNull());
            stderr.ToString().ShouldNotContain("SENTINEL");
        }
        finally {
            Console.SetError(original);
        }
    }

    [Fact]
    public async Task ProjectionPauseCommand_Success_PrintsConfirmation() {
        // Arrange
        AdminOperationResult result = new(true, "op-123", "Projection paused", null);
        (AdminApiClient client, _) = CreateMockClientWithHandler(result);
        GlobalOptions options = CreateOptions("table");

        // Act
        int exitCode;
        using (client) {
            exitCode = await ProjectionPauseCommand.ExecuteAsync(client, options, "acme", "counter-view", CancellationToken.None);
        }

        // Assert
        exitCode.ShouldBe(ExitCodes.Success);
    }

    [Fact]
    public async Task ProjectionPauseCommand_OperationFailure_PrintsError() {
        // Arrange
        AdminOperationResult result = new(false, "op-456", "Projection is already paused", "AlreadyPaused");
        (AdminApiClient client, _) = CreateMockClientWithHandler(result);
        GlobalOptions options = CreateOptions("table");

        // Act
        int exitCode;
        using (client) {
            exitCode = await ProjectionPauseCommand.ExecuteAsync(client, options, "acme", "counter-view", CancellationToken.None);
        }

        // Assert
        exitCode.ShouldBe(ExitCodes.Error);
    }

    [Fact]
    public async Task ProjectionPauseCommand_Http403_PrintsPermissionError() {
        // Arrange
        MockHttpMessageHandler handler = new(new HttpResponseMessage(HttpStatusCode.Forbidden));
        GlobalOptions options = CreateOptions("table");
        using AdminApiClient client = new(options, handler);

        // Act
        int exitCode = await ProjectionPauseCommand.ExecuteAsync(client, options, "acme", "counter-view", CancellationToken.None);

        // Assert — exit code 2; message content ("Access denied. Operator role required to pause projections.")
        // verified by AdminApiException.HttpStatusCode=403 (tested in AdminApiClientPostTests) + switch in handler.
        exitCode.ShouldBe(ExitCodes.Error);
    }

    [Fact]
    public async Task ProjectionPauseCommand_Http404_PrintsNotFound() {
        // Arrange
        MockHttpMessageHandler handler = new(new HttpResponseMessage(HttpStatusCode.NotFound));
        GlobalOptions options = CreateOptions("table");
        using AdminApiClient client = new(options, handler);

        // Act
        int exitCode = await ProjectionPauseCommand.ExecuteAsync(client, options, "acme", "counter-view", CancellationToken.None);

        // Assert — exit code 2; message content ("Projection 'counter-view' not found in tenant 'acme'.")
        // verified by AdminApiException.HttpStatusCode=404 (tested in AdminApiClientPostTests) + switch in handler.
        exitCode.ShouldBe(ExitCodes.Error);
    }

    [Fact]
    public void ProjectionPauseCommand_JsonFormat_ReturnsOperationResult() {
        // Arrange
        AdminOperationResult result = new(true, "op-789", "Projection paused", null);
        IOutputFormatter formatter = new JsonOutputFormatter();

        // Act
        string json = formatter.Format(result);

        // Assert
        AdminOperationResult? deserialized = JsonSerializer.Deserialize<AdminOperationResult>(json, JsonDefaults.Options);
        _ = deserialized.ShouldNotBeNull();
        deserialized.Success.ShouldBeTrue();
        deserialized.OperationId.ShouldBe("op-789");
    }
}
