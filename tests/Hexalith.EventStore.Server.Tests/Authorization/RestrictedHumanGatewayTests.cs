using System.Security.Claims;
using System.Text.Json;

using Hexalith.EventStore.Authorization;
using Hexalith.EventStore.Contracts.Commands;
using Hexalith.EventStore.Contracts.Streams;
using Hexalith.EventStore.Controllers;
using Hexalith.EventStore.Server.Actors;
using Hexalith.EventStore.Server.Commands;
using Hexalith.EventStore.Server.Pipeline;
using Hexalith.EventStore.Testing.Fakes;
using Hexalith.EventStore.Server.Pipeline.Commands;
using Hexalith.EventStore.Tests.Shared;

using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

using NSubstitute;

using Shouldly;

namespace Hexalith.EventStore.Server.Tests.Authorization;

public sealed class RestrictedHumanGatewayTests
{
    private static RestrictedHumanGateway Policy(bool current = true) => new(Guid.NewGuid(), "tenant", "ordinary",
        (_, _) => Task.FromResult(current), (_, domain, id, type, _) => (domain, id, type) == ("orders", "first", "Place"),
        (domain, id, type) => (domain, id, type) == ("orders", "first", "Place"), [("orders", "first")]);

    [Theory]
    [InlineData("ordinary", "ui", true, true, true)]
    [InlineData("ordinary", "agent", true, true, false)]
    [InlineData("ordinary", "ui", false, true, false)]
    [InlineData("ordinary", "ui", true, false, false)]
    [InlineData("another", "ui", true, true, false)]
    [InlineData("ordinary", null, true, true, false)]
    public async Task OnlyCurrentHumanOnPublicRoutesGetsTheRestriction(string subject, string? surface,
        bool current, bool humanRoute, bool allowed)
    {
        TokenValidatedContext context = await HumanClaimsFixtures.ValidateShapeAsync(JsonSerializer.Serialize(
            new Dictionary<string, object> { ["sub"] = subject, ["eventstore:tenant"] = "tenant",
                ["eventstore:domain"] = "orders", ["eventstore:permission"] = "Place",
                ["exp"] = DateTimeOffset.UtcNow.AddMinutes(2).ToUnixTimeSeconds() }));
        if (surface is not null) ((ClaimsIdentity)context.Principal!.Identity!).AddClaim(new("eventstore:surface", surface));
        var descriptor = new ControllerActionDescriptor
        {
            MethodInfo = typeof(CommandsController).GetMethod(humanRoute ? nameof(CommandsController.Submit)
                : nameof(CommandsController.SubmitWorkload))!,
        };
        context.HttpContext.SetEndpoint(new Endpoint(null, new EndpointMetadataCollection(descriptor), "test"));
        var services = new ServiceCollection();
        var policy = Policy(current);
        policy.Register(services);
        using var provider = services.BuildServiceProvider();
        var options = provider.GetRequiredService<IOptionsMonitor<JwtBearerOptions>>().Get("Bearer");
        await options.Events.TokenValidated(context);
        (context.HttpContext.Features.Get<RestrictedHumanGateway>() == policy).ShouldBe(allowed);
        if (allowed)
        {
            context.HttpContext.Request.Headers["X-Hexalith-Surface"] = "ui";
            (await policy.AuthorizeAsync(context)).ShouldBeFalse();
            context.HttpContext.Request.Headers.Clear();
            ((ClaimsIdentity)context.Principal!.Identity!).AddClaim(new("eventstore:surface", "ui"));
            (await policy.AuthorizeAsync(context)).ShouldBeFalse();
        }
    }

    [Fact]
    public void ChecksCommandsAndExactStreamTargets()
    {
        var policy = Policy();
        var submit = new SubmitCommandRequest("id", "tenant", "orders", "first", "Place", JsonSerializer.SerializeToElement(new { }));
        policy.Allows(submit).ShouldBeTrue();
        policy.Allows(submit with { Tenant = "elsewhere" }).ShouldBeFalse();
        policy.Allows(submit with { CommandType = "Other" }).ShouldBeFalse();
        policy.Allows(submit with { Extensions = [] }).ShouldBeFalse();
        var read = new StreamReadRequest("tenant", "orders", "first");
        policy.Allows(read).ShouldBeTrue();
        policy.Allows(read with { AggregateId = null }).ShouldBeFalse();
        policy.Allows(read with { AggregateId = "second" }).ShouldBeFalse();
        policy.Allows(read with { ProjectionName = "all" }).ShouldBeFalse();
        policy.Allows(read with { RequireNativeProof = true }).ShouldBeFalse();
    }

