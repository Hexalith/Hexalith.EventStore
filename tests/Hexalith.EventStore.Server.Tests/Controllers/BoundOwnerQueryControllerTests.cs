using System.Security.Claims;
using System.Security.Cryptography;
using System.Text.Json;

using Hexalith.EventStore.Authorization;
using Hexalith.EventStore.Client.Gateway;
using Hexalith.EventStore.Contracts.Queries;
using Hexalith.EventStore.Controllers;
using Hexalith.EventStore.Server.Pipeline.Queries;
using Hexalith.EventStore.Server.Queries;
using Hexalith.EventStore.ServiceDefaults.Authentication;

using Hexalith.EventStore.Server.Pipeline;

using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;

using NSubstitute;

using Shouldly;

namespace Hexalith.EventStore.Server.Tests.Controllers;

public sealed class BoundOwnerQueryControllerTests
{
    [Fact]
    public async Task Signed_query_binds_caller_principal_payload_and_allowlisted_type()
    {
        using RSA key = RSA.Create(2048);
        string privateKey = Convert.ToBase64String(key.ExportPkcs8PrivateKey());
        string publicKey = Convert.ToBase64String(key.ExportSubjectPublicKeyInfo());
        IConfiguration config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Authentication:BoundStreamRead:PublicKeys:chatbot"] = publicKey,
            ["Authentication:BoundOwnerQuery:AllowedQueries:chatbot"] = "tenants:ResolveTenantOwnerAuthority",
        }).Build();
        IRequestDispatcher mediator = Substitute.For<IRequestDispatcher>();
        mediator.SendAsync(Arg.Any<SubmitQuery>(), Arg.Any<CancellationToken>())
            .Returns(new SubmitQueryResult("corr-1", JsonSerializer.SerializeToElement(new { allowed = true }), null, null));
        var controller = new QueriesController(mediator, Substitute.For<IETagService>(),
            Substitute.For<ITenantValidator>(), Substitute.For<IRbacValidator>(),
            NullLogger<QueriesController>.Instance, configuration: config)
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
        var request = new BoundOwnerQueryRequest(new SubmitQueryRequest("tenant-a", "tenants", "tenant-a",
            "ResolveTenantOwnerAuthority", Payload: JsonSerializer.SerializeToElement(new { tenantId = "tenant-a" })), "user-a");
        controller.Request.Headers[BoundOwnerQueryProof.HeaderName] = BoundOwnerQueryProof.Issue(request, "chatbot", privateKey, DateTimeOffset.UtcNow);

        (await controller.SubmitBoundOwnerAuthorityAsync(request, CancellationToken.None)).ShouldBeOfType<OkObjectResult>();
        _ = await mediator.Received(1).SendAsync(Arg.Is<SubmitQuery>(value => value.UserId == "user-a"
            && value.AuthenticatedWorkloadId == "chatbot" && value.OriginalActorId == "user-a"
            && value.Tenant == "tenant-a"), Arg.Any<CancellationToken>());
        (await controller.SubmitBoundOwnerAuthorityAsync(request with { PrincipalId = "user-b" }, CancellationToken.None))
            .ShouldBeOfType<ForbidResult>();
        (await controller.SubmitBoundOwnerAuthorityAsync(request with { Query = request.Query with
            { Payload = JsonSerializer.SerializeToElement(new { tenantId = "tenant-b" }) } }, CancellationToken.None))
            .ShouldBeOfType<ForbidResult>();
        (await controller.SubmitBoundOwnerAuthorityAsync(request with { Query = request.Query with
            { QueryType = "OtherQuery" } }, CancellationToken.None)).ShouldBeOfType<ForbidResult>();
        controller.HttpContext.User = new ClaimsPrincipal(new ClaimsIdentity(
        [
            new Claim(ClaimTypes.NameIdentifier, "workload:other"),
            new Claim(EventStoreWorkloadAuthenticationDefaults.WorkloadClaimType, "chatbot"),
        ], "workload"));
        (await controller.SubmitBoundOwnerAuthorityAsync(request, CancellationToken.None)).ShouldBeOfType<ForbidResult>();
        await mediator.Received(1).SendAsync(Arg.Any<SubmitQuery>(), Arg.Any<CancellationToken>());
    }

    /// <summary>Verifies that <c>SubmitBoundOwnerAuthorityAsync</c> preserves <c>Cache-Control: no-store</c> and suppresses ETag emission even for projection-backed responses with a strong producer validator.</summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Fact]
    public async Task SubmitBoundOwnerAuthorityAsync_ProjectionBackedStrongETag_SetsNoStoreAndSuppressesETag()
    {
        using RSA key = RSA.Create(2048);
        string privateKey = Convert.ToBase64String(key.ExportPkcs8PrivateKey());
        string publicKey = Convert.ToBase64String(key.ExportSubjectPublicKeyInfo());
        IConfiguration config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Authentication:BoundStreamRead:PublicKeys:chatbot"] = publicKey,
            ["Authentication:BoundOwnerQuery:AllowedQueries:chatbot"] = "tenants:ResolveTenantOwnerAuthority",
        }).Build();

        string producerETag = SelfRoutingETag.GenerateNew("tenants");
        IRequestDispatcher mediator = Substitute.For<IRequestDispatcher>();
        _ = mediator.SendAsync(Arg.Any<SubmitQuery>(), Arg.Any<CancellationToken>())
            .Returns(new SubmitQueryResult(
                "corr-1",
                JsonSerializer.SerializeToElement(new { allowed = true }),
                "tenants",
                new QueryResponseMetadata(ETag: producerETag, ProjectionVersion: "v1")
                {
                    Provenance = QueryResponseProvenance.ProjectionBacked,
                    Lifecycle = ProjectionLifecycleState.Current,
                }));

        var controller = new QueriesController(
            mediator,
            Substitute.For<IETagService>(),
            Substitute.For<ITenantValidator>(),
            Substitute.For<IRbacValidator>(),
            NullLogger<QueriesController>.Instance,
            configuration: config)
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

        var request = new BoundOwnerQueryRequest(
            new SubmitQueryRequest(
                "tenant-a",
                "tenants",
                "tenant-a",
                "ResolveTenantOwnerAuthority",
                Payload: JsonSerializer.SerializeToElement(new { tenantId = "tenant-a" })),
            "user-a");
        controller.Request.Headers[BoundOwnerQueryProof.HeaderName] = BoundOwnerQueryProof.Issue(request, "chatbot", privateKey, DateTimeOffset.UtcNow);
        controller.Request.Headers.IfNoneMatch = $"\"{producerETag}\"";

        IActionResult actionResult = await controller.SubmitBoundOwnerAuthorityAsync(request, TestContext.Current.CancellationToken);

        OkObjectResult ok = actionResult.ShouldBeOfType<OkObjectResult>();
        ok.StatusCode.ShouldBe(StatusCodes.Status200OK);
        controller.Response.Headers.CacheControl.ToString().ShouldBe("no-store");
        controller.Response.Headers.ETag.Count.ShouldBe(0);
        controller.Response.Headers.ContainsKey("ETag").ShouldBeFalse();

        SubmitQueryResponse response = ok.Value.ShouldBeOfType<SubmitQueryResponse>();
        response.Payload.GetProperty("allowed").GetBoolean().ShouldBeTrue();
        QueryResponseMetadata metadata = response.Metadata.ShouldNotBeNull();
        metadata.ETag.ShouldBeNull();
        metadata.Provenance.ShouldBe(QueryResponseProvenance.ProjectionBacked);
        metadata.ProjectionVersion.ShouldBe("v1");
    }

    /// <summary>
    /// Verifies that <c>SubmitBoundOwnerAuthorityAsync</c> binds privileged owner-query authorization to the
    /// exact <c>(domain, queryType)</c> pair and denies cross-domain, cross-query, and cross-pair requests
    /// without installing prevalidated authorization or dispatching to MediatR.
    /// </summary>
    /// <param name="requestDomain">The signed request domain.</param>
    /// <param name="requestQueryType">The signed request query type.</param>
    /// <param name="expectedAllowed">Whether the exact pair is authorized.</param>
    /// <returns>A task representing the asynchronous test.</returns>
    [Theory]
    [InlineData("tenants", "ResolveTenantOwnerAuthority", true)]
    [InlineData("folders", "AuthorizeFolderRead", true)]
    [InlineData("other-domain", "ResolveTenantOwnerAuthority", false)]
    [InlineData("folders", "ResolveTenantOwnerAuthority", false)]
    [InlineData("tenants", "AuthorizeFolderRead", false)]
    [InlineData("tenants", "OtherQuery", false)]
    [InlineData("TENANTS", "ResolveTenantOwnerAuthority", false)]
    [InlineData("tenants", "resolvetenantownerauthority", false)]
    public async Task SubmitBoundOwnerAuthorityAsync_EnforcesExactDomainAndQueryTypePairAsync(
        string requestDomain,
        string requestQueryType,
        bool expectedAllowed)
    {
        using RSA key = RSA.Create(2048);
        string privateKey = Convert.ToBase64String(key.ExportPkcs8PrivateKey());
        string publicKey = Convert.ToBase64String(key.ExportSubjectPublicKeyInfo());
        IConfiguration config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Authentication:BoundStreamRead:PublicKeys:chatbot"] = publicKey,
            ["Authentication:BoundOwnerQuery:AllowedQueries:chatbot"] =
                "tenants:ResolveTenantOwnerAuthority, folders:AuthorizeFolderRead",
        }).Build();

        IRequestDispatcher mediator = Substitute.For<IRequestDispatcher>();
        _ = mediator.SendAsync(Arg.Any<SubmitQuery>(), Arg.Any<CancellationToken>())
            .Returns(new SubmitQueryResult("corr-1", JsonSerializer.SerializeToElement(new { allowed = true }), null, null));

        QueriesController controller = CreateBoundController(mediator, config, "chatbot");
        var request = new BoundOwnerQueryRequest(
            new SubmitQueryRequest(
                "tenant-a",
                requestDomain,
                "aggregate-a",
                requestQueryType,
                Payload: JsonSerializer.SerializeToElement(new { tenantId = "tenant-a" })),
            "user-a");
        controller.Request.Headers[BoundOwnerQueryProof.HeaderName] =
            BoundOwnerQueryProof.Issue(request, "chatbot", privateKey, DateTimeOffset.UtcNow);

        IActionResult result = await controller.SubmitBoundOwnerAuthorityAsync(request, TestContext.Current.CancellationToken);

        if (expectedAllowed)
        {
            _ = result.ShouldBeOfType<OkObjectResult>();
            _ = await mediator.Received(1).SendAsync(
                Arg.Is<SubmitQuery>(q => q.Domain == requestDomain && q.QueryType == requestQueryType),
                Arg.Any<CancellationToken>());
        }
        else
        {
            _ = result.ShouldBeOfType<ForbidResult>();
            _ = await mediator.DidNotReceive().SendAsync(Arg.Any<SubmitQuery>(), Arg.Any<CancellationToken>());
            controller.HttpContext.Items.ContainsKey(
                Hexalith.EventStore.Pipeline.AuthorizationBehavior<SubmitQuery, SubmitQueryResult>.PrevalidatedAuthorizationContextKey)
                .ShouldBeFalse();
        }
    }

    /// <summary>
    /// Verifies that unbound bare query types and malformed <c>AllowedQueries</c> configuration values
    /// fail closed with <c>403 Forbid</c> without installing prevalidated authorization or dispatching.
    /// </summary>
    /// <param name="configuredAllowlist">The malformed or unbound allowlist configuration string.</param>
    /// <returns>A task representing the asynchronous test.</returns>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("ResolveTenantOwnerAuthority")]
    [InlineData(":ResolveTenantOwnerAuthority")]
    [InlineData("tenants:")]
    [InlineData(":")]
    [InlineData("tenants:ResolveTenantOwnerAuthority:extra")]
    [InlineData("tenants::ResolveTenantOwnerAuthority")]
    [InlineData("tenants :ResolveTenantOwnerAuthority")]
    [InlineData("tenants: ResolveTenantOwnerAuthority")]
    [InlineData("tenants : ResolveTenantOwnerAuthority")]
    [InlineData("tenants:\tResolveTenantOwnerAuthority")]
    [InlineData("tenants:Resolve TenantOwnerAuthority")]
    [InlineData("ten ants:ResolveTenantOwnerAuthority")]
    [InlineData("Tenants:ResolveTenantOwnerAuthority")]
    [InlineData("-tenants:ResolveTenantOwnerAuthority")]
    [InlineData("tenants-:ResolveTenantOwnerAuthority")]
    [InlineData("tenants/ResolveTenantOwnerAuthority")]
    [InlineData("*:ResolveTenantOwnerAuthority")]
    [InlineData("tenants:*")]
    [InlineData("tenants:ResolveTenantOwnerAuthority,")]
    [InlineData(",tenants:ResolveTenantOwnerAuthority")]
    [InlineData("tenants:ResolveTenantOwnerAuthority,,folders:AuthorizeFolderRead")]
    [InlineData("tenants:ResolveTenantOwnerAuthority, ")]
    [InlineData("tenants:ResolveTenantOwnerAuthority,ResolveTenantOwnerAuthority")]
    [InlineData("tenants:ResolveTenantOwnerAuthority,:BadQuery")]
    public async Task SubmitBoundOwnerAuthorityAsync_MalformedOrBareAllowlist_FailsClosedAsync(string? configuredAllowlist)
    {
        using RSA key = RSA.Create(2048);
        string privateKey = Convert.ToBase64String(key.ExportPkcs8PrivateKey());
        string publicKey = Convert.ToBase64String(key.ExportSubjectPublicKeyInfo());
        IConfiguration config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Authentication:BoundStreamRead:PublicKeys:chatbot"] = publicKey,
            ["Authentication:BoundOwnerQuery:AllowedQueries:chatbot"] = configuredAllowlist,
        }).Build();

        IRequestDispatcher mediator = Substitute.For<IRequestDispatcher>();
        QueriesController controller = CreateBoundController(mediator, config, "chatbot");
        var request = new BoundOwnerQueryRequest(
            new SubmitQueryRequest(
                "tenant-a",
                "tenants",
                "tenant-a",
                "ResolveTenantOwnerAuthority",
                Payload: JsonSerializer.SerializeToElement(new { tenantId = "tenant-a" })),
            "user-a");
        controller.Request.Headers[BoundOwnerQueryProof.HeaderName] =
            BoundOwnerQueryProof.Issue(request, "chatbot", privateKey, DateTimeOffset.UtcNow);

        IActionResult result = await controller.SubmitBoundOwnerAuthorityAsync(request, TestContext.Current.CancellationToken);

        _ = result.ShouldBeOfType<ForbidResult>();
        _ = await mediator.DidNotReceive().SendAsync(Arg.Any<SubmitQuery>(), Arg.Any<CancellationToken>());
        controller.HttpContext.Items.ContainsKey(
            Hexalith.EventStore.Pipeline.AuthorizationBehavior<SubmitQuery, SubmitQueryResult>.PrevalidatedAuthorizationContextKey)
            .ShouldBeFalse();
    }

    private static QueriesController CreateBoundController(IRequestDispatcher mediator, IConfiguration configuration, string caller)
        => new(
            mediator,
            Substitute.For<IETagService>(),
            Substitute.For<ITenantValidator>(),
            Substitute.For<IRbacValidator>(),
            NullLogger<QueriesController>.Instance,
            configuration: configuration)
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext
                {
                    User = new ClaimsPrincipal(new ClaimsIdentity(
                    [
                        new Claim(ClaimTypes.NameIdentifier, "workload:" + caller),
                        new Claim(EventStoreWorkloadAuthenticationDefaults.WorkloadClaimType, caller),
                    ], "workload")),
                },
            },
        };
}
