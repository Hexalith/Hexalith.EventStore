
using System.Diagnostics;
using System.Security.Claims;

using Hexalith.EventStore.Contracts.Commands;
using Hexalith.EventStore.Controllers;
using Hexalith.EventStore.ErrorHandling;
using Hexalith.EventStore.Middleware;
using Hexalith.EventStore.Models;
using Hexalith.EventStore.Server.Commands;
using Hexalith.EventStore.Server.Pipeline.Commands;
using Hexalith.EventStore.Server.Tests.Routing;
using Hexalith.EventStore.ServiceDefaults.Routing;
using Hexalith.EventStore.Testing.Fakes;

using Hexalith.EventStore.Server.Pipeline;

using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging.Abstractions;

using NSubstitute;

using Shouldly;

namespace Hexalith.EventStore.Server.Tests.Commands;

public class ReplayControllerTests {
    private readonly InMemoryCommandArchiveStore _archiveStore = new();
    private readonly InMemoryCommandStatusStore _statusStore = new();
    private readonly InMemoryCommandCorrelationIndex _correlationIndex = new();
    private readonly IRequestDispatcher _mediator = Substitute.For<IRequestDispatcher>();

    [Fact]
    public void ArchiveConversionCannotStripConditionalEvidenceAndCreateAnOrdinaryRetry()
    {
        var command = new SubmitCommand("message", "tenant-a", "party", "party-1", "RebindHumanActorBinding",
            "{}"u8.ToArray(), "trace", "principal", new() { ["identity:current-v1"] = "conditions" });
        var archive = new ArchivedCommand(command.Tenant, command.Domain, command.AggregateId, command.CommandType,
            command.Payload, command.Extensions, DateTimeOffset.UtcNow);

        Should.Throw<OwnerCommandRefusedException>(() => command.ToArchivedCommand());
        Should.Throw<OwnerCommandRefusedException>(() => archive.ToSubmitCommand("new-trace", "tenant-a"));
    }

    [Fact]
    public async Task CurrentReceiptArchiveRefusedBeforeStatusLookupOrReplay()
    {
        const string id = "archived-receipt";
        var archive = new ArchivedCommand("tenant-a", "party", "party-1", "RevokeHumanActorBinding",
            """{"bindingPurpose":"receipt-v1"}"""u8.ToArray(), null, DateTimeOffset.UtcNow);
        await _archiveStore.WriteCommandAsync("tenant-a", id, archive, TestContext.Current.CancellationToken);

        // Missing status would yield a conflict on the ordinary path.
        var response = await CreateController().Replay(id, TestContext.Current.CancellationToken);
        response.ShouldBeOfType<ForbidResult>();
        _mediator.ReceivedCalls().ShouldBeEmpty();
    }

    /// <summary>A failed archive cannot bypass the managed creation guard on replay.</summary>
    [Theory]
    [InlineData("CreateTenant")]
    [InlineData("create-synthetic-tenant")]
    public async Task ReservedCreationArchiveCannotBeSubmittedAgain(string commandType)
    {
        string id = "archived-create-" + commandType;
        var archive = new ArchivedCommand("tenant-a", "tenants", "SYSTEM", commandType,
            """{"tenantId":"SYSTEM"}"""u8.ToArray(), null, DateTimeOffset.UtcNow);
        await _archiveStore.WriteCommandAsync("tenant-a", id, archive, CancellationToken.None);
        await _statusStore.WriteStatusAsync("tenant-a", id,
            new CommandStatusRecord(CommandStatus.Rejected, DateTimeOffset.UtcNow, "SYSTEM", null, null, null, null),
            CancellationToken.None);
        var result = await CreateController().Replay(id, CancellationToken.None);
        result.ShouldBeOfType<BadRequestObjectResult>().Value.ShouldBeOfType<ValidationProblemDetails>()
            .Extensions["code"].ShouldBe("tenant-id-reserved");
        _mediator.ReceivedCalls().ShouldBeEmpty();
    }