    [Fact]
    public async Task EnrolledSubmissionCanPollReceivedAndCompletedFromTheHandlerStores()
    {
        var policy = Policy();
        var archive = new InMemoryCommandArchiveStore();
        var status = new InMemoryCommandStatusStore();
        var router = Substitute.For<ICommandRouter>();
        router.RouteCommandAsync(Arg.Any<SubmitCommand>(), Arg.Any<CancellationToken>())
            .Returns(new CommandProcessingResult(true));
        var handler = new SubmitCommandHandler(status, archive, router, NullLogger<SubmitCommandHandler>.Instance);
        var command = new SubmitCommand("id", "tenant", "orders", "first", "Place", "{}"u8.ToArray(), "trace", "ordinary")
            { StatusEnrollment = policy.Enrollment };
        var token = TestContext.Current.CancellationToken;
        await handler.Handle(command, token);
        using var provider = new ServiceCollection().AddSingleton<ICommandArchiveStore>(archive).BuildServiceProvider();
        var http = new DefaultHttpContext
        {
            RequestServices = provider,
            User = new ClaimsPrincipal(new ClaimsIdentity([new Claim("eventstore:tenant", "tenant")], "Bearer")),
        };
        http.Features.Set(policy);
        http.Request.Headers["X-Hexalith-Tenant"] = "tenant";
        var controller = new CommandStatusController(status, NullLogger<CommandStatusController>.Instance)
        {
            ControllerContext = new ControllerContext { HttpContext = http },
        };
        var received = (await status.ReadStatusAsync("tenant", "id", token)).ShouldNotBeNull();
        foreach (var expected in new[] { CommandStatus.Received, CommandStatus.Completed })
        {
            if (expected == CommandStatus.Completed)
                await status.WriteStatusAsync("tenant", "id", received with { Status = expected }, token);
            var result = (await controller.GetStatus("id", token)).ShouldBeOfType<OkObjectResult>();
            result.Value.ShouldBeOfType<Hexalith.EventStore.Models.CommandStatusResponse>().Status.ShouldBe(expected.ToString());
        }
    }

