
using System.Security.Claims;

using Hexalith.EventStore.Contracts.Commands;
using Hexalith.EventStore.Controllers;
using Hexalith.EventStore.Models;
using Hexalith.EventStore.Server.Commands;
using Hexalith.EventStore.ServiceDefaults.Authentication;
using Hexalith.EventStore.Testing.Fakes;

using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

using NSubstitute;

using Shouldly;

namespace Hexalith.EventStore.Server.Tests.Commands;

public class CommandStatusControllerTests {
    private readonly InMemoryCommandStatusStore _statusStore = new();
    private readonly CommandStatusController _controller;
    private const string StatusMessageId = "01ARZ3NDEKTSV4RRFFQ69G5FAV";

    public CommandStatusControllerTests() {
        _controller = new CommandStatusController(_statusStore, NullLogger<CommandStatusController>.Instance);
        SetupHttpContext("default-tenant");
    }

    [Fact]
    public void ControllerActivation_UsesTheConstructorWithoutTheIndex()
    {
        var compatibilityConstructor = typeof(CommandStatusController).GetConstructor(
            [typeof(ICommandStatusStore), typeof(ILogger<CommandStatusController>), typeof(ICommandCorrelationIndex)]);
        _ = compatibilityConstructor.ShouldNotBeNull();
        var indexParameter = compatibilityConstructor.GetParameters()[2];
        indexParameter.HasDefaultValue.ShouldBeTrue();
        indexParameter.DefaultValue.ShouldBeNull();

        var services = new ServiceCollection()
            .AddSingleton<ICommandStatusStore>(_statusStore)
            .AddSingleton<ILogger<CommandStatusController>>(NullLogger<CommandStatusController>.Instance)
            .AddSingleton<ICommandCorrelationIndex>(_ => throw new InvalidOperationException("Status activation requested the index."));
        using ServiceProvider provider = services.BuildServiceProvider();
        ObjectFactory factory = ActivatorUtilities.CreateFactory(typeof(CommandStatusController), Type.EmptyTypes);

        _ = factory(provider, []).ShouldBeOfType<CommandStatusController>();
    }