    /// <summary>Refused platform replays must not advance the catalog's durable lease sequence.</summary>
    [Theory]
    [InlineData("CreateTenant", "SyStEm", true, 400)]
    [InlineData("create-synthetic-tenant", "SYSTEM", true, 400)]
    [InlineData("create-tenant", "system", false, 403)]
    [InlineData("create-tenant", "system-1", true, 202)]
    public async Task PlatformCreationReplayOnlyAcquiresDispatchLeaseForValidTargets(
        string commandType, string target, bool canCreate, int expectedStatus)
    {
        var ct = TestContext.Current.CancellationToken;
        var catalog = new RouteCatalogTestFixture();
        await catalog.ActivateAsync(catalog.Candidate());
        var claims = new List<Claim> { new("sub", "admin"), new("eventstore:permission", "tenants:read") };
        if (canCreate)
        {
            claims.Add(new("eventstore:permission", "tenants:create"));
        }

        var controller = CreateController(new ClaimsPrincipal(new ClaimsIdentity(claims, "test")), catalog.Authorities[0]);
        controller.Request.Headers["X-Hexalith-Scope"] = "platform:tenants";
        const string id = "archived-platform-create";
        var archive = new ArchivedCommand("system", "tenants", target, commandType,
            System.Text.Json.JsonSerializer.SerializeToUtf8Bytes(new { tenantId = target, name = "Example" }),
            null, DateTimeOffset.UtcNow, id);
        await _archiveStore.WriteCommandAsync("system", id, archive, ct);
        await _statusStore.WriteStatusAsync("system", id,
            new CommandStatusRecord(CommandStatus.Rejected, DateTimeOffset.UtcNow, target, null, null, null, null, id), ct);
        var before = await catalog.Store.ReadAsync(ct);

        IActionResult result = await controller.Replay(id, ct);

        var after = await catalog.Store.ReadAsync(ct);
        if (expectedStatus == 202)
        {
            result.ShouldBeOfType<AcceptedResult>();
            after.State.LastLease.ShouldBe(before.State.LastLease + 1);
            await _mediator.Received(1).SendAsync(Arg.Is<SubmitCommand>(command =>
                command.Tenant == "system" && command.AggregateId == target), ct);
            return;
        }

        if (expectedStatus == 400)
        {
            var problem = result.ShouldBeOfType<BadRequestObjectResult>().Value.ShouldBeOfType<ValidationProblemDetails>();
            problem.Extensions["code"].ShouldBe("tenant-id-reserved");
            problem.Errors["tenantId"].ShouldHaveSingleItem().ShouldBe("This tenant ID cannot be used.");
        }
        else
        {
            result.ShouldBeOfType<ForbidResult>();
        }

        _mediator.ReceivedCalls().ShouldBeEmpty();
        after.State.LastLease.ShouldBe(before.State.LastLease);
        after.ETag.ShouldBe(before.ETag);
    }

    private ReplayController CreateController(ClaimsPrincipal? user = null, IRouteCatalogAuthority? catalog = null) {
        var controller = new ReplayController(
            _archiveStore,
            _statusStore,
            _mediator,
            NullLogger<ReplayController>.Instance,
            _correlationIndex,
            catalog);

        var httpContext = new DefaultHttpContext {
            User = user ?? CreateUserWithTenants("tenant-a"),
        };
        httpContext.Items["CorrelationId"] = "request-corr-id";
        string? scope = httpContext.User.FindFirst("eventstore:tenant")?.Value;
        if (scope is not null) httpContext.Request.Headers["X-Hexalith-Tenant"] = scope;
        controller.ControllerContext = new ControllerContext { HttpContext = httpContext };

        return controller;
    }

    private async Task SeedMessagePrimaryCommand(
        string tenant,
        string messageId,
        string correlationId,
        CommandStatus status) {
        var archived = new ArchivedCommand(
            Tenant: tenant,
            Domain: "orders",
            AggregateId: "agg-001",
            CommandType: "CreateOrder",
            Payload: [1, 2, 3],
            Extensions: null,
            OriginalTimestamp: DateTimeOffset.UtcNow,
            MessageId: messageId,
            CorrelationId: correlationId);

        await _archiveStore.WriteCommandAsync(tenant, messageId, archived, CancellationToken.None);
        await _statusStore.WriteStatusAsync(
            tenant,
            messageId,
            new CommandStatusRecord(status, DateTimeOffset.UtcNow, "agg-001", null, null, null, null, messageId, correlationId),
            CancellationToken.None);
        _ = await _correlationIndex.AddAsync(tenant, correlationId, messageId);
    }

    private static ClaimsPrincipal CreateUserWithTenants(params string[] tenants) {
        var claims = new List<Claim>
        {
            new("sub", "test-user"),
        };
        claims.AddRange(tenants.Select(t => new Claim("eventstore:tenant", t)));

        var identity = new ClaimsIdentity(claims, "TestAuth");
        return new ClaimsPrincipal(identity);
    }

    private async Task SeedArchivedCommand(
        string tenant,
        string correlationId,
        CommandStatus status,
        Dictionary<string, string>? extensions = null,
        bool? retryable = null)
    {
        var archived = new ArchivedCommand(
            Tenant: tenant,
            Domain: "orders",
            AggregateId: "agg-001",
            CommandType: "CreateOrder",
            Payload: [1, 2, 3],
            Extensions: extensions,
            OriginalTimestamp: DateTimeOffset.UtcNow);

        await _archiveStore.WriteCommandAsync(tenant, correlationId, archived, CancellationToken.None).ConfigureAwait(false);
        await _statusStore.WriteStatusAsync(
            tenant,
            correlationId,
            new CommandStatusRecord(status, DateTimeOffset.UtcNow, "agg-001", null, null, null, null, Retryable: retryable),
            CancellationToken.None).ConfigureAwait(false);
    }

