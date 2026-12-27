using System.Net;

using Hexalith.EventStore.Admin.Abstractions.Models.Tenants;
using Hexalith.EventStore.Admin.UI.Services.Exceptions;
using Hexalith.EventStore.Testing.Http;

using Microsoft.Extensions.Logging.Abstractions;

using NSubstitute;

namespace Hexalith.EventStore.Admin.UI.Tests.Services;

public class AdminTenantApiClientTests {
    private static AdminTenantApiClient CreateClient(HttpClient httpClient) {
        IHttpClientFactory factory = Substitute.For<IHttpClientFactory>();
        _ = factory.CreateClient("AdminApi").Returns(httpClient);
        return new AdminTenantApiClient(factory, NullLogger<AdminTenantApiClient>.Instance);
    }

    /// <summary>Rejects invalid identifiers without opening an HTTP client.</summary>
    [Theory]
    [InlineData("system", "tenant-id-reserved")]
    [InlineData("SYSTEM", "tenant-id-reserved")]
    [InlineData(" system", "invalid-request")]
    public async Task ProvisioningStopsBeforeTransport(string id, string code)
    {
        var factory = Substitute.For<IHttpClientFactory>();
        var client = new AdminTenantApiClient(factory, NullLogger<AdminTenantApiClient>.Instance);
        var failure = await client.CreateTenantAsync(new(id, "Example", null));
        failure.ShouldNotBeNull().ErrorCode.ShouldBe(code);
        factory.ReceivedCalls().ShouldBeEmpty();
    }

    /// <summary>Canonicalizes valid mixed-case tenant identifiers before sending the HTTP request.</summary>
    [Fact]
    public async Task CreateTenantAsync_CanonicalizesMixedCaseTenantIdBeforeSending()
    {
        string? capturedBody = null;
        using var handler = new MockHttpMessageHandler(async (request, ct) =>
        {
            request.Method.ShouldBe(HttpMethod.Post);
            request.RequestUri!.AbsolutePath.ShouldBe("/api/v1/admin/tenants");
            capturedBody = await request.Content!.ReadAsStringAsync(ct).ConfigureAwait(false);
            return new HttpResponseMessage(HttpStatusCode.Accepted)
            {
                Content = new StringContent(
                    """{"success":true,"operationId":"op-1","message":"Accepted."}""",
                    System.Text.Encoding.UTF8,
                    "application/json"),
            };
        });
        using var httpClient = new HttpClient(handler) { BaseAddress = new Uri("https://admin.local/") };
        AdminTenantApiClient client = CreateClient(httpClient);

        AdminOperationResult? result = await client.CreateTenantAsync(new("System-1", "Example", null));

        result.ShouldNotBeNull().Success.ShouldBeFalse();
        result.State.ShouldBe("accepted");
        capturedBody.ShouldNotBeNull().ShouldContain("\"tenantId\":\"system-1\"");
    }

    // === ListTenantsAsync ===

    [Fact]
    public async Task ListTenantsAsync_ReturnsTenants_WhenApiResponds() {
        string json = """[{"tenantId":"t1","name":"Tenant 1","status":0}]""";
        using HttpClient httpClient = MockHttpMessageHandler.CreateJsonClient(HttpStatusCode.OK, json);

        AdminTenantApiClient client = CreateClient(httpClient);

        IReadOnlyList<TenantSummary> result = await client.ListTenantsAsync();

        result.Count.ShouldBe(1);
        result[0].TenantId.ShouldBe("t1");
        result[0].Name.ShouldBe("Tenant 1");
    }

    [Fact]
    public async Task ListTenantsAsync_ThrowsServiceUnavailable_WhenApiReturnsError() {
        using HttpClient httpClient = MockHttpMessageHandler.CreateJsonClient(HttpStatusCode.InternalServerError, "{}");

        AdminTenantApiClient client = CreateClient(httpClient);

        _ = await Should.ThrowAsync<ServiceUnavailableException>(
            () => client.ListTenantsAsync());
    }

