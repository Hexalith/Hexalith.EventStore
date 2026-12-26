using System.Security.Claims;
using System.Text.Json;

using Hexalith.EventStore.Configuration;
using Hexalith.EventStore.Controllers;
using Hexalith.EventStore.Contracts.Commands;
using Hexalith.EventStore.Contracts.Effects;
using Hexalith.EventStore.Middleware;
using Hexalith.EventStore.Server.Pipeline;
using Hexalith.EventStore.Server.Pipeline.Commands;
using Hexalith.EventStore.Validation;

using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

using NSubstitute;

using Shouldly;

namespace Hexalith.EventStore.Server.Tests.Controllers;

/// <summary>Ordinary command ingress cannot enter the trusted-effect identifier namespace.</summary>
public sealed class CommandsControllerTrustedEffectNamespaceTests
{
    /// <summary>A reserved message identifier or idempotency key is refused before gateway admission.</summary>
    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public async Task ReservedEffectIdentifierIsRejectedBeforeAdmission(bool reservedMessageId, bool reservedIdempotencyKey)
    {
        IRequestDispatcher requestDispatcher = Substitute.For<IRequestDispatcher>();
        CommandsController controller = CreateController(requestDispatcher);
        var identity = new EffectIdentity(
            "tenant-a", "works", "source-1", 1,
            EffectKindCatalog.DateResume, "works", "target-1", 0);
        string effectMessageId = EffectIdentityCodec.ComputeMessageId(identity);
        var request = new SubmitCommandRequest(
            MessageId: reservedMessageId ? effectMessageId : "message-1",
            Tenant: "tenant-a",
            Domain: "works",
            AggregateId: "target-1",
            CommandType: "ResumeWorkItem",
            Payload: JsonSerializer.SerializeToElement(new { }),
            CorrelationId: "correlation-1",
            IdempotencyKey: reservedIdempotencyKey ? effectMessageId : "message-1");

        IActionResult result = await controller.Submit(request, CancellationToken.None);

        _ = result.ShouldBeOfType<BadRequestObjectResult>();
        await requestDispatcher.DidNotReceiveWithAnyArgs().SendAsync<SubmitCommandResult>(default!, default);
    }

    /// <summary>The reserved prefix is invalid even when the suffix is not a complete effect ID.</summary>
    [Theory]
    [InlineData("wrk-short", null, "MessageId")]
    [InlineData("message-1", "wrk-", "IdempotencyKey")]
    public async Task IncompleteEffectIdentifiersFailValidationAndNeverReachDispatch(
        string messageId, string? key, string property)
    {
        var request = new SubmitCommandRequest(messageId, "tenant-a", "works", "target-1", "ResumeWorkItem",
            JsonSerializer.SerializeToElement(new { }), IdempotencyKey: key);
        var validation = new SubmitCommandRequestValidator().Validate(request);
        validation.Errors.ShouldContain(error => error.PropertyName == property);

        IRequestDispatcher requestDispatcher = Substitute.For<IRequestDispatcher>();
        IActionResult result = await CreateController(requestDispatcher).Submit(request, TestContext.Current.CancellationToken);
        result.ShouldBeOfType<BadRequestObjectResult>();
        requestDispatcher.ReceivedCalls().ShouldBeEmpty();
    }

    /// <summary>An ordinary identifier still reaches gateway admission.</summary>
    [Fact]
    public async Task OrdinaryIdentifierReachesAdmission()
    {
        IRequestDispatcher requestDispatcher = Substitute.For<IRequestDispatcher>();
        _ = requestDispatcher.SendAsync(Arg.Any<SubmitCommand>(), Arg.Any<CancellationToken>())
            .Returns(new SubmitCommandResult("correlation-1"));
        CommandsController controller = CreateController(requestDispatcher);
        var request = new SubmitCommandRequest(
            MessageId: "message-1",
            Tenant: "tenant-a",
            Domain: "works",
            AggregateId: "target-1",
            CommandType: "ResumeWorkItem",
            Payload: JsonSerializer.SerializeToElement(new { }),
            CorrelationId: "correlation-1",
            IdempotencyKey: "message-1");

        IActionResult result = await controller.Submit(request, CancellationToken.None);

        _ = result.ShouldBeOfType<AcceptedResult>();
        await requestDispatcher.Received(1).SendAsync(Arg.Any<SubmitCommand>(), Arg.Any<CancellationToken>());
    }

    private static CommandsController CreateController(IRequestDispatcher requestDispatcher)
    {
        ExtensionMetadataSanitizer sanitizer = new(Options.Create(new ExtensionMetadataOptions()));
        var controller = new CommandsController(requestDispatcher, sanitizer, NullLogger<CommandsController>.Instance, []);
        var httpContext = new DefaultHttpContext
        {
            User = new ClaimsPrincipal(new ClaimsIdentity([
                new Claim("sub", "system:agents"), new Claim("eventstore:tenant", "tenant-a")], "test")),
        };
        httpContext.Items[CorrelationIdMiddleware.HttpContextKey] = "correlation-1";
        httpContext.Request.Scheme = "https";
        httpContext.Request.Host = new HostString("localhost");
        controller.ControllerContext = new ControllerContext { HttpContext = httpContext };
        return controller;
    }
}