    [Fact]
    public async Task Replay_RejectedStatus_Returns202WithReplayResponse() {
        // Arrange
        string correlationId = Guid.NewGuid().ToString();
        await SeedArchivedCommand("tenant-a", correlationId, CommandStatus.Rejected);

        _ = _mediator.SendAsync(Arg.Any<SubmitCommand>(), Arg.Any<CancellationToken>())
            .Returns(callInfo => new SubmitCommandResult(callInfo.Arg<SubmitCommand>().CorrelationId));

        ReplayController controller = CreateController();

        // Act
        IActionResult result = await controller.Replay(correlationId, CancellationToken.None);

        // Assert — replay generates a new correlation ID distinct from the original
        AcceptedResult accepted = result.ShouldBeOfType<AcceptedResult>();
        ReplayCommandResponse response = accepted.Value.ShouldBeOfType<ReplayCommandResponse>();
        response.CorrelationId.ShouldNotBe(correlationId);
        CorrelationIdMiddleware.IsValidIdentifier(response.CorrelationId).ShouldBeTrue();
        response.IsReplay.ShouldBeTrue();
        response.PreviousStatus.ShouldBe("Rejected");
        response.OriginalCorrelationId.ShouldBe(correlationId);
        string responseMessageId = response.MessageId.ShouldNotBeNull();
        responseMessageId.ShouldNotBeNullOrWhiteSpace();
        CorrelationIdMiddleware.IsValidIdentifier(responseMessageId).ShouldBeTrue();
        responseMessageId.ShouldNotBe(response.CorrelationId);
    }

    [Fact]
    public async Task Replay_StripsColonNamespacedExtensionsAndPreservesCaseDistinctOrdinaryKeysBeforeResubmission() {
        string correlationId = Guid.NewGuid().ToString();
        await SeedArchivedCommand(
            "tenant-a",
            correlationId,
            CommandStatus.Rejected,
            new Dictionary<string, string> {
                ["provider:selectionValidation"] = "Valid",
                ["trace-id"] = "trace-1",
                ["TRACE-ID"] = "trace-2",
            });
        SubmitCommand? submitted = null;
        _ = _mediator.SendAsync(Arg.Any<SubmitCommand>(), Arg.Any<CancellationToken>())
            .Returns(callInfo => {
                submitted = callInfo.Arg<SubmitCommand>();
                return new SubmitCommandResult(submitted.CorrelationId);
            });
        ReplayController controller = CreateController();

        IActionResult result = await controller.Replay(correlationId, CancellationToken.None);

        result.ShouldBeOfType<AcceptedResult>();
        Dictionary<string, string> extensions = submitted.ShouldNotBeNull().Extensions.ShouldNotBeNull();
        extensions.ShouldBe(new Dictionary<string, string> {
            ["trace-id"] = "trace-1",
            ["TRACE-ID"] = "trace-2",
        });
    }

    [Fact]
    public async Task Replay_MessagePrimary_UsesNewMessageIdForResponseAndLocation() {
        const string originalMessageId = "01ORIGINALMESSAGE00000000001";
        const string originalCorrelationId = "01ORIGINALCORRELATION000001";
        await SeedMessagePrimaryCommand("tenant-a", originalMessageId, originalCorrelationId, CommandStatus.Rejected);
        SubmitCommand? submitted = null;
        _ = _mediator.SendAsync(Arg.Any<SubmitCommand>(), Arg.Any<CancellationToken>())
            .Returns(callInfo => {
                submitted = callInfo.Arg<SubmitCommand>();
                return new SubmitCommandResult(submitted.CorrelationId, MessageId: submitted.MessageId);
            });
        ReplayController controller = CreateController();
        controller.Request.Scheme = "https";
        controller.Request.Host = new HostString("gateway.example");

        IActionResult result = await controller.Replay(originalMessageId, CancellationToken.None);

        AcceptedResult accepted = result.ShouldBeOfType<AcceptedResult>();
        ReplayCommandResponse response = accepted.Value.ShouldBeOfType<ReplayCommandResponse>();
        SubmitCommand replay = submitted.ShouldNotBeNull();
        response.MessageId.ShouldBe(replay.MessageId);
        response.OriginalMessageId.ShouldBe(originalMessageId);
        response.CorrelationId.ShouldBe(replay.CorrelationId);
        response.OriginalCorrelationId.ShouldBe(originalCorrelationId);
        response.MessageId.ShouldNotBe(response.CorrelationId);
        response.MessageId.ShouldNotBe(originalMessageId);
        controller.Response.Headers.Location.ToString().ShouldBe(
            $"https://gateway.example/api/v1/commands/status/{response.MessageId}");
    }

    [Fact]
    public async Task Replay_UniqueCorrelationCompatibility_ResolvesMessagePrimaryArchive() {
        const string originalMessageId = "01ORIGINALMESSAGE00000000002";
        const string originalCorrelationId = "01ORIGINALCORRELATION000002";
        await SeedMessagePrimaryCommand("tenant-a", originalMessageId, originalCorrelationId, CommandStatus.Rejected);
        _ = _mediator.SendAsync(Arg.Any<SubmitCommand>(), Arg.Any<CancellationToken>())
            .Returns(callInfo => new SubmitCommandResult(
                callInfo.Arg<SubmitCommand>().CorrelationId,
                MessageId: callInfo.Arg<SubmitCommand>().MessageId));
        ReplayController controller = CreateController();

        IActionResult result = await controller.Replay(originalCorrelationId, CancellationToken.None);

        ReplayCommandResponse response = result.ShouldBeOfType<AcceptedResult>()
            .Value.ShouldBeOfType<ReplayCommandResponse>();
        response.OriginalMessageId.ShouldBe(originalMessageId);
        response.OriginalCorrelationId.ShouldBe(originalCorrelationId);
    }

