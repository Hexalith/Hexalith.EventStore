using Hexalith.EventStore.Tests.Shared;
using System.Security.Claims;

using Hexalith.EventStore.Admin.Abstractions.Models.Common;
using Hexalith.EventStore.Admin.Abstractions.Models.DeadLetters;
using Hexalith.EventStore.Admin.Abstractions.Services;
using Hexalith.EventStore.Admin.Server.Authorization;
using Hexalith.EventStore.Admin.Server.Controllers;

using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging.Abstractions;

using NSubstitute;

namespace Hexalith.EventStore.Admin.Server.Tests.Controllers;

/// <summary>
/// Verifies the unfiltered dead-letter listing cannot widen a non-admin caller to the global backlog.
/// </summary>
public sealed class AdminDeadLettersControllerTenantScopeTests {
    private readonly IDeadLetterCommandService _commandService = Substitute.For<IDeadLetterCommandService>();
    private readonly IDeadLetterQueryService _queryService = Substitute.For<IDeadLetterQueryService>();

    /// <summary>Verifies a non-admin caller with no tenant claim is refused instead of scoped globally.</summary>
    [Fact]
    public async Task ListDeadLettersDeniesUnscopedNonAdminCaller() {
        AdminDeadLettersController controller = CreateController(CreatePrincipal("Operator", tenant: null));

        IActionResult result = await controller.ListDeadLetters(null);

        result.ShouldBeOfType<ObjectResult>().StatusCode.ShouldBe(StatusCodes.Status403Forbidden);
        _ = await _queryService.DidNotReceive().ListDeadLettersAsync(
            Arg.Any<string?>(),
            Arg.Any<int>(),
            Arg.Any<string?>(),
            Arg.Any<CancellationToken>());
    }

    /// <summary>Verifies a sole grant does not infer a tenant.</summary>
    [Fact]
    public async Task ListDeadLettersRequiresExplicitTenantEvenWithOneGrant() {
        var credential = await HumanClaimsFixtures.ValidateShapeAsync("""{"sub":"user","tenants":"tenant-a","permissions":"command:replay"}""");
        AdminDeadLettersController controller = CreateController(credential.Principal.ShouldNotBeNull());

        IActionResult result = await controller.ListDeadLetters(null);

        result.ShouldBeOfType<ObjectResult>().StatusCode.ShouldBe(StatusCodes.Status403Forbidden);
        _queryService.ReceivedCalls().ShouldBeEmpty();
    }

    /// <summary>Verifies a global grant does not infer a tenant.</summary>
    [Fact]
    public async Task ListDeadLettersRequiresExplicitTenantEvenForGlobalAdmin() {
        var credential = await HumanClaimsFixtures.ValidateShapeAsync("""{"sub":"user","global_admin":true}""");
        AdminDeadLettersController controller = CreateController(credential.Principal.ShouldNotBeNull());

        IActionResult result = await controller.ListDeadLetters(null);

        result.ShouldBeOfType<ObjectResult>().StatusCode.ShouldBe(StatusCodes.Status403Forbidden);
        _queryService.ReceivedCalls().ShouldBeEmpty();
    }

    /// <summary>
    /// Verifies an authorization refusal from the operations workload reaches the operator as Forbidden.
    /// </summary>
    /// <remarks>
    /// Reporting it as the transient 503 the outage path uses would tell the operator to retry a refusal that
    /// retrying cannot clear.
    /// </remarks>
    [Fact]
    public async Task ReadSurfacesMapOperationsRefusalToForbidden() {
        var credential = await HumanClaimsFixtures.ValidateShapeAsync("""{"sub":"user","global_admin":true}""");
        AdminDeadLettersController controller = CreateController(credential.Principal.ShouldNotBeNull());
        _ = _queryService
            .ListDeadLettersAsync(Arg.Any<string?>(), Arg.Any<int>(), Arg.Any<string?>(), Arg.Any<CancellationToken>())
            .Returns<PagedResult<DeadLetterEntry>>(_ => throw new UnauthorizedAccessException("denied"));
        _ = _queryService.GetDeadLetterSummaryAsync("tenant-a", Arg.Any<CancellationToken>())
            .Returns<DeadLetterSummary>(_ => throw new UnauthorizedAccessException("denied"));

        IActionResult list = await controller.ListDeadLetters("tenant-a");
        IActionResult count = await controller.GetDeadLetterCount(tenantId: "tenant-a");

        list.ShouldBeOfType<ObjectResult>().StatusCode.ShouldBe(StatusCodes.Status403Forbidden);
        count.ShouldBeOfType<ObjectResult>().StatusCode.ShouldBe(StatusCodes.Status403Forbidden);
    }

    private static ClaimsPrincipal CreatePrincipal(string adminRole, string? tenant) {
        List<Claim> claims = [new(AdminClaimTypes.AdminRole, adminRole)];
        if (tenant is not null) {
            claims.Add(new Claim(AdminClaimTypes.Tenant, tenant));
        }

        return new ClaimsPrincipal(new ClaimsIdentity(claims, "TestAuth"));
    }

    private AdminDeadLettersController CreateController(ClaimsPrincipal principal)
        => new(_queryService, _commandService, NullLogger<AdminDeadLettersController>.Instance) {
            ControllerContext = new ControllerContext {
                HttpContext = new DefaultHttpContext { User = principal },
            },
        };
}
