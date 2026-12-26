using System.Security.Claims;
using System.Security.Cryptography;
using System.Text.Json;

using Hexalith.EventStore.Client.Gateway;
using Hexalith.EventStore.Configuration;
using Hexalith.EventStore.Contracts.Commands;
using Hexalith.EventStore.Contracts.Queries;
using Hexalith.EventStore.Contracts.Routing;
using Hexalith.EventStore.Contracts.Streams;
using Hexalith.EventStore.Controllers;
using Hexalith.EventStore.Models;
using Hexalith.EventStore.Server.Commands;
using Hexalith.EventStore.Server.Pipeline.Commands;
using Hexalith.EventStore.Server.Tests.Routing;
using Hexalith.EventStore.ServiceDefaults.Authentication;
using Hexalith.EventStore.ServiceDefaults.Routing;
using Hexalith.EventStore.Testing.Fakes;
using Hexalith.EventStore.Validation;

using Hexalith.EventStore.Server.Pipeline;

using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Primitives;

using NSubstitute;

using Shouldly;

using SubmitCommandRequest = Hexalith.EventStore.Contracts.Commands.SubmitCommandRequest;

namespace Hexalith.EventStore.Server.Tests.Commands;

/// <summary>Verifies fail-closed status polling authorization for bound-workload submissions lacking tenant/domain JWT bindings.</summary>
public sealed class BoundWorkloadCommandStatusTests
{
    private const string Caller = "chatbot";
    private const string Domain = "chatbot";
    private const string Tenant = "tenant-a";
    private const string MessageId = "01ARZ3NDEKTSV4RRFFQ69G5FAV";
    private const string CorrelationId = "01ARZ3NDEKTSV4RRFFQ69G5FAW";

