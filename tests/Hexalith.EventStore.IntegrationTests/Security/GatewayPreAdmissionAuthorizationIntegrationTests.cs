extern alias eventstore;

using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text.Json;

using Hexalith.EventStore.Contracts.Commands;
using Hexalith.EventStore.IntegrationTests.Helpers;
using Hexalith.EventStore.Server.Actors;
using Hexalith.EventStore.Server.Commands;
using Hexalith.EventStore.Server.DomainServices;
using Hexalith.EventStore.Server.Pipeline.Commands;
using Hexalith.EventStore.Testing.Fakes;

using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

using NSubstitute;

using Shouldly;

namespace Hexalith.EventStore.IntegrationTests.Security;

/// <summary>
/// Proves direct Gateway HTTP ingress (<c>POST /api/v1/commands</c> and <c>POST /api/v1/commands/submit</c>)
/// enforces current Folders authorization before durable idempotency admission or disclosure of replay,
/// conflict, or expiry, and returns metadata-only safe denials when denied or unavailable.
/// </summary>
public sealed class GatewayPreAdmissionAuthorizationIntegrationTests
{
    private static readonly string SigningKey = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));

    [Theory]
    [InlineData("/api/v1/commands", 401, "authentication_failure", IdempotencyAdmissionDecision.Execute)]
    [InlineData("/api/v1/commands", 403, "authorization_denied", IdempotencyAdmissionDecision.Replay)]
    [InlineData("/api/v1/commands/submit", 403, "authorization_denied", IdempotencyAdmissionDecision.Conflict)]
    [InlineData("/api/v1/commands", 404, "not_found_to_caller", IdempotencyAdmissionDecision.Expired)]
    [InlineData("/api/v1/commands/submit", 503, "read_model_unavailable", IdempotencyAdmissionDecision.Pending)]
    public async Task DirectGatewayIngress_DeniedPreAdmissionReturnsMetadataOnlySafeDenialWithoutAdmittingOrDisclosing(
        string route,
        int expectedStatus,
        string expectedCode,
        IdempotencyAdmissionDecision wouldBeDecision)
    {
        IIdempotencyAdmissionCoordinator coordinator = Substitute.For<IIdempotencyAdmissionCoordinator>();
        _ = coordinator.AdmitAsync(Arg.Any<SubmitCommand>(), Arg.Any<CancellationToken>())
            .Returns(new IdempotencyAdmissionSession(
                "tenant-a:v1:digest",
                1,
                wouldBeDecision,
                wouldBeDecision == IdempotencyAdmissionDecision.Replay
                    ? new CommandProcessingResult(true, ResultPayload: "{\"leaked\":\"never\"}")
                    : null,
                ExecutionMessageId: "01J00000000000000000000010",
                ExecutionCorrelationId: "corr-prior"));

        SubmitCommand? observedCommand = null;
        ICommandPreAdmissionAuthorizer authorizer = Substitute.For<ICommandPreAdmissionAuthorizer>();
        _ = authorizer.AuthorizeAsync(Arg.Any<SubmitCommand>(), Arg.Any<CancellationToken>())
            .Returns(callInfo =>
            {
                observedCommand = callInfo.Arg<SubmitCommand>();
                return Task.FromException(new DomainServiceSafeDenialException(expectedStatus));
            });

        using var factory = new PreAdmissionGatewayFactory(coordinator, authorizer);
        var fakeActor = new FakeAggregateActor();
        factory.Router.FakeActor = fakeActor;
        using HttpClient client = CreateAuthenticatedFoldersClient(factory, tenant: "tenant-a", subject: "user-revoked");

        object body = CreateFoldersCommandBody(tenant: "tenant-a", idempotencyKey: "secret-key-must-never-leak");
        HttpResponseMessage response = await client.PostAsJsonAsync(route, body, TestContext.Current.CancellationToken);

        ((int)response.StatusCode).ShouldBe(expectedStatus);
        response.Content.Headers.ContentType?.MediaType.ShouldBe("application/problem+json");
        string rawBody = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        rawBody.ShouldNotContain("secret-key-must-never-leak");
        rawBody.ShouldNotContain("tenant-a");
        rawBody.ShouldNotContain("folder-001");
        rawBody.ShouldNotContain("leaked");
        rawBody.ShouldNotContain("idempotency_conflict");
        rawBody.ShouldNotContain("idempotency_key_expired");

        using JsonDocument json = JsonDocument.Parse(rawBody);
        json.RootElement.GetProperty("code").GetString().ShouldBe(expectedCode);
        json.RootElement.GetProperty("category").GetString().ShouldBe(expectedCode);
        json.RootElement.GetProperty("details").GetProperty("visibility").GetString().ShouldBe("metadata_only");

        observedCommand.ShouldNotBeNull();
        observedCommand.Domain.ShouldBe("folders");
        observedCommand.HumanAuthority.ShouldNotBeNull();
        observedCommand.HumanAuthority.Tenant.ShouldBe("tenant-a");
        observedCommand.HumanAuthority.Subject.ShouldBe("user-revoked");
        observedCommand.HumanAuthority.Permissions.ShouldContain("CreateFolderCommand");

        await coordinator.DidNotReceiveWithAnyArgs().AdmitAsync(default!, default);
        fakeActor.ReceivedCommands.ShouldBeEmpty();
    }

    [Fact]
    public async Task DirectGatewayIngress_AllowedPreAdmissionReachesIdempotencyReplayAndReturnsResult()
    {
        IIdempotencyAdmissionCoordinator coordinator = Substitute.For<IIdempotencyAdmissionCoordinator>();
        _ = coordinator.AdmitAsync(Arg.Any<SubmitCommand>(), Arg.Any<CancellationToken>())
            .Returns(new IdempotencyAdmissionSession(
                "tenant-a:v1:digest",
                2,
                IdempotencyAdmissionDecision.Replay,
                new CommandProcessingResult(true, ResultPayload: "{\"folderId\":\"folder-001\"}"),
                ExecutionMessageId: "01J00000000000000000000011",
                ExecutionCorrelationId: "corr-original"));

        ICommandPreAdmissionAuthorizer authorizer = Substitute.For<ICommandPreAdmissionAuthorizer>();
        _ = authorizer.AuthorizeAsync(Arg.Any<SubmitCommand>(), Arg.Any<CancellationToken>())
            .Returns(Task.CompletedTask);

        using var factory = new PreAdmissionGatewayFactory(coordinator, authorizer);
        using HttpClient client = CreateAuthenticatedFoldersClient(factory, tenant: "tenant-a", subject: "user-allowed");

        HttpResponseMessage response = await client.PostAsJsonAsync(
            "/api/v1/commands",
            CreateFoldersCommandBody(tenant: "tenant-a", idempotencyKey: "live-key-1"),
            TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.Accepted);
        string rawBody = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        rawBody.ShouldContain("folder-001");
        await authorizer.Received(1).AuthorizeAsync(Arg.Any<SubmitCommand>(), Arg.Any<CancellationToken>());
        await coordinator.Received(1).AdmitAsync(Arg.Any<SubmitCommand>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task DirectGatewayIngress_AllowedPreAdmissionReachesExpiredKeyDecision()
    {
        IIdempotencyAdmissionCoordinator coordinator = Substitute.For<IIdempotencyAdmissionCoordinator>();
        _ = coordinator.AdmitAsync(Arg.Any<SubmitCommand>(), Arg.Any<CancellationToken>())
            .Returns(new IdempotencyAdmissionSession(
                "tenant-a:v1:digest",
                3,
                IdempotencyAdmissionDecision.Expired,
                ExecutionMessageId: "01J00000000000000000000012",
                ExecutionCorrelationId: "corr-original"));

        ICommandPreAdmissionAuthorizer authorizer = Substitute.For<ICommandPreAdmissionAuthorizer>();
        _ = authorizer.AuthorizeAsync(Arg.Any<SubmitCommand>(), Arg.Any<CancellationToken>())
            .Returns(Task.CompletedTask);

        using var factory = new PreAdmissionGatewayFactory(coordinator, authorizer);
        using HttpClient client = CreateAuthenticatedFoldersClient(factory, tenant: "tenant-a", subject: "user-allowed");

        HttpResponseMessage response = await client.PostAsJsonAsync(
            "/api/v1/commands",
            CreateFoldersCommandBody(tenant: "tenant-a", idempotencyKey: "expired-key-1"),
            TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        string rawBody = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        rawBody.ShouldContain("idempotency_key_expired");
        await authorizer.Received(1).AuthorizeAsync(Arg.Any<SubmitCommand>(), Arg.Any<CancellationToken>());
        await coordinator.Received(1).AdmitAsync(Arg.Any<SubmitCommand>(), Arg.Any<CancellationToken>());
    }

    private static HttpClient CreateAuthenticatedFoldersClient(
        PreAdmissionGatewayFactory factory,
        string tenant,
        string subject)
    {
        string token = TestJwtTokenGenerator.GenerateToken(
            subject: subject,
            tenants: [tenant],
            domains: ["folders"],
            permissions: ["CreateFolderCommand"]);
        HttpClient client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return client;
    }

    private static object CreateFoldersCommandBody(string tenant, string idempotencyKey)
        => new
        {
            messageId = "01J00000000000000000000099",
            tenant,
            domain = "folders",
            aggregateId = "folder-001",
            commandType = "CreateFolderCommand",
            idempotencyKey,
            payload = new { folderId = "folder-001", name = "docs" },
        };

    private sealed class PreAdmissionGatewayFactory(
        IIdempotencyAdmissionCoordinator coordinator,
        ICommandPreAdmissionAuthorizer authorizer) : JwtAuthenticatedWebApplicationFactory
    {
        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            base.ConfigureWebHost(builder);
            _ = builder.ConfigureAppConfiguration((_, config) => config.AddInMemoryCollection(
                new Dictionary<string, string?>
                {
                    ["Authentication:HumanAuthorityReceipt:SigningKey"] = SigningKey,
                }));
            _ = builder.ConfigureServices(services =>
            {
                _ = services.Replace(ServiceDescriptor.Singleton(coordinator));
                _ = services.Replace(ServiceDescriptor.Singleton(authorizer));
            });
        }
    }
}