    [Fact]
    public async Task GetStatus_PreservesCommittedCommandProofThroughTheHttpResponse()
    {
        SetupHttpContext("tenant-a");
        await _statusStore.WriteStatusAsync("tenant-a", StatusMessageId,
            new CommandStatusRecord(CommandStatus.Completed, DateTimeOffset.UtcNow, "aggregate", 1, null, null, null, MessageId: StatusMessageId)
                { CommittedEventSequence = 8, Domain = "tenants" }, CancellationToken.None);
        CommandStatusResponse response = (await _controller.GetStatus(StatusMessageId, CancellationToken.None))
            .ShouldBeOfType<OkObjectResult>().Value.ShouldBeOfType<CommandStatusResponse>();
        response.CommittedEventSequence.ShouldBe(8);
        response.Domain.ShouldBe("tenants");
        response.AggregateId.ShouldBe("aggregate");
        response.TenantId.ShouldBe("tenant-a");
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    [InlineData(null)]
    public async Task GetStatus_PublishFailed_advertises_polling_only_for_armed_recovery(bool? retryable)
    {
        SetupHttpContext("tenant-a");
        var record = new CommandStatusRecord(CommandStatus.PublishFailed, DateTimeOffset.UtcNow,
            "aggregate", 2, null, "publication unavailable", null, MessageId: StatusMessageId) { Retryable = retryable };
        await _statusStore.WriteStatusAsync("tenant-a", StatusMessageId, record, CancellationToken.None);

        CommandStatusResponse response = (await _controller.GetStatus(StatusMessageId, CancellationToken.None))
            .ShouldBeOfType<OkObjectResult>().Value.ShouldBeOfType<CommandStatusResponse>();

        response.Status.ShouldBe("PublishFailed");
        response.Retryable.ShouldBe(retryable);
        _controller.Response.Headers.ContainsKey("Retry-After").ShouldBe(retryable == true);
        if (retryable == true) { _controller.Response.Headers["Retry-After"].ToString().ShouldBe("1"); }
        CommandStatus.PublishFailed.IsTerminal().ShouldBeTrue();
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    [InlineData(null)]
    public async Task GetWorkloadStatus_UsesTheSameRecordAwarePublicationPollingPolicy(bool? retryable)
    {
        SetupHttpContext("tenant-a");
        _controller.Request.Headers.Remove("X-Hexalith-Tenant");
        var identity = (ClaimsIdentity)_controller.User.Identity!;
        identity.AddClaims([
            new Claim(EventStoreWorkloadAuthenticationDefaults.WorkloadClaimType, "caller"),
            new Claim(EventStoreWorkloadAuthenticationDefaults.TenantBindingClaimType, "tenant-a"),
            new Claim(EventStoreWorkloadAuthenticationDefaults.DomainBindingClaimType, "tenants"),
        ]);
        var record = new CommandStatusRecord(CommandStatus.PublishFailed, DateTimeOffset.UtcNow,
            "aggregate", 2, null, "publication unavailable", null, StatusMessageId, StatusMessageId)
        {
            Domain = "tenants",
            Retryable = retryable,
        };
        await _statusStore.WriteStatusAsync("tenant-a", StatusMessageId, record, CancellationToken.None);

        CommandStatusResponse response = (await _controller.GetWorkloadStatus("tenant-a", StatusMessageId, CancellationToken.None))
            .ShouldBeOfType<OkObjectResult>().Value.ShouldBeOfType<CommandStatusResponse>();
        response.Status.ShouldBe("PublishFailed");
        response.Retryable.ShouldBe(retryable);
        _controller.Response.Headers.ContainsKey("Retry-After").ShouldBe(retryable == true);
    }

    [Fact]
    public async Task GetStatus_ExactMessage_ReadsOnlyTheSelectedTenantAndPreservesBothIdentities()
    {
        const string messageId = "01MESSAGEPRIMARY000000000001";
        const string correlationId = "01CORRELATIONTRACE0000000001";
        const string indexedMessageId = "same-scope-indexed-command";
        using var cancellationSource = new CancellationTokenSource();
        CancellationToken cancellationToken = cancellationSource.Token;
        ICommandStatusStore store = Substitute.For<ICommandStatusStore>();
        ICommandCorrelationIndex index = Substitute.For<ICommandCorrelationIndex>();
        _ = store.ReadStatusAsync("tenant-a", messageId, cancellationToken)
            .Returns(new CommandStatusRecord(CommandStatus.Received, DateTimeOffset.UtcNow,
                "selected-aggregate", null, null, null, null, messageId, correlationId));
        _ = store.ReadStatusAsync("tenant-b", messageId, cancellationToken)
            .Returns(new CommandStatusRecord(CommandStatus.Completed, DateTimeOffset.UtcNow,
                "other-aggregate", 1, null, null, null, messageId, "other-correlation"));
        _ = index.ResolveAsync("tenant-a", messageId, cancellationToken)
            .Returns(new CommandCorrelationResolution(CommandCorrelationResolutionOutcome.Resolved, indexedMessageId));
        _ = store.ReadStatusAsync("tenant-a", indexedMessageId, cancellationToken)
            .Returns(new CommandStatusRecord(CommandStatus.Completed, DateTimeOffset.UtcNow,
                "indexed-aggregate", 1, null, null, null, indexedMessageId, messageId));
        var controller = CreateController(store, index, "tenant-a", "tenant-b");

        CommandStatusResponse response = (await controller.GetStatus(messageId, cancellationToken))
            .ShouldBeOfType<OkObjectResult>().Value.ShouldBeOfType<CommandStatusResponse>();

        response.TenantId.ShouldBe("tenant-a");
        response.AggregateId.ShouldBe("selected-aggregate");
        response.Status.ShouldBe("Received");
        response.MessageId.ShouldBe(messageId);
        response.CorrelationId.ShouldBe(correlationId);
        controller.Response.Headers["Retry-After"].ToString().ShouldBe("1");
        _ = await store.Received(1).ReadStatusAsync("tenant-a", messageId, cancellationToken);
        store.ReceivedCalls().Count().ShouldBe(1);
        index.ReceivedCalls().ShouldBeEmpty();
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task GetStatus_WithLegacyConstructor_IgnoresUniqueAndAmbiguousCorrelationMappings(bool ambiguous)
    {
        const string messageId = "01MESSAGEPRIMARY000000000002";
        const string correlationId = "01CORRELATIONTRACE0000000002";
        ICommandStatusStore store = Substitute.For<ICommandStatusStore>();
        ICommandCorrelationIndex index = Substitute.For<ICommandCorrelationIndex>();
        _ = index.ResolveAsync("tenant-a", correlationId, Arg.Any<CancellationToken>())
            .Returns(ambiguous
                ? new CommandCorrelationResolution(CommandCorrelationResolutionOutcome.Ambiguous)
                : new CommandCorrelationResolution(CommandCorrelationResolutionOutcome.Resolved, messageId));
        _ = store.ReadStatusAsync("tenant-a", messageId, Arg.Any<CancellationToken>())
            .Returns(new CommandStatusRecord(CommandStatus.Completed, DateTimeOffset.UtcNow,
                "aggregate", 0, null, null, null, messageId, correlationId));
        var controller = CreateController(store, index, "tenant-a");

        IActionResult result = await controller.GetStatus(correlationId, CancellationToken.None);

        AssertStatusNotFound(result);
        _ = await store.Received(1).ReadStatusAsync("tenant-a", correlationId, CancellationToken.None);
        store.ReceivedCalls().Count().ShouldBe(1);
        index.ReceivedCalls().ShouldBeEmpty();
    }

    [Theory]
    [InlineData(null)]
    [InlineData("another-message")]
    [InlineData("message-a")]
    public async Task GetStatus_KeyWithoutExactRetainedMessageId_Returns404(string? retainedMessageId)
    {
        const string requestedId = "Message-a";
        ICommandStatusStore store = Substitute.For<ICommandStatusStore>();
        ICommandCorrelationIndex index = Substitute.For<ICommandCorrelationIndex>();
        _ = store.ReadStatusAsync("tenant-a", requestedId, Arg.Any<CancellationToken>())
            .Returns(new CommandStatusRecord(CommandStatus.Completed, DateTimeOffset.UtcNow,
                "aggregate", 1, null, null, null, retainedMessageId, requestedId));
        var controller = CreateController(store, index, "tenant-a");

        AssertStatusNotFound(await controller.GetStatus(requestedId, CancellationToken.None));
        _ = await store.Received(1).ReadStatusAsync("tenant-a", requestedId, CancellationToken.None);
        store.ReceivedCalls().Count().ShouldBe(1);
        index.ReceivedCalls().ShouldBeEmpty();
    }

    [Theory]
    [InlineData("platform:tenants", "tenants:read", "tenants", true)]
    [InlineData("platform:global-administrators", "global-administrators:read", "global-administrators", true)]
    [InlineData("platform:tenants", "tenants:read", "global-administrators", false)]
    [InlineData("platform:global-administrators", "global-administrators:read", "tenants", false)]
    [InlineData("platform:tenants", "tenants:read", null, false)]
    public async Task GetStatus_PlatformScope_OnlyReturnsItsDomain(
        string platformScope, string permission, string? domain, bool found)
    {
        const string messageId = "platform-message";
        ICommandStatusStore store = Substitute.For<ICommandStatusStore>();
        ICommandCorrelationIndex index = Substitute.For<ICommandCorrelationIndex>();
        _ = store.ReadStatusAsync("system", messageId, Arg.Any<CancellationToken>())
            .Returns(new CommandStatusRecord(CommandStatus.Completed, DateTimeOffset.UtcNow,
                "aggregate", 1, null, null, null, messageId, "platform-trace") { Domain = domain });
        var controller = CreateController(store, index);
        controller.Request.Headers["X-Hexalith-Scope"] = platformScope;
        ((ClaimsIdentity)controller.User.Identity!).AddClaim(new Claim("eventstore:permission", permission));

        IActionResult result = await controller.GetStatus(messageId, CancellationToken.None);

        if (found)
        {
            CommandStatusResponse response = result.ShouldBeOfType<OkObjectResult>()
                .Value.ShouldBeOfType<CommandStatusResponse>();
            response.MessageId.ShouldBe(messageId);
            response.CorrelationId.ShouldBe("platform-trace");
            response.Domain.ShouldBe(domain);
        }
        else
        {
            AssertStatusNotFound(result);
        }

        _ = await store.Received(1).ReadStatusAsync("system", messageId, CancellationToken.None);
        store.ReceivedCalls().Count().ShouldBe(1);
        index.ReceivedCalls().ShouldBeEmpty();
    }

    [Fact]
    public async Task GetStatus_DuplicateNormalizedClaimsRefuseBeforeStatusLookup()
    {
        ICommandStatusStore store = Substitute.For<ICommandStatusStore>();
        ICommandCorrelationIndex index = Substitute.For<ICommandCorrelationIndex>();
        store.ReadStatusAsync("tenant-a", StatusMessageId, Arg.Any<CancellationToken>())
            .Returns(new CommandStatusRecord(CommandStatus.Completed, DateTimeOffset.UtcNow,
                "aggregate", 1, null, null, null, StatusMessageId, "trace"));
        var controller = CreateController(store, index, "tenant-a", "tenant-a", "tenant-b");

        (await controller.GetStatus(StatusMessageId, CancellationToken.None))
            .ShouldBeOfType<ObjectResult>().StatusCode.ShouldBe(StatusCodes.Status403Forbidden);
        _ = await store.DidNotReceive().ReadStatusAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>());
        _ = await index.DidNotReceive().ResolveAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>());
        _ = await store.DidNotReceive().ReadStatusAsync("tenant-secret", Arg.Any<string>(), Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData(null, null)]
    [InlineData("ungranted-tenant", null)]
    [InlineData("tenant-a", "platform:tenants")]
    [InlineData(null, "platform:tenants")]
    public async Task GetStatus_InvalidOrUnauthorizedScope_Returns403WithoutRead(
        string? tenantHeader, string? platformHeader)
    {
        ICommandStatusStore store = Substitute.For<ICommandStatusStore>();
        ICommandCorrelationIndex index = Substitute.For<ICommandCorrelationIndex>();
        var controller = CreateController(store, index, "tenant-a");
        _ = controller.Request.Headers.Remove("X-Hexalith-Tenant");
        if (tenantHeader is not null)
        {
            controller.Request.Headers["X-Hexalith-Tenant"] = tenantHeader;
        }

        if (platformHeader is not null)
        {
            controller.Request.Headers["X-Hexalith-Scope"] = platformHeader;
        }

        ObjectResult result = (await controller.GetStatus("command-message", CancellationToken.None))
            .ShouldBeOfType<ObjectResult>();
        result.StatusCode.ShouldBe(StatusCodes.Status403Forbidden);
        result.Value.ShouldBeOfType<ProblemDetails>().Type.ShouldBe("https://hexalith.io/problems/forbidden");
        store.ReceivedCalls().ShouldBeEmpty();
        index.ReceivedCalls().ShouldBeEmpty();
    }

    [Theory]
    [InlineData("X-Hexalith-Tenant", "tenant-a", null)]
    [InlineData("X-Hexalith-Scope", "platform:tenants", null)]
    [InlineData(null, null, "tenant")]
    [InlineData(null, null, "tenantId")]
    public async Task GetStatus_RepeatedScopeHeaderOrQuerySelector_Returns403WithoutRead(
        string? repeatedHeader, string? headerValue, string? querySelector)
    {
        ICommandStatusStore store = Substitute.For<ICommandStatusStore>();
        ICommandCorrelationIndex index = Substitute.For<ICommandCorrelationIndex>();
        var controller = CreateController(store, index, "tenant-a");
        if (repeatedHeader is not null)
        {
            _ = controller.Request.Headers.Remove("X-Hexalith-Tenant");
            controller.Request.Headers[repeatedHeader] = new Microsoft.Extensions.Primitives.StringValues([headerValue!, headerValue!]);
            ((ClaimsIdentity)controller.User.Identity!).AddClaim(new Claim("eventstore:permission", "tenants:read"));
        }
        else
        {
            controller.Request.QueryString = new QueryString($"?{querySelector}=tenant-a");
        }

        ObjectResult result = (await controller.GetStatus(StatusMessageId, CancellationToken.None))
            .ShouldBeOfType<ObjectResult>();
        result.StatusCode.ShouldBe(StatusCodes.Status403Forbidden);
        store.ReceivedCalls().ShouldBeEmpty();
        index.ReceivedCalls().ShouldBeEmpty();
    }

    [Fact]
    public async Task GetStatus_NonExistentMessageId_Returns404ProblemDetails() {
        // Arrange
        const string messageId = StatusMessageId;
        SetupHttpContext("tenant-a");

        // Act
        IActionResult result = await _controller.GetStatus(messageId, CancellationToken.None);

        // Assert
        ObjectResult objResult = result.ShouldBeOfType<ObjectResult>();
        objResult.StatusCode.ShouldBe(404);
        ProblemDetails pd = objResult.Value.ShouldBeOfType<ProblemDetails>();
        pd.Detail!.ShouldContain(messageId);
        pd.Type.ShouldBe("https://hexalith.io/problems/command-status-not-found");
        pd.Title.ShouldBe("Not Found");
        pd.Extensions.ShouldContainKey("correlationId");
        _controller.HttpContext.Response.ContentType.ShouldBe("application/problem+json");
    }

    [Fact]
    public async Task GetStatus_TenantMismatch_Returns404ProblemDetails() {
        // Arrange - status belongs to tenant-a
        const string messageId = StatusMessageId;
        await _statusStore.WriteStatusAsync(
            "tenant-a", messageId,
            new CommandStatusRecord(CommandStatus.Received, DateTimeOffset.UtcNow, "agg-1", null, null, null, null, MessageId: messageId),
            CancellationToken.None);

        // Query as tenant-b (SEC-3: should return 404 not 403)
        SetupHttpContext("tenant-b");

        // Act
        IActionResult result = await _controller.GetStatus(messageId, CancellationToken.None);

        // Assert
        ObjectResult objResult = result.ShouldBeOfType<ObjectResult>();
        objResult.StatusCode.ShouldBe(404);
    }

    [Fact]
    public async Task GetStatus_NoTenantClaims_Returns403ProblemDetails() {
        // Arrange - user with no tenant claims
        const string messageId = StatusMessageId;
        SetupHttpContextWithClaims([]); // no tenant claims

        // Act
        IActionResult result = await _controller.GetStatus(messageId, CancellationToken.None);

        // Assert
        ObjectResult objResult = result.ShouldBeOfType<ObjectResult>();
        objResult.StatusCode.ShouldBe(403);
        ProblemDetails pd = objResult.Value.ShouldBeOfType<ProblemDetails>();
        pd.Detail!.ShouldContain("An authorized explicit scope is required");
        pd.Type.ShouldBe("https://hexalith.io/problems/forbidden");
        pd.Extensions.ShouldContainKey("correlationId");
        _controller.HttpContext.Response.ContentType.ShouldBe("application/problem+json");
    }

    [Fact]
    public async Task GetStatus_MultipleTenantClaims_UsesSelectedTenantOnly() {
        // Arrange - status belongs to tenant-b, user has [tenant-a, tenant-b]
        const string messageId = StatusMessageId;
        await _statusStore.WriteStatusAsync(
            "tenant-b", messageId,
            new CommandStatusRecord(CommandStatus.Processing, DateTimeOffset.UtcNow, "agg-multi", null, null, null, null, MessageId: messageId),
            CancellationToken.None);

        SetupHttpContextWithClaims(["tenant-a", "tenant-b"]);
        _controller.Request.Headers["X-Hexalith-Tenant"] = "tenant-b";

        // Act
        IActionResult result = await _controller.GetStatus(messageId, CancellationToken.None);

        // Assert
        OkObjectResult okResult = result.ShouldBeOfType<OkObjectResult>();
        CommandStatusResponse response = okResult.Value.ShouldBeOfType<CommandStatusResponse>();
        response.Status.ShouldBe("Processing");
    }

    [Fact]
    public async Task GetStatus_CompletedStatus_IncludesEventCount() {
        // Arrange
        const string messageId = StatusMessageId;
        SetupHttpContext("tenant-a");
        await _statusStore.WriteStatusAsync(
            "tenant-a", messageId,
            new CommandStatusRecord(CommandStatus.Completed, DateTimeOffset.UtcNow, "agg-done", 5, null, null, null, MessageId: messageId),
            CancellationToken.None);

        // Act
        IActionResult result = await _controller.GetStatus(messageId, CancellationToken.None);

        // Assert
        OkObjectResult okResult = result.ShouldBeOfType<OkObjectResult>();
        CommandStatusResponse response = okResult.Value.ShouldBeOfType<CommandStatusResponse>();
        response.Status.ShouldBe("Completed");
        response.EventCount.ShouldBe(5);
    }

    [Fact]
    public async Task GetStatus_CompletedNoOp_PreservesZeroEventCount() {
        SetupHttpContext("tenant-a");
        await _statusStore.WriteStatusAsync(
            "tenant-a", StatusMessageId,
            new CommandStatusRecord(CommandStatus.Completed, DateTimeOffset.UtcNow, "agg-done", 0, null, null, null, MessageId: StatusMessageId),
            CancellationToken.None);

        IActionResult result = await _controller.GetStatus(StatusMessageId, CancellationToken.None);

        CommandStatusResponse response = result.ShouldBeOfType<OkObjectResult>().Value.ShouldBeOfType<CommandStatusResponse>();
        response.Status.ShouldBe("Completed");
        response.EventCount.ShouldBe(0);
    }

    [Fact]
    public async Task GetStatus_RejectedStatus_IncludesRejectionEventType() {
        // Arrange
        const string messageId = StatusMessageId;
        SetupHttpContext("tenant-a");
        await _statusStore.WriteStatusAsync(
            "tenant-a", messageId,
            new CommandStatusRecord(CommandStatus.Rejected, DateTimeOffset.UtcNow, "agg-rej", null, "OrderRejected", null, null, MessageId: messageId),
            CancellationToken.None);

        // Act
        IActionResult result = await _controller.GetStatus(messageId, CancellationToken.None);

        // Assert
        OkObjectResult okResult = result.ShouldBeOfType<OkObjectResult>();
        CommandStatusResponse response = okResult.Value.ShouldBeOfType<CommandStatusResponse>();
        response.Status.ShouldBe("Rejected");
        response.RejectionEventType.ShouldBe("OrderRejected");
    }

    [Fact]
    public async Task GetStatus_RejectedInfrastructureFailure_IncludesFailureReason() {
        // Arrange
        const string messageId = StatusMessageId;
        SetupHttpContext("tenant-a");
        await _statusStore.WriteStatusAsync(
            "tenant-a", messageId,
            new CommandStatusRecord(CommandStatus.Rejected, DateTimeOffset.UtcNow, "agg-rej", null, null, "Service unavailable", null, MessageId: messageId),
            CancellationToken.None);

        // Act
        IActionResult result = await _controller.GetStatus(messageId, CancellationToken.None);

        // Assert
        OkObjectResult okResult = result.ShouldBeOfType<OkObjectResult>();
        CommandStatusResponse response = okResult.Value.ShouldBeOfType<CommandStatusResponse>();
        response.Status.ShouldBe("Rejected");
        response.FailureReason.ShouldBe("Service unavailable");
        response.RejectionEventType.ShouldBeNull();
    }

    [Theory]
    [InlineData("   ")]
    [InlineData("-edge-")]
    [InlineData("legacy\n")]
    public async Task GetStatus_InvalidMessageId_Returns400WithoutRead(string identifier)
    {
        ICommandStatusStore store = Substitute.For<ICommandStatusStore>();
        ICommandCorrelationIndex index = Substitute.For<ICommandCorrelationIndex>();
        var controller = CreateController(store, index, "tenant-a");

        ObjectResult result = (await controller.GetStatus(identifier, CancellationToken.None))
            .ShouldBeOfType<ObjectResult>();

        result.StatusCode.ShouldBe(StatusCodes.Status400BadRequest);
        ProblemDetails problem = result.Value.ShouldBeOfType<ProblemDetails>();
        problem.Detail.ShouldBe("Message ID must be 1-128 characters of alphanumerics and hyphens (with alphanumeric anchors).");
        problem.Type.ShouldBe("https://hexalith.io/problems/bad-request");
        problem.Extensions.ShouldContainKey("correlationId");
        controller.Response.ContentType.ShouldBe("application/problem+json");
        store.ReceivedCalls().ShouldBeEmpty();
        index.ReceivedCalls().ShouldBeEmpty();
    }

    [Fact]
    public async Task GetStatus_TimedOutStatus_IncludesIso8601Duration() {
        // Arrange
        const string messageId = StatusMessageId;
        SetupHttpContext("tenant-a");
        await _statusStore.WriteStatusAsync(
            "tenant-a", messageId,
            new CommandStatusRecord(CommandStatus.TimedOut, DateTimeOffset.UtcNow, "agg-timeout", null, null, null, TimeSpan.FromSeconds(30), MessageId: messageId),
            CancellationToken.None);

        // Act
        IActionResult result = await _controller.GetStatus(messageId, CancellationToken.None);

        // Assert
        OkObjectResult okResult = result.ShouldBeOfType<OkObjectResult>();
        CommandStatusResponse response = okResult.Value.ShouldBeOfType<CommandStatusResponse>();
        response.Status.ShouldBe("TimedOut");
        response.TimeoutDuration.ShouldBe("PT30S");
    }

    [Fact]
    public async Task GetStatus_NonTerminalStatus_IncludesRetryAfterHeader() {
        // Arrange
        const string messageId = StatusMessageId;
        SetupHttpContext("tenant-a");
        await _statusStore.WriteStatusAsync(
            "tenant-a", messageId,
            new CommandStatusRecord(CommandStatus.Received, DateTimeOffset.UtcNow, "agg-1", null, null, null, null, MessageId: messageId),
            CancellationToken.None);

        // Act
        _ = await _controller.GetStatus(messageId, CancellationToken.None);

        // Assert
        _controller.HttpContext.Response.Headers["Retry-After"].ToString().ShouldBe("1");
    }

    [Fact]
    public async Task GetStatus_ProcessingStatus_IncludesRetryAfterHeader() {
        // Arrange
        const string messageId = StatusMessageId;
        SetupHttpContext("tenant-a");
        await _statusStore.WriteStatusAsync(
            "tenant-a", messageId,
            new CommandStatusRecord(CommandStatus.Processing, DateTimeOffset.UtcNow, "agg-proc", null, null, null, null, MessageId: messageId),
            CancellationToken.None);

        // Act
        _ = await _controller.GetStatus(messageId, CancellationToken.None);

        // Assert
        _controller.HttpContext.Response.Headers["Retry-After"].ToString().ShouldBe("1");
    }

    [Fact]
    public async Task GetStatus_EventsStoredStatus_IncludesRetryAfterHeader() {
        // Arrange
        const string messageId = StatusMessageId;
        SetupHttpContext("tenant-a");
        await _statusStore.WriteStatusAsync(
            "tenant-a", messageId,
            new CommandStatusRecord(CommandStatus.EventsStored, DateTimeOffset.UtcNow, "agg-stored", null, null, null, null, MessageId: messageId),
            CancellationToken.None);

        // Act
        _ = await _controller.GetStatus(messageId, CancellationToken.None);

        // Assert
        _controller.HttpContext.Response.Headers["Retry-After"].ToString().ShouldBe("1");
    }

    [Fact]
    public async Task GetStatus_EventsPublishedStatus_IncludesRetryAfterHeader() {
        // Arrange
        const string messageId = StatusMessageId;
        SetupHttpContext("tenant-a");
        await _statusStore.WriteStatusAsync(
            "tenant-a", messageId,
            new CommandStatusRecord(CommandStatus.EventsPublished, DateTimeOffset.UtcNow, "agg-pub", null, null, null, null, MessageId: messageId),
            CancellationToken.None);

        // Act
        _ = await _controller.GetStatus(messageId, CancellationToken.None);

        // Assert
        _controller.HttpContext.Response.Headers["Retry-After"].ToString().ShouldBe("1");
    }

    [Fact]
    public async Task GetStatus_CompletedStatus_DoesNotIncludeRetryAfterHeader() {
        // Arrange
        const string messageId = StatusMessageId;
        SetupHttpContext("tenant-a");
        await _statusStore.WriteStatusAsync(
            "tenant-a", messageId,
            new CommandStatusRecord(CommandStatus.Completed, DateTimeOffset.UtcNow, "agg-done", 5, null, null, null, MessageId: messageId),
            CancellationToken.None);

        // Act
        _ = await _controller.GetStatus(messageId, CancellationToken.None);

        // Assert
        _controller.HttpContext.Response.Headers.ContainsKey("Retry-After").ShouldBeFalse();
    }

    [Fact]
    public async Task GetStatus_RejectedStatus_DoesNotIncludeRetryAfterHeader() {
        // Arrange
        const string messageId = StatusMessageId;
        SetupHttpContext("tenant-a");
        await _statusStore.WriteStatusAsync(
            "tenant-a", messageId,
            new CommandStatusRecord(CommandStatus.Rejected, DateTimeOffset.UtcNow, "agg-rej", null, "OrderRejected", null, null, MessageId: messageId),
            CancellationToken.None);

        // Act
        _ = await _controller.GetStatus(messageId, CancellationToken.None);

        // Assert
        _controller.HttpContext.Response.Headers.ContainsKey("Retry-After").ShouldBeFalse();
    }

    [Fact]
    public async Task GetStatus_TimedOutStatus_DoesNotIncludeRetryAfterHeader() {
        // Arrange
        const string messageId = StatusMessageId;
        SetupHttpContext("tenant-a");
        await _statusStore.WriteStatusAsync(
            "tenant-a", messageId,
            new CommandStatusRecord(CommandStatus.TimedOut, DateTimeOffset.UtcNow, "agg-timeout", null, null, null, TimeSpan.FromSeconds(30), MessageId: messageId),
            CancellationToken.None);

        // Act
        _ = await _controller.GetStatus(messageId, CancellationToken.None);

        // Assert
        _controller.HttpContext.Response.Headers.ContainsKey("Retry-After").ShouldBeFalse();
    }

    [Fact]
    public async Task GetStatus_PublishFailedStatus_DoesNotIncludeRetryAfterHeader() {
        // Arrange
        const string messageId = StatusMessageId;
        SetupHttpContext("tenant-a");
        await _statusStore.WriteStatusAsync(
            "tenant-a", messageId,
            new CommandStatusRecord(CommandStatus.PublishFailed, DateTimeOffset.UtcNow, "agg-pubfail", null, null, "Pub/sub unavailable", null, MessageId: messageId),
            CancellationToken.None);

        // Act
        _ = await _controller.GetStatus(messageId, CancellationToken.None);

        // Assert
        _controller.HttpContext.Response.Headers.ContainsKey("Retry-After").ShouldBeFalse();
    }

    private void SetupHttpContext(string tenantId) => SetupHttpContextWithClaims([tenantId]);

    private void SetupHttpContextWithClaims(string[] tenants) {
        var claims = new List<Claim>
        {
            new("sub", "test-user"),
        };

        foreach (string tenant in tenants) {
            claims.Add(new Claim("eventstore:tenant", tenant));
        }

        var identity = new ClaimsIdentity(claims, "TestAuth");
        var principal = new ClaimsPrincipal(identity);

        var httpContext = new DefaultHttpContext {
            User = principal,
        };
        if (tenants.Length > 0) httpContext.Request.Headers["X-Hexalith-Tenant"] = tenants[0];
        httpContext.Items["CorrelationId"] = Guid.NewGuid().ToString();

        _controller.ControllerContext = new ControllerContext {
            HttpContext = httpContext,
        };
    }

    // --- Story 4.4: recovery fields must reach the poll endpoint ---

    [Fact]
    public async Task GetStatus_ExhaustedPublication_SurfacesNonRetryableRecoveryFields() {
        const string messageId = "01MESSAGEEXHAUSTED0000000001";
        const string correlationId = "01CORRELATIONEXHAUSTED000001";
        var store = new InMemoryCommandStatusStore();
        await store.WriteStatusAsync(
            "tenant-a",
            messageId,
            new CommandStatusRecord(
                CommandStatus.PublishFailed,
                DateTimeOffset.UtcNow,
                "agg-1",
                2,
                null,
                "drain_attempts_exhausted",
                null,
                messageId,
                correlationId,
                Retryable: false,
                RecoveryReasonCode: "drain_attempts_exhausted",
                DrainAttemptCount: 8),
            CancellationToken.None);
        var controller = CreateController(store, new InMemoryCommandCorrelationIndex(), "tenant-a");

        IActionResult result = await controller.GetStatus(messageId, CancellationToken.None);

        CommandStatusResponse response = result.ShouldBeOfType<OkObjectResult>()
            .Value.ShouldBeOfType<CommandStatusResponse>();
        response.Retryable.ShouldBe(false);
        response.RecoveryReasonCode.ShouldBe("drain_attempts_exhausted");
        response.DrainAttemptCount.ShouldBe(8);
    }

    [Fact]
    public async Task GetStatus_ArmedDrain_SurfacesRetryableRecoveryFields() {
        const string messageId = "01MESSAGEARMEDDRAIN000000001";
        const string correlationId = "01CORRELATIONARMEDDRAIN00001";
        var store = new InMemoryCommandStatusStore();
        await store.WriteStatusAsync(
            "tenant-a",
            messageId,
            new CommandStatusRecord(
                CommandStatus.PublishFailed,
                DateTimeOffset.UtcNow,
                "agg-1",
                2,
                null,
                "drain_publish_failed",
                null,
                messageId,
                correlationId,
                Retryable: true,
                RecoveryReasonCode: "drain_publish_failed",
                DrainAttemptCount: 3),
            CancellationToken.None);
        var controller = CreateController(store, new InMemoryCommandCorrelationIndex(), "tenant-a");

        IActionResult result = await controller.GetStatus(messageId, CancellationToken.None);

        CommandStatusResponse response = result.ShouldBeOfType<OkObjectResult>()
            .Value.ShouldBeOfType<CommandStatusResponse>();
        response.Retryable.ShouldBe(true);
        response.RecoveryReasonCode.ShouldBe("drain_publish_failed");
        response.DrainAttemptCount.ShouldBe(3);
    }

    [Fact]
    public async Task GetStatus_LegacyRecordWithoutRecoveryFields_KeepsRetryableNullRatherThanFalse() {
        // null is "written before the field existed", never "permanently failed".
        const string messageId = "01MESSAGELEGACYRECOVERY00001";
        var store = new InMemoryCommandStatusStore();
        await store.WriteStatusAsync(
            "tenant-a",
            messageId,
            new CommandStatusRecord(
                CommandStatus.Completed, DateTimeOffset.UtcNow, "agg-1", 1, null, null, null, messageId, messageId),
            CancellationToken.None);
        var controller = CreateController(store, new InMemoryCommandCorrelationIndex(), "tenant-a");

        IActionResult result = await controller.GetStatus(messageId, CancellationToken.None);

        CommandStatusResponse response = result.ShouldBeOfType<OkObjectResult>()
            .Value.ShouldBeOfType<CommandStatusResponse>();
        response.Retryable.ShouldBeNull();
        response.RecoveryReasonCode.ShouldBeNull();
        response.DrainAttemptCount.ShouldBeNull();
    }

    private static void AssertStatusNotFound(IActionResult action)
    {
        ObjectResult result = action.ShouldBeOfType<ObjectResult>();
        result.StatusCode.ShouldBe(StatusCodes.Status404NotFound);
        result.Value.ShouldBeOfType<ProblemDetails>().Type
            .ShouldBe("https://hexalith.io/problems/command-status-not-found");
    }

    private static CommandStatusController CreateController(
        ICommandStatusStore store,
        ICommandCorrelationIndex index,
        params string[] tenants) {
        var controller = new CommandStatusController(store, NullLogger<CommandStatusController>.Instance, index);
        var claims = new List<Claim> { new("sub", "test-user") };
        claims.AddRange(tenants.Select(tenant => new Claim("eventstore:tenant", tenant)));
        controller.ControllerContext = new ControllerContext {
            HttpContext = new DefaultHttpContext {
                User = new ClaimsPrincipal(new ClaimsIdentity(claims, "TestAuth")),
            },
        };
        if (tenants.Length > 0) controller.Request.Headers["X-Hexalith-Tenant"] = tenants[0];
        return controller;
    }
}
