using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;

using Hexalith.EventStore.Contracts.Commands;
using Hexalith.EventStore.IntegrationTests.Helpers;
using Hexalith.EventStore.Server.Commands;

using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

using NSubstitute;

using Shouldly;

using CommandStatusResponse = Hexalith.EventStore.Models.CommandStatusResponse;

namespace Hexalith.EventStore.IntegrationTests.EventStore;

public class CommandStatusIntegrationTests(JwtAuthenticatedWebApplicationFactory factory)
    : IClassFixture<JwtAuthenticatedWebApplicationFactory> {

    [Fact]
    public async Task GetStatus_ExpiredMessageId_Returns404Async() {
        // Arrange - write status with very short TTL
        string tenantId = "ttl-tenant";
        HttpClient client = CreateAuthenticatedClient(tenantId);
        const string messageId = "expired-message";

        // Set TTL to -1 so the entry is immediately expired (expiry in the past)
        factory.StatusStore.TtlSeconds = -1;
        var record = new CommandStatusRecord(CommandStatus.Received, DateTimeOffset.UtcNow.AddHours(-1),
            "agg-expired", null, null, null, null, MessageId: messageId);
        await factory.StatusStore.WriteStatusAsync(tenantId, messageId, record, CancellationToken.None);
        factory.StatusStore.TtlSeconds = CommandStatusConstants.DefaultTtlSeconds; // Reset

        // Act
        HttpResponseMessage response = await GetStatusAsync(client, messageId, tenantId);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task GetStatus_NoAuthentication_Returns401WithoutReadAsync() {
        ICommandStatusStore store = Substitute.For<ICommandStatusStore>();
        using var host = factory.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
            services.Replace(ServiceDescriptor.Singleton(store))));
        using HttpClient client = host.CreateClient();

        using HttpResponseMessage response = await GetStatusAsync(client, "unauthenticated-message", "test-tenant");

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        store.ReceivedCalls().ShouldBeEmpty();
    }

    [Fact]
    public async Task GetStatus_NonExistentMessageId_Returns404ProblemDetailsAsync() {
        // Arrange
        HttpClient client = CreateAuthenticatedClient("test-tenant");
        string nonExistentId = Guid.NewGuid().ToString();

        // Act
        HttpResponseMessage response = await GetStatusAsync(client, nonExistentId, "test-tenant");

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        response.Content.Headers.ContentType!.MediaType!.ShouldContain("problem+json");

        JsonElement problemDetails = await response.Content.ReadFromJsonAsync<JsonElement>();
        problemDetails.GetProperty("status").GetInt32().ShouldBe(404);
        problemDetails.GetProperty("detail").GetString()!.ShouldContain(nonExistentId);
    }

    [Fact]
    public async Task GetStatus_NoTenantClaims_Returns403Async() {
        // Arrange - JWT with NO tenant claims
        string token = TestJwtTokenGenerator.GenerateToken(subject: "no-tenant-user");
        HttpClient client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

        string correlationId = Guid.NewGuid().ToString();

        // Act
        HttpResponseMessage response = await GetStatusAsync(client, correlationId, "test-tenant");

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        response.Content.Headers.ContentType!.MediaType!.ShouldContain("problem+json");

        JsonElement problemDetails = await response.Content.ReadFromJsonAsync<JsonElement>();
        problemDetails.GetProperty("detail").GetString()!.ShouldContain("An authorized explicit scope is required.");
    }

    [Fact]
    public async Task GetStatus_ResponseIncludesCorrelationIdInProblemDetailsAsync() {
        // Arrange
        HttpClient client = CreateAuthenticatedClient("test-tenant");
        string correlationId = Guid.NewGuid().ToString();

        // Act
        HttpResponseMessage response = await GetStatusAsync(client, correlationId, "test-tenant");

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        JsonElement problemDetails = await response.Content.ReadFromJsonAsync<JsonElement>();
        problemDetails.TryGetProperty("correlationId", out JsonElement corrIdProp).ShouldBeTrue();
        corrIdProp.GetString().ShouldNotBeNullOrEmpty();
    }

    [Fact]
    public async Task GetStatus_ValidTenant_Returns200Async() {
        // Arrange
        string tenantId = "valid-tenant-200";
        HttpClient client = CreateAuthenticatedClient(tenantId);

        // Pre-seed status via the store
        const string messageId = "seeded-message";
        await factory.StatusStore.WriteStatusAsync(
            tenantId,
            messageId,
            new CommandStatusRecord(CommandStatus.Completed, DateTimeOffset.UtcNow,
                "agg-ok", 3, null, null, null, MessageId: messageId),
            CancellationToken.None);

        // Act
        HttpResponseMessage response = await GetStatusAsync(client, messageId, tenantId);

        // Assert
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        CommandStatusResponse? status = await response.Content.ReadFromJsonAsync<CommandStatusResponse>();
        _ = status.ShouldNotBeNull();
        status.Status.ShouldBe("Completed");
        status.EventCount.ShouldBe(3);
    }

    [Fact]
    public async Task GetStatus_WrongTenant_Returns404ProblemDetailsAsync() {
        // Arrange - submit command as tenant-a
        HttpClient tenantAClient = CreateAuthenticatedClient("tenant-a");
        var request = new {
            messageId = Guid.NewGuid().ToString(),
            tenant = "tenant-a",
            domain = "test-domain",
            aggregateId = "agg-sec3",
            commandType = "CreateOrder",
            payload = new { amount = 100 },
        };

        HttpResponseMessage submitResponse = await tenantAClient.PostAsJsonAsync("/api/v1/commands", request);
        submitResponse.StatusCode.ShouldBe(HttpStatusCode.Accepted);
        SubmitCommandResponse? submitResult = await submitResponse.Content.ReadFromJsonAsync<SubmitCommandResponse>();
        _ = submitResult.ShouldNotBeNull();

        // Act - query status as tenant-b (SEC-3: should return 404, not 403)
        HttpClient tenantBClient = CreateAuthenticatedClient("tenant-b");
        string statusKey = submitResult.MessageId.ShouldNotBeNull();
        HttpResponseMessage statusResponse = await GetStatusAsync(tenantBClient, statusKey, "tenant-b");

        // Assert
        statusResponse.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task PostCommands_StatusLocationHeader_MatchesGetEndpointAsync() {
        // Arrange
        HttpClient client = CreateAuthenticatedClient("test-tenant");
        var request = new {
            messageId = Guid.NewGuid().ToString(),
            tenant = "test-tenant",
            domain = "test-domain",
            aggregateId = "agg-location",
            commandType = "CreateOrder",
            payload = new { amount = 100 },
        };

        // Act
        HttpResponseMessage submitResponse = await client.PostAsJsonAsync("/api/v1/commands", request);
        submitResponse.StatusCode.ShouldBe(HttpStatusCode.Accepted);

        SubmitCommandResponse? submitResult = await submitResponse.Content.ReadFromJsonAsync<SubmitCommandResponse>();
        _ = submitResult.ShouldNotBeNull();

        // Get the Location header
        string? locationHeader = submitResponse.Headers.Location?.ToString();
        _ = locationHeader.ShouldNotBeNull();
        string statusKey = submitResult.MessageId.ShouldNotBeNull();
        locationHeader.ShouldContain($"/api/v1/commands/status/{statusKey}");

        // Act - verify the Location URL is accessible
        HttpResponseMessage statusResponse = await JwtAuthenticatedWebApplicationFactory.SendForTenantAsync(
            client, HttpMethod.Get, locationHeader, "test-tenant");

        // Assert - the endpoint works
        statusResponse.StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task PostCommands_StatusWriteIncludesAggregateIdAsync() {
        // Arrange
        HttpClient client = CreateAuthenticatedClient("test-tenant");
        var request = new {
            messageId = Guid.NewGuid().ToString(),
            tenant = "test-tenant",
            domain = "test-domain",
            aggregateId = "specific-agg-id",
            commandType = "CreateOrder",
            payload = new { amount = 100 },
        };

        // Act
        HttpResponseMessage submitResponse = await client.PostAsJsonAsync("/api/v1/commands", request);
        submitResponse.StatusCode.ShouldBe(HttpStatusCode.Accepted);
        SubmitCommandResponse? submitResult = await submitResponse.Content.ReadFromJsonAsync<SubmitCommandResponse>();
        string statusKey = submitResult!.MessageId.ShouldNotBeNull();

        HttpResponseMessage statusResponse = await GetStatusAsync(client, statusKey, "test-tenant");

        // Assert
        statusResponse.StatusCode.ShouldBe(HttpStatusCode.OK);
        CommandStatusResponse? status = await statusResponse.Content.ReadFromJsonAsync<CommandStatusResponse>();
        status!.AggregateId.ShouldBe("specific-agg-id");
    }

    [Fact]
    public async Task PostCommands_ThenGetStatus_UsesMessageIdAndNotIndexedCorrelationIdAsync() {
        const string tenant = "test-tenant";
        const string messageId = "submitted-status-message";
        const string correlationId = "submitted-status-correlation";
        using HttpClient client = CreateAuthenticatedClient(tenant);

        var request = new {
            messageId,
            correlationId,
            tenant,
            domain = "test-domain",
            aggregateId = "agg-status-1",
            commandType = "CreateOrder",
            payload = new { amount = 100 },
        };

        using HttpResponseMessage submitResponse = await client.PostAsJsonAsync("/api/v1/commands", request);
        submitResponse.StatusCode.ShouldBe(HttpStatusCode.Accepted);
        SubmitCommandResponse? submitResult = await submitResponse.Content.ReadFromJsonAsync<SubmitCommandResponse>();
        _ = submitResult.ShouldNotBeNull();
        submitResult.MessageId.ShouldBe(messageId);
        submitResult.CorrelationId.ShouldBe(correlationId);

        CommandStatusRecord storedRecord = (await factory.StatusStore.ReadStatusAsync(tenant, messageId)).ShouldNotBeNull();
        storedRecord.Status.ShouldBe(CommandStatus.Received);
        storedRecord.MessageId.ShouldBe(messageId);
        storedRecord.CorrelationId.ShouldBe(correlationId);
        storedRecord.AggregateId.ShouldBe(request.aggregateId);
        CommandCorrelationResolution resolution = await factory.CorrelationIndex.ResolveAsync(tenant, correlationId);
        resolution.Outcome.ShouldBe(CommandCorrelationResolutionOutcome.Resolved);
        resolution.MessageId.ShouldBe(messageId);

        using HttpResponseMessage correlationResponse = await GetStatusAsync(client, correlationId, tenant);
        correlationResponse.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        JsonElement problem = await correlationResponse.Content.ReadFromJsonAsync<JsonElement>();
        problem.GetProperty("type").GetString().ShouldBe("https://hexalith.io/problems/command-status-not-found");
        problem.GetProperty("detail").GetString()
            .ShouldBe($"No command status found for message ID '{correlationId}' in the selected scope.");

        using HttpResponseMessage statusResponse = await GetStatusAsync(client, messageId, tenant);
        statusResponse.StatusCode.ShouldBe(HttpStatusCode.OK);
        CommandStatusResponse? status = await statusResponse.Content.ReadFromJsonAsync<CommandStatusResponse>();
        _ = status.ShouldNotBeNull();
        status.Status.ShouldBe("Received");
        status.StatusCode.ShouldBe(0);
        status.AggregateId.ShouldBe(request.aggregateId);
        status.TenantId.ShouldBe(tenant);
        status.MessageId.ShouldBe(messageId);
        status.CorrelationId.ShouldBe(correlationId);
        statusResponse.Headers.RetryAfter?.Delta.ShouldBe(TimeSpan.FromSeconds(1));
    }

    private static Task<HttpResponseMessage> GetStatusAsync(HttpClient client, string messageId, string tenant)
        => JwtAuthenticatedWebApplicationFactory.SendForTenantAsync(
            client, HttpMethod.Get, $"/api/v1/commands/status/{messageId}", tenant);

    private HttpClient CreateAuthenticatedClient(string tenantId) {
        HttpClient client = factory.CreateClient();
        string token = TestJwtTokenGenerator.GenerateToken(tenants: [tenantId], domains: ["test-domain"]);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return client;
    }
}
