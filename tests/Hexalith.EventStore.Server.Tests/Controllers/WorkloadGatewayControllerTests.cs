using System.Security.Claims;
using System.Security.Cryptography;
using System.Text.Json;

using Dapr.Actors.Client;

using Hexalith.EventStore.Authorization;
using Hexalith.EventStore.Authentication;
using Hexalith.EventStore.Configuration;
using Hexalith.EventStore.Controllers;
using Hexalith.EventStore.Contracts.Commands;
using Hexalith.EventStore.Contracts.Streams;
using Hexalith.EventStore.Client.Gateway;
using Hexalith.EventStore.Server.Actors;
using Hexalith.EventStore.Server.Pipeline.Commands;
using Hexalith.EventStore.Server.Tests.Fakes;
using Hexalith.EventStore.ServiceDefaults.Authentication;
using Hexalith.EventStore.Testing.Fakes;
using Hexalith.EventStore.Validation;

using Hexalith.EventStore.Server.Pipeline;

using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

using NSubstitute;

using Shouldly;

namespace Hexalith.EventStore.Server.Tests.Controllers;

public sealed class WorkloadGatewayControllerTests
{
    [Fact]
    public async Task ExplicitRetryRequiresTheBoundWorkloadAndOnlyTheVersionedOperation()
    {
        IRequestDispatcher mediator = Substitute.For<IRequestDispatcher>();
        mediator.SendAsync(Arg.Any<SubmitCommand>(), Arg.Any<CancellationToken>())
            .Returns(new SubmitCommandResult("original", MessageId: "successor"));
        SubmitCommandRequest request = WorkloadRetry.Request(CommandRequest());
        CommandsController controller = CommandController(mediator, "tenant-a", "operator-1");
        CancellationToken token = TestContext.Current.CancellationToken;
        (await controller.SubmitWorkload(request, token)).ShouldBeOfType<AcceptedResult>();
        (await CommandController(mediator, "tenant-a").SubmitWorkload(request, token)).ShouldBeOfType<ForbidResult>();
        (await controller.SubmitWorkload(request with { IdempotencyKey = "other" }, token)).ShouldBeOfType<ForbidResult>();
        (await controller.SubmitWorkload(request with
        {
            Extensions = new() { [WorkloadRetry.ExtensionKey] = "retry-v2" },
        }, token)).ShouldBeOfType<ForbidResult>();
        (await controller.SubmitWorkload(request with
        {
            Extensions = new() { [WorkloadRetry.ExtensionKey] = WorkloadRetry.Retry, ["eligible"] = "true" },
        }, token)).ShouldBeOfType<ForbidResult>();
        await mediator.Received(1).SendAsync(Arg.Is<SubmitCommand>(c => c.Extensions!.Count == 3
            && c.Extensions[WorkloadRetry.ExtensionKey] == WorkloadRetry.Retry
            && c.Extensions[EventStoreGatewayVerifiedOrigin.ActorExtensionKey] == "operator-1"), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task WorkloadActorBindingReachesDeclaredIntentAndActorlessCallsReject()
    {
        var registry = new Hexalith.EventStore.Server.Commands.IdempotencyIntentAdapterRegistry(
            Hexalith.Tenants.Server.Routing.TenantIntentAdapters.Create(), new());
        var intents = new List<byte[]>();
        IRequestDispatcher mediator = Substitute.For<IRequestDispatcher>();
        mediator.SendAsync(Arg.Any<SubmitCommand>(), Arg.Any<CancellationToken>()).Returns(call =>
        {
            intents.Add(registry.Resolve(call.Arg<SubmitCommand>()).CanonicalIntent);
            return new SubmitCommandResult("correlation-1");
        });
        foreach (string actor in new[] { "operator-1", "operator-2" })
        {
            CommandsController controller = CommandController(mediator, "tenant-a", actor);
            ClaimsIdentity identity = (ClaimsIdentity)controller.User.Identity!;
            identity.RemoveClaim(identity.FindFirst(EventStoreWorkloadAuthenticationDefaults.DomainBindingClaimType)!);
            identity.AddClaim(new(EventStoreWorkloadAuthenticationDefaults.DomainBindingClaimType, "global-administrators"));
            (await controller.SubmitWorkload(SubjectSensitiveRequest() with { Extensions = null }, TestContext.Current.CancellationToken)).ShouldBeOfType<AcceptedResult>();
            System.Text.Encoding.UTF8.GetString(intents[^1]).ShouldContain(actor);
            System.Text.Encoding.UTF8.GetString(intents[^1]).ShouldNotContain("spoofed-subject");
        }
        intents[0].ShouldNotBe(intents[1]);
        CommandsController actorless = CommandController(mediator, "tenant-a");
        ClaimsIdentity actorlessIdentity = (ClaimsIdentity)actorless.User.Identity!;
        actorlessIdentity.RemoveClaim(actorlessIdentity.FindFirst(EventStoreWorkloadAuthenticationDefaults.DomainBindingClaimType)!);
        actorlessIdentity.AddClaim(new(EventStoreWorkloadAuthenticationDefaults.DomainBindingClaimType, "global-administrators"));
        actorlessIdentity.AddClaim(new(ClaimTypes.NameIdentifier, "workload:timesheets"));
        actorlessIdentity.AddClaim(new("sub", "workload:timesheets"));
        (await actorless.SubmitWorkload(SubjectSensitiveRequest(), TestContext.Current.CancellationToken)).ShouldBeOfType<ForbidResult>();
        await Should.ThrowAsync<InvalidOperationException>(() => actorless.SubmitWorkload(SubjectSensitiveRequest() with { Extensions = null }, TestContext.Current.CancellationToken));
        intents.Count.ShouldBe(2);
        await mediator.Received(1).SendAsync(Arg.Is<SubmitCommand>(command => command.AuthenticatedSubject == null), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task SignedBoundPrincipalReachesDeclaredIntentAndChangesItsIdentity()
    {
        using RSA rsa = RSA.Create(2048);
        string privateKey = Convert.ToBase64String(rsa.ExportPkcs8PrivateKey());
        IConfiguration configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Authentication:BoundStreamRead:PublicKeys:timesheets"] = Convert.ToBase64String(rsa.ExportSubjectPublicKeyInfo()),
            ["Authentication:BoundCommand:AllowedDomains:timesheets"] = "global-administrators",
        }).Build();
        var registry = new Hexalith.EventStore.Server.Commands.IdempotencyIntentAdapterRegistry(
            Hexalith.Tenants.Server.Routing.TenantIntentAdapters.Create(), new());
        var intents = new List<byte[]>();
        IRequestDispatcher mediator = Substitute.For<IRequestDispatcher>();
        mediator.SendAsync(Arg.Any<SubmitCommand>(), Arg.Any<CancellationToken>()).Returns(call =>
        {
            intents.Add(registry.Resolve(call.Arg<SubmitCommand>()).CanonicalIntent);
            return new SubmitCommandResult("correlation-1");
        });
        var controller = new CommandsController(mediator,
            new ExtensionMetadataSanitizer(Options.Create(new ExtensionMetadataOptions())),
            NullLogger<CommandsController>.Instance, configuration: configuration)
        {
            ControllerContext = new ControllerContext { HttpContext = Context("tenant-a", "ignored-claim-actor") },
        };
        controller.Request.Scheme = "https";
        controller.Request.Host = new HostString("localhost");
        ((ClaimsIdentity)controller.User.Identity!).AddClaim(new(ClaimTypes.NameIdentifier, "workload:timesheets"));
        foreach (string actor in new[] { "signed-actor-1", "signed-actor-2" })
        {
            var request = new BoundWorkloadCommandRequest(SubjectSensitiveRequest(), actor);
            controller.Request.Headers[BoundWorkloadCommandProof.HeaderName] = BoundWorkloadCommandProof.Issue(request, "timesheets", privateKey, DateTimeOffset.UtcNow);
            (await controller.SubmitBoundWorkload(request, TestContext.Current.CancellationToken)).ShouldBeOfType<AcceptedResult>();
            System.Text.Encoding.UTF8.GetString(intents[^1]).ShouldContain(actor);
            System.Text.Encoding.UTF8.GetString(intents[^1]).ShouldNotContain("ignored-claim-actor");
            System.Text.Encoding.UTF8.GetString(intents[^1]).ShouldNotContain("spoofed-subject");
            (await controller.SubmitBoundWorkload(request with { PrincipalId = "unsigned-substitution" }, TestContext.Current.CancellationToken)).ShouldBeOfType<ForbidResult>();
        }
        intents.Count.ShouldBe(2);
        intents[0].ShouldNotBe(intents[1]);
    }

    private static SubmitCommandRequest SubjectSensitiveRequest() => new("message-123", "tenant-a", "global-administrators", "target-1", "set-global-administrator",
        JsonSerializer.SerializeToElement(new { UserId = "target-user" }), Extensions: new() { ["subject"] = "spoofed-subject" });

    [Fact]
    public void Workload_routes_require_distinct_signed_operation_policies()
    {
        typeof(CommandsController).GetMethod(nameof(CommandsController.SubmitWorkload))!
            .GetCustomAttributes(typeof(AuthorizeAttribute), false)
            .Cast<AuthorizeAttribute>().ShouldHaveSingleItem().Policy
            .ShouldBe(DaprInternalAuthenticationOptions.GatewayCommandSubmitPolicy);
        typeof(CommandsController).GetMethod(nameof(CommandsController.SubmitBoundWorkload))!
            .GetCustomAttributes(typeof(AuthorizeAttribute), false)
            .Cast<AuthorizeAttribute>().ShouldHaveSingleItem().Policy
            .ShouldBe(DaprInternalAuthenticationOptions.GatewayCommandSubmitPolicy);
        typeof(CommandStatusController).GetMethod(nameof(CommandStatusController.GetWorkloadStatus))!
            .GetCustomAttributes(typeof(AuthorizeAttribute), false)
            .Cast<AuthorizeAttribute>().ShouldHaveSingleItem().Policy
            .ShouldBe(DaprInternalAuthenticationOptions.GatewayCommandStatusPolicy);
        typeof(StreamsController).GetMethod(nameof(StreamsController.ReadWorkloadStreamAsync))!
            .GetCustomAttributes(typeof(AuthorizeAttribute), false)
            .Cast<AuthorizeAttribute>().ShouldHaveSingleItem().Policy
            .ShouldBe(DaprInternalAuthenticationOptions.GatewayStreamReadPolicy);
    }

    [Fact]
    public async Task Submit_stamps_verified_workload_and_bound_actor()
    {
        IRequestDispatcher mediator = Substitute.For<IRequestDispatcher>();
        mediator.SendAsync(Arg.Any<SubmitCommand>(), Arg.Any<CancellationToken>())
            .Returns(new SubmitCommandResult("correlation-1"));
        CommandsController controller = CommandController(mediator, "tenant-a", "operator-1");

        IActionResult result = await controller.SubmitWorkload(CommandRequest(), CancellationToken.None);

        result.ShouldBeOfType<AcceptedResult>();
        controller.Response.Headers.Location.ToString().ShouldBe(
            "https://localhost/api/v1/commands/status/workload/tenant-a/message-123");
        await mediator.Received(1).SendAsync(Arg.Is<SubmitCommand>(command =>
            command.UserId == "operator-1"
            && command.Extensions != null
            && command.Extensions[EventStoreGatewayVerifiedOrigin.ExtensionKey] == "timesheets"
            && command.Extensions[EventStoreGatewayVerifiedOrigin.ActorExtensionKey] == "operator-1"),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Submit_rejects_cross_tenant_or_caller_supplied_origin_before_dispatch()
    {
        IRequestDispatcher mediator = Substitute.For<IRequestDispatcher>();
        CommandsController controller = CommandController(mediator, "tenant-b");
        (await controller.SubmitWorkload(CommandRequest(), CancellationToken.None))
            .ShouldBeOfType<ForbidResult>();

        controller = CommandController(mediator, "tenant-a");
        (await controller.SubmitWorkload(CommandRequest() with { Domain = "projects" }, CancellationToken.None))
            .ShouldBeOfType<ForbidResult>();
        SubmitCommandRequest forged = CommandRequest() with
        {
            Extensions = new Dictionary<string, string>
            {
                [EventStoreGatewayVerifiedOrigin.ExtensionKey] = "timesheets"
            }
        };
        (await controller.SubmitWorkload(forged, CancellationToken.None))
            .ShouldBeOfType<BadRequestObjectResult>();
        await mediator.DidNotReceiveWithAnyArgs().SendAsync<SubmitCommandResult>(default!, default);
    }

    [Fact]
    public async Task Bound_command_requires_exact_signed_requester_and_domain()
    {
        using RSA rsa = RSA.Create(2048);
        string generatedSigningMaterial = Convert.ToBase64String(rsa.ExportPkcs8PrivateKey());
        string publicKey = Convert.ToBase64String(rsa.ExportSubjectPublicKeyInfo());
        IConfiguration configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Authentication:BoundStreamRead:PublicKeys:chatbot"] = publicKey,
            ["Authentication:BoundCommand:AllowedDomains:chatbot"] = "chatbot",
        }).Build();
        IRequestDispatcher mediator = Substitute.For<IRequestDispatcher>();
        mediator.SendAsync(Arg.Any<SubmitCommand>(), Arg.Any<CancellationToken>())
            .Returns(new SubmitCommandResult("correlation-1"));
        var controller = new CommandsController(mediator,
            new ExtensionMetadataSanitizer(Options.Create(new ExtensionMetadataOptions())),
            NullLogger<CommandsController>.Instance, configuration: configuration)
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext
                {
                    User = new ClaimsPrincipal(new ClaimsIdentity(
                    [
                        new Claim(ClaimTypes.NameIdentifier, "workload:chatbot"),
                        new Claim(EventStoreWorkloadAuthenticationDefaults.WorkloadClaimType, "chatbot"),
                    ], "workload")),
                },
            },
        };
        controller.HttpContext.Request.Scheme = "https";
        controller.HttpContext.Request.Host = new HostString("localhost");
        var command = new SubmitCommandRequest("message-123", "tenant-a", "chatbot", "entry-1", "GrantChatBotAuthority",
            JsonSerializer.SerializeToElement(new { authorityKey = "entry-1" }), Extensions: new Dictionary<string, string>
            {
                ["actorId"] = "actor-alpha",
                ["surfaceOrigin"] = "api",
                ["chatbot.admission.v1"] = "protected-marker",
            });
        var bound = new BoundWorkloadCommandRequest(command, "actor-alpha");
        controller.Request.Headers[BoundWorkloadCommandProof.HeaderName] =
            BoundWorkloadCommandProof.Issue(bound, "chatbot", generatedSigningMaterial, DateTimeOffset.UtcNow);

        (await controller.SubmitBoundWorkload(bound, CancellationToken.None)).ShouldBeOfType<AcceptedResult>();
        await mediator.Received(1).SendAsync(Arg.Is<SubmitCommand>(submitted =>
            submitted.UserId == "actor-alpha" && submitted.Extensions != null &&
            submitted.Extensions[EventStoreGatewayVerifiedOrigin.ExtensionKey] == "chatbot" &&
            submitted.Extensions[EventStoreGatewayVerifiedOrigin.ActorExtensionKey] == "actor-alpha" &&
            submitted.Extensions["chatbot.admission.v1"] == "protected-marker"), Arg.Any<CancellationToken>());

        (await controller.SubmitBoundWorkload(bound with { PrincipalId = "other" }, CancellationToken.None))
            .ShouldBeOfType<ForbidResult>();
        (await controller.SubmitBoundWorkload(bound with { Command = command with { Domain = "projects" } }, CancellationToken.None))
            .ShouldBeOfType<ForbidResult>();
        (await controller.SubmitBoundWorkload(bound with
        {
            Command = command with { Payload = JsonSerializer.SerializeToElement(new { authorityKey = "entry-other" }) },
        }, CancellationToken.None)).ShouldBeOfType<ForbidResult>();
        (await controller.SubmitBoundWorkload(bound with
        {
            Command = command with { Extensions = new Dictionary<string, string> { ["actorId"] = "actor-other" } },
        }, CancellationToken.None)).ShouldBeOfType<ForbidResult>();
        await mediator.Received(1).SendAsync(Arg.Any<SubmitCommand>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Status_uses_bound_tenant_and_message_primary_record_only()
    {
        const string messageId = "message-123";
        var store = new InMemoryCommandStatusStore();
        await store.WriteStatusAsync("tenant-a", messageId,
            new CommandStatusRecord(CommandStatus.Completed, DateTimeOffset.UtcNow,
                "entry-1", 2, null, null, null, messageId, "correlation-1")
                { Domain = "timesheets", CommittedEventSequence = 7 }, CancellationToken.None);
        var controller = new CommandStatusController(store, NullLogger<CommandStatusController>.Instance)
        {
            ControllerContext = new ControllerContext { HttpContext = Context("tenant-a") }
        };

        var response = (await controller.GetWorkloadStatus("tenant-a", messageId, CancellationToken.None))
            .ShouldBeOfType<OkObjectResult>().Value
            .ShouldBeOfType<Hexalith.EventStore.Models.CommandStatusResponse>();
        response.TenantId.ShouldBe("tenant-a");
        response.Domain.ShouldBe("timesheets");
        response.AggregateId.ShouldBe("entry-1");
        response.EventCount.ShouldBe(2);
        response.CommittedEventSequence.ShouldBe(7);
        (await controller.GetWorkloadStatus("tenant-b", messageId, CancellationToken.None))
            .ShouldBeOfType<ForbidResult>();
        (await controller.GetWorkloadStatus("tenant-a", "correlation-1", CancellationToken.None))
            .ShouldBeOfType<NotFoundResult>();
        await store.WriteStatusAsync("tenant-a", "foreign-message",
            new CommandStatusRecord(CommandStatus.Completed, DateTimeOffset.UtcNow,
                "project-1", 1, null, null, null, "foreign-message", "foreign-correlation")
                { Domain = "projects" }, CancellationToken.None);
        (await controller.GetWorkloadStatus("tenant-a", "foreign-message", CancellationToken.None))
            .ShouldBeOfType<NotFoundResult>();
    }

    [Fact]
    public async Task Stream_read_requires_bound_tenant_and_skips_human_tenant_and_rbac_checks()
    {
        IAggregateActor actor = Substitute.For<IAggregateActor>();
        actor.GetStreamMetadataAsync().Returns(new AggregateStreamMetadata(false, 0));
        IActorProxyFactory proxy = Substitute.For<IActorProxyFactory>();
        proxy.CreateActorProxy<IAggregateActor>(Arg.Any<Dapr.Actors.ActorId>(), "AggregateActor", Arg.Any<ActorProxyOptions?>())
            .Returns(actor);
        var tenantValidator = new FakeTenantValidator { ConfiguredResult = TenantValidationResult.Denied("denied") };
        var rbacValidator = new FakeRbacValidator { ConfiguredResult = RbacValidationResult.Denied("denied") };
        var controller = new StreamsController(proxy, tenantValidator, rbacValidator,
            NullLogger<StreamsController>.Instance)
        {
            ControllerContext = new ControllerContext { HttpContext = Context("tenant-a") }
        };

        IActionResult result = await controller.ReadWorkloadStreamAsync(
            new StreamReadRequest("tenant-a", "timesheets", "entry-1"));
        result.ShouldBeOfType<ObjectResult>().StatusCode.ShouldBe(StatusCodes.Status404NotFound);
        tenantValidator.ReceivedRequests.ShouldBeEmpty();
        rbacValidator.ReceivedRequests.ShouldBeEmpty();

        (await controller.ReadWorkloadStreamAsync(
            new StreamReadRequest("tenant-b", "timesheets", "entry-1")))
            .ShouldBeOfType<ForbidResult>();
        (await controller.ReadWorkloadStreamAsync(
            new StreamReadRequest("tenant-a", "projects", "entry-1")))
            .ShouldBeOfType<ForbidResult>();
    }

    [Fact]
    public async Task Stream_read_accepts_only_signed_exact_second_proof_when_oidc_cannot_bind_resources()
    {
        using RSA rsa = RSA.Create(2048);
        string generatedSigningMaterial = Convert.ToBase64String(rsa.ExportPkcs8PrivateKey());
        string publicKey = Convert.ToBase64String(rsa.ExportSubjectPublicKeyInfo());
        IConfiguration configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Authentication:BoundStreamRead:PublicKeys:timesheets"] = publicKey,
            ["Authentication:BoundStreamRead:AllowedDomains:timesheets"] = "timesheets",
        }).Build();
        IAggregateActor actor = Substitute.For<IAggregateActor>();
        actor.GetStreamMetadataAsync().Returns(new AggregateStreamMetadata(false, 0));
        IActorProxyFactory proxy = Substitute.For<IActorProxyFactory>();
        proxy.CreateActorProxy<IAggregateActor>(Arg.Any<Dapr.Actors.ActorId>(), "AggregateActor", Arg.Any<ActorProxyOptions?>())
            .Returns(actor);
        var controller = new StreamsController(proxy, new FakeTenantValidator(), new FakeRbacValidator(),
            NullLogger<StreamsController>.Instance, configuration: configuration)
        {
            ControllerContext = new ControllerContext { HttpContext = Context("tenant-a") },
        };
        ClaimsIdentity identity = (ClaimsIdentity)controller.User.Identity!;
        identity.RemoveClaim(identity.FindFirst(EventStoreWorkloadAuthenticationDefaults.TenantBindingClaimType)!);
        identity.RemoveClaim(identity.FindFirst(EventStoreWorkloadAuthenticationDefaults.DomainBindingClaimType)!);
        var exact = new StreamReadRequest("tenant-a", "timesheets", "entry-1");
        controller.Request.Headers[BoundStreamReadProof.HeaderName] = BoundStreamReadProof.Issue(exact, "timesheets", generatedSigningMaterial, DateTimeOffset.UtcNow);

        (await controller.ReadWorkloadStreamAsync(exact)).ShouldBeOfType<ObjectResult>().StatusCode
            .ShouldBe(StatusCodes.Status404NotFound);
        (await controller.ReadWorkloadStreamAsync(exact with { Tenant = "tenant-b" })).ShouldBeOfType<ForbidResult>();
        (await controller.ReadWorkloadStreamAsync(exact with { Domain = "projects" })).ShouldBeOfType<ForbidResult>();
        controller.Request.Headers[BoundStreamReadProof.HeaderName] = "invalid";
        (await controller.ReadWorkloadStreamAsync(exact)).ShouldBeOfType<ForbidResult>();
    }

