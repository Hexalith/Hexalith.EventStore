extern alias eventstore;

using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

using Hexalith.EventStore.Authentication;
using Hexalith.EventStore.Client.Gateway;
using Hexalith.EventStore.Client.Registration;
using Hexalith.EventStore.Contracts.Commands;
using Hexalith.EventStore.Contracts.Effects;
using Hexalith.EventStore.Contracts.Queries;
using Hexalith.EventStore.DomainService;
using Hexalith.EventStore.ErrorHandling;
using Hexalith.EventStore.HealthChecks;
using Hexalith.EventStore.Server.Actors;
using Hexalith.EventStore.Server.Commands;
using Hexalith.EventStore.Server.DomainServices;
using Hexalith.EventStore.Server.Pipeline.Commands;
using Hexalith.EventStore.Server.Tests.Integration;
using Hexalith.EventStore.Server.Tests.TestUtilities;
using Hexalith.EventStore.ServiceDefaults.Authentication;

using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

using NSubstitute;

using Shouldly;

using EventStoreProgram = eventstore::Program;

namespace Hexalith.EventStore.Server.Tests.Authentication;

/// <summary>
/// Story 5.5 (FR28): the <c>DaprInternal</c> boundary of the real EventStore host never mints identity from a
/// plaintext <c>dapr-caller-app-id</c> header or a wire administrator flag. It admits an internal caller only with
/// the app-channel token plus a short-lived workload assertion from the trusted issuer, and the resulting principal
/// carries no administrator, tenant, or permission authority. Every denial performs zero downstream work.
/// </summary>
public sealed class DaprInternalAuthenticationHandlerTests : IClassFixture<DaprInternalAuthenticationHandlerTests.InternalBoundaryFactory>
{
    private const string ChannelToken = "story-5-5-channel-token";
    private const string Audience = DaprInternalAuthenticationOptions.DefaultAudience;
    private const string AllowedCaller = "reactor";
    private const string TrustedEffectsRoute = "/api/v1/trusted-effects";
    private const string CommandsRoute = "/api/v1/commands";

