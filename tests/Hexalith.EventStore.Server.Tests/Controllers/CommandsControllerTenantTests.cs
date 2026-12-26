using Hexalith.EventStore.Tests.Shared;
using System.Security.Claims;
using System.Text.Json;

using Dapr.Actors;
using Dapr.Actors.Client;

using Hexalith.EventStore.Authorization;
using Hexalith.EventStore.Configuration;
using Hexalith.EventStore.Controllers;
using Hexalith.EventStore.ErrorHandling;
using Hexalith.EventStore.Middleware;
using Hexalith.EventStore.Models;
using Hexalith.EventStore.Pipeline;
using Hexalith.EventStore.Server.Actors.Authorization;
using Hexalith.EventStore.Server.Pipeline.Commands;
using Hexalith.EventStore.Validation;

using Hexalith.EventStore.Server.Pipeline;

using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

using NSubstitute;
using NSubstitute.ExceptionExtensions;

using Shouldly;

namespace Hexalith.EventStore.Server.Tests.Controllers;

/// <summary>
/// Delegation verification tests proving that CommandsController delegates tenant/auth
/// decisions to the MediatR pipeline (AuthorizationBehavior) after Story 17-3 refactoring.
/// Replaces the 7 characterization tests that tested inline tenant checks removed in 17-3.
/// </summary>
public class CommandsControllerTenantTests {
    /// <summary>Verifies that an additional tenant header is rejected before command dispatch.</summary>
    /// <param name="headerTenant">The additional header value alongside the body tenant.</param>
    /// <returns>A task representing the asynchronous test.</returns>
    [Theory]
    [InlineData("test-tenant")]
    [InlineData("other-tenant")]
    [InlineData("")]
    public async Task Submit_AdditionalTenantHeader_RejectsBeforeDispatch(string headerTenant)
    {
        (CommandsController controller, IRequestDispatcher mediator) = CreateControllerWithMediator(CreateAuthenticatedPrincipal("test-tenant"));
        controller.Request.Headers["X-Hexalith-Tenant"] = headerTenant;

        (await controller.Submit(CreateTestRequest(), CancellationToken.None)).ShouldBeOfType<BadRequestObjectResult>();

        mediator.ReceivedCalls().ShouldBeEmpty();
    }

    [Fact]
    public async Task Submit_GlobalAdministratorCommandCapturesAuthenticatedSubjectWithoutReceiptOrExtensionFallback()
    {
        (CommandsController controller, IRequestDispatcher mediator) = CreateControllerWithMediator(CreateAuthenticatedPrincipal("test-tenant"));
        await controller.Submit(CreateTestRequest(domain: "global-administrators", commandType: "set-global-administrator",
            extensions: new() { ["subject"] = "spoofed" }), TestContext.Current.CancellationToken);
        await mediator.Received(1).SendAsync(Arg.Is<SubmitCommand>(command => command.AuthenticatedSubject == "test-user"
            && command.HumanAuthority == null), Arg.Any<CancellationToken>());
    }

    private static SubmitCommandRequest CreateTestRequest(
        string tenant = "test-tenant",
        string domain = "test-domain",
        string commandType = "CreateOrder",
        string aggregateId = "agg-001",
        Dictionary<string, string>? extensions = null,
        string? idempotencyKey = null) =>
        new(
            MessageId: Guid.NewGuid().ToString(),
            Tenant: tenant,
            Domain: domain,
            AggregateId: aggregateId,
            CommandType: commandType,
            Payload: JsonSerializer.SerializeToElement(new { Value = 1 }),
            Extensions: extensions,
            IdempotencyKey: idempotencyKey);