    [Fact]
    public async Task Replay_AmbiguousCorrelation_ReturnsSupportSafe409() {
        const string correlationId = "01AMBIGUOUSREPLAY0000000001";
        _ = await _correlationIndex.AddAsync("tenant-a", correlationId, "01MESSAGE000000000000000011");
        _ = await _correlationIndex.AddAsync("tenant-a", correlationId, "01MESSAGE000000000000000012");
        ReplayController controller = CreateController();

        IActionResult result = await controller.Replay(correlationId, CancellationToken.None);

        ObjectResult conflict = result.ShouldBeOfType<ObjectResult>();
        conflict.StatusCode.ShouldBe(StatusCodes.Status409Conflict);
        ProblemDetails problem = conflict.Value.ShouldBeOfType<ProblemDetails>();
        problem.Type.ShouldBe(ProblemTypeUris.CommandCorrelationAmbiguous);
        problem.Detail.ShouldContain("MessageId");
        problem.Detail.ShouldNotContain("01MESSAGE000000000000000011");
        _ = await _mediator.DidNotReceive().SendAsync(Arg.Any<SubmitCommand>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Replay_AuthorizedTenantOnly_DoesNotProbeOtherTenantArchiveOrIndex() {
        ICommandArchiveStore archiveStore = Substitute.For<ICommandArchiveStore>();
        ICommandStatusStore statusStore = Substitute.For<ICommandStatusStore>();
        ICommandCorrelationIndex index = Substitute.For<ICommandCorrelationIndex>();
        _ = index.ResolveAsync("tenant-a", Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(new CommandCorrelationResolution(CommandCorrelationResolutionOutcome.NotFound));
        var controller = new ReplayController(
            archiveStore,
            statusStore,
            _mediator,
            NullLogger<ReplayController>.Instance,
            index) {
            ControllerContext = new ControllerContext {
                HttpContext = new DefaultHttpContext { User = CreateUserWithTenants("tenant-a") },
            },
        };
        const string trackingId = "01AUTHORIZEDLOOKUP0000000001";
        controller.Request.Headers["X-Hexalith-Tenant"] = "tenant-a";

        _ = await controller.Replay(trackingId, CancellationToken.None);

        _ = await archiveStore.Received(1).ReadCommandAsync("tenant-a", trackingId, Arg.Any<CancellationToken>());
        _ = await index.Received(1).ResolveAsync("tenant-a", trackingId, Arg.Any<CancellationToken>());
        _ = await archiveStore.DidNotReceive().ReadCommandAsync("tenant-secret", Arg.Any<string>(), Arg.Any<CancellationToken>());
        _ = await index.DidNotReceive().ResolveAsync("tenant-secret", Arg.Any<string>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Replay_NonGuidCorrelationId_Returns202WithReplayResponse() {
        // Arrange
        const string correlationId = "01JZ6Q5D7XK2S9R8M4N3P2Q1T0";
        await SeedArchivedCommand("tenant-a", correlationId, CommandStatus.Rejected);

        _ = _mediator.SendAsync(Arg.Any<SubmitCommand>(), Arg.Any<CancellationToken>())
            .Returns(callInfo => new SubmitCommandResult(callInfo.Arg<SubmitCommand>().CorrelationId));

        ReplayController controller = CreateController();

        // Act
        IActionResult result = await controller.Replay(correlationId, CancellationToken.None);

        // Assert
        AcceptedResult accepted = result.ShouldBeOfType<AcceptedResult>();
        ReplayCommandResponse response = accepted.Value.ShouldBeOfType<ReplayCommandResponse>();
        response.IsReplay.ShouldBeTrue();
        response.PreviousStatus.ShouldBe("Rejected");
        response.OriginalCorrelationId.ShouldBe(correlationId);

        _ = await _mediator.Received(1).SendAsync(
            Arg.Is<SubmitCommand>(c => c.Tenant == "tenant-a" && c.CorrelationId != correlationId),
            Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData("   ")]
    [InlineData("-edge-")]
    [InlineData("legacy\n")]
    public async Task Replay_InvalidLookupIdentifier_Returns400ProblemDetails(string identifier) {
        // Arrange
        ReplayController controller = CreateController();

        // Act
        IActionResult result = await controller.Replay(identifier, CancellationToken.None);

        // Assert
        ObjectResult objectResult = result.ShouldBeOfType<ObjectResult>();
        objectResult.StatusCode.ShouldBe(400);
        ProblemDetails problemDetails = objectResult.Value.ShouldBeOfType<ProblemDetails>();
        problemDetails.Detail.ShouldBe("Correlation ID must be 1-128 characters of alphanumerics and hyphens (with alphanumeric anchors).");
    }

    [Fact]
    public async Task Replay_PublishFailedStatus_Returns202() {
        // Arrange
        string correlationId = Guid.NewGuid().ToString();
        await SeedArchivedCommand("tenant-a", correlationId, CommandStatus.PublishFailed);

        _ = _mediator.SendAsync(Arg.Any<SubmitCommand>(), Arg.Any<CancellationToken>())
            .Returns(new SubmitCommandResult(correlationId));

        ReplayController controller = CreateController();

        // Act
        IActionResult result = await controller.Replay(correlationId, CancellationToken.None);

        // Assert
        AcceptedResult accepted = result.ShouldBeOfType<AcceptedResult>();
        ReplayCommandResponse response = accepted.Value.ShouldBeOfType<ReplayCommandResponse>();
        response.IsReplay.ShouldBeTrue();
        response.PreviousStatus.ShouldBe("PublishFailed");
        response.OriginalCorrelationId.ShouldBe(correlationId);
    }

    [Fact]
    public async Task Replay_PublishFailedWithRetryableTrue_Returns409AndDoesNotDispatch()
    {
        // Arrange
        string correlationId = Guid.NewGuid().ToString();
        string requestCorrelationId = $"req-{correlationId}";
        await SeedArchivedCommand("tenant-a", correlationId, CommandStatus.PublishFailed, retryable: true);

        Activity? capturedActivity = null;
        using var listener = new ActivityListener
        {
            ShouldListenTo = source => source.Name == "Hexalith.EventStore",
            Sample = (ref ActivityCreationOptions<ActivityContext> _) => ActivitySamplingResult.AllDataAndRecorded,
            ActivityStopped = activity =>
            {
                if (activity.OperationName == Hexalith.EventStore.Telemetry.EventStoreActivitySources.Replay
                    && string.Equals(
                        activity.GetTagItem(Hexalith.EventStore.Server.Telemetry.EventStoreActivitySource.TagCorrelationId)?.ToString(),
                        requestCorrelationId,
                        StringComparison.Ordinal))
                {
                    capturedActivity = activity;
                }
            },
        };
        ActivitySource.AddActivityListener(listener);

        ReplayController controller = CreateController();
        controller.HttpContext.Items["CorrelationId"] = requestCorrelationId;

        // Act
        IActionResult result = await controller.Replay(correlationId, CancellationToken.None);

        // Assert
        ObjectResult objectResult = result.ShouldBeOfType<ObjectResult>();
        objectResult.StatusCode.ShouldBe(StatusCodes.Status409Conflict);
        ProblemDetails problemDetails = objectResult.Value.ShouldBeOfType<ProblemDetails>();
        problemDetails.Type.ShouldBe(ProblemTypeUris.ConcurrencyConflict);
        problemDetails.Extensions["currentStatus"]!.ToString().ShouldBe("PublishFailed");
        problemDetails.Detail!.ShouldContain("in-flight");
        problemDetails.Detail!.ShouldContain("retryable");
        problemDetails.Detail!.ShouldContain("terminal failure");
        _ = capturedActivity.ShouldNotBeNull();
        capturedActivity.Status.ShouldBe(ActivityStatusCode.Error);
        capturedActivity.StatusDescription.ShouldBe("Conflict");
        _ = await _mediator.DidNotReceive().SendAsync(Arg.Any<SubmitCommand>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Replay_PublishFailedWithRetryableFalse_Returns202AndDispatches()
    {
        // Arrange
        string correlationId = Guid.NewGuid().ToString();
        await SeedArchivedCommand("tenant-a", correlationId, CommandStatus.PublishFailed, retryable: false);

        _ = _mediator.SendAsync(Arg.Any<SubmitCommand>(), Arg.Any<CancellationToken>())
            .Returns(callInfo => new SubmitCommandResult(callInfo.Arg<SubmitCommand>().CorrelationId));

        ReplayController controller = CreateController();

        // Act
        IActionResult result = await controller.Replay(correlationId, CancellationToken.None);

        // Assert
        AcceptedResult accepted = result.ShouldBeOfType<AcceptedResult>();
        ReplayCommandResponse response = accepted.Value.ShouldBeOfType<ReplayCommandResponse>();
        response.IsReplay.ShouldBeTrue();
        response.PreviousStatus.ShouldBe("PublishFailed");
        response.OriginalCorrelationId.ShouldBe(correlationId);
        _ = await _mediator.Received(1).SendAsync(Arg.Any<SubmitCommand>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Replay_PublishFailedWithRetryableNull_Returns202AndDispatches()
    {
        // Arrange — legacy status record written before Retryable existed
        string correlationId = Guid.NewGuid().ToString();
        await SeedArchivedCommand("tenant-a", correlationId, CommandStatus.PublishFailed, retryable: null);

        _ = _mediator.SendAsync(Arg.Any<SubmitCommand>(), Arg.Any<CancellationToken>())
            .Returns(callInfo => new SubmitCommandResult(callInfo.Arg<SubmitCommand>().CorrelationId));

        ReplayController controller = CreateController();

        // Act
        IActionResult result = await controller.Replay(correlationId, CancellationToken.None);

        // Assert
        AcceptedResult accepted = result.ShouldBeOfType<AcceptedResult>();
        ReplayCommandResponse response = accepted.Value.ShouldBeOfType<ReplayCommandResponse>();
        response.IsReplay.ShouldBeTrue();
        response.PreviousStatus.ShouldBe("PublishFailed");
        response.OriginalCorrelationId.ShouldBe(correlationId);
        _ = await _mediator.Received(1).SendAsync(Arg.Any<SubmitCommand>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Replay_TimedOutStatus_Returns202() {
        // Arrange
        string correlationId = Guid.NewGuid().ToString();
        await SeedArchivedCommand("tenant-a", correlationId, CommandStatus.TimedOut);

        _ = _mediator.SendAsync(Arg.Any<SubmitCommand>(), Arg.Any<CancellationToken>())
            .Returns(new SubmitCommandResult(correlationId));

        ReplayController controller = CreateController();

        // Act
        IActionResult result = await controller.Replay(correlationId, CancellationToken.None);

        // Assert
        AcceptedResult accepted = result.ShouldBeOfType<AcceptedResult>();
        ReplayCommandResponse response = accepted.Value.ShouldBeOfType<ReplayCommandResponse>();
        response.IsReplay.ShouldBeTrue();
        response.PreviousStatus.ShouldBe("TimedOut");
        response.OriginalCorrelationId.ShouldBe(correlationId);
    }

    [Fact]
    public async Task Replay_CompletedStatus_Returns409ProblemDetails() {
        // Arrange
        string correlationId = Guid.NewGuid().ToString();
        await SeedArchivedCommand("tenant-a", correlationId, CommandStatus.Completed);
        ReplayController controller = CreateController();

        // Act
        IActionResult result = await controller.Replay(correlationId, CancellationToken.None);

        // Assert
        ObjectResult objectResult = result.ShouldBeOfType<ObjectResult>();
        objectResult.StatusCode.ShouldBe(409);
        ProblemDetails problemDetails = objectResult.Value.ShouldBeOfType<ProblemDetails>();
        problemDetails.Detail!.ShouldContain("completed successfully");
        problemDetails.Extensions["currentStatus"]!.ToString().ShouldBe("Completed");
    }

    [Fact]
    public async Task Replay_ProcessingStatus_Returns409ProblemDetails() {
        // Arrange
        string correlationId = Guid.NewGuid().ToString();
        await SeedArchivedCommand("tenant-a", correlationId, CommandStatus.Processing);
        ReplayController controller = CreateController();

        // Act
        IActionResult result = await controller.Replay(correlationId, CancellationToken.None);

        // Assert
        ObjectResult objectResult = result.ShouldBeOfType<ObjectResult>();
        objectResult.StatusCode.ShouldBe(409);
        ProblemDetails problemDetails = objectResult.Value.ShouldBeOfType<ProblemDetails>();
        problemDetails.Detail!.ShouldContain("in-flight");
    }

    [Fact]
    public async Task Replay_ReceivedStatus_Returns409ProblemDetails() {
        // Arrange
        string correlationId = Guid.NewGuid().ToString();
        await SeedArchivedCommand("tenant-a", correlationId, CommandStatus.Received);
        ReplayController controller = CreateController();

        // Act
        IActionResult result = await controller.Replay(correlationId, CancellationToken.None);

        // Assert
        ObjectResult objectResult = result.ShouldBeOfType<ObjectResult>();
        objectResult.StatusCode.ShouldBe(409);
    }

    [Fact]
    public async Task Replay_EventsStoredStatus_Returns409ProblemDetails() {
        // Arrange
        string correlationId = Guid.NewGuid().ToString();
        await SeedArchivedCommand("tenant-a", correlationId, CommandStatus.EventsStored);
        ReplayController controller = CreateController();

        // Act
        IActionResult result = await controller.Replay(correlationId, CancellationToken.None);

        // Assert
        ObjectResult objectResult = result.ShouldBeOfType<ObjectResult>();
        objectResult.StatusCode.ShouldBe(409);
        ProblemDetails problemDetails = objectResult.Value.ShouldBeOfType<ProblemDetails>();
        problemDetails.Detail!.ShouldContain("in-flight");
    }

    [Fact]
    public async Task Replay_EventsPublishedStatus_Returns409ProblemDetails() {
        // Arrange
        string correlationId = Guid.NewGuid().ToString();
        await SeedArchivedCommand("tenant-a", correlationId, CommandStatus.EventsPublished);
        ReplayController controller = CreateController();

        // Act
        IActionResult result = await controller.Replay(correlationId, CancellationToken.None);

        // Assert
        ObjectResult objectResult = result.ShouldBeOfType<ObjectResult>();
        objectResult.StatusCode.ShouldBe(409);
        ProblemDetails problemDetails = objectResult.Value.ShouldBeOfType<ProblemDetails>();
        problemDetails.Detail!.ShouldContain("in-flight");
    }

    [Fact]
    public async Task Replay_NonExistentCorrelationId_Returns404ProblemDetails() {
        // Arrange
        string correlationId = Guid.NewGuid().ToString();
        ReplayController controller = CreateController();

        // Act
        IActionResult result = await controller.Replay(correlationId, CancellationToken.None);

        // Assert
        ObjectResult objectResult = result.ShouldBeOfType<ObjectResult>();
        objectResult.StatusCode.ShouldBe(404);
        ProblemDetails problemDetails = objectResult.Value.ShouldBeOfType<ProblemDetails>();
        problemDetails.Detail!.ShouldContain(correlationId);
    }

    [Fact]
    public async Task Replay_TenantMismatch_Returns404ProblemDetails() {
        // Arrange - archived as tenant-a, requesting as tenant-b
        string correlationId = Guid.NewGuid().ToString();
        await SeedArchivedCommand("tenant-a", correlationId, CommandStatus.Rejected);

        ReplayController controller = CreateController(CreateUserWithTenants("tenant-b"));

        // Act
        IActionResult result = await controller.Replay(correlationId, CancellationToken.None);

        // Assert - SEC-3: returns 404, not 403
        ObjectResult objectResult = result.ShouldBeOfType<ObjectResult>();
        objectResult.StatusCode.ShouldBe(404);
    }

    [Fact]
    public async Task Replay_NoTenantClaims_Returns403ProblemDetails() {
        // Arrange - user with no tenant claims
        string correlationId = Guid.NewGuid().ToString();
        var userWithNoClaims = new ClaimsPrincipal(new ClaimsIdentity([new Claim("sub", "test-user")], "TestAuth"));

        ReplayController controller = CreateController(userWithNoClaims);

        // Act
        IActionResult result = await controller.Replay(correlationId, CancellationToken.None);

        // Assert
        ObjectResult objectResult = result.ShouldBeOfType<ObjectResult>();
        objectResult.StatusCode.ShouldBe(403);
        ProblemDetails problemDetails = objectResult.Value.ShouldBeOfType<ProblemDetails>();
        problemDetails.Detail!.ShouldContain("An authorized explicit scope is required");
    }

    [Fact]
    public async Task Replay_StatusResetByHandler() {
        // Arrange
        string correlationId = Guid.NewGuid().ToString();
        await SeedArchivedCommand("tenant-a", correlationId, CommandStatus.Rejected);

        _ = _mediator.SendAsync(Arg.Any<SubmitCommand>(), Arg.Any<CancellationToken>())
            .Returns(new SubmitCommandResult(correlationId));

        ReplayController controller = CreateController();

        // Act
        _ = await controller.Replay(correlationId, CancellationToken.None);

        // Assert - mediator.Send was called (handler resets status)
        _ = await _mediator.Received(1).SendAsync(Arg.Any<SubmitCommand>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Replay_ResubmitsThroughMediatRPipeline() {
        // Arrange
        string correlationId = Guid.NewGuid().ToString();
        await SeedArchivedCommand("tenant-a", correlationId, CommandStatus.Rejected);

        _ = _mediator.SendAsync(Arg.Any<SubmitCommand>(), Arg.Any<CancellationToken>())
            .Returns(new SubmitCommandResult(correlationId));

        ReplayController controller = CreateController();

        // Act
        _ = await controller.Replay(correlationId, CancellationToken.None);

        // Assert — replay generates a new correlation ID, so just verify Send was called with correct tenant
        _ = await _mediator.Received(1).SendAsync(
            Arg.Is<SubmitCommand>(c => c.Tenant == "tenant-a"),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Replay_GeneratesNewCorrelationId() {
        // Arrange
        string correlationId = Guid.NewGuid().ToString();
        await SeedArchivedCommand("tenant-a", correlationId, CommandStatus.Rejected);

        SubmitCommand? capturedCommand = null;
        _ = _mediator.SendAsync(Arg.Any<SubmitCommand>(), Arg.Any<CancellationToken>())
            .Returns(callInfo => {
                capturedCommand = callInfo.Arg<SubmitCommand>();
                return new SubmitCommandResult(callInfo.Arg<SubmitCommand>().CorrelationId);
            });

        ReplayController controller = CreateController();

        // Act
        _ = await controller.Replay(correlationId, CancellationToken.None);

        // Assert — replay should generate a new correlation ID, not reuse the original
        _ = capturedCommand.ShouldNotBeNull();
        capturedCommand.CorrelationId.ShouldNotBe(correlationId);
        CorrelationIdMiddleware.IsValidIdentifier(capturedCommand.CorrelationId).ShouldBeTrue();
    }

    [Fact]
    public async Task Replay_NullStatus_ArchiveExists_Returns409ProblemDetails() {
        // Arrange - archive exists but status is null (expired)
        string correlationId = Guid.NewGuid().ToString();
        var archived = new ArchivedCommand(
            "tenant-a", "orders", "agg-001", "CreateOrder", [1, 2, 3], null, DateTimeOffset.UtcNow);
        await _archiveStore.WriteCommandAsync("tenant-a", correlationId, archived, CancellationToken.None);
        // No status written -- simulates expired status

        ReplayController controller = CreateController();

        // Act
        IActionResult result = await controller.Replay(correlationId, CancellationToken.None);

        // Assert - H5: null status returns 409 (indeterminate)
        ObjectResult objectResult = result.ShouldBeOfType<ObjectResult>();
        objectResult.StatusCode.ShouldBe(409);
        ProblemDetails problemDetails = objectResult.Value.ShouldBeOfType<ProblemDetails>();
        problemDetails.Detail!.ShouldContain("expired");
        problemDetails.Extensions["currentStatus"]!.ToString().ShouldBe("Unknown");
    }

    [Theory]
    [InlineData("orders", "CreateOrder")]
    [InlineData("tenants", "CreateTenant")]
    [InlineData("tenants", "create-synthetic-tenant")]
    public async Task Replay_CorruptedArchive_EmptyPayload_Returns500ProblemDetails(string domain, string commandType) {
        // Arrange - archived command with empty payload (simulates corrupted state store deserialization)
        string correlationId = Guid.NewGuid().ToString();
        var corrupted = new ArchivedCommand(
            Tenant: "tenant-a",
            Domain: domain,
            AggregateId: "agg-001",
            CommandType: commandType,
            Payload: [],
            Extensions: null,
            OriginalTimestamp: DateTimeOffset.UtcNow);

        await _archiveStore.WriteCommandAsync("tenant-a", correlationId, corrupted, CancellationToken.None);
        await _statusStore.WriteStatusAsync(
            "tenant-a",
            correlationId,
            new CommandStatusRecord(CommandStatus.Rejected, DateTimeOffset.UtcNow, "agg-001", null, null, null, null),
            CancellationToken.None);

        ReplayController controller = CreateController();

        // Act
        IActionResult result = await controller.Replay(correlationId, CancellationToken.None);

        // Assert - graceful error, not unhandled exception
        ObjectResult objectResult = result.ShouldBeOfType<ObjectResult>();
        objectResult.StatusCode.ShouldBe(500);
        ProblemDetails problemDetails = objectResult.Value.ShouldBeOfType<ProblemDetails>();
        problemDetails.Type.ShouldBe(ProblemTypeUris.InternalServerError);
        problemDetails.Detail!.ShouldContain("invalid");
    }

    [Fact]
    public async Task Replay_CorruptedArchive_NullCommandType_Returns500ProblemDetails() {
        // Arrange - archived command with null CommandType (simulates corrupted state store deserialization)
        string correlationId = Guid.NewGuid().ToString();
        var corrupted = new ArchivedCommand(
            Tenant: "tenant-a",
            Domain: "orders",
            AggregateId: "agg-001",
            CommandType: null!,
            Payload: [1, 2, 3],
            Extensions: null,
            OriginalTimestamp: DateTimeOffset.UtcNow);

        await _archiveStore.WriteCommandAsync("tenant-a", correlationId, corrupted, CancellationToken.None);
        await _statusStore.WriteStatusAsync(
            "tenant-a",
            correlationId,
            new CommandStatusRecord(CommandStatus.Rejected, DateTimeOffset.UtcNow, "agg-001", null, null, null, null),
            CancellationToken.None);

        ReplayController controller = CreateController();

        // Act
        IActionResult result = await controller.Replay(correlationId, CancellationToken.None);

        // Assert - graceful error, not unhandled exception
        ObjectResult objectResult = result.ShouldBeOfType<ObjectResult>();
        objectResult.StatusCode.ShouldBe(500);
        ProblemDetails problemDetails = objectResult.Value.ShouldBeOfType<ProblemDetails>();
        problemDetails.Type.ShouldBe(ProblemTypeUris.InternalServerError);
        problemDetails.Detail!.ShouldContain("invalid");
    }

    [Fact]
    public async Task Replay_CorruptedArchive_TenantMismatch_Returns500ProblemDetails() {
        // Arrange - archive key tenant differs from archived tenant content
        string correlationId = Guid.NewGuid().ToString();
        var corrupted = new ArchivedCommand(
            Tenant: "tenant-b",
            Domain: "orders",
            AggregateId: "agg-001",
            CommandType: "CreateOrder",
            Payload: [1, 2, 3],
            Extensions: null,
            OriginalTimestamp: DateTimeOffset.UtcNow);

        await _archiveStore.WriteCommandAsync("tenant-a", correlationId, corrupted, CancellationToken.None);
        await _statusStore.WriteStatusAsync(
            "tenant-a",
            correlationId,
            new CommandStatusRecord(CommandStatus.Rejected, DateTimeOffset.UtcNow, "agg-001", null, null, null, null),
            CancellationToken.None);

        ReplayController controller = CreateController();

        // Act
        IActionResult result = await controller.Replay(correlationId, CancellationToken.None);

        // Assert - deterministic corruption response
        ObjectResult objectResult = result.ShouldBeOfType<ObjectResult>();
        objectResult.StatusCode.ShouldBe(500);
        ProblemDetails problemDetails = objectResult.Value.ShouldBeOfType<ProblemDetails>();
        problemDetails.Type.ShouldBe(ProblemTypeUris.InternalServerError);
        problemDetails.Detail!.ShouldContain("invalid");
        problemDetails.Detail!.ShouldNotContain("tenant mismatch");
    }

    [Fact]
    public async Task Replay_CorruptedArchive_MissingAggregateIdentityFields_Returns500ProblemDetails() {
        // Arrange - null domain and aggregate id simulate deserialization corruption
        string correlationId = Guid.NewGuid().ToString();
        var corrupted = new ArchivedCommand(
            Tenant: "tenant-a",
            Domain: null!,
            AggregateId: null!,
            CommandType: "CreateOrder",
            Payload: [1, 2, 3],
            Extensions: null,
            OriginalTimestamp: DateTimeOffset.UtcNow);

        await _archiveStore.WriteCommandAsync("tenant-a", correlationId, corrupted, CancellationToken.None);
        await _statusStore.WriteStatusAsync(
            "tenant-a",
            correlationId,
            new CommandStatusRecord(CommandStatus.Rejected, DateTimeOffset.UtcNow, "agg-001", null, null, null, null),
            CancellationToken.None);

        ReplayController controller = CreateController();

        // Act
        IActionResult result = await controller.Replay(correlationId, CancellationToken.None);

        // Assert - deterministic corruption response
        ObjectResult objectResult = result.ShouldBeOfType<ObjectResult>();
        objectResult.StatusCode.ShouldBe(500);
        ProblemDetails problemDetails = objectResult.Value.ShouldBeOfType<ProblemDetails>();
        problemDetails.Type.ShouldBe(ProblemTypeUris.InternalServerError);
        problemDetails.Detail!.ShouldContain("invalid");
    }
}