    /// <summary>Verifies an unbound workload accepted by SubmitBoundWorkload can poll the returned Location URL with a signed status lookup proof.</summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Fact]
    public async Task UnboundWorkloadAcceptedBySubmitBoundWorkloadCanPollReturnedLocation()
    {
        using RSA key = RSA.Create(2048);
        string privateKey = Convert.ToBase64String(key.ExportPkcs8PrivateKey());
        string publicKey = Convert.ToBase64String(key.ExportSubjectPublicKeyInfo());
        IConfiguration configuration = BuildConfiguration(Caller, publicKey, Domain);
        var store = new InMemoryCommandStatusStore();
        IRequestDispatcher mediator = Substitute.For<IRequestDispatcher>();
        mediator.SendAsync(Arg.Any<SubmitCommand>(), Arg.Any<CancellationToken>()).Returns(async call =>
        {
            SubmitCommand submitted = call.Arg<SubmitCommand>();
            await store.WriteStatusAsync(
                submitted.Tenant,
                submitted.MessageId,
                new CommandStatusRecord(
                    CommandStatus.Completed,
                    DateTimeOffset.UtcNow,
                    submitted.AggregateId,
                    EventCount: 1,
                    RejectionEventType: null,
                    FailureReason: null,
                    TimeoutDuration: null,
                    MessageId: submitted.MessageId,
                    CorrelationId: CorrelationId)
                {
                    Domain = submitted.Domain,
                    CommittedEventSequence = 4,
                },
                CancellationToken.None).ConfigureAwait(false);
            return new SubmitCommandResult(CorrelationId, submitted.MessageId);
        });

        var commandsController = new CommandsController(
            mediator,
            new ExtensionMetadataSanitizer(Options.Create(new ExtensionMetadataOptions())),
            NullLogger<CommandsController>.Instance,
            configuration: configuration)
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = CreateWorkloadContext(Caller, includeSubject: true),
            },
        };
        commandsController.Request.Scheme = "https";
        commandsController.Request.Host = new HostString("localhost");

        var command = new SubmitCommandRequest(
            MessageId,
            "Tenant-A",
            Domain,
            "entry-1",
            "GrantChatBotAuthority",
            JsonSerializer.SerializeToElement(new { authorityKey = "entry-1" }));
        var bound = new BoundWorkloadCommandRequest(command, "actor-alpha");
        commandsController.Request.Headers[BoundWorkloadCommandProof.HeaderName] =
            BoundWorkloadCommandProof.Issue(bound, Caller, privateKey, DateTimeOffset.UtcNow);

        IActionResult submitResult = await commandsController.SubmitBoundWorkload(bound, TestContext.Current.CancellationToken);
        _ = submitResult.ShouldBeOfType<AcceptedResult>();

        string location = commandsController.Response.Headers.Location.ToString();
        location.ShouldBe($"https://localhost/api/v1/commands/status/workload/{Tenant}/{MessageId}");

        Uri locationUri = new(location);
        string[] segments = locationUri.AbsolutePath.Trim('/').Split('/');
        string polledTenant = Uri.UnescapeDataString(segments[^2]);
        string polledMessageId = Uri.UnescapeDataString(segments[^1]);

        CommandStatusController statusController = CreateStatusController(
            store,
            configuration,
            CreateWorkloadContext(Caller, includeSubject: true));
        statusController.Request.Headers[BoundWorkloadCommandProof.HeaderName] =
            BoundWorkloadCommandProof.IssueStatusLookup(polledTenant, polledMessageId, Caller, privateKey, DateTimeOffset.UtcNow);

        CommandStatusResponse status = (await statusController.GetWorkloadStatus(
            polledTenant,
            polledMessageId,
            TestContext.Current.CancellationToken))
            .ShouldBeOfType<OkObjectResult>()
            .Value.ShouldBeOfType<CommandStatusResponse>();

        status.TenantId.ShouldBe(Tenant);
        status.Domain.ShouldBe(Domain);
        status.MessageId.ShouldBe(MessageId);
        status.CorrelationId.ShouldBe(CorrelationId);
        status.AggregateId.ShouldBe("entry-1");
        status.Status.ShouldBe("Completed");
        status.EventCount.ShouldBe(1);
        status.CommittedEventSequence.ShouldBe(4);
    }

    /// <summary>Verifies mixed-case route tenant canonicalizes before proof verification and storage lookup.</summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Fact]
    public async Task MixedCaseRouteTenantUsesCanonicalStatusLookupProofAndStorageTenant()
    {
        using RSA key = RSA.Create(2048);
        string privateKey = Convert.ToBase64String(key.ExportPkcs8PrivateKey());
        string publicKey = Convert.ToBase64String(key.ExportSubjectPublicKeyInfo());
        IConfiguration configuration = BuildConfiguration(Caller, publicKey, Domain);
        ICommandStatusStore store = Substitute.For<ICommandStatusStore>();
        store.ReadStatusAsync("acme", MessageId, Arg.Any<CancellationToken>()).Returns(
            new CommandStatusRecord(CommandStatus.Completed, DateTimeOffset.UtcNow, "agg-1", 1, null, null, null, MessageId, CorrelationId)
            {
                Domain = Domain,
            });

        CommandStatusController controller = CreateStatusController(store, configuration, CreateWorkloadContext(Caller, includeSubject: true));
        controller.Request.Headers[BoundWorkloadCommandProof.HeaderName] =
            BoundWorkloadCommandProof.IssueStatusLookup("acme", MessageId, Caller, privateKey, DateTimeOffset.UtcNow);

        CommandStatusResponse response = (await controller.GetWorkloadStatus("AcMe", MessageId, TestContext.Current.CancellationToken))
            .ShouldBeOfType<OkObjectResult>()
            .Value.ShouldBeOfType<CommandStatusResponse>();

        response.TenantId.ShouldBe("acme");
        _ = await store.Received(1).ReadStatusAsync("acme", MessageId, Arg.Any<CancellationToken>());
    }

    /// <summary>Verifies cross-domain and missing-domain records return 404 NotFound without leaking existence.</summary>
    /// <param name="recordDomain">The stored command domain outside the caller allowlist.</param>
    /// <returns>A task representing the asynchronous test.</returns>
    [Theory]
    [InlineData("projects")]
    [InlineData(null)]
    [InlineData("")]
    public async Task UnboundWorkloadStatusLookupReturnsNotFoundForDisallowedOrMissingRecordDomain(string? recordDomain)
    {
        using RSA key = RSA.Create(2048);
        string privateKey = Convert.ToBase64String(key.ExportPkcs8PrivateKey());
        string publicKey = Convert.ToBase64String(key.ExportSubjectPublicKeyInfo());
        IConfiguration configuration = BuildConfiguration(Caller, publicKey, Domain);
        ICommandStatusStore store = Substitute.For<ICommandStatusStore>();
        store.ReadStatusAsync(Tenant, MessageId, Arg.Any<CancellationToken>()).Returns(
            new CommandStatusRecord(CommandStatus.Completed, DateTimeOffset.UtcNow, "agg-1", 1, null, null, null, MessageId, CorrelationId)
            {
                Domain = recordDomain,
            });

        CommandStatusController controller = CreateStatusController(store, configuration, CreateWorkloadContext(Caller, includeSubject: true));
        controller.Request.Headers[BoundWorkloadCommandProof.HeaderName] =
            BoundWorkloadCommandProof.IssueStatusLookup(Tenant, MessageId, Caller, privateKey, DateTimeOffset.UtcNow);

        _ = (await controller.GetWorkloadStatus(Tenant, MessageId, TestContext.Current.CancellationToken))
            .ShouldBeOfType<NotFoundResult>();
        _ = await store.Received(1).ReadStatusAsync(Tenant, MessageId, Arg.Any<CancellationToken>());
    }

    /// <summary>Verifies missing, invalid, expired, duplicate, wrong-scope, and wrong-purpose proofs fail closed with 403 before touching storage.</summary>
    /// <param name="scenario">The invalid proof scenario.</param>
    /// <returns>A task representing the asynchronous test.</returns>
    [Theory]
    [InlineData("missing")]
    [InlineData("empty")]
    [InlineData("malformed")]
    [InlineData("expired")]
    [InlineData("future")]
    [InlineData("wrong-tenant")]
    [InlineData("wrong-message")]
    [InlineData("wrong-caller")]
    [InlineData("wrong-key")]
    [InlineData("submit-proof")]
    [InlineData("stream-read-proof")]
    [InlineData("owner-query-proof")]
    [InlineData("governed-lookup-proof")]
    [InlineData("duplicate-header")]
    public async Task InvalidOrWrongPurposeStatusProofReturnsForbidWithoutReadingStore(string scenario)
    {
        using RSA key = RSA.Create(2048);
        using RSA otherKey = RSA.Create(2048);
        string privateKey = Convert.ToBase64String(key.ExportPkcs8PrivateKey());
        string otherPrivateKey = Convert.ToBase64String(otherKey.ExportPkcs8PrivateKey());
        string publicKey = Convert.ToBase64String(key.ExportSubjectPublicKeyInfo());
        IConfiguration configuration = BuildConfiguration(Caller, publicKey, Domain);
        ICommandStatusStore store = Substitute.For<ICommandStatusStore>();
        CommandStatusController controller = CreateStatusController(store, configuration, CreateWorkloadContext(Caller, includeSubject: true));
        DateTimeOffset now = DateTimeOffset.UtcNow;

        switch (scenario)
        {
            case "missing":
                break;
            case "empty":
                controller.Request.Headers[BoundWorkloadCommandProof.HeaderName] = string.Empty;
                break;
            case "malformed":
                controller.Request.Headers[BoundWorkloadCommandProof.HeaderName] = "not-a-valid-proof";
                break;
            case "expired":
                controller.Request.Headers[BoundWorkloadCommandProof.HeaderName] =
                    BoundWorkloadCommandProof.IssueStatusLookup(Tenant, MessageId, Caller, privateKey, now.AddSeconds(-31));
                break;
            case "future":
                controller.Request.Headers[BoundWorkloadCommandProof.HeaderName] =
                    BoundWorkloadCommandProof.IssueStatusLookup(Tenant, MessageId, Caller, privateKey, now.AddSeconds(10));
                break;
            case "wrong-tenant":
                controller.Request.Headers[BoundWorkloadCommandProof.HeaderName] =
                    BoundWorkloadCommandProof.IssueStatusLookup("tenant-b", MessageId, Caller, privateKey, now);
                break;
            case "wrong-message":
                controller.Request.Headers[BoundWorkloadCommandProof.HeaderName] =
                    BoundWorkloadCommandProof.IssueStatusLookup(Tenant, "01ARZ3NDEKTSV4RRFFQ69G5FAW", Caller, privateKey, now);
                break;
            case "wrong-caller":
                controller.Request.Headers[BoundWorkloadCommandProof.HeaderName] =
                    BoundWorkloadCommandProof.IssueStatusLookup(Tenant, MessageId, "other-caller", privateKey, now);
                break;
            case "wrong-key":
                controller.Request.Headers[BoundWorkloadCommandProof.HeaderName] =
                    BoundWorkloadCommandProof.IssueStatusLookup(Tenant, MessageId, Caller, otherPrivateKey, now);
                break;
            case "submit-proof":
                controller.Request.Headers[BoundWorkloadCommandProof.HeaderName] = BoundWorkloadCommandProof.Issue(
                    new BoundWorkloadCommandRequest(
                        new SubmitCommandRequest(MessageId, Tenant, Domain, "entry-1", "Cmd", JsonSerializer.SerializeToElement(new { })),
                        "actor-1"),
                    Caller,
                    privateKey,
                    now);
                break;
            case "stream-read-proof":
                controller.Request.Headers[BoundWorkloadCommandProof.HeaderName] = BoundStreamReadProof.Issue(
                    new StreamReadRequest(Tenant, BoundWorkloadCommandProof.StatusLookupDomainScope, MessageId),
                    Caller,
                    privateKey,
                    now);
                break;
            case "owner-query-proof":
                controller.Request.Headers[BoundWorkloadCommandProof.HeaderName] = BoundOwnerQueryProof.Issue(
                    new BoundOwnerQueryRequest(
                        new SubmitQueryRequest(Tenant, Domain, "entry-1", "GetState", Payload: JsonSerializer.SerializeToElement(new { })),
                        "actor-1"),
                    Caller,
                    privateKey,
                    now);
                break;
            case "governed-lookup-proof":
                controller.Request.Headers[BoundWorkloadCommandProof.HeaderName] = BoundGovernedCommandProof.Issue(
                    new GovernedCommandRequest(
                        new SubmitCommandRequest(MessageId, Tenant, Domain, "entry-1", "Cmd", JsonSerializer.SerializeToElement(new { })),
                        "actor-1",
                        "human",
                        "contract-v1",
                        "op-1",
                        0,
                        JsonSerializer.SerializeToElement(new { })),
                    Caller,
                    privateKey,
                    now,
                    lookup: true);
                break;
            case "duplicate-header":
                string validProof = BoundWorkloadCommandProof.IssueStatusLookup(Tenant, MessageId, Caller, privateKey, now);
                controller.Request.Headers[BoundWorkloadCommandProof.HeaderName] = new StringValues([validProof, validProof]);
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(scenario), scenario, null);
        }

        _ = (await controller.GetWorkloadStatus(Tenant, MessageId, TestContext.Current.CancellationToken))
            .ShouldBeOfType<ForbidResult>();
        store.ReceivedCalls().ShouldBeEmpty();
    }

    /// <summary>Verifies mismatched, missing, or duplicate workload subject claims or missing allowlist fail closed with 403.</summary>
    /// <param name="scenario">The caller identity or configuration failure scenario.</param>
    /// <returns>A task representing the asynchronous test.</returns>
    [Theory]
    [InlineData("missing-subject")]
    [InlineData("wrong-subject")]
    [InlineData("duplicate-subject")]
    [InlineData("duplicate-caller")]
    [InlineData("missing-allowed-domains")]
    [InlineData("empty-allowed-domains")]
    [InlineData("wildcard-only-allowed-domains")]
    [InlineData("missing-public-key")]
    [InlineData("null-configuration")]
    public async Task InvalidWorkloadSubjectOrConfigurationReturnsForbidWithoutReadingStore(string scenario)
    {
        using RSA key = RSA.Create(2048);
        string privateKey = Convert.ToBase64String(key.ExportPkcs8PrivateKey());
        string publicKey = Convert.ToBase64String(key.ExportSubjectPublicKeyInfo());

        IConfiguration? configuration = scenario switch
        {
            "missing-allowed-domains" => BuildConfiguration(Caller, publicKey, allowedDomains: null),
            "empty-allowed-domains" => BuildConfiguration(Caller, publicKey, allowedDomains: " , "),
            "wildcard-only-allowed-domains" => BuildConfiguration(Caller, publicKey, allowedDomains: "*"),
            "missing-public-key" => BuildConfiguration(Caller, publicKey: null, allowedDomains: Domain),
            "null-configuration" => null,
            _ => BuildConfiguration(Caller, publicKey, Domain),
        };

        List<Claim> claims = [new Claim(EventStoreWorkloadAuthenticationDefaults.WorkloadClaimType, Caller)];
        switch (scenario)
        {
            case "missing-subject":
                break;
            case "wrong-subject":
                claims.Add(new Claim(ClaimTypes.NameIdentifier, "workload:other"));
                break;
            case "duplicate-subject":
                claims.Add(new Claim(ClaimTypes.NameIdentifier, "workload:" + Caller));
                claims.Add(new Claim(ClaimTypes.NameIdentifier, "workload:" + Caller));
                break;
            case "duplicate-caller":
                claims.Add(new Claim(EventStoreWorkloadAuthenticationDefaults.WorkloadClaimType, Caller));
                claims.Add(new Claim(ClaimTypes.NameIdentifier, "workload:" + Caller));
                break;
            default:
                claims.Add(new Claim(ClaimTypes.NameIdentifier, "workload:" + Caller));
                break;
        }

        ICommandStatusStore store = Substitute.For<ICommandStatusStore>();
        var httpContext = new DefaultHttpContext
        {
            User = new ClaimsPrincipal(new ClaimsIdentity(claims, "workload")),
        };
        CommandStatusController controller = CreateStatusController(store, configuration, httpContext);
        controller.Request.Headers[BoundWorkloadCommandProof.HeaderName] =
            BoundWorkloadCommandProof.IssueStatusLookup(Tenant, MessageId, Caller, privateKey, DateTimeOffset.UtcNow);

        _ = (await controller.GetWorkloadStatus(Tenant, MessageId, TestContext.Current.CancellationToken))
            .ShouldBeOfType<ForbidResult>();
        store.ReceivedCalls().ShouldBeEmpty();
    }

    /// <summary>Verifies conflicting headers and query parameters fail closed even with a valid status lookup proof.</summary>
    /// <param name="source">The conflicting header or query key.</param>
    /// <param name="value">The conflicting value.</param>
    /// <returns>A task representing the asynchronous test.</returns>
    [Theory]
    [InlineData("X-Hexalith-Tenant", Tenant)]
    [InlineData("X-Hexalith-Scope", "platform:tenants")]
    [InlineData("tenant", Tenant)]
    [InlineData("tenantId", "tenant-b")]
    public async Task ConflictingHeadersOrQuerySelectorsFailClosedEvenWithValidProof(string source, string value)
    {
        ArgumentNullException.ThrowIfNull(source);
        using RSA key = RSA.Create(2048);
        string privateKey = Convert.ToBase64String(key.ExportPkcs8PrivateKey());
        string publicKey = Convert.ToBase64String(key.ExportSubjectPublicKeyInfo());
        IConfiguration configuration = BuildConfiguration(Caller, publicKey, Domain);
        ICommandStatusStore store = Substitute.For<ICommandStatusStore>();
        CommandStatusController controller = CreateStatusController(store, configuration, CreateWorkloadContext(Caller, includeSubject: true));
        controller.Request.Headers[BoundWorkloadCommandProof.HeaderName] =
            BoundWorkloadCommandProof.IssueStatusLookup(Tenant, MessageId, Caller, privateKey, DateTimeOffset.UtcNow);

        if (source.StartsWith("X-", StringComparison.Ordinal))
        {
            controller.Request.Headers[source] = value;
        }
        else
        {
            controller.Request.QueryString = QueryString.Create(source, value);
        }

        _ = (await controller.GetWorkloadStatus(Tenant, MessageId, TestContext.Current.CancellationToken))
            .ShouldBeOfType<ForbidResult>();
        store.ReceivedCalls().ShouldBeEmpty();
    }

    /// <summary>Verifies partial or mismatched JWT bindings can never be bypassed by a valid status lookup proof.</summary>
    /// <param name="boundTenant">The JWT tenant binding claim, if present.</param>
    /// <param name="boundDomain">The JWT domain binding claim, if present.</param>
    /// <returns>A task representing the asynchronous test.</returns>
    [Theory]
    [InlineData(Tenant, null)]
    [InlineData(null, Domain)]
    [InlineData("tenant-b", Domain)]
    [InlineData("TENANT-A", Domain)]
    [InlineData(Tenant, "   ")]
    public async Task PartialOrMismatchedJwtBindingsNeverBypassWithValidProof(string? boundTenant, string? boundDomain)
    {
        using RSA key = RSA.Create(2048);
        string privateKey = Convert.ToBase64String(key.ExportPkcs8PrivateKey());
        string publicKey = Convert.ToBase64String(key.ExportSubjectPublicKeyInfo());
        IConfiguration configuration = BuildConfiguration(Caller, publicKey, Domain);
        ICommandStatusStore store = Substitute.For<ICommandStatusStore>();
        DefaultHttpContext httpContext = CreateWorkloadContext(Caller, includeSubject: true, boundTenant, boundDomain);
        CommandStatusController controller = CreateStatusController(store, configuration, httpContext);
        controller.Request.Headers[BoundWorkloadCommandProof.HeaderName] =
            BoundWorkloadCommandProof.IssueStatusLookup(Tenant, MessageId, Caller, privateKey, DateTimeOffset.UtcNow);

        _ = (await controller.GetWorkloadStatus(Tenant, MessageId, TestContext.Current.CancellationToken))
            .ShouldBeOfType<ForbidResult>();
        store.ReceivedCalls().ShouldBeEmpty();
    }

    /// <summary>Verifies a valid proof never relaxes a JWT domain binding, and an invalid proof still fails closed when JWT bindings match.</summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Fact]
    public async Task BoundJwtCombinedWithProofIntersectsConstraintsAndFailsClosedOnInvalidProof()
    {
        using RSA key = RSA.Create(2048);
        string privateKey = Convert.ToBase64String(key.ExportPkcs8PrivateKey());
        string publicKey = Convert.ToBase64String(key.ExportSubjectPublicKeyInfo());
        IConfiguration configuration = BuildConfiguration(Caller, publicKey, $"{Domain},other-domain");
        ICommandStatusStore store = Substitute.For<ICommandStatusStore>();
        store.ReadStatusAsync(Tenant, MessageId, Arg.Any<CancellationToken>()).Returns(
            new CommandStatusRecord(CommandStatus.Completed, DateTimeOffset.UtcNow, "agg-1", 1, null, null, null, MessageId, CorrelationId)
            {
                Domain = Domain,
            });

        // JWT bound to other-domain, proof valid, AllowedDomains includes chatbot -> JWT domain binding still enforced (404).
        CommandStatusController mismatchedDomainJwt = CreateStatusController(
            store,
            configuration,
            CreateWorkloadContext(Caller, includeSubject: true, boundTenant: Tenant, boundDomain: "other-domain"));
        mismatchedDomainJwt.Request.Headers[BoundWorkloadCommandProof.HeaderName] =
            BoundWorkloadCommandProof.IssueStatusLookup(Tenant, MessageId, Caller, privateKey, DateTimeOffset.UtcNow);
        _ = (await mismatchedDomainJwt.GetWorkloadStatus(Tenant, MessageId, TestContext.Current.CancellationToken))
            .ShouldBeOfType<NotFoundResult>();

        // Matching JWT bindings + invalid proof -> 403 Forbid before store read.
        ICommandStatusStore untouchedStore = Substitute.For<ICommandStatusStore>();
        CommandStatusController invalidProofWithJwt = CreateStatusController(
            untouchedStore,
            configuration,
            CreateWorkloadContext(Caller, includeSubject: true, boundTenant: Tenant, boundDomain: Domain));
        invalidProofWithJwt.Request.Headers[BoundWorkloadCommandProof.HeaderName] = "tampered";
        _ = (await invalidProofWithJwt.GetWorkloadStatus(Tenant, MessageId, TestContext.Current.CancellationToken))
            .ShouldBeOfType<ForbidResult>();
        untouchedStore.ReceivedCalls().ShouldBeEmpty();

        // Matching JWT bindings + valid proof + domain in AllowedDomains -> 200 OK.
        CommandStatusController matchingBoth = CreateStatusController(
            store,
            configuration,
            CreateWorkloadContext(Caller, includeSubject: true, boundTenant: Tenant, boundDomain: Domain));
        matchingBoth.Request.Headers[BoundWorkloadCommandProof.HeaderName] =
            BoundWorkloadCommandProof.IssueStatusLookup(Tenant, MessageId, Caller, privateKey, DateTimeOffset.UtcNow);
        _ = (await matchingBoth.GetWorkloadStatus(Tenant, MessageId, TestContext.Current.CancellationToken))
            .ShouldBeOfType<OkObjectResult>();
    }

    /// <summary>Verifies platform-scope SubmitBoundWorkload emits the human status Location URL rather than the reserved storage tenant path.</summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Fact]
    public async Task PlatformScopeSubmitBoundWorkloadReturnsPlatformStatusLocationWithoutReservedTenant()
    {
        using RSA key = RSA.Create(2048);
        string privateKey = Convert.ToBase64String(key.ExportPkcs8PrivateKey());
        string publicKey = Convert.ToBase64String(key.ExportSubjectPublicKeyInfo());
        IConfiguration configuration = BuildConfiguration(Caller, publicKey, "tenants");
        IRequestDispatcher mediator = Substitute.For<IRequestDispatcher>();
        mediator.SendAsync(Arg.Any<SubmitCommand>(), Arg.Any<CancellationToken>())
            .Returns(new SubmitCommandResult(CorrelationId, MessageId));

        RouteCatalogEnvelope envelope = new RouteCatalogTestFixture().Envelope;
        var snapshot = new CommittedRouteCatalogSnapshot(
            RouteCatalogCodec.Encode(envelope),
            RouteCatalogCodec.ComputeRootDigest(envelope),
            1);
        var lease = new RouteCatalogDispatchLease(snapshot, static () => Task.CompletedTask);
        IRouteCatalogAuthority authority = Substitute.For<IRouteCatalogAuthority>();
        authority.AcquireAsync(Arg.Any<CancellationToken>()).Returns(Task.FromResult(lease));

        var humanPrincipal = new ClaimsPrincipal(new ClaimsIdentity(
        [
            new Claim("sub", "admin-user"),
            new Claim("eventstore:permission", "tenants:create"),
        ], JwtBearerDefaults.AuthenticationScheme));
        IAuthenticationService authService = Substitute.For<IAuthenticationService>();
        authService.AuthenticateAsync(Arg.Any<HttpContext>(), JwtBearerDefaults.AuthenticationScheme)
            .Returns(AuthenticateResult.Success(new AuthenticationTicket(humanPrincipal, JwtBearerDefaults.AuthenticationScheme)));

        var serviceProvider = new ServiceCollection()
            .AddSingleton(authService)
            .BuildServiceProvider();
        await using (serviceProvider.ConfigureAwait(false))
        {
            DefaultHttpContext httpContext = CreateWorkloadContext(Caller, includeSubject: true);
            httpContext.RequestServices = serviceProvider;
            httpContext.Request.Scheme = "https";
            httpContext.Request.Host = new HostString("localhost");
            httpContext.Request.Headers["X-Hexalith-Scope"] = "platform:tenants";

            var controller = new CommandsController(
                mediator,
                new ExtensionMetadataSanitizer(Options.Create(new ExtensionMetadataOptions())),
                NullLogger<CommandsController>.Instance,
                configuration: configuration,
                catalogAuthority: authority)
            {
                ControllerContext = new ControllerContext { HttpContext = httpContext },
            };

            var command = new SubmitCommandRequest(
                MessageId,
                "platform:tenants",
                "tenants",
                "acme",
                "CreateTenant",
                JsonSerializer.SerializeToElement(new { tenantId = "acme" }));
            var bound = new BoundWorkloadCommandRequest(command, "admin-user");
            controller.Request.Headers[BoundWorkloadCommandProof.HeaderName] =
                BoundWorkloadCommandProof.Issue(bound, Caller, privateKey, DateTimeOffset.UtcNow);

            _ = (await controller.SubmitBoundWorkload(bound, TestContext.Current.CancellationToken))
                .ShouldBeOfType<AcceptedResult>();

            string location = controller.Response.Headers.Location.ToString();
            location.ShouldBe($"https://localhost/api/v1/commands/status/{MessageId}");
            location.ShouldNotContain("/workload/system/");
        }
    }

    /// <summary>Verifies DI activation injects IConfiguration into CommandStatusController without resolving the legacy correlation index.</summary>
    /// <returns>A task representing the asynchronous test.</returns>
    [Fact]
    public async Task DiActivationInjectsConfigurationForProofVerificationWithoutRequestingCorrelationIndex()
    {
        using RSA key = RSA.Create(2048);
        string privateKey = Convert.ToBase64String(key.ExportPkcs8PrivateKey());
        string publicKey = Convert.ToBase64String(key.ExportSubjectPublicKeyInfo());
        IConfiguration configuration = BuildConfiguration(Caller, publicKey, Domain);
        var store = new InMemoryCommandStatusStore();
        await store.WriteStatusAsync(
            Tenant,
            MessageId,
            new CommandStatusRecord(CommandStatus.Completed, DateTimeOffset.UtcNow, "agg-1", 1, null, null, null, MessageId, CorrelationId)
            {
                Domain = Domain,
            },
            TestContext.Current.CancellationToken);

        await using ServiceProvider provider = new ServiceCollection()
            .AddSingleton<ICommandStatusStore>(store)
            .AddSingleton<ILogger<CommandStatusController>>(NullLogger<CommandStatusController>.Instance)
            .AddSingleton(configuration)
            .AddSingleton<ICommandCorrelationIndex>(_ => throw new InvalidOperationException("Legacy index must not be requested."))
            .BuildServiceProvider();

        ObjectFactory factory = ActivatorUtilities.CreateFactory(typeof(CommandStatusController), Type.EmptyTypes);
        var controller = (CommandStatusController)factory(provider, []);
        controller.ControllerContext = new ControllerContext
        {
            HttpContext = CreateWorkloadContext(Caller, includeSubject: true),
        };
        controller.Request.Headers[BoundWorkloadCommandProof.HeaderName] =
            BoundWorkloadCommandProof.IssueStatusLookup(Tenant, MessageId, Caller, privateKey, DateTimeOffset.UtcNow);

        _ = (await controller.GetWorkloadStatus(Tenant, MessageId, TestContext.Current.CancellationToken))
            .ShouldBeOfType<OkObjectResult>();
    }

    private static IConfiguration BuildConfiguration(string caller, string? publicKey, string? allowedDomains)
    {
        var values = new Dictionary<string, string?>();
        if (publicKey is not null)
        {
            values[$"Authentication:BoundStreamRead:PublicKeys:{caller}"] = publicKey;
        }

        if (allowedDomains is not null)
        {
            values[$"Authentication:BoundCommand:AllowedDomains:{caller}"] = allowedDomains;
        }

        return new ConfigurationBuilder().AddInMemoryCollection(values).Build();
    }

    private static DefaultHttpContext CreateWorkloadContext(
        string caller,
        bool includeSubject,
        string? boundTenant = null,
        string? boundDomain = null)
    {
        List<Claim> claims = [new Claim(EventStoreWorkloadAuthenticationDefaults.WorkloadClaimType, caller)];
        if (includeSubject)
        {
            claims.Add(new Claim(ClaimTypes.NameIdentifier, "workload:" + caller));
        }

        if (boundTenant is not null)
        {
            claims.Add(new Claim(EventStoreWorkloadAuthenticationDefaults.TenantBindingClaimType, boundTenant));
        }

        if (boundDomain is not null)
        {
            claims.Add(new Claim(EventStoreWorkloadAuthenticationDefaults.DomainBindingClaimType, boundDomain));
        }

        return new DefaultHttpContext
        {
            User = new ClaimsPrincipal(new ClaimsIdentity(claims, "workload")),
        };
    }

    private static CommandStatusController CreateStatusController(
        ICommandStatusStore store,
        IConfiguration? configuration,
        HttpContext httpContext)
        => new(store, NullLogger<CommandStatusController>.Instance, configuration)
        {
            ControllerContext = new ControllerContext { HttpContext = httpContext },
        };
}
