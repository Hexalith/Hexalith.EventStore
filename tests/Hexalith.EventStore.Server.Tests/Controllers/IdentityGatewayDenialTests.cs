using System.Security.Claims;
using System.Text.Json;
using Hexalith.EventStore.Authorization;
using Hexalith.EventStore.Configuration;
using Hexalith.EventStore.Contracts.Authorization;
using Hexalith.EventStore.Contracts.Commands;
using Hexalith.EventStore.Contracts.Queries;
using Hexalith.EventStore.Controllers;
using Hexalith.EventStore.Server.Identity;
using Hexalith.EventStore.Server.Queries;
using Hexalith.EventStore.Validation;
using Hexalith.EventStore.Server.Pipeline;
using Hexalith.EventStore.Server.Pipeline.Commands;
using Hexalith.EventStore.Server.Pipeline.Queries;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using NSubstitute;
using Shouldly;

namespace Hexalith.EventStore.Server.Tests.Controllers;

public sealed class IdentityGatewayDenialTests
{
    [Fact]
    public async Task IdentityCommandWithoutProvider_DeniesBeforeMediator()
    {
        IRequestDispatcher mediator = Substitute.For<IRequestDispatcher>();
        var controller = new CommandsController(mediator, new(Options.Create(new ExtensionMetadataOptions())), NullLogger<CommandsController>.Instance)
            { ControllerContext = Context() };
        var request = new SubmitCommandRequest("01HX0000000000000000000001", "tenant-a", "party", "party-1", "ProvisionAgentParty", JsonSerializer.SerializeToElement(new { logicalId = "logical" }));
        (await controller.Submit(request, TestContext.Current.CancellationToken)).ShouldBeOfType<StatusCodeResult>().StatusCode.ShouldBe(403);
        await mediator.DidNotReceiveWithAnyArgs().SendAsync<SubmitCommandResult>(default!, default);
    }

    [Theory]
    [InlineData(false, "party-1", "Hexalith.Parties.Contracts.Queries.VerifyPartyCaller")]
    [InlineData(false, "party-1", "Hexalith.Parties.Contracts.Queries.ResolvePredefinedApprover")]
    [InlineData(true, "party-1", "Hexalith.Parties.Contracts.Queries.VerifyPartyCaller, Hexalith.Parties.Contracts")]
    [InlineData(true, "party-1", "ResolvePredefinedApprover")]
    [InlineData(false, "party-1")]
    [InlineData(true, "party-other")]
    public async Task IdentityQueryMissingProviderOrForeignEntity_DeniesBeforeAdmissionAndMediator(bool install, string entity, string operation = "ResolvePartyIdentity")
    {
        IRequestDispatcher mediator = Substitute.For<IRequestDispatcher>();
        ITenantValidator tenants = Substitute.For<ITenantValidator>();
        tenants.ValidateAsync(Arg.Any<ClaimsPrincipal>(), Arg.Any<string>(), Arg.Any<CancellationToken>(), Arg.Any<string?>()).Returns(TenantValidationResult.Allowed);
        IRbacValidator rbac = Substitute.For<IRbacValidator>();
        rbac.ValidateAsync(Arg.Any<ClaimsPrincipal>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>(), Arg.Any<string?>()).Returns(RbacValidationResult.Allowed);
        IIdentityGatewayAdmission admission = Substitute.For<IIdentityGatewayAdmission>();
        var controller = new QueriesController(mediator, Substitute.For<IETagService>(), tenants, rbac, NullLogger<QueriesController>.Instance, install ? admission : null)
            { ControllerContext = Context() };
        var request = new SubmitQueryRequest("tenant-a", "party", "party-1", operation, Payload: JsonSerializer.SerializeToElement(new { tenantId = "tenant-a", partyId = "party-1" }), EntityId: entity);
        (await controller.Submit(request, null, TestContext.Current.CancellationToken)).ShouldBeOfType<StatusCodeResult>().StatusCode.ShouldBe(403);
        await mediator.DidNotReceiveWithAnyArgs().SendAsync<SubmitQueryResult>(default!, default);
        await admission.DidNotReceiveWithAnyArgs().AdmitAsync(default!, default!, default!, default);
    }

    private static ControllerContext Context() => new() { HttpContext = new DefaultHttpContext
        { User = new ClaimsPrincipal(new ClaimsIdentity([new Claim("sub", "test-user"), new Claim("eventstore:tenant", "tenant-a")], "test")) } };
}