    [Fact]
    public async Task ListTenantsAsync_ThrowsUnauthorized_When401() {
        using HttpClient httpClient = MockHttpMessageHandler.CreateStatusClient(HttpStatusCode.Unauthorized);

        AdminTenantApiClient client = CreateClient(httpClient);

        _ = await Should.ThrowAsync<UnauthorizedAccessException>(
            () => client.ListTenantsAsync());
    }

    // === GetTenantDetailAsync ===

    [Fact]
    public async Task GetTenantDetailAsync_ReturnsDetail_WhenApiResponds() {
        string json = """{"tenantId":"t1","name":"Tenant 1","description":null,"status":0,"createdAt":"2026-01-01T00:00:00Z"}""";
        using HttpClient httpClient = MockHttpMessageHandler.CreateJsonClient(HttpStatusCode.OK, json);

        AdminTenantApiClient client = CreateClient(httpClient);

        TenantDetail? result = await client.GetTenantDetailAsync("t1");

        _ = result.ShouldNotBeNull();
        result.TenantId.ShouldBe("t1");
        result.Name.ShouldBe("Tenant 1");
        result.Status.ShouldBe(TenantStatusType.Active);
    }

    [Fact]
    public async Task GetTenantDetailAsync_ThrowsServiceUnavailable_WhenApiReturnsError() {
        using HttpClient httpClient = MockHttpMessageHandler.CreateJsonClient(HttpStatusCode.InternalServerError, "{}");

        AdminTenantApiClient client = CreateClient(httpClient);

        _ = await Should.ThrowAsync<ServiceUnavailableException>(
            () => client.GetTenantDetailAsync("t1"));
    }

    [Fact]
    public async Task GetTenantDetailAsync_ReturnsNull_WhenNotFound() {
        using HttpClient httpClient = MockHttpMessageHandler.CreateStatusClient(HttpStatusCode.NotFound);

        AdminTenantApiClient client = CreateClient(httpClient);

        TenantDetail? result = await client.GetTenantDetailAsync("missing");

        result.ShouldBeNull();
    }

    [Fact]
    public async Task EnableTenantAsync_ThrowsServiceUnavailableWithProblemDetail_WhenGatewayTimeout() {
        string json = """
        {
          "status": 504,
          "title": "Operation Timed Out",
          "detail": "Enable request timed out. The operation may still be processing. Operation ID: 01JAXYZ1234567890ABCDEFGH.",
          "operationId": "01JAXYZ1234567890ABCDEFGH",
          "errorCode": "timeout"
        }
        """;
        using HttpClient httpClient = MockHttpMessageHandler.CreateJsonClient(HttpStatusCode.GatewayTimeout, json);

        AdminTenantApiClient client = CreateClient(httpClient);

        ServiceUnavailableException ex = await Should.ThrowAsync<ServiceUnavailableException>(
            () => client.EnableTenantAsync("manual-test-tenant-a"));

        ex.Message.ShouldContain("may still be processing");
        ex.Message.ShouldContain("01JAXYZ1234567890ABCDEFGH");
    }

    [Fact]
    public async Task EnableTenantAsync_IncludesProblemExtensions_WhenDetailOmitsOperationId() {
        string json = """
        {
          "status": 504,
          "title": "Operation Timed Out",
          "operationId": "01JAXYZ1234567890ABCDEFGH",
          "errorCode": "timeout"
        }
        """;
        using HttpClient httpClient = MockHttpMessageHandler.CreateJsonClient(HttpStatusCode.GatewayTimeout, json);

        AdminTenantApiClient client = CreateClient(httpClient);

        ServiceUnavailableException ex = await Should.ThrowAsync<ServiceUnavailableException>(
            () => client.EnableTenantAsync("manual-test-tenant-a"));

        ex.Message.ShouldContain("Operation Timed Out");
        ex.Message.ShouldContain("01JAXYZ1234567890ABCDEFGH");
        ex.Message.ShouldContain("timeout");
    }
}