    private static (CommandsController Controller, IRequestDispatcher Mediator) CreateControllerWithMediator(ClaimsPrincipal? principal = null) {
        IRequestDispatcher mediator = Substitute.For<IRequestDispatcher>();
        _ = mediator.SendAsync(Arg.Any<SubmitCommand>(), Arg.Any<CancellationToken>())
            .Returns(new SubmitCommandResult("test-correlation-id"));

        ExtensionMetadataSanitizer sanitizer = new(Options.Create(new ExtensionMetadataOptions()));
        ILogger<CommandsController> logger = Substitute.For<ILogger<CommandsController>>();

        var controller = new CommandsController(mediator, sanitizer, logger);

        var httpContext = new DefaultHttpContext();
        if (principal is not null) {
            httpContext.User = principal;
        }

        httpContext.Items[CorrelationIdMiddleware.HttpContextKey] = "test-correlation-id";

        controller.ControllerContext = new ControllerContext {
            HttpContext = httpContext,
        };

        return (controller, mediator);
    }

    private static ClaimsPrincipal CreateAuthenticatedPrincipal(params string[] tenants) {
        var claims = new List<Claim>();
        foreach (string t in tenants) {
            claims.Add(new Claim("eventstore:tenant", t));
        }

        claims.Add(new Claim("sub", "test-user"));
        claims.Add(new Claim(ClaimTypes.NameIdentifier, "test-user"));

        return new ClaimsPrincipal(new ClaimsIdentity(claims, "test"));
    }

    private static async Task<ClaimsPrincipal> CreateGlobalAdministratorPrincipalAsync(params string[] tenants) {
        var context = await HumanClaimsFixtures.ValidateShapeAsync(
            System.Text.Json.JsonSerializer.Serialize(new { sub = "global-admin-user", global_admin = true, tenants }));
        ClaimsPrincipal principal = context.Principal.ShouldNotBeNull();
        principal.Identities.Single().AddClaim(new Claim("sub", "global-admin-user"));
        return principal;
    }

    private static ClaimsPrincipal CreateAuthenticatedPrincipalWithoutTenants() =>
        new(new ClaimsIdentity(
        [
            new Claim("sub", "test-user"),
            new Claim(ClaimTypes.NameIdentifier, "test-user"),
        ],
        "test"));

    private static CommandsController CreateControllerWithRealAuthorizationPipeline(
        ClaimsPrincipal principal,
        ITenantValidator tenantValidator,
        IRbacValidator rbacValidator,
        out DefaultHttpContext httpContext) {
        var services = new ServiceCollection();
        var accessor = new HttpContextAccessor();

        _ = services.AddLogging();
        _ = services.AddSingleton<IHttpContextAccessor>(accessor);
        _ = services.AddSingleton(tenantValidator);
        _ = services.AddSingleton(rbacValidator);
        _ = services.AddSingleton<ITenantValidator>(tenantValidator);
        _ = services.AddSingleton<IRbacValidator>(rbacValidator);
        _ = services.AddTransient<IRequestHandler<SubmitCommand, SubmitCommandResult>, PipelineTestSubmitCommandHandler>();
        _ = services.AddEventStoreRequestPipeline(cfg => {
            _ = cfg.AddOpenBehavior(typeof(AuthorizationBehavior<,>));
        });

        ServiceProvider provider = services.BuildServiceProvider();
        IRequestDispatcher requestDispatcher = provider.GetRequiredService<IRequestDispatcher>();
        ExtensionMetadataSanitizer sanitizer = new(Options.Create(new ExtensionMetadataOptions()));
        var controller = new CommandsController(requestDispatcher, sanitizer, NullLogger<CommandsController>.Instance);

        httpContext = new DefaultHttpContext {
            RequestServices = provider,
            User = principal,
        };

        httpContext.Items[CorrelationIdMiddleware.HttpContextKey] = "test-correlation-id";
        httpContext.Request.Path = "/api/v1/commands";
        httpContext.Request.Scheme = "https";
        httpContext.Request.Host = new HostString("localhost");
        httpContext.Response.Body = new MemoryStream();

        accessor.HttpContext = httpContext;

        controller.ControllerContext = new ControllerContext {
            HttpContext = httpContext,
        };

        return controller;
    }