    /// <summary>The bound platform command keeps its separate workload and human credential checks.</summary>
    [Theory]
    [InlineData("/api/v1/commands/bound/workload", "platform:global-administrators", HttpStatusCode.Forbidden)]
    [InlineData("/api/v1/commands/bound/workload", "tenant-a", HttpStatusCode.Unauthorized)]
    [InlineData("/api/v1/commands/workload", "platform:global-administrators", HttpStatusCode.Unauthorized)]
    public async Task BoundPlatformCommandKeepsBothCredentialBoundaries(
        string route, string scope, HttpStatusCode expectedStatus)
    {
        using HttpClient client = _factory.CreateClient();
        var command = new SubmitCommandRequest("01ARZ3NDEKTSV4RRFFQ69G5FAV", scope,
            "global-administrators", "global-administrators", "BootstrapGlobalAdmin",
            JsonSerializer.SerializeToElement(new { userId = "administrator" }));
        using var request = new HttpRequestMessage(HttpMethod.Post, route)
        {
            Content = JsonContent.Create(new BoundWorkloadCommandRequest(command, "administrator")),
        };
        AddInternalHeaders(request, WorkloadAssertionTestTokens.Create(Audience, AllowedCaller,
            [EventStoreWorkloadOperations.GatewayCommandSubmit]), includeChannelToken: true);
        request.Headers.Add("X-Hexalith-Scope", scope);
        request.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", TestJwtHelper.GenerateToken());

        using HttpResponseMessage response = await client.SendAsync(request, TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(expectedStatus);
        _factory.CommandRouter.ReceivedCalls().ShouldBeEmpty();
    }

    /// <summary>Signed owner-query requests with absent, mismatched, or out-of-scope human proof cannot dispatch.</summary>
    [Theory]
    [InlineData("missing-bearer")]
    [InlineData("wrong-actor")]
    [InlineData("wrong-tenant")]
    [InlineData("mixed-provenance")]
    [InlineData("unconfigured-domain")]
    public async Task BoundOwnerQueryRejectsInvalidHumanProofWithoutDispatchAsync(string scenario)
    {
        const string OwnerDomain = "owners";
        const string OwnerQuery = "ResolveOwner";
        const string ForwardedAudience = "owner-query-human";
        const string Actor = "actor-a";
        using RSA key = RSA.Create(2048);
        Hexalith.EventStore.Server.Pipeline.IRequestDispatcher mediator = Substitute.For<Hexalith.EventStore.Server.Pipeline.IRequestDispatcher>();
        await using var factory = _factory.WithWebHostBuilder(builder =>
        {
            _ = builder.ConfigureAppConfiguration((_, configuration) => configuration.AddInMemoryCollection(new Dictionary<string, string?>
            {
                [ForwardedOwnerQueryCaller.AudienceKey] = ForwardedAudience,
                [$"Authentication:BoundOwnerQuery:ForwardedHumanQueries:{AllowedCaller}:{OwnerDomain}:{OwnerQuery}"] = "tenant",
                [$"Authentication:BoundOwnerQuery:AllowedQueries:{AllowedCaller}"] = scenario == "unconfigured-domain"
                    ? $"{OwnerDomain}:{OwnerQuery},other-owner:{OwnerQuery}"
                    : $"{OwnerDomain}:{OwnerQuery}",
                [$"Authentication:BoundStreamRead:PublicKeys:{AllowedCaller}"] = Convert.ToBase64String(key.ExportSubjectPublicKeyInfo()),
            }));
            _ = builder.ConfigureTestServices(services => services.Replace(ServiceDescriptor.Singleton(mediator)));
        });
        using HttpClient client = factory.CreateClient();
        mediator.ClearReceivedCalls();

        var bound = new BoundOwnerQueryRequest(new SubmitQueryRequest("tenant-a",
            scenario == "unconfigured-domain" ? "other-owner" : OwnerDomain, "aggregate-a", OwnerQuery,
            Payload: JsonSerializer.SerializeToElement(new { selector = "one" })), Actor)
        {
            OriginatingAssertion = scenario == "mixed-provenance" ? "unexpected-originating-assertion" : null,
        };
        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/v1/queries/owner-authority/workload")
        {
            Content = JsonContent.Create(bound),
        };
        AddInternalHeaders(request, WorkloadAssertionTestTokens.Create(Audience, AllowedCaller,
            [EventStoreWorkloadOperations.GatewayOwnerAuthorityQuery]), includeChannelToken: true);
        request.Headers.Add(BoundOwnerQueryProof.HeaderName, BoundOwnerQueryProof.Issue(bound, AllowedCaller,
            Convert.ToBase64String(key.ExportPkcs8PrivateKey()), DateTimeOffset.UtcNow));
        if (scenario != "missing-bearer")
        {
            string bearer = new Microsoft.IdentityModel.JsonWebTokens.JsonWebTokenHandler().CreateToken(new Microsoft.IdentityModel.Tokens.SecurityTokenDescriptor
            {
                Issuer = WorkloadAssertionTestTokens.Issuer,
                Audience = ForwardedAudience,
                Claims = new Dictionary<string, object>(StringComparer.Ordinal)
                {
                    ["sub"] = scenario == "wrong-actor" ? "actor-b" : Actor,
                    ["eventstore:surface"] = "ui",
                    ["eventstore:tenant"] = scenario == "wrong-tenant" ? "tenant-b" : "tenant-a",
                },
                SigningCredentials = new Microsoft.IdentityModel.Tokens.SigningCredentials(
                    new Microsoft.IdentityModel.Tokens.SymmetricSecurityKey(Encoding.UTF8.GetBytes(AuthenticationTestEnvironment.SigningKey)),
                    Microsoft.IdentityModel.Tokens.SecurityAlgorithms.HmacSha256),
            });
            request.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", bearer);
        }

        using HttpResponseMessage response = await client.SendAsync(request, TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        mediator.ReceivedCalls().ShouldBeEmpty();
    }

    /// <summary>
    /// QCL-6: an OIDC/configuration outage on <see cref="ForwardedOwnerQueryCaller.Scheme"/> returns a bounded 503
    /// instead of 403 without leaking token or exception details, while genuine JWT validation failures preserve 403.
    /// </summary>
    /// <param name="scenario">The forwarded-human validation failure or outage scenario.</param>
    /// <param name="expectedStatus">The expected HTTP status.</param>
    [Theory]
    [InlineData("verifier-unavailable", HttpStatusCode.ServiceUnavailable)]
    [InlineData("invalid-signature", HttpStatusCode.Forbidden)]
    [InlineData("wrong-audience", HttpStatusCode.Forbidden)]
    [InlineData("expired", HttpStatusCode.Forbidden)]
    public async Task BoundOwnerQueryForwardedHumanFailure_ReturnsBoundedStatusWithoutDispatchAsync(
        string scenario,
        HttpStatusCode expectedStatus)
    {
        const string OwnerDomain = "owners";
        const string OwnerQuery = "ResolveOwner";
        const string ForwardedAudience = "owner-query-human";
        const string Actor = "actor-a";
        using RSA key = RSA.Create(2048);
        var logs = new CapturingLoggerProvider();
        Hexalith.EventStore.Server.Pipeline.IRequestDispatcher mediator = Substitute.For<Hexalith.EventStore.Server.Pipeline.IRequestDispatcher>();
        await using var factory = _factory.WithWebHostBuilder(builder =>
        {
            _ = builder.ConfigureAppConfiguration((_, configuration) => configuration.AddInMemoryCollection(new Dictionary<string, string?>
            {
                [ForwardedOwnerQueryCaller.AudienceKey] = ForwardedAudience,
                [$"Authentication:BoundOwnerQuery:ForwardedHumanQueries:{AllowedCaller}:{OwnerDomain}:{OwnerQuery}"] = "tenant",
                [$"Authentication:BoundOwnerQuery:AllowedQueries:{AllowedCaller}"] = $"{OwnerDomain}:{OwnerQuery}",
                [$"Authentication:BoundStreamRead:PublicKeys:{AllowedCaller}"] = Convert.ToBase64String(key.ExportSubjectPublicKeyInfo()),
            }));
            _ = builder.ConfigureLogging(logging => logging.AddProvider(logs));
            _ = builder.ConfigureTestServices(services => services.Replace(ServiceDescriptor.Singleton(mediator)));
        });
        using HttpClient client = factory.CreateClient();
        if (scenario == "verifier-unavailable")
        {
            Microsoft.AspNetCore.Authentication.JwtBearer.JwtBearerOptions forwardedOptions = factory.Services
                .GetRequiredService<IOptionsMonitor<Microsoft.AspNetCore.Authentication.JwtBearer.JwtBearerOptions>>()
                .Get(ForwardedOwnerQueryCaller.Scheme);
            forwardedOptions.ConfigurationManager = new UnavailableOpenIdConnectConfigurationManager();
        }

        mediator.ClearReceivedCalls();
        logs.Clear();

        var bound = new BoundOwnerQueryRequest(new SubmitQueryRequest("tenant-a", OwnerDomain, "aggregate-a", OwnerQuery,
            Payload: JsonSerializer.SerializeToElement(new { selector = "one" })), Actor);
        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/v1/queries/owner-authority/workload")
        {
            Content = JsonContent.Create(bound),
        };
        AddInternalHeaders(request, WorkloadAssertionTestTokens.Create(Audience, AllowedCaller,
            [EventStoreWorkloadOperations.GatewayOwnerAuthorityQuery]), includeChannelToken: true);
        request.Headers.Add(BoundOwnerQueryProof.HeaderName, BoundOwnerQueryProof.Issue(bound, AllowedCaller,
            Convert.ToBase64String(key.ExportPkcs8PrivateKey()), DateTimeOffset.UtcNow));

        DateTime now = DateTime.UtcNow;
        bool invalidSignature = scenario == "invalid-signature";
        string tokenKey = invalidSignature
            ? Convert.ToBase64String(RandomNumberGenerator.GetBytes(48))
            : AuthenticationTestEnvironment.SigningKey;
        string bearer = new Microsoft.IdentityModel.JsonWebTokens.JsonWebTokenHandler().CreateToken(new Microsoft.IdentityModel.Tokens.SecurityTokenDescriptor
        {
            Issuer = WorkloadAssertionTestTokens.Issuer,
            Audience = scenario == "wrong-audience" ? "hexalith-eventstore" : ForwardedAudience,
            IssuedAt = now.AddMinutes(-10),
            NotBefore = now.AddMinutes(-10),
            Expires = scenario == "expired" ? now.AddMinutes(-5) : now.AddMinutes(5),
            Claims = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["sub"] = Actor,
                ["eventstore:surface"] = "ui",
                ["eventstore:tenant"] = "tenant-a",
            },
            SigningCredentials = new Microsoft.IdentityModel.Tokens.SigningCredentials(
                new Microsoft.IdentityModel.Tokens.SymmetricSecurityKey(Encoding.UTF8.GetBytes(tokenKey)),
                Microsoft.IdentityModel.Tokens.SecurityAlgorithms.HmacSha256),
        });
        request.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", bearer);

        using HttpResponseMessage response = await client.SendAsync(request, TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(expectedStatus, scenario);
        string body = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        if (expectedStatus == HttpStatusCode.ServiceUnavailable)
        {
            using JsonDocument document = JsonDocument.Parse(body);
            JsonElement problem = document.RootElement;
            problem.GetProperty("status").GetInt32().ShouldBe((int)HttpStatusCode.ServiceUnavailable);
            problem.GetProperty("title").GetString().ShouldBe("Service Unavailable");
            problem.TryGetProperty("detail", out _).ShouldBeFalse();
            body.ShouldNotContain("Simulated OIDC discovery outage");
            body.ShouldNotContain(bearer);
        }
        else
        {
            body.ShouldBeEmpty(scenario);
        }

        mediator.ReceivedCalls().ShouldBeEmpty();
        logs.Messages.ShouldAllBe(message => !message.Contains(bearer, StringComparison.Ordinal));
    }

    /// <summary>
    /// QCL-6: whitespace-only Bearer headers on bound workload routes are rejected at the workload credential-conflict
    /// gate before reaching the controller.
    /// </summary>
    /// <param name="route">The bound ingress route.</param>
    /// <param name="operation">The workload operation required by the route.</param>
    /// <param name="scopeHeader">Optional platform scope header for bound platform commands.</param>
    /// <param name="authorizationHeader">The whitespace-only Authorization header value.</param>
    /// <param name="emitsRequestLog">Whether the route emits per-request denial logs (false for privacy-protected read endpoints).</param>
    [Theory]
    [InlineData("/api/v1/queries/owner-authority/workload", EventStoreWorkloadOperations.GatewayOwnerAuthorityQuery, null, "Bearer   ", false)]
    [InlineData("/api/v1/queries/owner-authority/workload", EventStoreWorkloadOperations.GatewayOwnerAuthorityQuery, null, "Bearer \t", false)]
    [InlineData("/api/v1/commands/bound/workload", EventStoreWorkloadOperations.GatewayCommandSubmit, "platform:global-administrators", "Bearer   ", true)]
    [InlineData("/api/v1/commands/bound/workload", EventStoreWorkloadOperations.GatewayCommandSubmit, "platform:global-administrators", "Bearer \t", true)]
    public async Task BoundWorkloadRoutes_RejectWhitespaceOnlyBearerAtCredentialConflictGateAsync(
        string route,
        string operation,
        string? scopeHeader,
        string authorizationHeader,
        bool emitsRequestLog)
    {
        using HttpClient client = _factory.CreateClient();
        using var request = new HttpRequestMessage(HttpMethod.Post, route)
        {
            Content = new StringContent("{}", Encoding.UTF8, "application/json"),
        };
        AddInternalHeaders(request, WorkloadAssertionTestTokens.Create(Audience, AllowedCaller, [operation]),
            includeChannelToken: true);
        if (scopeHeader is not null)
        {
            request.Headers.Add("X-Hexalith-Scope", scopeHeader);
        }

        _ = request.Headers.TryAddWithoutValidation("Authorization", authorizationHeader);

        using HttpResponseMessage response = await client.SendAsync(request, TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken)).ShouldBeEmpty();
        _factory.CommandRouter.ReceivedCalls().ShouldBeEmpty();
        if (emitsRequestLog)
        {
            string denial = _factory.Logs.Messages
                .Where(static message => message.Contains("InternalAuthenticationDenied", StringComparison.Ordinal))
                .ShouldHaveSingleItem();
            denial.ShouldContain($"Scheme={DaprInternalAuthenticationOptions.SchemeName}", Case.Sensitive);
            denial.ShouldContain($"Reason={WorkloadAuthenticationReasons.CredentialConflict}", Case.Sensitive);
            denial.ShouldContain("StatusCode=401", Case.Sensitive);
            denial.ShouldContain("CorrelationId=story-5-5-correlation", Case.Sensitive);
        }
    }

    /// <summary>Every workload gateway route admits only its signed operation through the real middleware.</summary>
    [Theory]
    [InlineData("/api/v1/commands/workload", EventStoreWorkloadOperations.GatewayCommandSubmit, true)]
    [InlineData("/api/v1/commands/status/workload/tenant-a/!", EventStoreWorkloadOperations.GatewayCommandStatus, false)]
    [InlineData("/api/v1/streams/read/workload", EventStoreWorkloadOperations.GatewayStreamRead, true)]
    public async Task WorkloadGatewayRoutesRequireTheirSignedOperation(string route, string operation, bool post)
    {
        using HttpClient client = _factory.CreateClient();
        var bindings = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            [EventStoreWorkloadAuthenticationDefaults.TenantBindingClaimType] = "tenant-a",
            [EventStoreWorkloadAuthenticationDefaults.DomainBindingClaimType] = "timesheets"
        };
        using HttpRequestMessage admitted = new(post ? HttpMethod.Post : HttpMethod.Get, route);
        if (post)
        {
            admitted.Content = new StringContent("{}", Encoding.UTF8, "application/json");
        }

        AddInternalHeaders(admitted, WorkloadAssertionTestTokens.Create(
            Audience, AllowedCaller, [operation], bindings: bindings), includeChannelToken: true);
        using HttpResponseMessage admittedResponse = await client.SendAsync(admitted, TestContext.Current.CancellationToken);
        admittedResponse.StatusCode.ShouldBe(HttpStatusCode.BadRequest);

        using HttpRequestMessage wrongOperation = new(post ? HttpMethod.Post : HttpMethod.Get, route);
        if (post)
        {
            wrongOperation.Content = new StringContent("{}", Encoding.UTF8, "application/json");
        }

        AddInternalHeaders(wrongOperation, WorkloadAssertionTestTokens.Create(
            Audience, AllowedCaller, [EventStoreWorkloadOperations.TrustedEffect], bindings: bindings), includeChannelToken: true);
        using HttpResponseMessage denied = await client.SendAsync(wrongOperation, TestContext.Current.CancellationToken);
        denied.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    /// <summary>The bound command route alone may carry a separately validated human bearer.</summary>
    [Fact]
    public async Task BoundCommandRouteAllowsHumanBearerPastWorkloadAuthenticationOnly()
    {
        using HttpClient client = _factory.CreateClient();
        string assertion = WorkloadAssertionTestTokens.Create(
            Audience, AllowedCaller, [EventStoreWorkloadOperations.GatewayCommandSubmit]);
        string bearer = TestJwtHelper.GenerateToken();
        using var bound = new HttpRequestMessage(HttpMethod.Post, "/api/v1/commands/bound/workload")
        {
            Content = new StringContent("{}", Encoding.UTF8, "application/json"),
        };
        AddInternalHeaders(bound, assertion, includeChannelToken: true);
        bound.Headers.Add("X-Hexalith-Scope", "platform:global-administrators");
        bound.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", bearer);
        using HttpResponseMessage boundResponse = await client.SendAsync(bound, TestContext.Current.CancellationToken);
        boundResponse.StatusCode.ShouldBe(HttpStatusCode.BadRequest);

        using var ordinary = new HttpRequestMessage(HttpMethod.Post, "/api/v1/commands/workload")
        {
            Content = new StringContent("{}", Encoding.UTF8, "application/json"),
        };
        AddInternalHeaders(ordinary, assertion, includeChannelToken: true);
        ordinary.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", bearer);
        using HttpResponseMessage ordinaryResponse = await client.SendAsync(ordinary, TestContext.Current.CancellationToken);
        ordinaryResponse.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        _factory.CommandRouter.ReceivedCalls().ShouldBeEmpty();
    }

    /// <summary>The actual domain issuer's signed status grant crosses receiving authentication and exact binding checks.</summary>
    /// <param name="scenario">The exact grant or refused binding under test.</param>
    /// <param name="expectedStatus">The receiving HTTP outcome.</param>
    /// <param name="expectedReads">The number of admitted message-primary status reads.</param>
    [Theory]
    [InlineData("valid", HttpStatusCode.OK, 1)]
    [InlineData("audience", HttpStatusCode.Unauthorized, 0)]
    [InlineData("operation", HttpStatusCode.Forbidden, 0)]
    [InlineData("tenant", HttpStatusCode.Forbidden, 0)]
    [InlineData("domain", HttpStatusCode.NotFound, 1)]
    [InlineData("missing-credentials", HttpStatusCode.Unauthorized, 0)]
    public async Task RealDomainIssuerStatusGrantIsValidatedByReceivingAuthentication(
        string scenario, HttpStatusCode expectedStatus, int expectedReads)
    {
        const string message = "01ARZ3NDEKTSV4RRFFQ69G5FAV";
        const string correlation = "01ARZ3NDEKTSV4RRFFQ69G5FAW";
        _factory.StatusStore.ReadStatusAsync("tenant-a", message, Arg.Any<CancellationToken>()).Returns(
            new CommandStatusRecord(CommandStatus.Rejected, DateTimeOffset.UtcNow, "entry-1", null,
                "InvalidTimeEntryRejection", null, null, message, correlation) { Domain = "timesheets" });
        var services = new ServiceCollection();
        services.AddLogging();
        string? signingKey = null;
        if (scenario != "missing-credentials")
        {
            signingKey = AuthenticationTestEnvironment.SigningKey;
        }
        services.AddSingleton<IConfiguration>(new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Authentication:JwtBearer:Issuer"] = WorkloadAssertionTestTokens.Issuer,
            ["Authentication:JwtBearer:Audience"] = "hexalith-eventstore",
            ["Authentication:JwtBearer:SigningKey"] = signingKey,
            ["Authentication:JwtBearer:AllowedAlgorithms:0"] = "HS256",
            ["Authentication:WorkloadIssuer:Workload"] = AllowedCaller,
        }).Build());
        IHostEnvironment environment = Substitute.For<IHostEnvironment>();
        environment.EnvironmentName.Returns(Environments.Development);
        services.AddSingleton(environment);
        services.AddEventStoreGatewayClient(options => options.BaseAddress = new Uri("http://localhost/"))
            .AddEventStoreGatewayMultiDomainWorkloadTransport(["timesheets", "projects"], scenario == "audience" ? "foreign-gateway" : Audience);
        await using ServiceProvider domainService = services.BuildServiceProvider();
        string? assertion = await domainService.GetRequiredService<IEventStoreGatewayWorkloadAssertionSource>().IssueAsync(
            scenario == "operation" ? EventStoreGatewayWorkloadOperations.CommandSubmit : EventStoreGatewayWorkloadOperations.CommandStatus,
            scenario == "tenant" ? "tenant-b" : "tenant-a", scenario == "domain" ? "projects" : "timesheets",
            TestContext.Current.CancellationToken);
        if (scenario == "missing-credentials") { assertion.ShouldBeNull(); }
        else { assertion.ShouldNotBeNull(); }
        using HttpClient client = _factory.CreateClient();
        using var request = new HttpRequestMessage(HttpMethod.Get, $"/api/v1/commands/status/workload/tenant-a/{message}");
        AddInternalHeaders(request, assertion, includeChannelToken: true);
        using HttpResponseMessage response = await client.SendAsync(request, TestContext.Current.CancellationToken);
        response.StatusCode.ShouldBe(expectedStatus);
        await _factory.StatusStore.Received(expectedReads).ReadStatusAsync("tenant-a", message, Arg.Any<CancellationToken>());
        _factory.StatusStore.ReceivedCalls().Count().ShouldBe(expectedReads);
        if (expectedStatus == HttpStatusCode.OK)
        {
            CommandStatusQueryResponse status = (await response.Content.ReadFromJsonAsync<CommandStatusQueryResponse>(
                TestContext.Current.CancellationToken)).ShouldNotBeNull();
            status.IsRejected.ShouldBeTrue();
            status.TenantId.ShouldBe("tenant-a");
            status.Domain.ShouldBe("timesheets");
            status.MessageId.ShouldBe(message);
            status.CorrelationId.ShouldBe(correlation);
        }
        else
        {
            (await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken)).ShouldNotContain("InvalidTimeEntryRejection");
        }
    }

    /// <summary>An unbound workload accepted by SubmitBoundWorkload can poll the returned Location with a signed status proof through real middleware.</summary>
    /// <param name="scenario">The end-to-end bound-workload polling scenario.</param>
    /// <param name="expectedStatus">The expected HTTP status from the polled Location URL.</param>
    /// <param name="expectedReads">The expected status store read count.</param>
    /// <returns>A task representing the asynchronous test.</returns>
    [Theory]
    [InlineData("valid", HttpStatusCode.OK, 1)]
    [InlineData("missing-proof", HttpStatusCode.Forbidden, 0)]
    [InlineData("wrong-purpose-submit-proof", HttpStatusCode.Forbidden, 0)]
    [InlineData("disallowed-domain", HttpStatusCode.NotFound, 1)]
    public async Task UnboundBoundWorkloadSubmissionPollsReturnedLocationThroughRealMiddleware(
        string scenario,
        HttpStatusCode expectedStatus,
        int expectedReads)
    {
        const string message = "01ARZ3NDEKTSV4RRFFQ69G5FAV";
        const string correlation = "01ARZ3NDEKTSV4RRFFQ69G5FAW";
        using RSA key = RSA.Create(2048);
        string privateKey = Convert.ToBase64String(key.ExportPkcs8PrivateKey());
        string publicKey = Convert.ToBase64String(key.ExportSubjectPublicKeyInfo());
        ICommandStatusStore statusStore = Substitute.For<ICommandStatusStore>();
        statusStore.ReadStatusAsync("tenant-a", message, Arg.Any<CancellationToken>()).Returns(
            new CommandStatusRecord(CommandStatus.Completed, DateTimeOffset.UtcNow, "entry-1", 1, null, null, null, message, correlation)
            {
                Domain = scenario == "disallowed-domain" ? "projects" : "timesheets",
            });
        ICommandRouter commandRouter = Substitute.For<ICommandRouter>();
        commandRouter.RouteCommandAsync(Arg.Any<SubmitCommand>(), Arg.Any<CancellationToken>())
            .Returns(new CommandProcessingResult(Accepted: true, CorrelationId: correlation));

        await using var factory = _factory.WithWebHostBuilder(builder =>
        {
            _ = builder.ConfigureAppConfiguration((_, configuration) => configuration.AddInMemoryCollection(new Dictionary<string, string?>
            {
                [$"Authentication:BoundStreamRead:PublicKeys:{AllowedCaller}"] = publicKey,
                [$"Authentication:BoundCommand:AllowedDomains:{AllowedCaller}"] = "timesheets",
            }));
            _ = builder.ConfigureTestServices(services =>
            {
                _ = services.Replace(ServiceDescriptor.Singleton(statusStore));
                _ = services.Replace(ServiceDescriptor.Singleton(commandRouter));
            });
        });

        using HttpClient client = factory.CreateClient();
        var command = new SubmitCommandRequest(
            message,
            "tenant-a",
            "timesheets",
            "entry-1",
            "CommitMagicLinkUse",
            JsonSerializer.SerializeToElement(new { }));
        var bound = new BoundWorkloadCommandRequest(command, "actor-alpha");
        string submitProof = BoundWorkloadCommandProof.Issue(bound, AllowedCaller, privateKey, DateTimeOffset.UtcNow);
        using var submitRequest = new HttpRequestMessage(HttpMethod.Post, "/api/v1/commands/bound/workload")
        {
            Content = JsonContent.Create(bound),
        };
        AddInternalHeaders(
            submitRequest,
            WorkloadAssertionTestTokens.Create(Audience, AllowedCaller, [EventStoreWorkloadOperations.GatewayCommandSubmit]),
            includeChannelToken: true);
        submitRequest.Headers.Add(BoundWorkloadCommandProof.HeaderName, submitProof);

        using HttpResponseMessage submitResponse = await client.SendAsync(submitRequest, TestContext.Current.CancellationToken);
        submitResponse.StatusCode.ShouldBe(HttpStatusCode.Accepted);
        _ = await commandRouter.Received(1).RouteCommandAsync(
            Arg.Is<SubmitCommand>(submitted => submitted.MessageId == message), Arg.Any<CancellationToken>());
        Uri location = submitResponse.Headers.Location.ShouldNotBeNull();
        location.AbsolutePath.ShouldBe($"/api/v1/commands/status/workload/tenant-a/{message}");

        using var pollRequest = new HttpRequestMessage(HttpMethod.Get, location.PathAndQuery);
        AddInternalHeaders(
            pollRequest,
            WorkloadAssertionTestTokens.Create(Audience, AllowedCaller, [EventStoreWorkloadOperations.GatewayCommandStatus]),
            includeChannelToken: true);
        if (scenario is "valid" or "disallowed-domain")
        {
            pollRequest.Headers.Add(
                BoundWorkloadCommandProof.HeaderName,
                BoundWorkloadCommandProof.IssueStatusLookup("tenant-a", message, AllowedCaller, privateKey, DateTimeOffset.UtcNow));
        }
        else if (scenario == "wrong-purpose-submit-proof")
        {
            pollRequest.Headers.Add(BoundWorkloadCommandProof.HeaderName, submitProof);
        }

        using HttpResponseMessage pollResponse = await client.SendAsync(pollRequest, TestContext.Current.CancellationToken);
        pollResponse.StatusCode.ShouldBe(expectedStatus);
        _ = await statusStore.Received(expectedReads).ReadStatusAsync("tenant-a", message, Arg.Any<CancellationToken>());
        statusStore.ReceivedCalls().Count().ShouldBe(expectedReads);

        if (expectedStatus == HttpStatusCode.OK)
        {
            CommandStatusQueryResponse status = (await pollResponse.Content.ReadFromJsonAsync<CommandStatusQueryResponse>(
                TestContext.Current.CancellationToken)).ShouldNotBeNull();
            status.TenantId.ShouldBe("tenant-a");
            status.Domain.ShouldBe("timesheets");
            status.MessageId.ShouldBe(message);
            status.CorrelationId.ShouldBe(correlation);
        }
    }

    /// <summary>A valid signed workload command crosses the real MediatR authorization pipeline.</summary>
    [Fact]
    public async Task ValidSignedWorkloadCommandReachesRouter()
    {
        _ = _factory.CommandRouter.RouteCommandAsync(
                Arg.Any<SubmitCommand>(),
                Arg.Any<CancellationToken>())
            .Returns(new CommandProcessingResult(
                Accepted: true, CorrelationId: "workload-correlation"));
        using HttpClient client = _factory.CreateClient();
        using HttpRequestMessage request = SignedWorkloadCommandRequest();

        using HttpResponseMessage response = await client.SendAsync(request, TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.Accepted);
        _ = await _factory.CommandRouter.Received(1).RouteCommandAsync(
            Arg.Is<SubmitCommand>(command =>
                command.Tenant == "tenant-a"
                && command.Domain == "timesheets"
                && command.CommandType == "CommitMagicLinkUse"
                && command.Extensions != null
                && command.Extensions[EventStoreGatewayVerifiedOrigin.ExtensionKey] == AllowedCaller),
            Arg.Any<CancellationToken>());
    }

    /// <summary>The shared gateway preserves a trusted owner's refusal of a frozen mutation.</summary>
    [Fact]
    public async Task WorkloadCommandReturnsSafeProblemWhenOwnerFreezesMutations()
    {
        var denial = new DomainServiceSafeDenialException((int)HttpStatusCode.ServiceUnavailable);
        _ = _factory.CommandRouter.RouteCommandAsync(Arg.Any<SubmitCommand>(), Arg.Any<CancellationToken>())
            .Returns(new CommandProcessingResult(Accepted: false, ErrorMessage: denial.SafeResultCode,
                CorrelationId: "workload-correlation"));
        using HttpClient client = _factory.CreateClient();
        using HttpRequestMessage request = SignedWorkloadCommandRequest();

        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        using HttpResponseMessage response = await client.SendAsync(request, cancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.ServiceUnavailable);
        response.Content.Headers.ContentType.ShouldNotBeNull().MediaType.ShouldBe("application/problem+json");
        string body = await response.Content.ReadAsStringAsync(cancellationToken);
        using JsonDocument document = JsonDocument.Parse(body);
        JsonElement problem = document.RootElement;
        problem.GetProperty("status").GetInt32().ShouldBe((int)HttpStatusCode.ServiceUnavailable);
        problem.GetProperty("type").GetString().ShouldBe(ProblemTypeUris.ServiceUnavailable);
        problem.GetProperty("title").GetString().ShouldBe("Read model unavailable");
        problem.TryGetProperty("detail", out _).ShouldBeFalse();
        problem.GetProperty("category").GetString().ShouldBe("read_model_unavailable");
        problem.GetProperty("code").GetString().ShouldBe("read_model_unavailable");
        problem.GetProperty("retryable").GetBoolean().ShouldBeTrue();
        problem.GetProperty("details").GetProperty("visibility").GetString().ShouldBe("metadata_only");
        body.ShouldNotContain(denial.SafeResultCode);
        body.ShouldNotContain(denial.Message);
        body.ShouldNotContain("tenant-a");
        body.ShouldNotContain("time-entry-1");
        _ = await _factory.CommandRouter.Received(1).RouteCommandAsync(Arg.Any<SubmitCommand>(), Arg.Any<CancellationToken>());
        _factory.Logs.Messages.ShouldContain(message => message.Contains("SecurityEvent=DomainServiceSafeDenial", StringComparison.Ordinal)
            && message.Contains("CorrelationId=story-5-5-correlation", StringComparison.Ordinal)
            && message.Contains("StatusCode=503", StringComparison.Ordinal));
    }

    private static HttpRequestMessage SignedWorkloadCommandRequest()
    {
        var bindings = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            [EventStoreWorkloadAuthenticationDefaults.TenantBindingClaimType] = "tenant-a",
            [EventStoreWorkloadAuthenticationDefaults.DomainBindingClaimType] = "timesheets"
        };
        string assertion = WorkloadAssertionTestTokens.Create(
            Audience, AllowedCaller, [EventStoreWorkloadOperations.GatewayCommandSubmit], bindings: bindings);
        var body = new
        {
            MessageId = "01JWORKLOADCOMMAND0000000000",
            Tenant = "tenant-a",
            Domain = "timesheets",
            AggregateId = "time-entry-1",
            CommandType = "CommitMagicLinkUse",
            Payload = new { capabilityId = "capability-1" },
            CorrelationId = "workload-correlation"
        };
        var request = new HttpRequestMessage(HttpMethod.Post, "/api/v1/commands/workload")
        {
            Content = new StringContent(JsonSerializer.Serialize(body, JsonSerializerOptions.Web), Encoding.UTF8, "application/json")
        };
        AddInternalHeaders(request, assertion, includeChannelToken: true);
        return request;
    }

    private readonly InternalBoundaryFactory _factory;

    public DaprInternalAuthenticationHandlerTests(InternalBoundaryFactory factory)
    {
        ArgumentNullException.ThrowIfNull(factory);
        _factory = factory;
        _factory.Reset();
    }

    /// <summary>A plaintext caller header plus a valid channel token authenticates nothing and reaches nothing.</summary>
    [Fact]
    public async Task ForgedCallerHeaderWithChannelToken_IsDeniedWithoutDownstreamWork()
    {
        using HttpClient client = _factory.CreateClient();
        using HttpRequestMessage request = TrustedEffectRequest(assertion: null);
        request.Headers.Add(DaprInternalAuthenticationOptions.CallerHeaderName, AllowedCaller);

        using HttpResponseMessage response = await client.SendAsync(request, TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        await AssertNoTrustedEffectWorkAsync();
    }

    /// <summary>
    /// A forged internal caller with a wire administrator flag cannot submit a command: no global-administrator
    /// principal is minted and the command router is never reached.
    /// </summary>
    [Fact]
    public async Task ForgedCallerHeaderAndAdminFlag_GrantNothingOnCommands()
    {
        using HttpClient client = _factory.CreateClient();
        using HttpRequestMessage request = CommandRequest(assertion: null);
        request.Headers.Add(DaprInternalAuthenticationOptions.CallerHeaderName, "tenants");
        request.Headers.Add("global_admin", "true");

        using HttpResponseMessage response = await client.SendAsync(request, TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        _factory.CommandRouter.ReceivedCalls().ShouldBeEmpty();
    }

    /// <summary>A valid assertion admits only the asserted workload, which reaches the operation it was granted.</summary>
    [Fact]
    public async Task ValidWorkloadAssertion_AdmitsTheSignedWorkloadOnly()
    {
        using HttpClient client = _factory.CreateClient();
        string assertion = WorkloadAssertionTestTokens.Create(Audience, AllowedCaller, [EventStoreWorkloadOperations.TrustedEffect]);
        using HttpRequestMessage request = TrustedEffectRequest(assertion);
        request.Headers.Add(DaprInternalAuthenticationOptions.CallerHeaderName, AllowedCaller);

        using HttpResponseMessage response = await client.SendAsync(request, TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        _ = await _factory.Admission.Received(1).AdmitAsync(
            Arg.Any<TrustedEffectSubmission>(),
            Arg.Is<TrustedEffectContext>(context => context.Workload == AllowedCaller),
            Arg.Any<CancellationToken>());
    }

    /// <summary>
    /// An authenticated internal workload carries no human subject and no administrator or tenant authority: a
    /// command it submits with a wire administrator flag is refused before authorization or the command router runs.
    /// </summary>
    [Fact]
    public async Task ValidWorkloadAssertion_CarriesNoAdministratorAuthority()
    {
        using HttpClient client = _factory.CreateClient();
        string assertion = WorkloadAssertionTestTokens.Create(Audience, AllowedCaller, [EventStoreWorkloadOperations.TrustedEffect]);
        using HttpRequestMessage request = CommandRequest(assertion);

        using HttpResponseMessage response = await client.SendAsync(request, TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        _factory.CommandRouter.ReceivedCalls().ShouldBeEmpty();
    }

    /// <summary>Every wrong, stale, duplicate, conflicting, or missing credential is denied before any work.</summary>
    /// <param name="scenario">The denial scenario.</param>
    /// <param name="expectedStatus">The expected bounded status.</param>
    /// <param name="expectedReason">The expected bounded reason code.</param>
    [Theory]
    [InlineData("missing-channel-token", HttpStatusCode.Unauthorized, WorkloadAuthenticationReasons.ChannelTokenMissing)]
    [InlineData("wrong-channel-token", HttpStatusCode.Unauthorized, WorkloadAuthenticationReasons.ChannelTokenInvalid)]
    [InlineData("duplicate-channel-token", HttpStatusCode.Unauthorized, WorkloadAuthenticationReasons.ChannelTokenDuplicate)]
    [InlineData("wrong-audience", HttpStatusCode.Unauthorized, WorkloadAuthenticationReasons.AudienceInvalid)]
    [InlineData("wrong-caller", HttpStatusCode.Unauthorized, WorkloadAuthenticationReasons.CallerNotAllowed)]
    [InlineData("missing-caller", HttpStatusCode.Unauthorized, WorkloadAuthenticationReasons.CallerMissing)]
    [InlineData("conflicting-caller-header", HttpStatusCode.Unauthorized, WorkloadAuthenticationReasons.CallerConflict)]
    [InlineData("wrong-operation", HttpStatusCode.Forbidden, WorkloadAuthenticationReasons.OperationNotGranted)]
    [InlineData("expired", HttpStatusCode.Unauthorized, WorkloadAuthenticationReasons.AssertionExpired)]
    [InlineData("future-issued", HttpStatusCode.Unauthorized, WorkloadAuthenticationReasons.AssertionNotYetValid)]
    [InlineData("long-lived", HttpStatusCode.Unauthorized, WorkloadAuthenticationReasons.AssertionStale)]
    [InlineData("wrong-key", HttpStatusCode.Unauthorized, WorkloadAuthenticationReasons.SignatureInvalid)]
    [InlineData("wrong-issuer", HttpStatusCode.Unauthorized, WorkloadAuthenticationReasons.IssuerInvalid)]
    [InlineData("duplicate-assertion", HttpStatusCode.Unauthorized, WorkloadAuthenticationReasons.AssertionDuplicate)]
    [InlineData("human-bearer-conflict", HttpStatusCode.Unauthorized, WorkloadAuthenticationReasons.CredentialConflict)]
    [InlineData("malformed", HttpStatusCode.Unauthorized, WorkloadAuthenticationReasons.AssertionMalformed)]
    public async Task InvalidInternalCredential_IsDeniedWithBoundedTelemetryAndNoWork(
        string scenario,
        HttpStatusCode expectedStatus,
        string expectedReason)
    {
        using HttpClient client = _factory.CreateClient();
        string valid = WorkloadAssertionTestTokens.Create(Audience, AllowedCaller, [EventStoreWorkloadOperations.TrustedEffect]);
        string assertion = scenario switch
        {
            "wrong-audience" => WorkloadAssertionTestTokens.Create("sample", AllowedCaller, [EventStoreWorkloadOperations.TrustedEffect]),
            "wrong-caller" => WorkloadAssertionTestTokens.Create(Audience, "intruder", [EventStoreWorkloadOperations.TrustedEffect]),
            "missing-caller" => WorkloadAssertionTestTokens.Create(Audience, caller: null, [EventStoreWorkloadOperations.TrustedEffect]),
            "wrong-operation" => WorkloadAssertionTestTokens.Create(Audience, AllowedCaller, [EventStoreWorkloadOperations.ProjectionNotify]),
            "expired" => WorkloadAssertionTestTokens.Create(Audience, AllowedCaller, [EventStoreWorkloadOperations.TrustedEffect], issuedAt: DateTime.UtcNow.AddMinutes(-10)),
            "future-issued" => WorkloadAssertionTestTokens.Create(Audience, AllowedCaller, [EventStoreWorkloadOperations.TrustedEffect], issuedAt: DateTime.UtcNow.AddHours(1), notBefore: DateTime.UtcNow.AddMinutes(-1)),
            "long-lived" => WorkloadAssertionTestTokens.Create(Audience, AllowedCaller, [EventStoreWorkloadOperations.TrustedEffect], lifetime: TimeSpan.FromHours(1)),
            "wrong-key" => WorkloadAssertionTestTokens.Create(Audience, AllowedCaller, [EventStoreWorkloadOperations.TrustedEffect], signingKey: Convert.ToBase64String(new byte[48])),
            "wrong-issuer" => WorkloadAssertionTestTokens.Create(Audience, AllowedCaller, [EventStoreWorkloadOperations.TrustedEffect], issuer: "https://unexpected.example.test"),
            "malformed" => "not-a-jwt",
            _ => valid,
        };
        using HttpRequestMessage request = TrustedEffectRequest(assertion, includeChannelToken: scenario != "missing-channel-token");
        switch (scenario)
        {
            case "wrong-channel-token":
                _ = request.Headers.Remove(DaprAppChannelToken.HeaderName);
                request.Headers.Add(DaprAppChannelToken.HeaderName, "wrong-channel-token");
                break;
            case "duplicate-channel-token":
                request.Headers.Add(DaprAppChannelToken.HeaderName, ChannelToken);
                break;
            case "conflicting-caller-header":
                request.Headers.Add(DaprInternalAuthenticationOptions.CallerHeaderName, "eventstore-admin");
                break;
            case "duplicate-assertion":
                request.Headers.Add(EventStoreWorkloadAuthenticationDefaults.AssertionHeaderName, valid);
                break;
            case "human-bearer-conflict":
                request.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", TestJwtHelper.GenerateToken());
                break;
        }

        using HttpResponseMessage response = await client.SendAsync(request, TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(expectedStatus, scenario);
        (await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken)).ShouldBeEmpty(scenario);
        await AssertNoTrustedEffectWorkAsync();
        string denial = _factory.Logs.Messages
            .Where(static message => message.Contains("InternalAuthenticationDenied", StringComparison.Ordinal))
            .ShouldHaveSingleItem(scenario);
        denial.ShouldContain($"Reason={expectedReason}", Case.Sensitive, scenario);
        denial.ShouldContain("CorrelationId=story-5-5-correlation", Case.Sensitive, scenario);
        _factory.Logs.Messages.ShouldAllBe(message => !message.Contains(assertion, StringComparison.Ordinal) || assertion.Length < 16);
        _factory.Logs.Messages.ShouldAllBe(message => !message.Contains(ChannelToken, StringComparison.Ordinal));
    }

    /// <summary>
    /// Story 5.5 (P-1): a plain <c>[Authorize]</c> endpoint authenticates the JwtBearer scheme only, so even a valid,
    /// allow-listed workload assertion never satisfies the gateway default policy.
    /// </summary>
    [Fact]
    public async Task DefaultPolicy_AuthenticatesOnlyHumanBearers()
    {
        using HttpClient client = _factory.CreateClient();
        Microsoft.AspNetCore.Authorization.AuthorizationPolicy defaultPolicy = await _factory.Services
            .GetRequiredService<Microsoft.AspNetCore.Authorization.IAuthorizationPolicyProvider>()
            .GetDefaultPolicyAsync();
        string assertion = WorkloadAssertionTestTokens.Create(Audience, AllowedCaller, [EventStoreWorkloadOperations.TrustedEffect]);
        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/v1/commands/status/01JSTATUS000000000000000000");
        AddInternalHeaders(request, assertion, includeChannelToken: true);

        using HttpResponseMessage response = await client.SendAsync(request, TestContext.Current.CancellationToken);

        defaultPolicy.AuthenticationSchemes.ShouldBe([Microsoft.AspNetCore.Authentication.JwtBearer.JwtBearerDefaults.AuthenticationScheme]);
        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        _factory.CommandRouter.ReceivedCalls().ShouldBeEmpty();
    }

    /// <summary>
    /// Story 5.5 (BS-A): a domain service's <see cref="Client.Effects.HttpTrustedEffectSubmitter"/>, configured with its
    /// own workload assertion, is admitted as exactly that workload for <c>eventstore:trusted-effect</c>. Without the
    /// assertion, or as a workload the gateway does not allow-list, the submission gets 401 and nothing is admitted.
    /// </summary>
    /// <param name="submitter">The submitting domain service's workload identity.</param>
    /// <param name="attachAssertion">Whether the submitter client attaches its workload assertion.</param>
    /// <param name="expectedStatus">The expected status.</param>
    [Theory]
    [InlineData(AllowedCaller, true, HttpStatusCode.OK)]
    [InlineData(AllowedCaller, false, HttpStatusCode.Unauthorized)]
    [InlineData("sample", true, HttpStatusCode.Unauthorized)]
    public async Task DomainServiceTrustedEffectSubmitter_IsAdmittedOnlyWithItsOwnAllowListedAssertion(
        string submitter,
        bool attachAssertion,
        HttpStatusCode expectedStatus)
    {
        _ = _factory.Server;
        var services = new ServiceCollection();
        _ = services.AddLogging();
        _ = services.AddSingleton<IConfiguration>(new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Authentication:JwtBearer:Issuer"] = WorkloadAssertionTestTokens.Issuer,
            ["Authentication:JwtBearer:Audience"] = "hexalith-eventstore",
            ["Authentication:JwtBearer:SigningKey"] = AuthenticationTestEnvironment.SigningKey,
            ["Authentication:JwtBearer:AllowedAlgorithms:0"] = "HS256",
            ["Authentication:JwtBearer:RequireHttpsMetadata"] = "false",
            ["Authentication:WorkloadIssuer:Workload"] = submitter,
        }).Build());
        IHostEnvironment environment = Substitute.For<IHostEnvironment>();
        environment.EnvironmentName.Returns(Environments.Development);
        _ = services.AddSingleton(environment);
        IHttpClientBuilder submitterClient = services.AddHttpClient<Client.Effects.ITrustedEffectSubmitter, Client.Effects.HttpTrustedEffectSubmitter>(
            client => client.BaseAddress = _factory.Server.BaseAddress);
        if (attachAssertion)
        {
            _ = submitterClient.AddEventStoreTrustedEffectWorkloadAssertion();
        }

        // The gateway's own sidecar presents its app-channel token on every delivery.
        _ = submitterClient
            .AddHttpMessageHandler(() => new GatewaySidecarHandler(ChannelToken))
            .ConfigurePrimaryHttpMessageHandler(() => _factory.Server.CreateHandler());
        await using ServiceProvider domainService = services.BuildServiceProvider();
        Client.Effects.ITrustedEffectSubmitter submitterService = domainService.GetRequiredService<Client.Effects.ITrustedEffectSubmitter>();
        using HttpRequestMessage template = TrustedEffectRequest(assertion: null);
        TrustedEffectSubmitRequest body = JsonSerializer.Deserialize<TrustedEffectSubmitRequest>(
            await template.Content!.ReadAsStringAsync(TestContext.Current.CancellationToken),
            JsonSerializerOptions.Web)!;

        if (expectedStatus == HttpStatusCode.OK)
        {
            TrustedEffectResult result = await submitterService.SubmitAsync(
                body.Submission,
                new TrustedEffectContext(submitter, body.Purpose, body.CausationId, body.DelegationToken),
                TestContext.Current.CancellationToken);
            result.Disposition.ShouldBe(TrustedEffectDisposition.Success);
            _ = await _factory.Admission.Received(1).AdmitAsync(
                Arg.Any<TrustedEffectSubmission>(),
                Arg.Is<TrustedEffectContext>(context => context.Workload == submitter),
                Arg.Any<CancellationToken>());
            return;
        }

        HttpRequestException failure = await Should.ThrowAsync<HttpRequestException>(() => submitterService.SubmitAsync(
            body.Submission,
            new TrustedEffectContext(submitter, body.Purpose, body.CausationId, body.DelegationToken),
            TestContext.Current.CancellationToken));
        failure.StatusCode.ShouldBe(expectedStatus);
        await AssertNoTrustedEffectWorkAsync();
    }

    /// <summary>
    /// A delegated administrator credential cannot expose the historical system tenant through public command ingress.
    /// </summary>
    [Fact]
    public async Task DelegatedAdministratorCredential_CannotBootstrapThroughPublicSystemScope()
    {
        _ = _factory.CommandRouter.RouteCommandAsync(Arg.Any<Hexalith.EventStore.Server.Pipeline.Commands.SubmitCommand>(), Arg.Any<CancellationToken>())
            .Returns(new Hexalith.EventStore.Server.Actors.CommandProcessingResult(Accepted: true, CorrelationId: "story-5-5-correlation"));
        using HttpClient client = _factory.CreateClient();
        DateTime now = DateTime.UtcNow;
        string delegated = new Microsoft.IdentityModel.JsonWebTokens.JsonWebTokenHandler().CreateToken(new Microsoft.IdentityModel.Tokens.SecurityTokenDescriptor
        {
            Issuer = WorkloadAssertionTestTokens.Issuer,
            Audience = "hexalith-eventstore",
            IssuedAt = now,
            NotBefore = now,
            Expires = now.AddSeconds(120),
            Claims = new Dictionary<string, object>(StringComparer.Ordinal)
            {
                ["sub"] = "bootstrap-administrator",
                ["global_admin"] = true,
            },
            SigningCredentials = new Microsoft.IdentityModel.Tokens.SigningCredentials(
                new Microsoft.IdentityModel.Tokens.SymmetricSecurityKey(Encoding.UTF8.GetBytes(AuthenticationTestEnvironment.SigningKey)),
                Microsoft.IdentityModel.Tokens.SecurityAlgorithms.HmacSha256),
        });
        var body = new
        {
            MessageId = "01JBOOTSTRAP00000000000000",
            Tenant = "system",
            Domain = "global-administrators",
            AggregateId = "global-administrators",
            CommandType = "BootstrapGlobalAdmin",
            Payload = new { userId = "bootstrap-administrator" },
            CorrelationId = "01JBOOTSTRAPCORRELATION000",
        };
        using var request = new HttpRequestMessage(HttpMethod.Post, CommandsRoute)
        {
            Content = new StringContent(JsonSerializer.Serialize(body, JsonSerializerOptions.Web), Encoding.UTF8, "application/json"),
        };
        request.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", delegated);

        using HttpResponseMessage response = await client.SendAsync(request, TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        _ = await _factory.CommandRouter.DidNotReceiveWithAnyArgs().RouteCommandAsync(default!, default);
    }

    /// <summary>
    /// Story 5.5 (P-11), Story 5.14: in every environment, including Development, a host without
    /// <c>APP_API_TOKEN</c> verifies no channel at all (<see cref="DaprAppChannelTokenStatus.Unconfigured"/>) and admits nothing.
    /// </summary>
    /// <param name="configured">The configured token, or <see langword="null"/>.</param>
    /// <param name="isDevelopment">Whether the host runs in Development.</param>
    /// <param name="expected">The expected status.</param>
    [Theory]
    [InlineData(null, false, DaprAppChannelTokenStatus.Unconfigured)]
    [InlineData("   ", false, DaprAppChannelTokenStatus.Unconfigured)]
    [InlineData(null, true, DaprAppChannelTokenStatus.Unconfigured)]
    [InlineData("configured", false, DaprAppChannelTokenStatus.Missing)]
    public void AppChannelToken_IsUnconfiguredInEveryEnvironment(string? configured, bool isDevelopment, DaprAppChannelTokenStatus expected)
    {
        var context = new Microsoft.AspNetCore.Http.DefaultHttpContext();

        DaprAppChannelTokenStatus status = DaprAppChannelToken.Verify(context.Request, configured, isDevelopment);

        status.ShouldBe(expected);
        DaprAppChannelToken.IsAdmitted(status).ShouldBeFalse();
    }

    /// <summary>
    /// Story 5.5 (P-11): through the real pipeline of a non-Development gateway without <c>APP_API_TOKEN</c>, even a
    /// valid assertion from an allow-listed caller is denied with the bounded <c>channel-unconfigured</c> reason and no work.
    /// </summary>
    [Fact]
    public async Task UnconfiguredChannelOutsideDevelopment_DeniesValidAssertionWithoutWork()
    {
        var logs = new CapturingLoggerProvider();
        ITrustedEffectAdmissionPolicy admission = Substitute.For<ITrustedEffectAdmissionPolicy>();
        await using WebApplicationFactory<EventStoreProgram> staging = new WebApplicationFactory<EventStoreProgram>().WithWebHostBuilder(builder =>
        {
            _ = builder.UseEnvironment(Environments.Staging);
            _ = builder.ConfigureAppConfiguration((_, configuration) => configuration.AddInMemoryCollection(new Dictionary<string, string?>
            {
                [DaprAppChannelToken.ConfigurationKey] = null,
                ["Authentication:JwtBearer:AllowedAlgorithms:0"] = "HS256",
                ["Authentication:JwtBearer:AllowInsecureSymmetricKey"] = "true",
                ["Authentication:DaprInternal:AllowedCallers:0"] = AllowedCaller,
            }));
            _ = builder.ConfigureLogging(logging => logging.AddProvider(logs));
            _ = builder.ConfigureTestServices(services =>
            {
                WebApplicationFactoryServiceOverrides.RemoveAdminOperationalIndexHostedService(services);
                services.RemoveAll<ITrustedEffectAdmissionPolicy>();
                _ = services.AddSingleton(admission);
            });
        });
        using HttpClient client = staging.CreateClient();
        using HttpRequestMessage request = TrustedEffectRequest(
            WorkloadAssertionTestTokens.Create(Audience, AllowedCaller, [EventStoreWorkloadOperations.TrustedEffect]));

        using HttpResponseMessage response = await client.SendAsync(request, TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        _ = await admission.DidNotReceiveWithAnyArgs().AdmitAsync(default!, default!, default);
        logs.Messages.ShouldContain(message => message.Contains("InternalAuthenticationDenied", StringComparison.Ordinal)
            && message.Contains($"Reason={WorkloadAuthenticationReasons.ChannelUnconfigured}", StringComparison.Ordinal));
    }

    /// <summary>Readiness fails without a configured channel secret in Production and Development alike.</summary>
    /// <param name="environmentName">The host environment.</param>
    /// <param name="configuredToken">The configured token.</param>
    /// <param name="expectedStatus">The expected readiness status.</param>
    [Theory]
    [InlineData("Production", null, HealthStatus.Unhealthy)]
    [InlineData("Production", "configured-token", HealthStatus.Healthy)]
    [InlineData("Development", null, HealthStatus.Unhealthy)]
    [InlineData("Development", "configured-token", HealthStatus.Healthy)]
    public async Task AppChannelReadiness_RequiresConfiguredSecretInEveryEnvironment(
        string environmentName,
        string? configuredToken,
        HealthStatus expectedStatus)
    {
        IHostEnvironment environment = Substitute.For<IHostEnvironment>();
        environment.EnvironmentName.Returns(environmentName);
        IConfiguration configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { [DaprAppChannelTokenValidator.ConfigurationKey] = configuredToken })
            .Build();
        var check = new DaprAppChannelTokenHealthCheck(
            new DaprAppChannelTokenValidator(environment, configuration));

        HealthCheckResult result = await check.CheckHealthAsync(new HealthCheckContext(), TestContext.Current.CancellationToken);

        result.Status.ShouldBe(expectedStatus);
    }

    /// <summary>Readiness requires the channel secret only while internal callers are allow-listed.</summary>
    /// <param name="hasAllowedCallers">Whether a caller is allow-listed.</param>
    /// <param name="configuredToken">The configured token.</param>
    /// <param name="expectedStatus">The expected readiness status.</param>
    [Theory]
    [InlineData(false, null, HealthStatus.Healthy)]
    [InlineData(true, null, HealthStatus.Unhealthy)]
    [InlineData(true, "configured-token", HealthStatus.Healthy)]
    public async Task AppChannelReadiness_RequiresSecretOnlyWhenInternalCallersAreAllowListed(
        bool hasAllowedCallers,
        string? configuredToken,
        HealthStatus expectedStatus)
    {
        IHostEnvironment environment = Substitute.For<IHostEnvironment>();
        environment.EnvironmentName.Returns(Environments.Production);
        IConfiguration configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { [DaprAppChannelTokenValidator.ConfigurationKey] = configuredToken })
            .Build();
        var options = new TestOptionsMonitor<DaprInternalAuthenticationOptions>(new DaprInternalAuthenticationOptions
        {
            AllowedCallers = hasAllowedCallers ? ["tenants"] : [],
        });
        var check = new DaprAppChannelTokenHealthCheck(
            new DaprAppChannelTokenValidator(environment, configuration, options));

        HealthCheckResult result = await check.CheckHealthAsync(new HealthCheckContext(), TestContext.Current.CancellationToken);

        result.Status.ShouldBe(expectedStatus);
    }

    private async Task AssertNoTrustedEffectWorkAsync()
    {
        _ = await _factory.Admission.DidNotReceiveWithAnyArgs().AdmitAsync(default!, default!, default);
        _ = await _factory.Proof.DidNotReceiveWithAnyArgs().SignAsync(default!, default);
        _ = await _factory.Router.DidNotReceiveWithAnyArgs().RouteAsync(default!, default!, default!, default);
    }

    /// <summary>Optional whitespace around a configured channel token is normalized before comparison.</summary>
    [Fact]
    public void AppChannelToken_TrimsConfiguredWhitespace()
    {
        var context = new Microsoft.AspNetCore.Http.DefaultHttpContext();
        context.Request.Headers[DaprAppChannelToken.HeaderName] = ChannelToken;

        DaprAppChannelToken.Verify(context.Request, " \t" + ChannelToken + " \t", isDevelopment: false)
            .ShouldBe(DaprAppChannelTokenStatus.Valid);
    }

    private static HttpRequestMessage TrustedEffectRequest(string? assertion, bool includeChannelToken = true)
    {
        var identity = new EffectIdentity(
            "tenant-a", "works", "source-1", 1,
            EffectKindCatalog.DateResume, "works", "target-1", 0);
        string messageId = EffectIdentityCodec.ComputeMessageId(identity);
        var body = new TrustedEffectSubmitRequest(
            new TrustedEffectSubmission(identity, "ResumeWorkItem", [123, 125], messageId, messageId),
            "date-resume",
            "source-event",
            "signed-token");
        var request = new HttpRequestMessage(HttpMethod.Post, TrustedEffectsRoute)
        {
            Content = new StringContent(JsonSerializer.Serialize(body, JsonSerializerOptions.Web), Encoding.UTF8, "application/json"),
        };
        AddInternalHeaders(request, assertion, includeChannelToken);
        return request;
    }

    private static HttpRequestMessage CommandRequest(string? assertion)
    {
        var body = new
        {
            MessageId = "01JCOMMAND0000000000000000",
            Tenant = "system",
            Domain = "global-administrators",
            AggregateId = "singleton",
            CommandType = "BootstrapGlobalAdmin",
            Payload = new { userId = "attacker" },
            Extensions = new Dictionary<string, string>(StringComparer.Ordinal) { ["actor:globalAdmin"] = "true" },
        };
        var request = new HttpRequestMessage(HttpMethod.Post, CommandsRoute)
        {
            Content = new StringContent(JsonSerializer.Serialize(body, JsonSerializerOptions.Web), Encoding.UTF8, "application/json"),
        };
        AddInternalHeaders(request, assertion, includeChannelToken: true);
        return request;
    }

    private static void AddInternalHeaders(HttpRequestMessage request, string? assertion, bool includeChannelToken)
    {
        request.Headers.Add("X-Correlation-ID", "story-5-5-correlation");
        if (includeChannelToken)
        {
            request.Headers.Add(DaprAppChannelToken.HeaderName, ChannelToken);
        }

        if (assertion is not null)
        {
            request.Headers.Add(EventStoreWorkloadAuthenticationDefaults.AssertionHeaderName, assertion);
        }
    }

    /// <summary>The real EventStore host with an allow-listed internal caller and substitute downstream services.</summary>
    public sealed class InternalBoundaryFactory : WebApplicationFactory<EventStoreProgram>
    {
        public ITrustedEffectAdmissionPolicy Admission { get; } = Substitute.For<ITrustedEffectAdmissionPolicy>();

        public ITrustedEffectGatewayProof Proof { get; } = Substitute.For<ITrustedEffectGatewayProof>();

        public ITrustedEffectRouter Router { get; } = Substitute.For<ITrustedEffectRouter>();

        public ICommandRouter CommandRouter { get; } = Substitute.For<ICommandRouter>();

        public ICommandStatusStore StatusStore { get; } = Substitute.For<ICommandStatusStore>();

        public CapturingLoggerProvider Logs { get; } = new();

        public void Reset()
        {
            Admission.ClearReceivedCalls();
            Proof.ClearReceivedCalls();
            Router.ClearReceivedCalls();
            CommandRouter.ClearReceivedCalls();
            StatusStore.ClearReceivedCalls();
            StatusStore.ReadStatusAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
                .Returns(Task.FromResult<CommandStatusRecord?>(null));
            Logs.Clear();
            _ = Admission.AdmitAsync(Arg.Any<TrustedEffectSubmission>(), Arg.Any<TrustedEffectContext>(), Arg.Any<CancellationToken>())
                .Returns(call => new TrustedEffectAdmission(call.ArgAt<TrustedEffectSubmission>(0), call.ArgAt<TrustedEffectContext>(1), "DIGEST"));
            _ = Proof.SignAsync(Arg.Any<TrustedEffectAdmission>(), Arg.Any<CancellationToken>()).Returns("gateway-proof");
            _ = Router.RouteAsync(Arg.Any<TrustedEffectSubmission>(), Arg.Any<TrustedEffectContext>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
                .Returns(new TrustedEffectResult("effect", TrustedEffectDisposition.Success, Replayed: false, null));
        }

        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            ArgumentNullException.ThrowIfNull(builder);
            _ = builder.UseEnvironment(Environments.Development);
            _ = builder.ConfigureAppConfiguration((_, configuration) => configuration.AddInMemoryCollection(new Dictionary<string, string?>
            {
                [DaprAppChannelToken.ConfigurationKey] = ChannelToken,
                ["Authentication:DaprInternal:AllowedCallers:0"] = AllowedCaller,
            }));
            _ = builder.ConfigureLogging(logging => logging.AddProvider(Logs));
            _ = builder.ConfigureTestServices(services =>
            {
                WebApplicationFactoryServiceOverrides.RemoveAdminOperationalIndexHostedService(services);
                services.RemoveAll<ITrustedEffectAdmissionPolicy>();
                services.RemoveAll<ITrustedEffectGatewayProof>();
                services.RemoveAll<ITrustedEffectRouter>();
                services.RemoveAll<ICommandRouter>();
                services.RemoveAll<ICommandStatusStore>();
                services.RemoveAll<Hexalith.EventStore.Server.Projections.IProjectionActivationOutbox>();
                services.RemoveAll<ICommandCorrelationIndex>();
                _ = services.AddSingleton(Substitute.For<Hexalith.EventStore.Server.Projections.IProjectionActivationOutbox>());
                _ = services.AddSingleton(Substitute.For<ICommandCorrelationIndex>());
                _ = services.AddSingleton(Admission);
                _ = services.AddSingleton(Proof);
                _ = services.AddSingleton(Router);
                _ = services.AddSingleton(CommandRouter);
                _ = services.AddSingleton(StatusStore);
                WebApplicationFactoryServiceOverrides.UseActivatedDevelopmentRouteCatalog(services);
                // This legacy HTTP authentication suite isolates catalog activation through the existing
                // friend-only handler seam; the complete authorization/logging/validation pipeline still runs.
                services.RemoveAll<Hexalith.EventStore.Server.Pipeline.IRequestHandler<Hexalith.EventStore.Server.Pipeline.Commands.SubmitCommand, Hexalith.EventStore.Server.Pipeline.Commands.SubmitCommandResult>>();
                // Honor per-host router overrides while keeping submission reads separate from the polling store.
                services.AddScoped<Hexalith.EventStore.Server.Pipeline.IRequestHandler<Hexalith.EventStore.Server.Pipeline.Commands.SubmitCommand, Hexalith.EventStore.Server.Pipeline.Commands.SubmitCommandResult>>(provider =>
                    new Hexalith.EventStore.Server.Pipeline.SubmitCommandHandler(StatusStore,
                        Substitute.For<ICommandArchiveStore>(), provider.GetRequiredService<ICommandRouter>(),
                        Microsoft.Extensions.Logging.Abstractions.NullLogger<Hexalith.EventStore.Server.Pipeline.SubmitCommandHandler>.Instance));
            });
        }
    }

    /// <summary>Simulates the receiving gateway sidecar: it presents the app-channel token and a correlation ID.</summary>
    private sealed class GatewaySidecarHandler(string channelToken) : DelegatingHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            ArgumentNullException.ThrowIfNull(request);
            request.Headers.Add(DaprAppChannelToken.HeaderName, channelToken);
            request.Headers.Add("X-Correlation-ID", "story-5-5-correlation");
            return base.SendAsync(request, cancellationToken);
        }
    }

    private sealed class TestOptionsMonitor<T>(T value) : IOptionsMonitor<T>
    {
        public T CurrentValue => value;

        public T Get(string? name) => value;

        public IDisposable? OnChange(Action<T, string?> listener) => null;
    }

    private sealed class UnavailableOpenIdConnectConfigurationManager
        : Microsoft.IdentityModel.Protocols.IConfigurationManager<Microsoft.IdentityModel.Protocols.OpenIdConnect.OpenIdConnectConfiguration>
    {
        public Task<Microsoft.IdentityModel.Protocols.OpenIdConnect.OpenIdConnectConfiguration> GetConfigurationAsync(CancellationToken cancel)
            => throw new InvalidOperationException("Simulated OIDC discovery outage.");

        public void RequestRefresh()
        {
        }
    }
}
