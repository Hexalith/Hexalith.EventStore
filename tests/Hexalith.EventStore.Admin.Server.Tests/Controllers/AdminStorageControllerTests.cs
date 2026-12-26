using System.Security.Claims;

using Hexalith.EventStore.Admin.Abstractions.Deferred;
using Hexalith.EventStore.Admin.Abstractions.Models.Common;
using Hexalith.EventStore.Admin.Abstractions.Models.Storage;
using Hexalith.EventStore.Admin.Abstractions.Services;
using Hexalith.EventStore.Admin.Server.Authorization;
using Hexalith.EventStore.Admin.Server.Controllers;
using Hexalith.EventStore.Contracts.Identity;
using Hexalith.EventStore.Contracts.Routing;

using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging.Abstractions;

using NSubstitute;

namespace Hexalith.EventStore.Admin.Server.Tests.Controllers;

public class AdminStorageControllerTests
{
    private readonly IStorageQueryService _queryService = Substitute.For<IStorageQueryService>();
    private readonly IStorageCommandService _commandService = Substitute.For<IStorageCommandService>();
    private readonly AdminStorageController _sut;

    public AdminStorageControllerTests() => _sut = new AdminStorageController(_queryService, _commandService, NullLogger<AdminStorageController>.Instance)
    {
        ControllerContext = new ControllerContext
        {
            HttpContext = new DefaultHttpContext
            {
                User = CreatePrincipal("Operator", "tenant-a"),
            },
        }
    };

    [Fact]
    public async Task GetStorageOverview_DelegatesToQueryService()
    {
        var expected = new StorageOverview(0, 0, []);
        _ = _queryService.GetStorageOverviewAsync(Arg.Any<string?>(), Arg.Any<CancellationToken>())
            .Returns(expected);

        IActionResult result = await _sut.GetStorageOverview("tenant-a");

        OkObjectResult okResult = result.ShouldBeOfType<OkObjectResult>();
        okResult.Value.ShouldBe(expected);
    }

    [Fact]
    public async Task StorageReads_RejectNullTenantWithoutValidatedPlatformScope()
    {
        (await _sut.GetStorageOverview(null)).ShouldBeOfType<ObjectResult>().StatusCode.ShouldBe(StatusCodes.Status403Forbidden);
        (await _sut.GetHotStreams(null, 10)).ShouldBeOfType<ObjectResult>().StatusCode.ShouldBe(StatusCodes.Status403Forbidden);
        (await _sut.GetSnapshotPolicies(null)).ShouldBeOfType<ObjectResult>().StatusCode.ShouldBe(StatusCodes.Status403Forbidden);
        (await _sut.GetCompactionJobs(null)).ShouldBeOfType<ObjectResult>().StatusCode.ShouldBe(StatusCodes.Status403Forbidden);
        _queryService.ReceivedCalls().ShouldBeEmpty();
    }

    [Fact]
    public async Task StorageReads_DelegateGlobalScopeWhenPlatformScopeValidated()
    {
        _sut.HttpContext.Items[AdminPlatformScopeCatalog.ValidatedContextKey] = AdminPlatformScopeCatalog.Namespace;
        var overview = new StorageOverview(10, null, [new TenantStorageInfo("all", 10, null, null)], 1);
        _ = _queryService.GetStorageOverviewAsync(null, Arg.Any<CancellationToken>()).Returns(overview);
        _ = _queryService.GetHotStreamsAsync(null, 10, Arg.Any<CancellationToken>()).Returns([]);
        _ = _queryService.GetSnapshotPoliciesAsync(null, Arg.Any<CancellationToken>()).Returns([]);
        _ = _queryService.GetCompactionJobsAsync(null, Arg.Any<CancellationToken>()).Returns([]);

        (await _sut.GetStorageOverview(null)).ShouldBeOfType<OkObjectResult>().Value.ShouldBe(overview);
        _ = (await _sut.GetHotStreams(null, 10)).ShouldBeOfType<OkObjectResult>();
        _ = (await _sut.GetSnapshotPolicies(null)).ShouldBeOfType<OkObjectResult>();
        _ = (await _sut.GetCompactionJobs(null)).ShouldBeOfType<OkObjectResult>();
    }

    [Fact]
    public async Task TriggerCompaction_ValidRequest_ReturnsTyped501WithoutCallingService()
    {
        IActionResult result = await _sut.TriggerCompaction("tenant-a", "orders");

        ObjectResult objectResult = result.ShouldBeOfType<ObjectResult>();
        objectResult.StatusCode.ShouldBe(StatusCodes.Status501NotImplemented);
        objectResult.ContentTypes.ShouldContain("application/problem+json");
        ProblemDetails problem = objectResult.Value.ShouldBeOfType<ProblemDetails>();
        problem.Type.ShouldBe(AdminDeferredOperationProblem.TypeUri);
        problem.Title.ShouldBe(AdminDeferredOperationProblem.DefaultTitle);
        problem.Status.ShouldBe(StatusCodes.Status501NotImplemented);
        problem.Detail.ShouldBe(AdminDeferredOperationProblem.UnavailableDetail);
        problem.Extensions[AdminDeferredOperationProblem.ExtensionReasonCode].ShouldBe(AdminDeferredOperationProblem.ReasonCodeOperationDeferred);
        problem.Extensions[AdminDeferredOperationProblem.ExtensionCapabilityId].ShouldBe(DeferredCapabilityCatalog.CompactionTrigger);
        problem.Extensions[AdminDeferredOperationProblem.ExtensionTrackingArtifact].ShouldBe("NFR15 / BACKLOG-COMPACTION");
        problem.Extensions[AdminDeferredOperationProblem.ExtensionTrackingStory].ShouldBe("BACKLOG-COMPACTION");
        MessageIdGrammar.IsValid(problem.Extensions[AdminDeferredOperationProblem.ExtensionCorrelationId]?.ToString(), 2).ShouldBeTrue();
        _commandService.ReceivedCalls().ShouldBeEmpty();
    }