    private static ITenantValidator CreateUnavailableActorTenantValidator() {
        IActorProxyFactory factory = Substitute.For<IActorProxyFactory>();
        ITenantValidatorActor actor = Substitute.For<ITenantValidatorActor>();
        _ = actor.ValidateTenantAccessAsync(Arg.Any<TenantValidationRequest>())
            .Throws(new HttpRequestException("Connection refused"));

        _ = factory.CreateActorProxy<ITenantValidatorActor>(Arg.Any<ActorId>(), Arg.Any<string>())
            .Returns(actor);

        return new ActorTenantValidator(
            factory,
            Options.Create(new EventStoreAuthorizationOptions {
                TenantValidatorActorName = "TestTenantValidatorActor",
            }),
            NullLoggerFactory.Instance.CreateLogger<ActorTenantValidator>());
    }

    [Fact]
    public async Task Submit_ValidRequest_DelegatesToMediatR() {
        // Arrange — controller should delegate all auth to MediatR pipeline
        ClaimsPrincipal principal = CreateAuthenticatedPrincipal("test-tenant");
        (CommandsController controller, IRequestDispatcher mediator) = CreateControllerWithMediator(principal);
        SubmitCommandRequest request = CreateTestRequest();

        // Act
        _ = await controller.Submit(request, CancellationToken.None);

        // Assert — MediatR.Send was called exactly once
        _ = await mediator.Received(1).SendAsync(Arg.Any<SubmitCommand>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Submit_ValidRequest_SendsCorrectCommandToMediatR() {
        // Arrange
        ClaimsPrincipal principal = CreateAuthenticatedPrincipal("test-tenant");
        (CommandsController controller, IRequestDispatcher mediator) = CreateControllerWithMediator(principal);
        SubmitCommandRequest request = CreateTestRequest(tenant: "test-tenant", domain: "test-domain", commandType: "CreateOrder");

        // Act
        _ = await controller.Submit(request, CancellationToken.None);

        // Assert — verify command fields are passed through correctly
        _ = await mediator.Received(1).SendAsync(
            Arg.Is<SubmitCommand>(cmd =>
                cmd.Tenant == "test-tenant" &&
                cmd.Domain == "test-domain" &&
                cmd.CommandType == "CreateOrder" &&
                cmd.AggregateId == "agg-001"),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Submit_OpaqueIdempotencyKey_SendsExactValueToMediatR() {
        const string opaqueKey = "caller opaque/key:with spaces?yes";
        ClaimsPrincipal principal = CreateAuthenticatedPrincipal("test-tenant");
        (CommandsController controller, IRequestDispatcher mediator) = CreateControllerWithMediator(principal);
        SubmitCommandRequest request = CreateTestRequest(idempotencyKey: opaqueKey);

        _ = await controller.Submit(request, CancellationToken.None);

        _ = await mediator.Received(1).SendAsync(
            Arg.Is<SubmitCommand>(command => command.IdempotencyKey == opaqueKey),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Submit_NonGlobalAdministratorPrincipal_LeavesTrustedAdminFlagUnset() {
        // Arrange
        ClaimsPrincipal principal = CreateAuthenticatedPrincipal("test-tenant");
        (CommandsController controller, IRequestDispatcher mediator) = CreateControllerWithMediator(principal);
        SubmitCommand? capturedCommand = null;
        _ = mediator.SendAsync(Arg.Do<SubmitCommand>(cmd => capturedCommand = cmd), Arg.Any<CancellationToken>())
            .Returns(new SubmitCommandResult("test-correlation-id"));
        SubmitCommandRequest request = CreateTestRequest(
            extensions: new Dictionary<string, string> {
                ["requestId"] = "req-123",
            });

        // Act
        _ = await controller.Submit(request, CancellationToken.None);

        // Assert
        _ = await mediator.Received(1).SendAsync(Arg.Any<SubmitCommand>(), Arg.Any<CancellationToken>());
        _ = capturedCommand.ShouldNotBeNull();
        capturedCommand.IsGlobalAdmin.ShouldBeFalse();
        _ = capturedCommand.Extensions.ShouldNotBeNull();
        capturedCommand.Extensions["requestId"].ShouldBe("req-123");
    }

    [Fact]
    public async Task Submit_GlobalAdministratorPrincipal_SetsTrustedAdminFlag() {
        // Arrange
        ClaimsPrincipal principal = await CreateGlobalAdministratorPrincipalAsync("test-tenant");
        (CommandsController controller, IRequestDispatcher mediator) = CreateControllerWithMediator(principal);
        SubmitCommand? capturedCommand = null;
        _ = mediator.SendAsync(Arg.Do<SubmitCommand>(cmd => capturedCommand = cmd), Arg.Any<CancellationToken>())
            .Returns(new SubmitCommandResult("test-correlation-id"));
        SubmitCommandRequest request = CreateTestRequest(
            extensions: new Dictionary<string, string> {
                ["requestId"] = "req-456",
            });

        // Act
        _ = await controller.Submit(request, CancellationToken.None);

        // Assert
        _ = await mediator.Received(1).SendAsync(Arg.Any<SubmitCommand>(), Arg.Any<CancellationToken>());
        _ = capturedCommand.ShouldNotBeNull();
        capturedCommand.IsGlobalAdmin.ShouldBeTrue();
        _ = capturedCommand.Extensions.ShouldNotBeNull();
        capturedCommand.Extensions["requestId"].ShouldBe("req-456");
    }

    [Fact]
    public async Task Submit_NoTenantClaims_RefusesBeforeMediatR() {
        var principal = new ClaimsPrincipal(new ClaimsIdentity([new Claim("sub", "test-user")], "test"));
        (CommandsController controller, IRequestDispatcher mediator) = CreateControllerWithMediator(principal);
        SubmitCommandRequest request = CreateTestRequest();

        // Act
        IActionResult result = await controller.Submit(request, CancellationToken.None);

        _ = result.ShouldBeOfType<ForbidResult>();
        _ = await mediator.DidNotReceive().SendAsync(Arg.Any<SubmitCommand>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Submit_MissingSubClaim_ReturnsUnauthorizedAndDoesNotCallMediator() {
        // Arrange
        var principal = new ClaimsPrincipal(new ClaimsIdentity([new Claim("eventstore:tenant", "test-tenant")], "test"));
        (CommandsController controller, IRequestDispatcher mediator) = CreateControllerWithMediator(principal);
        SubmitCommandRequest request = CreateTestRequest();

        // Act
        IActionResult result = await controller.Submit(request, CancellationToken.None);

        // Assert
        _ = result.ShouldBeOfType<UnauthorizedResult>();
        _ = await mediator.DidNotReceive().SendAsync(Arg.Any<SubmitCommand>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Submit_NoTenantClaims_WithRealPipeline_RefusesBeforeBehavior() {
        ClaimsPrincipal principal = CreateAuthenticatedPrincipalWithoutTenants();
        CommandsController controller = CreateControllerWithRealAuthorizationPipeline(
            principal,
            new ClaimsTenantValidator(),
            new ClaimsRbacValidator(),
            out _);
        SubmitCommandRequest request = CreateTestRequest();

        IActionResult result = await controller.Submit(request, CancellationToken.None);
        _ = result.ShouldBeOfType<ForbidResult>();
    }

    [Fact]
    public async Task Submit_ActorTenantValidatorUnavailable_WithRealPipeline_HandlerReturns503WithRetryAfter() {
        // Arrange — prove the 503 path from controller -> MediatR pipeline -> AuthorizationBehavior -> actor-based validator -> exception handler
        ClaimsPrincipal principal = CreateAuthenticatedPrincipal("test-tenant");
        CommandsController controller = CreateControllerWithRealAuthorizationPipeline(
            principal,
            CreateUnavailableActorTenantValidator(),
            new ClaimsRbacValidator(),
            out DefaultHttpContext httpContext);
        SubmitCommandRequest request = CreateTestRequest();
        var handler = new AuthorizationServiceUnavailableHandler(NullLogger<AuthorizationServiceUnavailableHandler>.Instance);

        // Act
        AuthorizationServiceUnavailableException ex = await Should.ThrowAsync<AuthorizationServiceUnavailableException>(
            () => controller.Submit(request, CancellationToken.None));
        bool handled = await handler.TryHandleAsync(httpContext, ex, CancellationToken.None);

        // Assert
        handled.ShouldBeTrue();
        httpContext.Response.StatusCode.ShouldBe(StatusCodes.Status503ServiceUnavailable);
        httpContext.Response.Headers.RetryAfter.ToString().ShouldBe("30");
    }

    [Fact]
    public async Task Submit_MediatRThrowsCommandAuthorizationException_Propagates() {
        // Arrange — MediatR pipeline (behavior) throws auth exception
        IRequestDispatcher mediator = Substitute.For<IRequestDispatcher>();
        _ = mediator.SendAsync(Arg.Any<SubmitCommand>(), Arg.Any<CancellationToken>())
            .ThrowsAsync(new CommandAuthorizationException("test-tenant", "test-domain", "CreateOrder", "Tenant access denied."));

        ExtensionMetadataSanitizer sanitizer = new(Options.Create(new ExtensionMetadataOptions()));
        ILogger<CommandsController> logger = Substitute.For<ILogger<CommandsController>>();

        var controller = new CommandsController(mediator, sanitizer, logger);
        var httpContext = new DefaultHttpContext {
            User = CreateAuthenticatedPrincipal("test-tenant"),
        };
        httpContext.Items[CorrelationIdMiddleware.HttpContextKey] = "test-correlation-id";
        controller.ControllerContext = new ControllerContext { HttpContext = httpContext };

        SubmitCommandRequest request = CreateTestRequest();

        // Act & Assert — exception propagates (caught by AuthorizationExceptionHandler in real pipeline)
        _ = await Should.ThrowAsync<CommandAuthorizationException>(
            () => controller.Submit(request, CancellationToken.None));
    }

    [Fact]
    public async Task Submit_StoresRequestTenantIdInHttpContext() {
        // Arrange — verify RequestTenantId is set for rate limiter
        ClaimsPrincipal principal = CreateAuthenticatedPrincipal("my-tenant");
        (CommandsController controller, _) = CreateControllerWithMediator(principal);
        SubmitCommandRequest request = CreateTestRequest(tenant: "my-tenant");

        // Act
        _ = await controller.Submit(request, CancellationToken.None);

        // Assert
        controller.HttpContext.Items["RequestTenantId"].ShouldBe("my-tenant");
    }

    [Fact]
    public async Task Submit_AuthorizedTenantItem_NoLongerSetInHttpContext() {
        // Arrange — AuthorizedTenant was removed in 17-3 refactoring
        ClaimsPrincipal principal = CreateAuthenticatedPrincipal("test-tenant");
        (CommandsController controller, _) = CreateControllerWithMediator(principal);
        SubmitCommandRequest request = CreateTestRequest();

        // Act
        _ = await controller.Submit(request, CancellationToken.None);

        // Assert — AuthorizedTenant no longer set (moved to behavior layer)
        controller.HttpContext.Items.ShouldNotContainKey("AuthorizedTenant");
    }

    [Fact]
    public async Task Submit_SuccessfulRequest_Returns202Accepted() {
        // Arrange
        ClaimsPrincipal principal = CreateAuthenticatedPrincipal("test-tenant");
        (CommandsController controller, _) = CreateControllerWithMediator(principal);
        SubmitCommandRequest request = CreateTestRequest();

        // Act
        IActionResult result = await controller.Submit(request, CancellationToken.None);

        // Assert
        AcceptedResult accepted = result.ShouldBeOfType<AcceptedResult>();
        accepted.StatusCode.ShouldBe(StatusCodes.Status202Accepted);
    }

    private sealed class PipelineTestSubmitCommandHandler : IRequestHandler<SubmitCommand, SubmitCommandResult> {
        public Task<SubmitCommandResult> Handle(SubmitCommand request, CancellationToken cancellationToken) =>
            Task.FromResult(new SubmitCommandResult(request.CorrelationId));
    }
}