    private static CommandsController CommandController(IRequestDispatcher mediator, string tenant, string? actor = null)
    {
        var controller = new CommandsController(mediator,
            new ExtensionMetadataSanitizer(Options.Create(new ExtensionMetadataOptions())),
            NullLogger<CommandsController>.Instance)
        {
            ControllerContext = new ControllerContext { HttpContext = Context(tenant, actor) }
        };
        controller.HttpContext.Request.Scheme = "https";
        controller.HttpContext.Request.Host = new HostString("localhost");
        return controller;
    }

    private static DefaultHttpContext Context(string tenant, string? actor = null)
    {
        var claims = new List<Claim>
        {
            new(EventStoreWorkloadAuthenticationDefaults.WorkloadClaimType, "timesheets"),
            new(EventStoreWorkloadAuthenticationDefaults.TenantBindingClaimType, tenant),
            new(EventStoreWorkloadAuthenticationDefaults.DomainBindingClaimType, "timesheets")
        };
        if (actor is not null)
        {
            claims.Add(new Claim(EventStoreWorkloadAuthenticationDefaults.ActorBindingClaimType, actor));
        }

        return new DefaultHttpContext
        {
            User = new ClaimsPrincipal(new ClaimsIdentity(claims, "workload"))
        };
    }

    private static SubmitCommandRequest CommandRequest() => new(
        "message-123", "tenant-a", "timesheets", "entry-1", "CommitMagicLinkUse",
        JsonSerializer.SerializeToElement(new { }));
}