    [Fact]
    public async Task TriggerCompaction_BlankDomain_Returns400Before501()
    {
        IActionResult result = await _sut.TriggerCompaction("tenant-a", "   ");

        BadRequestObjectResult badRequest = result.ShouldBeOfType<BadRequestObjectResult>();
        ProblemDetails problem = badRequest.Value.ShouldBeOfType<ProblemDetails>();
        problem.Status.ShouldBe(StatusCodes.Status400BadRequest);
        _commandService.ReceivedCalls().ShouldBeEmpty();
    }

    [Fact]
    public async Task TriggerCompaction_InvalidDomain_Returns400Before501WithoutEchoingInput()
    {
        IActionResult result = await _sut.TriggerCompaction("tenant-a", "BAD$DOMAIN");

        BadRequestObjectResult badRequest = result.ShouldBeOfType<BadRequestObjectResult>();
        ProblemDetails problem = badRequest.Value.ShouldBeOfType<ProblemDetails>();
        problem.Status.ShouldBe(StatusCodes.Status400BadRequest);
        problem.Detail!.ShouldNotContain("BAD$DOMAIN");
        _commandService.ReceivedCalls().ShouldBeEmpty();
    }

    [Fact]
    public async Task CreateSnapshot_DelegatesToCommandService()
    {
        var expected = new AdminOperationResult(true, "op-2", "Snapshot created", null);
        _ = _commandService.CreateSnapshotAsync("tenant-a", "domain1", "agg1", Arg.Any<CancellationToken>())
            .Returns(expected);

        IActionResult result = await _sut.CreateSnapshot("tenant-a", "domain1", "agg1");

        OkObjectResult okResult = result.ShouldBeOfType<OkObjectResult>();
        okResult.Value.ShouldBe(expected);
    }

    [Fact]
    public async Task CreateSnapshot_DoesNotTreatDeferredErrorCodeAs200Ok()
    {
        var expected = new AdminOperationResult(false, "error-no-operation", "Unavailable in this release.", "Deferred");
        _ = _commandService.CreateSnapshotAsync("tenant-a", "domain1", "agg1", Arg.Any<CancellationToken>())
            .Returns(expected);

        IActionResult result = await _sut.CreateSnapshot("tenant-a", "domain1", "agg1");

        ObjectResult objectResult = result.ShouldBeOfType<ObjectResult>();
        objectResult.StatusCode.ShouldBe(StatusCodes.Status500InternalServerError);
    }

    [Theory]
    [InlineData("RejectedValidation")]
    [InlineData("RejectedUnauthorized")]
    [InlineData("NotFound")]
    [InlineData("UpstreamUnavailable")]
    [InlineData("UnsupportedBackend")]
    [InlineData("UnexpectedError")]
    public async Task SetSnapshotPolicy_ReturnsOkWithTypedOperationOutcome(string errorCode)
    {
        var expected = new AdminOperationResult(false, $"op-{errorCode}", $"{errorCode} outcome", errorCode);
        _ = _commandService.SetSnapshotPolicyAsync(
                "tenant-a",
                "domain1",
                "aggType",
                100,
                Arg.Any<CancellationToken>())
            .Returns(expected);

        IActionResult result = await _sut.SetSnapshotPolicy("tenant-a", "domain1", "aggType", 100);

        OkObjectResult okResult = result.ShouldBeOfType<OkObjectResult>();
        okResult.Value.ShouldBe(expected);
    }

    [Fact]
    public async Task DeleteSnapshotPolicy_DoesNotTreatDeferredErrorCodeAs200Ok()
    {
        var expected = new AdminOperationResult(false, "error-no-operation", "Unavailable in this release.", "Deferred");
        _ = _commandService.DeleteSnapshotPolicyAsync("tenant-a", "domain1", "aggType", Arg.Any<CancellationToken>())
            .Returns(expected);

        IActionResult result = await _sut.DeleteSnapshotPolicy("tenant-a", "domain1", "aggType");

        ObjectResult objectResult = result.ShouldBeOfType<ObjectResult>();
        objectResult.StatusCode.ShouldBe(StatusCodes.Status500InternalServerError);
    }

    [Fact]
    public async Task GetHotStreams_DelegatesToQueryService()
    {
        IReadOnlyList<StreamStorageInfo> expected = [];
        _ = _queryService.GetHotStreamsAsync(Arg.Any<string?>(), Arg.Any<int>(), Arg.Any<CancellationToken>())
            .Returns(expected);

        IActionResult result = await _sut.GetHotStreams("tenant-a", 10);

        OkObjectResult okResult = result.ShouldBeOfType<OkObjectResult>();
        okResult.Value.ShouldBe(expected);
    }

    private static ClaimsPrincipal CreatePrincipal(string adminRole, params string[] tenants)
    {
        var claims = new List<Claim> { new(AdminClaimTypes.AdminRole, adminRole) };
        foreach (string tenant in tenants)
        {
            claims.Add(new Claim(AdminClaimTypes.Tenant, tenant));
        }

        return new ClaimsPrincipal(new ClaimsIdentity(claims, "TestAuth"));
    }
}