    [Fact]
    public async Task FailedAdvisoryTransactionCannotAdvertisePollingOrCauseRedispatch()
    {
        var policy = Policy();
        var archive = Substitute.For<ICommandArchiveStore>();
        archive.WriteCommandAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<ArchivedCommand>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromException(new IOException("unavailable")));
        var status = new InMemoryCommandStatusStore();
        var router = Substitute.For<ICommandRouter>();
        router.RouteCommandAsync(Arg.Any<SubmitCommand>(), Arg.Any<CancellationToken>()).Returns(new CommandProcessingResult(true));
        var handler = new SubmitCommandHandler(status, archive, router, NullLogger<SubmitCommandHandler>.Instance);
        var mediator = Substitute.For<MediatR.IMediator>();
        var token = TestContext.Current.CancellationToken;
        mediator.Send(Arg.Any<SubmitCommand>(), token).Returns(call => handler.Handle(call.Arg<SubmitCommand>(), token));
        using var provider = new ServiceCollection().AddSingleton(archive).BuildServiceProvider();
        var http = new DefaultHttpContext
        {
            RequestServices = provider,
            User = new ClaimsPrincipal(new ClaimsIdentity([new Claim("sub", "ordinary"), new Claim("eventstore:tenant", "tenant")], "Bearer")),
        };
        http.Features.Set(policy);
        var controller = new CommandsController(mediator, new Hexalith.EventStore.Validation.ExtensionMetadataSanitizer(
            Options.Create(new Hexalith.EventStore.Configuration.ExtensionMetadataOptions())), NullLogger<CommandsController>.Instance)
        {
            ControllerContext = new ControllerContext { HttpContext = http },
        };
        var accepted = (await controller.Submit(new SubmitCommandRequest("id", "tenant", "orders", "first", "Place",
            JsonSerializer.SerializeToElement(new { })), token)).ShouldBeOfType<AcceptedResult>();
        JsonSerializer.SerializeToElement(accepted.Value).GetProperty("outcome").GetString().ShouldBe("accepted-status-unavailable");
        http.Response.Headers.Location.Count.ShouldBe(0);
        http.Response.Headers.RetryAfter.Count.ShouldBe(0);
        await router.Received(1).RouteCommandAsync(Arg.Any<SubmitCommand>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task PollRequiresMatchingArchiveBeforeReadingStatus()
    {
        var policy = Policy();
        var archive = Substitute.For<ICommandArchiveStore>();
        var status = Substitute.For<ICommandStatusStore>();
        using var provider = new ServiceCollection().AddSingleton(archive).BuildServiceProvider();
        var http = new DefaultHttpContext
        {
            RequestServices = provider,
            User = new ClaimsPrincipal(new ClaimsIdentity([new Claim("eventstore:tenant", "tenant")], "Bearer")),
        };
        http.Features.Set(policy);
        http.Request.Headers["X-Hexalith-Tenant"] = "tenant";
        var controller = new CommandStatusController(status, NullLogger<CommandStatusController>.Instance)
        {
            ControllerContext = new ControllerContext { HttpContext = http },
        };
        var command = new SubmitCommand("id", "tenant", "orders", "first", "Place", "{}"u8.ToArray(), "trace", "ordinary");
        var accepted = (command with { StatusEnrollment = policy.Enrollment }).ToArchivedCommand();
        accepted.ToSubmitCommand("trace", "tenant").StatusEnrollment.ShouldBeNull();
        var token = TestContext.Current.CancellationToken;
        var owner = new CommandStatusOwnership(policy.Enrollment, "tenant", "id", "orders", "first", "Place",
            "trace", DateTimeOffset.UtcNow.AddMinutes(1), Guid.NewGuid());
        foreach (var missing in new CommandStatusOwnership?[] { null, owner with { Enrollment = Guid.NewGuid() },
            owner with { ArchiveId = Guid.Empty }, owner with { Domain = "other" }, owner with { AggregateId = "other" },
            owner with { CommandType = "Other" }, owner with { Tenant = "other" }, owner with { MessageId = "other" }, owner with { Domain = "" },
            owner with { AggregateId = "" }, owner with { CorrelationId = "" }, owner with { CommandType = "" },
            owner with { ExpiresAt = DateTimeOffset.UtcNow } })
        {
            archive.ReadStatusOwnershipAsync("tenant", "id", token).Returns(missing);
            (await controller.GetStatus("id", token)).ShouldBeOfType<ForbidResult>();
        }
        archive.ReadStatusOwnershipAsync("tenant", "id", token)
            .Returns(Task.FromException<CommandStatusOwnership?>(new IOException("unavailable")));
        (await controller.GetStatus("id", token)).ShouldBeOfType<ForbidResult>();
        await archive.DidNotReceiveWithAnyArgs().ReadOwnedCommandAsync(default!, default);
        await archive.DidNotReceiveWithAnyArgs().ReadCommandAsync(default!, default!, default);
        await status.DidNotReceiveWithAnyArgs().ReadStatusAsync(default!, default!, default);

        archive.ReadStatusOwnershipAsync("tenant", "id", token).Returns(owner);
        foreach (ArchivedCommand? denied in new ArchivedCommand?[] { null, command.ToArchivedCommand(),
            accepted with { StatusEnrollment = Guid.NewGuid() }, accepted with { MessageId = "other" },
            accepted with { Domain = "other" }, accepted with { CorrelationId = "other" },
            accepted with { AggregateId = "other" }, accepted with { CommandType = "Other" } })
        {
            archive.ReadOwnedCommandAsync(owner, token).Returns(denied);
            (await controller.GetStatus("id", token)).ShouldBeOfType<ForbidResult>();
        }

        await status.DidNotReceiveWithAnyArgs().ReadStatusAsync(default!, default!, default);
        archive.ReadOwnedCommandAsync(owner, token).Returns(accepted);
        archive.ReadStatusOwnershipAsync("tenant", "id", token).Returns(owner, owner with { ArchiveId = Guid.NewGuid() });
        (await controller.GetStatus("id", token)).ShouldBeOfType<ForbidResult>();
        await status.DidNotReceiveWithAnyArgs().ReadStatusAsync(default!, default!, default);
        archive.ReadStatusOwnershipAsync("tenant", "id", token).Returns(owner);
        var record = new CommandStatusRecord(CommandStatus.Completed, DateTimeOffset.UtcNow, "first", 1,
            null, null, null, "id", "trace") { Domain = "orders" };
        status.ReadStatusAsync("tenant", "id", token).Returns(record with { Domain = "other" }, record);
        (await controller.GetStatus("id", token)).ShouldNotBeOfType<OkObjectResult>();
        (await controller.GetStatus("id", token)).ShouldBeOfType<OkObjectResult>();
    }
}
