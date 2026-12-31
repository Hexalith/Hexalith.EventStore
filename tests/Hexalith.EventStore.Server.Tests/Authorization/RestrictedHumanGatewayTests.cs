using Dapr.Actors;
using Dapr.Actors.Client;
using Hexalith.EventStore.Server.Tests.Commands;
using System.Security.Claims;
using System.Text.Json;

using Hexalith.EventStore.Authorization;
using Hexalith.EventStore.Contracts.Commands;
using Hexalith.EventStore.Contracts.Streams;
using Hexalith.EventStore.Controllers;
using Hexalith.EventStore.Server.Actors;
using Hexalith.EventStore.Server.Commands;
using Hexalith.EventStore.Server.Pipeline;
using Hexalith.EventStore.ServiceDefaults.Authentication;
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
    private static RestrictedHumanGateway Policy(bool current = true, bool twoStreams = false) => new(Guid.NewGuid(), "tenant", "ordinary",
        (_, _) => Task.FromResult(current), (_, domain, id, type, _) => (domain, id, type) == ("orders", "first", "Place"),
        (domain, id, type) => (domain, id, type) == ("orders", "first", "Place"),
        twoStreams ? [("orders", "first"), ("orders", "second")] : [("orders", "first")]);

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
    public async Task DedicatedHostStartsWithSharedInventoryAndAdditionalRestriction()
    {
        var builder = Microsoft.AspNetCore.Builder.WebApplication.CreateBuilder(new Microsoft.AspNetCore.Builder.WebApplicationOptions
        {
            EnvironmentName = "Development", Args = ["--urls=http://127.0.0.1:0"],
        });
        builder.Configuration["Authentication:JwtBearer:Issuer"] = "dedicated";
        builder.Configuration["Authentication:JwtBearer:Audience"] = "gateway";
        builder.Configuration["Authentication:JwtBearer:AllowedAlgorithms:0"] = "HS256";
        builder.Services.AddEventStoreHumanBearer();
        Policy().Register(builder.Services);
        await using var app = builder.Build();
        await app.StartAsync(TestContext.Current.CancellationToken);
        app.Services.GetRequiredService<JwtHostInventory>().Report.ShouldContainKey("Bearer/human-bearer");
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
            .Returns(call => new CommandProcessingResult(true) { StatusVersion = call.Arg<SubmitCommand>().StatusVersion });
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
        var owner = (await archive.ReadStatusOwnershipAsync("tenant", "id", token)).ShouldNotBeNull();
        var received = (await status.ObserveOwnedStatusAsync(owner, token)).Record.ShouldNotBeNull();
        (await status.ReadStatusAsync("tenant", "id", token)).ShouldBeNull();
        foreach (var expected in new[] { CommandStatus.Received, CommandStatus.Completed })
        {
            if (expected == CommandStatus.Completed)
                await status.WriteStatusAsync("tenant", CommandStatusOwnership.StatusAddress("id", owner.Version), received with { Status = expected }, token);
            var result = (await controller.GetStatus("id", token)).ShouldBeOfType<OkObjectResult>();
            result.Value.ShouldBeOfType<Hexalith.EventStore.Models.CommandStatusResponse>().Status.ShouldBe(expected.ToString());
        }
    }

    [Fact]
    public async Task FailedAdvisoryTransactionCannotAdvertisePollingOrCauseRedispatch()
    {
        var policy = Policy();
        var archive = Substitute.For<ICommandArchiveStore>();
        archive.WriteOwnedCommandAsync(Arg.Any<ArchivedCommand>(), Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromException<CommandStatusOwnership?>(new IOException("unavailable")));
        var status = new InMemoryCommandStatusStore();
        var router = Substitute.For<ICommandRouter>();
        router.RouteCommandAsync(Arg.Any<SubmitCommand>(), Arg.Any<CancellationToken>()).Returns(call => new CommandProcessingResult(true) { StatusVersion = call.Arg<SubmitCommand>().StatusVersion });
        var handler = new SubmitCommandHandler(status, archive, router, NullLogger<SubmitCommandHandler>.Instance);
        var mediator = Substitute.For<Hexalith.EventStore.Server.Pipeline.IRequestDispatcher>();
        var token = TestContext.Current.CancellationToken;
        mediator.SendAsync(Arg.Any<SubmitCommand>(), token).Returns(call => handler.Handle(call.Arg<SubmitCommand>(), token));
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
    public async Task MatchingEnrollmentAndPermissivePolicyCannotAuthorizeCurrentReceiptPolling()
    {
        var policy = new RestrictedHumanGateway(Guid.NewGuid(), "tenant", "operator",
            (_, _) => Task.FromResult(true), (_, _, _, _, _) => true, (_, _, _) => true, []);
        var archive = Substitute.For<ICommandArchiveStore>();
        var token = TestContext.Current.CancellationToken;
        var command = new ArchivedCommand("tenant", "party", "party-1", "RevokeHumanActorBinding",
            """{"bindingPurpose":"receipt-v1"}"""u8.ToArray(), null, DateTimeOffset.UtcNow, "id", "trace")
            { StatusEnrollment = policy.Enrollment };
        var owner = CommandStatusOwnership.Create(command, "tenant", "id", DateTimeOffset.UtcNow.AddMinutes(1),
            Guid.NewGuid()).ShouldNotBeNull();
        archive.ReadStatusOwnershipAsync("tenant", "id", token).Returns(owner);
        archive.ReadOwnedCommandAsync(owner, token).Returns(command);

        (await policy.CorrespondingAsync(archive, "tenant", "id", token)).ShouldBeNull();
        await archive.Received(1).ReadOwnedCommandAsync(owner, token);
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
            "trace", DateTimeOffset.UtcNow.AddMinutes(1), Guid.NewGuid()) { SchemaVersion = 1 };
        foreach (var missing in new CommandStatusOwnership?[] { null, owner with { SchemaVersion = 0 }, owner with { Enrollment = Guid.NewGuid() },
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
        status.ObserveOwnedStatusAsync(owner, token).Returns(CommandStatusObservation.Found(record with { Domain = "other" }),
            CommandStatusObservation.Found(record));
        (await controller.GetStatus("id", token)).ShouldNotBeOfType<OkObjectResult>();
        (await controller.GetStatus("id", token)).ShouldBeOfType<OkObjectResult>();
    }

    private static DefaultHttpContext Context(RestrictedHumanGateway policy, IServiceProvider services)
    {
        var http = new DefaultHttpContext
        {
            RequestServices = services,
            User = new ClaimsPrincipal(new ClaimsIdentity([new Claim("sub", "ordinary"), new Claim("eventstore:tenant", "tenant")], "Bearer")),
            RequestAborted = TestContext.Current.CancellationToken,
        };
        http.Features.Set(policy);
        return http;
    }

    private static async Task<IActionResult> SubmitAsync(HttpContext http, SubmitCommandHandler handler, string? key = null)
    {
        var mediator = Substitute.For<Hexalith.EventStore.Server.Pipeline.IRequestDispatcher>();
        mediator.SendAsync(Arg.Any<SubmitCommand>(), http.RequestAborted)
            .Returns(call => handler.Handle(call.Arg<SubmitCommand>(), http.RequestAborted));
        var controller = new CommandsController(mediator, new Hexalith.EventStore.Validation.ExtensionMetadataSanitizer(
            Options.Create(new Hexalith.EventStore.Configuration.ExtensionMetadataOptions())), NullLogger<CommandsController>.Instance)
        {
            ControllerContext = new ControllerContext { HttpContext = http },
        };
        return await controller.Submit(new SubmitCommandRequest("id", "tenant", "orders", "first", "Place",
            JsonSerializer.SerializeToElement(new { }), IdempotencyKey: key), http.RequestAborted);
    }

    private static Task<IActionResult> PollAsync(HttpContext http, ICommandStatusStore status, string messageId = "id")
    {
        http.Request.Headers["X-Hexalith-Tenant"] = "tenant";
        var controller = new CommandStatusController(status, NullLogger<CommandStatusController>.Instance)
        {
            ControllerContext = new ControllerContext { HttpContext = http },
        };
        return controller.GetStatus(messageId, http.RequestAborted);
    }

    private static async Task<string?> SeedAsync(RestrictedArchiveState state, Guid? enrollment, string id = "id")
    {
        var token = TestContext.Current.CancellationToken;
        var archived = new ArchivedCommand("tenant", "orders", "first", "Place", "{}"u8.ToArray(), null,
            DateTimeOffset.UtcNow, id, "trace") { StatusEnrollment = enrollment };
        string? version = null;
        string address = id;
        if (enrollment is null)
            await state.Archive.WriteCommandAsync("tenant", id, archived, token);
        else
        {
            var owner = (await state.Archive.WriteOwnedCommandAsync(archived, Guid.NewGuid(), token)).ShouldNotBeNull();
            version = owner.Version;
            address = CommandStatusOwnership.StatusAddress(id, version);
        }
        await state.Status.WriteStatusAsync("tenant", address,
            new CommandStatusRecord(CommandStatus.Completed, DateTimeOffset.UtcNow, "first", 1,
                null, null, null, id, "trace") { Domain = "orders" }, token);
        return version;
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    public async Task ReplacementAtEveryPollFetchRefusesStaleResultsWithoutReadingTheReplacement(int boundary)
    {
        var policy = Policy();
        var state = new RestrictedArchiveState();
        var replacement = new RestrictedArchiveState();
        await SeedAsync(state, policy.Enrollment);
        await SeedAsync(replacement, null);
        state.ReplaceAt(boundary, replacement);
        using var services = new ServiceCollection().AddSingleton<ICommandArchiveStore>(state.Archive).BuildServiceProvider();
        (await PollAsync(Context(policy, services), state.Status)).ShouldBeOfType<ForbidResult>();
        state.Reads.ShouldNotContain("tenant:id:command");
        state.Reads.ShouldNotContain("tenant:id:status");
        state.Reads.Count(k => k.EndsWith(":status", StringComparison.Ordinal)).ShouldBe(boundary > 3 ? 1 : 0);
        state.Reads.Count(k => k.Contains(":command:version:", StringComparison.Ordinal)).ShouldBe(boundary == 1 ? 0 : 1);
    }

    [Theory]
    [InlineData(true, "current")]
    [InlineData(false, "current")]
    [InlineData(true, "other")]
    [InlineData(false, "other")]
    [InlineData(true, "missing")]
    [InlineData(false, "missing")]
    [InlineData(true, "replaced")]
    [InlineData(false, "replaced")]
    public async Task ReplayAndReconciliationRequireTheExactExecutionBeforeStatus(bool reconcile, string version)
    {
        var policy = Policy();
        var state = new RestrictedArchiveState();
        string? original = await SeedAsync(state, version == "other" ? Guid.NewGuid() : policy.Enrollment);
        if (version == "replaced") await SeedAsync(state, policy.Enrollment);
        bool unrelated = version != "current";
        var token = TestContext.Current.CancellationToken;
        var router = Substitute.For<ICommandRouter>();
        var coordinator = Substitute.For<IIdempotencyAdmissionCoordinator>();
        var command = new SubmitCommand("new", "tenant", "orders", "first", "Place", "{}"u8.ToArray(),
            "new", "ordinary", IdempotencyKey: "key") { StatusEnrollment = policy.Enrollment };
        var accepted = new CommandProcessingResult(true, EventCount: 1) { StatusVersion = version == "missing" ? null : original };
        var context = new IdempotencyExecutionContext(1, "actor", 1, "key", "id", "trace",
            "tenant", "orders", "first", "Place", "proof");
        coordinator.AdmitAsync(command, token).Returns(new IdempotencyAdmissionSession("actor", 1,
            reconcile ? IdempotencyAdmissionDecision.UnknownProviderOutcome : IdempotencyAdmissionDecision.Replay,
            accepted, context, "id", "trace"));
        router.ReconcileFencedCommandAsync(Arg.Any<SubmitCommand>(), context, token)
            .Returns(new IdempotencyCheckResult(IdempotencyCheckOutcome.ExactTerminalDuplicate, accepted));
        var handler = new SubmitCommandHandler(state.Status, state.Archive, router, NullLogger<SubmitCommandHandler>.Instance, coordinator);
        var result = await handler.Handle(command, token);
        result.AcceptanceConfirmed.ShouldBeTrue();
        (result.Ownership is null).ShouldBe(unrelated);
        state.Reads.ShouldNotContain("tenant:id:command");
        state.Reads.ShouldNotContain("tenant:id:status");
        state.Reads.Any(k => k.EndsWith(":status", StringComparison.Ordinal)).ShouldBe(!unrelated);
        state.Reads.Any(k => k.Contains(":command:version:", StringComparison.Ordinal)).ShouldBe(!unrelated);
        await router.DidNotReceiveWithAnyArgs().RouteFencedCommandAsync(default!, default!, default);
    }

    [Fact]
    public async Task FailedOwnershipLookupReleasesTheReservationWithoutDispatch()
    {
        var token = TestContext.Current.CancellationToken;
        var state = new RestrictedArchiveState { BeforeFetch = _ => throw new IOException("unavailable") };
        var router = Substitute.For<ICommandRouter>();
        var coordinator = Substitute.For<IIdempotencyAdmissionCoordinator>();
        var command = new SubmitCommand("id", "tenant", "orders", "first", "Place", "{}"u8.ToArray(),
            "trace", "ordinary", IdempotencyKey: "key") { StatusEnrollment = Policy().Enrollment };
        var session = new IdempotencyAdmissionSession("actor", 1, IdempotencyAdmissionDecision.Execute,
            ExecutionMessageId: "id", ExecutionCorrelationId: "trace");
        coordinator.AdmitAsync(command, token).Returns(session);
        var handler = new SubmitCommandHandler(state.Status, state.Archive, router, NullLogger<SubmitCommandHandler>.Instance, coordinator);

        await Should.ThrowAsync<IOException>(() => handler.Handle(command, token));
        await coordinator.Received(1).MarkRecoveryAsync(session, IdempotencyAdmissionState.Recoverable, CancellationToken.None);
        await coordinator.DidNotReceiveWithAnyArgs().BeginAsync(default!, default!, default);
        await router.DidNotReceiveWithAnyArgs().RouteFencedCommandAsync(default!, default!, default);
    }

    [Fact]
    public async Task UnknownDispatchDoesNotPromiseAcceptancePollingOrRetry()
    {
        var state = new RestrictedArchiveState();
        var router = Substitute.For<ICommandRouter>();
        router.RouteCommandAsync(Arg.Any<SubmitCommand>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromException<CommandProcessingResult>(new IOException("protected")));
        var handler = new SubmitCommandHandler(state.Status, state.Archive, router, NullLogger<SubmitCommandHandler>.Instance);
        using var services = new ServiceCollection().AddSingleton<ICommandArchiveStore>(state.Archive).BuildServiceProvider();
        var http = Context(Policy(), services);
        var result = (await SubmitAsync(http, handler)).ShouldBeOfType<ObjectResult>();
        result.StatusCode.ShouldBe(503);
        JsonSerializer.Serialize(result.Value).ShouldBe("{\"outcome\":\"outcome-unknown\"}");
        http.Response.Headers.Location.Count.ShouldBe(0);
        http.Response.Headers.RetryAfter.Count.ShouldBe(0);
        state.Keys.ShouldBeEmpty();
        await router.Received(1).RouteCommandAsync(Arg.Any<SubmitCommand>(), Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData(0, "none")]
    [InlineData(1, "status")]
    [InlineData(2, "status")]
    [InlineData(1, "metadata")]
    [InlineData(2, "payload")]
    [InlineData(2, "poll")]
    [InlineData(2, "page")]
    [InlineData(2, "route")]
    [InlineData(2, "replay")]
    [InlineData(2, "sequence")]
    public async Task OnlyTheApprovedObserverCanReadBothCompleteCalibratedStarts(int suppressStart, string fault)
    {
        var run = Guid.NewGuid();
        var observer = new ClaimsPrincipal(new ClaimsIdentity([new Claim("sub", "approved")], "operator"));
        var other = new ClaimsPrincipal(new ClaimsIdentity([new Claim("sub", "other")], "operator"));
        var ui = new ClaimsPrincipal(new ClaimsIdentity([new Claim("sub", "approved"), new Claim("eventstore:surface", "ui")], "operator"));
        var collector = new RestrictedGatewayRun(run, "approved",
            (principal, selected) => principal.Identity?.AuthenticationType == "operator" && selected == run);
        for (int start = 1; start <= 2; start++)
        {
            string failure = start == suppressStart ? fault : "none";
            var policy = Policy(twoStreams: true);
            var state = new RestrictedArchiveState();
            using var services = new ServiceCollection().AddSingleton<ICommandArchiveStore>(state.Archive).BuildServiceProvider();
            var actors = Substitute.For<IActorProxyFactory>();
            var actor = Substitute.For<IAggregateActor>();
            actors.CreateActorProxy<IAggregateActor>(Arg.Any<ActorId>(), "AggregateActor", Arg.Any<ActorProxyOptions?>()).Returns(actor);
            var second = Substitute.For<IAggregateActor>();
            actors.CreateActorProxy<IAggregateActor>(Arg.Is<ActorId>(id => id.GetId() == "tenant:orders:second"),
                "AggregateActor", Arg.Any<ActorProxyOptions?>()).Returns(second);
            second.GetStreamMetadataAsync().Returns(new AggregateStreamMetadata(true, 1));
            second.ReadEventsRangeAsync(0, null, 101).Returns(Array.Empty<Server.Events.EventEnvelope>());
            long head = 0;
            actor.GetStreamMetadataAsync().Returns(_ => new AggregateStreamMetadata(head > 0, head));
            actor.ReadEventsRangeAsync(0, null, 101).Returns(Array.Empty<Server.Events.EventEnvelope>());
            actor.ProcessCommandAsync(Arg.Any<CommandEnvelope>()).Returns(async call =>
            {
                var bytes = JsonSerializer.SerializeToUtf8Bytes(call.Arg<CommandEnvelope>());
                var envelope = JsonSerializer.Deserialize<CommandEnvelope>(bytes).ShouldNotBeNull();
                head += 2;
                string address = CommandStatusOwnership.StatusAddress(envelope.MessageId, envelope.StatusVersion);
                await state.Status.WriteStatusAsync("tenant", address,
                    new CommandStatusRecord(CommandStatus.Completed, DateTimeOffset.UtcNow, "first",
                        2, null, null, null, envelope.MessageId, envelope.CorrelationId) { Domain = "orders" },
                    TestContext.Current.CancellationToken);
                return new CommandProcessingResult(true, EventCount: 2) { StatusVersion = envelope.StatusVersion };
            });

            var router = new CommandRouter(actors, NullLogger<CommandRouter>.Instance);
            var handler = new SubmitCommandHandler(state.Status, state.Archive, router, NullLogger<SubmitCommandHandler>.Instance);
            if (failure == "sequence")
            {
                Should.Throw<InvalidOperationException>(() => policy.EnableObservation(collector, start,
                    [RestrictedGatewayCase.Submit, RestrictedGatewayCase.Poll, RestrictedGatewayCase.Page], actors));
                collector.ReadStart(observer, 1).ShouldBeNull();
                return;
            }
            var scope = policy.EnableObservation(collector, start,
                [RestrictedGatewayCase.Submit, RestrictedGatewayCase.Poll, RestrictedGatewayCase.Page, RestrictedGatewayCase.Deny, RestrictedGatewayCase.Replay],
                actors);
            await scope.MeasureAsync(1, Context(policy, services), async http =>
            {
                var response = (await SubmitAsync(http, handler)).ShouldBeOfType<AcceptedResult>();
                http.Response.StatusCode = response.StatusCode!.Value;
                if (failure == "metadata") RestrictedGatewayCounters.Current!.Metadata--;
                if (failure == "payload") RestrictedGatewayCounters.Current!.Payload--;
                if (failure == "route")
                    http.SetEndpoint(new Endpoint(null, new EndpointMetadataCollection(new ControllerActionDescriptor
                    {
                        MethodInfo = typeof(CommandsController).GetMethod(nameof(CommandsController.SubmitWorkload))!,
                    }), "wrong route"));
            });
            collector.Read(observer).ShouldBeNull();
            if (failure is "metadata" or "payload" or "route")
            {
                await Should.ThrowAsync<InvalidOperationException>(() => scope.MeasureAsync(2, Context(policy, services), _ => Task.CompletedTask));
                return;
            }
            bool unrelated = failure == "poll";
            if (unrelated) await SeedAsync(state, policy.Enrollment, "other");
            await scope.MeasureAsync(2, Context(policy, services), async http =>
            {
                var response = (await PollAsync(http, state.Status, unrelated ? "other" : "id")).ShouldBeOfType<OkObjectResult>();
                http.Response.StatusCode = response.StatusCode!.Value;
                if (failure == "status") RestrictedGatewayCounters.Current!.Status--;
            });
            if (failure is "status" or "poll")
            {
                collector.Read(observer).ShouldBeNull();
                collector.ReadStart(observer, 1).ShouldBeNull();
                await Should.ThrowAsync<InvalidOperationException>(() => scope.MeasureAsync(3, Context(policy, services), _ => Task.CompletedTask));
                return;
            }

            string target = failure == "page" ? "second" : "first";
            var tenant = Substitute.For<Hexalith.EventStore.Authorization.ITenantValidator>();
            var rbac = Substitute.For<IRbacValidator>();
            tenant.ValidateAsync(Arg.Any<ClaimsPrincipal>(), "tenant", Arg.Any<CancellationToken>(), target).Returns(TenantValidationResult.Allowed);
            rbac.ValidateAsync(Arg.Any<ClaimsPrincipal>(), "tenant", "orders", "StreamRead", "replay",
                Arg.Any<CancellationToken>(), target).Returns(RbacValidationResult.Allowed);
            await scope.MeasureAsync(3, Context(policy, services), async http =>
            {
                var controller = new StreamsController(actors, tenant, rbac, NullLogger<StreamsController>.Instance)
                    { ControllerContext = new ControllerContext { HttpContext = http } };
                var response = (await controller.ReadStreamAsync(new StreamReadRequest("tenant", "orders", target),
                    http.RequestAborted)).ShouldBeOfType<OkObjectResult>();
                http.Response.StatusCode = response.StatusCode!.Value;
            });
            if (failure == "page")
            {
                await Should.ThrowAsync<InvalidOperationException>(() => scope.MeasureAsync(4, Context(policy, services), _ => Task.CompletedTask));
                return;
            }
            await scope.MeasureAsync(4, Context(policy, services), async http =>
            {
                (await PollAsync(http, state.Status, "unrelated")).ShouldBeOfType<ForbidResult>();
                http.Response.StatusCode = 403;
            });
            string replayId = failure == "replay" ? "other" : "id";
            if (failure == "replay") await SeedAsync(state, policy.Enrollment, replayId);
            var prior = (await state.Archive.ReadStatusOwnershipAsync("tenant", replayId, TestContext.Current.CancellationToken)).ShouldNotBeNull();
            var coordinator = Substitute.For<IIdempotencyAdmissionCoordinator>();
            coordinator.AdmitAsync(Arg.Any<SubmitCommand>(), Arg.Any<CancellationToken>()).Returns(new IdempotencyAdmissionSession(
                "actor", 1, IdempotencyAdmissionDecision.Replay, new CommandProcessingResult(true) { StatusVersion = prior.Version },
                ExecutionMessageId: replayId, ExecutionCorrelationId: prior.CorrelationId));
            var replay = new SubmitCommandHandler(state.Status, state.Archive, router, NullLogger<SubmitCommandHandler>.Instance, coordinator);
            await scope.MeasureAsync(5, Context(policy, services), async http =>
            {
                var response = (await SubmitAsync(http, replay, "key")).ShouldBeOfType<AcceptedResult>();
                http.Response.StatusCode = response.StatusCode!.Value;
            });
            if (failure == "replay")
            {
                collector.ReadStart(observer, 1).ShouldBeNull();
                collector.Read(observer).ShouldBeNull();
                return;
            }
            collector.Read(ui).ShouldBeNull();
            collector.Read(other).ShouldBeNull();
            if (start == 1)
            {
                collector.Read(observer).ShouldBeNull();
                collector.ReadStart(observer, 1).ShouldNotBeNull().Count.ShouldBe(5);
                continue;
            }

            var reports = collector.Read(observer).ShouldNotBeNull();
            reports.Count.ShouldBe(10);
            foreach (var group in reports.GroupBy(r => r.Start))
            {
                var rows = group.ToArray();
                rows[0].Appends.ShouldBe(2);
                rows[0].Dispatches.ShouldBe(1);
                rows[1].MetadataReads.ShouldBe(3);
                rows[1].PayloadReads.ShouldBe(1);
                rows[1].StatusReads.ShouldBe(1);
                rows[2].StreamReads.ShouldBe(1);
                rows[3].MetadataReads.ShouldBe(1);
                rows[3].PayloadReads.ShouldBe(0);
                rows[3].StatusReads.ShouldBe(0);
                rows[3].HeadsEqual.All(equal => equal).ShouldBeTrue();
                rows[4].Dispatches.ShouldBe(0);
                rows[4].MetadataReads.ShouldBe(5);
            }
            string json = JsonSerializer.Serialize(reports);
            foreach (string forbidden in new[] { "ordinary", "approved", "orders", "first", policy.Enrollment.ToString() })
                json.ShouldNotContain(forbidden);
        }
    }

    [Fact]
    public async Task PipelineReceivesLinkedCancellationAndCannotOutliveTheObservationBudget()
    {
        var actors = Substitute.For<IActorProxyFactory>();
        var actor = Substitute.For<IAggregateActor>();
        actors.CreateActorProxy<IAggregateActor>(Arg.Any<ActorId>(), "AggregateActor", Arg.Any<ActorProxyOptions?>()).Returns(actor);
        actor.GetStreamMetadataAsync().Returns(new AggregateStreamMetadata(true, 1));
        var scope = Policy().EnableObservation(new RestrictedGatewayRun(Guid.NewGuid(), "operator", (_, _) => true), 1,
            [RestrictedGatewayCase.Submit, RestrictedGatewayCase.Poll, RestrictedGatewayCase.Page], actors);
        using var original = new CancellationTokenSource();
        var http = new DefaultHttpContext { RequestAborted = original.Token };
        var blocked = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        CancellationToken observed = default;
        try
        {
            var measurement = scope.MeasureAsync(1, http, context =>
            {
                observed = context.RequestAborted;
                original.Cancel();
                return blocked.Task;
            });
            await Should.ThrowAsync<InvalidOperationException>(() => measurement.WaitAsync(TimeSpan.FromSeconds(2), TestContext.Current.CancellationToken));
            observed.ShouldNotBe(original.Token);
            observed.IsCancellationRequested.ShouldBeTrue();
            http.RequestAborted.ShouldBe(original.Token);
        }
        finally { blocked.SetResult(); }
    }

    [Fact]
    public async Task MissingHeadWithholdsObservationWithoutInvokingPipelineOrLeakingDiagnostics()
    {
        var actors = Substitute.For<IActorProxyFactory>();
        var actor = Substitute.For<IAggregateActor>();
        actors.CreateActorProxy<IAggregateActor>(Arg.Any<ActorId>(), "AggregateActor", Arg.Any<ActorProxyOptions?>()).Returns(actor);
        actor.GetStreamMetadataAsync().Returns(Task.FromException<AggregateStreamMetadata>(new IOException("private details")));
        var scope = Policy().EnableObservation(new RestrictedGatewayRun(Guid.NewGuid(), "operator", (_, _) => true), 1,
            [RestrictedGatewayCase.Submit, RestrictedGatewayCase.Poll, RestrictedGatewayCase.Page], actors);
        bool ran = false;
        var failure = await Should.ThrowAsync<InvalidOperationException>(() => scope.MeasureAsync(1, new DefaultHttpContext(), _ =>
        {
            ran = true;
            return Task.CompletedTask;
        }));
        ran.ShouldBeFalse();
        failure.ToString().ShouldNotContain("private details");
    }

    [Fact]
    public void ActorTransportPreservesThePrivateVersionAndReceiptOnlyInspection()
    {
        var command = new SubmitCommand("id", "tenant", "orders", "first", "Place", "{}"u8.ToArray(),
            "trace", "ordinary") { StatusEnrollment = Guid.NewGuid(), StatusVersion = new string('A', 64) };
        var fence = new IdempotencyExecutionContext(1, "actor", 1, "key", "id", "trace",
            "tenant", "orders", "first", "Place", "proof");
        var request = new FencedCommandEnvelope(command.ToCommandEnvelope(), fence) { ReceiptOnly = true };
        var serializer = new System.Runtime.Serialization.DataContractSerializer(typeof(FencedCommandEnvelope));
        using var buffer = new MemoryStream();
        serializer.WriteObject(buffer, request);
        buffer.Position = 0;
        var copy = serializer.ReadObject(buffer).ShouldBeOfType<FencedCommandEnvelope>();
        copy.Command.StatusVersion.ShouldBe(command.StatusVersion);
        copy.ReceiptOnly.ShouldBeTrue();
        JsonSerializer.Serialize((command with { StatusVersion = null }).ToCommandEnvelope()).ShouldNotContain("StatusVersion");
        var duplicate = new CommandProcessingResult(true) { ExistingExecution = true, StatusVersion = command.StatusVersion };
        JsonSerializer.Deserialize<CommandProcessingResult>(JsonSerializer.Serialize(duplicate)).ShouldBe(duplicate);
        var results = new System.Runtime.Serialization.DataContractSerializer(typeof(CommandProcessingResult));
        buffer.SetLength(0);
        results.WriteObject(buffer, duplicate);
        buffer.Position = 0;
        results.ReadObject(buffer).ShouldBe(duplicate);
        var now = DateTimeOffset.UtcNow;
        var record = IdempotencyRecord.FromResult(new CommandProcessingIdentity("id", "id", "Place"), duplicate,
            now, now.AddMinutes(1), IdempotencyRecordDisposition.Terminal);
        JsonSerializer.Deserialize<IdempotencyRecord>(JsonSerializer.Serialize(record)).ShouldNotBeNull()
            .ToResult().StatusVersion.ShouldBe(command.StatusVersion);
        JsonSerializer.Serialize(new CommandProcessingResult(true)).ShouldNotContain("StatusVersion");
    }

    [Fact]
    public async Task CachedAcceptanceCannotClaimAnOrdinaryExecution()
    {
        var state = new RestrictedArchiveState();
        await SeedAsync(state, null);
        var router = Substitute.For<ICommandRouter>();
        router.RouteCommandAsync(Arg.Any<SubmitCommand>(), Arg.Any<CancellationToken>())
            .Returns(new CommandProcessingResult(true) { ExistingExecution = true });
        var handler = new SubmitCommandHandler(state.Status, state.Archive, router, NullLogger<SubmitCommandHandler>.Instance);
        using var services = new ServiceCollection().AddSingleton<ICommandArchiveStore>(state.Archive).BuildServiceProvider();
        var http = Context(Policy(), services);
        var result = (await SubmitAsync(http, handler)).ShouldBeOfType<AcceptedResult>();
        JsonSerializer.Serialize(result.Value).ShouldBe("{\"outcome\":\"accepted-status-unavailable\"}");
        state.Reads.Single().ShouldBe("tenant:id:command:status-owner");
        state.Keys.ShouldNotContain("tenant:id:command:status-owner");
        http.Response.Headers.Location.Count.ShouldBe(0);
        http.Response.Headers.RetryAfter.Count.ShouldBe(0);
    }

    [Theory]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    public async Task ReplayReplacementNeverReadsOrdinaryStatusOrReturnsStalePayload(int boundary)
    {
        var policy = Policy();
        var state = new RestrictedArchiveState();
        var replacement = new RestrictedArchiveState();
        string? version = await SeedAsync(state, policy.Enrollment);
        await SeedAsync(replacement, null);
        state.ReplaceAt(boundary, replacement);
        var token = TestContext.Current.CancellationToken;
        var command = new SubmitCommand("other", "tenant", "orders", "first", "Place", "{}"u8.ToArray(),
            "other", "ordinary", IdempotencyKey: "key") { StatusEnrollment = policy.Enrollment };
        var coordinator = Substitute.For<IIdempotencyAdmissionCoordinator>();
        coordinator.AdmitAsync(command, token).Returns(new IdempotencyAdmissionSession("actor", 1,
            IdempotencyAdmissionDecision.Replay, new CommandProcessingResult(true, ResultPayload: "private") { StatusVersion = version },
            ExecutionMessageId: "id", ExecutionCorrelationId: "trace"));
        var handler = new SubmitCommandHandler(state.Status, state.Archive, Substitute.For<ICommandRouter>(),
            NullLogger<SubmitCommandHandler>.Instance, coordinator);
        var result = await handler.Handle(command, token);
        result.Ownership.ShouldBeNull();
        result.ResultPayload.ShouldBeNull();
        state.Reads.ShouldNotContain("tenant:id:command");
        state.Reads.ShouldNotContain("tenant:id:status");
    }
}
