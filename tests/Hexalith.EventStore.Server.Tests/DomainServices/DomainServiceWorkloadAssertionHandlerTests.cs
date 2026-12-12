using System.Net;
using System.Security.Cryptography;

using Dapr.Client;

using Hexalith.EventStore.DomainService;
using Hexalith.EventStore.Server.Configuration;
using Hexalith.EventStore.Server.DomainServices;
using Hexalith.EventStore.Server.Tests.TestUtilities;
using Hexalith.EventStore.ServiceDefaults.Authentication;

using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Time.Testing;

using NSubstitute;

using Shouldly;

namespace Hexalith.EventStore.Server.Tests.DomainServices;

/// <summary>
/// Story 5.5 (FR28, AD-18): every domain-service invocation leaving EventStore carries a fresh workload assertion for
/// exactly the receiving application and operation, and never a caller-supplied assertion or human bearer.
/// </summary>
public sealed partial class DomainServiceWorkloadAssertionHandlerTests
{
    /// <summary>The Dapr invocation URI resolves to the receiving application and the catalog operation.</summary>
    /// <param name="uri">The invocation URI.</param>
    /// <param name="expectedAppId">The expected receiving application, or <see langword="null"/>.</param>
    /// <param name="expectedOperation">The expected operation, or <see langword="null"/>.</param>
    [Theory]
    [InlineData("http://127.0.0.1:3501/v1.0/invoke/sample/method/process", "sample", EventStoreWorkloadOperations.DomainServiceProcess)]
    [InlineData("http://127.0.0.1:3501/v1.0/invoke/tenants/method/replay-state", "tenants", EventStoreWorkloadOperations.DomainServiceReplayState)]
    [InlineData("http://127.0.0.1:3501/v1.0/invoke/tenants/method/query", "tenants", EventStoreWorkloadOperations.DomainServiceQuery)]
    [InlineData("http://127.0.0.1:3501/v1.0/invoke/tenants/method/project", "tenants", EventStoreWorkloadOperations.DomainServiceProject)]
    [InlineData("http://127.0.0.1:3501/v1.0/invoke/tenants/method/project/v2/reconcile", "tenants", EventStoreWorkloadOperations.DomainServiceProject)]
    [InlineData("http://127.0.0.1:3501/v1.0/invoke/tenants/method/project/rebuild/shared/v1", "tenants", EventStoreWorkloadOperations.DomainServiceProject)]
    [InlineData("http://127.0.0.1:3501/v1.0/invoke/sample/method/admin/operational-index-metadata", "sample", EventStoreWorkloadOperations.DomainServiceMetadata)]
    [InlineData("http://127.0.0.1:3501/v1.0/invoke/eventstore/method/api/v1/commands", null, null)]
    [InlineData("http://127.0.0.1:3501/v1.0/state/statestore", null, null)]
    [InlineData("https://identity.example.test/realms/hexalith/protocol/openid-connect/token", null, null)]
    public void TryGetDomainServiceTarget_ResolvesOnlyCanonicalDomainServiceMethods(
        string uri,
        string? expectedAppId,
        string? expectedOperation)
    {
        bool resolved = DomainServiceWorkloadAssertionHandler.TryGetDomainServiceTarget(
            new Uri(uri),
            out string? appId,
            out EventStoreDomainServiceRoute? route);

        resolved.ShouldBe(expectedAppId is not null);
        appId.ShouldBe(expectedAppId);
        route?.Operation.ShouldBe(expectedOperation);
    }

    /// <summary>
    /// A forwarded human bearer and a caller-supplied assertion are removed and replaced by a fresh assertion.
    /// </summary>
    [Fact]
    public async Task SendAsync_ReplacesForwardedCredentialsWithFreshAssertion()
    {
        IWorkloadAssertionIssuer issuer = Substitute.For<IWorkloadAssertionIssuer>();
        _ = issuer.IssueAsync(Arg.Any<WorkloadAssertionRequest>(), Arg.Any<CancellationToken>())
            .Returns(ValueTask.FromResult<string?>("fresh-assertion"));
        var capture = new CapturingHandler();
        using var handler = new DomainServiceWorkloadAssertionHandler(IssuerProvider(issuer))
        {
            InnerHandler = capture,
        };
        using var invoker = new HttpMessageInvoker(handler);
        using var request = new HttpRequestMessage(HttpMethod.Post, "http://127.0.0.1:3501/v1.0/invoke/sample/method/process");
        string forwardedHumanCredential = Convert.ToHexString(RandomNumberGenerator.GetBytes(12));
        request.Headers.Add("Authorization", "Bearer " + forwardedHumanCredential);
        request.Headers.Add(EventStoreWorkloadAuthenticationDefaults.AssertionHeaderName, "caller-supplied-assertion");

        using HttpResponseMessage response = await invoker.SendAsync(request, TestContext.Current.CancellationToken);

        capture.Authorization.ShouldBeNull();
        capture.Assertions.ShouldBe(["fresh-assertion"]);
        _ = await issuer.Received(1).IssueAsync(
            Arg.Is<WorkloadAssertionRequest>(assertion => assertion.Audience == "sample"
                && assertion.Operation == EventStoreWorkloadOperations.DomainServiceProcess
                && assertion.Bindings == null),
            Arg.Any<CancellationToken>());
    }

    /// <summary>Requests that do not invoke a canonical domain-service method are left untouched.</summary>
    [Fact]
    public async Task SendAsync_LeavesOtherRequestsUntouched()
    {
        IWorkloadAssertionIssuer issuer = Substitute.For<IWorkloadAssertionIssuer>();
        var capture = new CapturingHandler();
        using var handler = new DomainServiceWorkloadAssertionHandler(IssuerProvider(issuer))
        {
            InnerHandler = capture,
        };
        using var invoker = new HttpMessageInvoker(handler);
        using var request = new HttpRequestMessage(HttpMethod.Post, "http://127.0.0.1:3501/v1.0/invoke/eventstore/method/api/v1/commands");
        string adminUserCredential = Convert.ToHexString(RandomNumberGenerator.GetBytes(12));
        request.Headers.Add("Authorization", "Bearer " + adminUserCredential);

        using HttpResponseMessage response = await invoker.SendAsync(request, TestContext.Current.CancellationToken);

        capture.Authorization.ShouldBe("Bearer " + adminUserCredential);
        capture.Assertions.ShouldBeEmpty();
        _ = await issuer.DidNotReceiveWithAnyArgs().IssueAsync(default!, default);
    }

    /// <summary>
    /// Story 5.5 (QS-1): when a command invocation carries <see cref="CommandActorAuthorityBinding.RequestBindings"/>,
    /// the handler passes actor/tenant/domain bindings whenever the issuer can bind resources, and falls back to an
    /// unbound operation assertion when the issuer does not support resource bindings (such as standard OIDC).
    /// </summary>
    /// <param name="canBindResources">Whether the configured workload issuer supports resource bindings.</param>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task SendAsync_CommandActorBindings_AreForwardedOnlyWhenIssuerCanBindResources(bool canBindResources)
    {
        IWorkloadAssertionIssuer issuer = Substitute.For<IWorkloadAssertionIssuer>();
        _ = issuer.CanBindResources.Returns(canBindResources);
        _ = issuer.IssueAsync(Arg.Any<WorkloadAssertionRequest>(), Arg.Any<CancellationToken>())
            .Returns(ValueTask.FromResult<string?>("bound-or-unbound-assertion"));
        var capture = new CapturingHandler();
        using var handler = new DomainServiceWorkloadAssertionHandler(IssuerProvider(issuer))
        {
            InnerHandler = capture,
        };
        using var invoker = new HttpMessageInvoker(handler);
        using var request = new HttpRequestMessage(HttpMethod.Post, "http://127.0.0.1:3501/v1.0/invoke/tenants/method/process");
        var command = new Hexalith.EventStore.Contracts.Commands.CommandEnvelope(
            "01ARZ3NDEKTSV4RRFFQ69G5FAV",
            "system",
            "tenants",
            "acme",
            "UpdateTenant",
            "{}"u8.ToArray(),
            "corr-1",
            null,
            "admin-user",
            new Dictionary<string, string>(StringComparer.Ordinal)
            {
                [DomainServiceAdministratorAssertions.GlobalAdminExtensionKey] = "true",
            });
        request.Options.Set(CommandActorAuthorityBinding.RequestBindings, CommandActorAuthorityBinding.Bind(command));

        using HttpResponseMessage response = await invoker.SendAsync(request, TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        capture.Assertions.ShouldBe(["bound-or-unbound-assertion"]);
        _ = await issuer.Received(1).IssueAsync(
            Arg.Is<WorkloadAssertionRequest>(assertion =>
                assertion.Audience == "tenants"
                && assertion.Operation == EventStoreWorkloadOperations.DomainServiceProcess
                && (canBindResources
                    ? assertion.Bindings != null
                        && assertion.Bindings[EventStoreWorkloadAuthenticationDefaults.TenantBindingClaimType] == "system"
                        && assertion.Bindings[EventStoreWorkloadAuthenticationDefaults.DomainBindingClaimType] == "tenants"
                        && assertion.Bindings[EventStoreWorkloadAuthenticationDefaults.ActorBindingClaimType] == "admin-user"
                    : assertion.Bindings == null)),
            Arg.Any<CancellationToken>());
    }

    /// <summary>
    /// Story 5.5 (QF-1): when a legacy query invocation carries <see cref="QueryActorAuthorityBinding.RequestBindings"/>,
    /// the handler passes actor/tenant/domain bindings whenever the issuer can bind resources, and falls back to an
    /// unbound operation assertion when the issuer does not support resource bindings (such as standard OIDC).
    /// </summary>
    /// <param name="canBindResources">Whether the configured workload issuer supports resource bindings.</param>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task SendAsync_QueryActorBindings_AreForwardedOnlyWhenIssuerCanBindResources(bool canBindResources)
    {
        IWorkloadAssertionIssuer issuer = Substitute.For<IWorkloadAssertionIssuer>();
        _ = issuer.CanBindResources.Returns(canBindResources);
        _ = issuer.IssueAsync(Arg.Any<WorkloadAssertionRequest>(), Arg.Any<CancellationToken>())
            .Returns(ValueTask.FromResult<string?>("bound-or-unbound-query-assertion"));
        var capture = new CapturingHandler();
        using var handler = new DomainServiceWorkloadAssertionHandler(IssuerProvider(issuer))
        {
            InnerHandler = capture,
        };
        using var invoker = new HttpMessageInvoker(handler);
        using var request = new HttpRequestMessage(HttpMethod.Post, "http://127.0.0.1:3501/v1.0/invoke/widget/method/query");
        var query = new Hexalith.EventStore.Contracts.Queries.QueryEnvelope(
            "tenant-a",
            "widget",
            "widget-1",
            "GetWidget",
            [],
            "corr-q1",
            "admin-user",
            isGlobalAdmin: true);
        request.Options.Set(QueryActorAuthorityBinding.RequestBindings, QueryActorAuthorityBinding.Bind(query));

        using HttpResponseMessage response = await invoker.SendAsync(request, TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        capture.Assertions.ShouldBe(["bound-or-unbound-query-assertion"]);
        _ = await issuer.Received(1).IssueAsync(
            Arg.Is<WorkloadAssertionRequest>(assertion =>
                assertion.Audience == "widget"
                && assertion.Operation == EventStoreWorkloadOperations.DomainServiceQuery
                && (canBindResources
                    ? assertion.Bindings != null
                        && assertion.Bindings[EventStoreWorkloadAuthenticationDefaults.TenantBindingClaimType] == "tenant-a"
                        && assertion.Bindings[EventStoreWorkloadAuthenticationDefaults.DomainBindingClaimType] == "widget"
                        && assertion.Bindings[EventStoreWorkloadAuthenticationDefaults.ActorBindingClaimType] == "admin-user"
                    : assertion.Bindings == null)),
            Arg.Any<CancellationToken>());
    }

    /// <summary>
    /// End to end: every factory client built by <c>AddEventStoreServer</c> carries the platform handler, and the
    /// assertion it attaches validates on a domain-service receiver for exactly that application and operation.
    /// </summary>
    [Fact]
    public async Task EventStoreServerClients_AttachAssertionsThatTheDomainServiceReceiverAccepts()
    {
        Dictionary<string, string?> settings = SymmetricContract();
        var capture = new CapturingHandler();
        IServiceCollection services = CreateHostServices(settings);
        _ = services.AddEventStoreServer(new ConfigurationBuilder().AddInMemoryCollection(settings).Build());
        _ = services.ConfigureHttpClientDefaults(builder => builder.ConfigurePrimaryHttpMessageHandler(() => capture));
        await using ServiceProvider eventStore = services.BuildServiceProvider();
        HttpClient client = eventStore.GetRequiredService<IHttpClientFactory>().CreateClient();

        using HttpResponseMessage response = await client.PostAsync(
            "http://127.0.0.1:3501/v1.0/invoke/sample/method/process",
            new StringContent("{}"),
            TestContext.Current.CancellationToken);

        string assertion = capture.Assertions.ShouldHaveSingleItem();
        await using ServiceProvider receiver = CreateReceiver(settings, audience: "sample");
        WorkloadAssertionValidator validator = receiver.GetRequiredService<WorkloadAssertionValidator>();
        WorkloadAssertionEvaluation accepted = await validator.ValidateAsync(
            EventStoreWorkloadAuthenticationDefaults.WorkloadScheme,
            assertion,
            EventStoreWorkloadOperations.DomainServiceProcess,
            allowedCallersOverride: null,
            TestContext.Current.CancellationToken);
        accepted.Succeeded.ShouldBeTrue(accepted.ReasonCode);
        accepted.Caller.ShouldBe(EventStoreServerServiceCollectionExtensions.EventStoreWorkloadIdentity);
        accepted.Principal!.FindAll("global_admin").ShouldBeEmpty();
        accepted.Principal.FindAll("eventstore:tenant").ShouldBeEmpty();

        WorkloadAssertionEvaluation wrongOperation = await validator.ValidateAsync(
            EventStoreWorkloadAuthenticationDefaults.WorkloadScheme,
            assertion,
            EventStoreWorkloadOperations.DomainServiceQuery,
            allowedCallersOverride: null,
            TestContext.Current.CancellationToken);
        wrongOperation.ReasonCode.ShouldBe(WorkloadAuthenticationReasons.OperationNotGranted);

        await using ServiceProvider otherReceiver = CreateReceiver(settings, audience: "tenants");
        WorkloadAssertionEvaluation wrongAudience = await otherReceiver.GetRequiredService<WorkloadAssertionValidator>().ValidateAsync(
            EventStoreWorkloadAuthenticationDefaults.WorkloadScheme,
            assertion,
            EventStoreWorkloadOperations.DomainServiceProcess,
            allowedCallersOverride: null,
            TestContext.Current.CancellationToken);
        wrongAudience.ReasonCode.ShouldBe(WorkloadAuthenticationReasons.AudienceInvalid);
    }

    /// <summary>
    /// End-to-end round trip for QS-1: an EventStore command invocation carrying <c>actor:globalAdmin</c>
    /// attaches a workload assertion signed with the acting user's tenant, domain, and actor bindings, and the
    /// domain-service receiver validates that binding and restores administrator context after membership verification.
    /// </summary>
    /// <param name="delegated">Whether the command carries authenticated gateway delegation metadata.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task EventStoreServerClients_CommandWithActorBinding_RestoresAdminContextAfterVerification(bool delegated)
    {
        Dictionary<string, string?> settings = SymmetricContract();
        var capture = new CapturingHandler();
        IServiceCollection services = CreateHostServices(settings);
        _ = services.AddEventStoreServer(new ConfigurationBuilder().AddInMemoryCollection(settings).Build());
        _ = services.ConfigureHttpClientDefaults(builder => builder.ConfigurePrimaryHttpMessageHandler(() => capture));
        await using ServiceProvider eventStore = services.BuildServiceProvider();
        HttpClient client = eventStore.GetRequiredService<IHttpClientFactory>().CreateClient();

        var extensions = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            [DomainServiceAdministratorAssertions.GlobalAdminExtensionKey] = "true",
        };
        if (delegated)
        {
            extensions[Hexalith.EventStore.Contracts.Commands.EventStoreGatewayVerifiedOrigin.ExtensionKey] = "tenants";
            extensions[Hexalith.EventStore.Contracts.Commands.EventStoreGatewayVerifiedOrigin.ActorExtensionKey] = "admin-user";
        }

        var command = new Hexalith.EventStore.Contracts.Commands.CommandEnvelope(
            "01ARZ3NDEKTSV4RRFFQ69G5FAV",
            "system",
            "tenants",
            "acme",
            "UpdateTenant",
            "{}"u8.ToArray(),
            "corr-qs1-roundtrip",
            null,
            "admin-user",
            extensions);
        using var outbound = new HttpRequestMessage(HttpMethod.Post, "http://127.0.0.1:3501/v1.0/invoke/tenants/method/process")
        {
            Content = new StringContent("{}"),
        };
        outbound.Options.Set(CommandActorAuthorityBinding.RequestBindings, CommandActorAuthorityBinding.Bind(command));

        using HttpResponseMessage response = await client.SendAsync(outbound, TestContext.Current.CancellationToken);
        response.StatusCode.ShouldBe(HttpStatusCode.OK);

        string assertion = capture.Assertions.ShouldHaveSingleItem();
        await using ServiceProvider receiver = CreateReceiver(settings, audience: "tenants");
        WorkloadAssertionValidator validator = receiver.GetRequiredService<WorkloadAssertionValidator>();
        WorkloadAssertionEvaluation accepted = await validator.ValidateAsync(
            EventStoreWorkloadAuthenticationDefaults.WorkloadScheme,
            assertion,
            EventStoreWorkloadOperations.DomainServiceProcess,
            allowedCallersOverride: null,
            TestContext.Current.CancellationToken);
        accepted.Succeeded.ShouldBeTrue(accepted.ReasonCode);

        IDomainServiceAdministratorVerifier verifier = Substitute.For<IDomainServiceAdministratorVerifier>();
        _ = verifier.IsCurrentGlobalAdministratorAsync(
            Arg.Is<DomainServiceAdministratorClaim>(claim =>
                claim.TenantId == "system"
                && claim.Domain == "tenants"
                && claim.UserId == "admin-user"),
            Arg.Any<CancellationToken>())
            .Returns(true);
        await using ServiceProvider domainServices = new ServiceCollection()
            .AddSingleton<Microsoft.AspNetCore.Http.IHttpContextAccessor>(new Microsoft.AspNetCore.Http.HttpContextAccessor
            {
                HttpContext = new Microsoft.AspNetCore.Http.DefaultHttpContext { User = accepted.Principal! },
            })
            .AddSingleton(verifier)
            .BuildServiceProvider();

        Hexalith.EventStore.Contracts.Commands.DomainServiceRequest rebuilt = await DomainServiceAdministratorAssertions.RebuildAsync(
            domainServices,
            new Hexalith.EventStore.Contracts.Commands.DomainServiceRequest(command, CurrentState: null),
            TestContext.Current.CancellationToken);

        rebuilt.Command.Extensions.ShouldNotBeNull();
        rebuilt.Command.Extensions[DomainServiceAdministratorAssertions.GlobalAdminExtensionKey].ShouldBe("true");
        _ = await verifier.Received(1).IsCurrentGlobalAdministratorAsync(Arg.Any<DomainServiceAdministratorClaim>(), Arg.Any<CancellationToken>());
    }

    /// <summary>
    /// End-to-end round trip for QF-1: a legacy EventStore query invocation carrying <c>IsGlobalAdmin = true</c>
    /// attaches a workload assertion signed with the acting user's tenant, domain, and actor bindings, and the
    /// domain-service receiver validates that binding before invoking the administrator verifier.
    /// </summary>
    /// <param name="delegated">Whether the query carries consistent delegated-actor metadata.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task EventStoreServerClients_LegacyQueryWithActorBinding_RestoresAdminHintAfterVerification(bool delegated)
    {
        Dictionary<string, string?> settings = SymmetricContract();
        var capture = new CapturingHandler();
        IServiceCollection services = CreateHostServices(settings);
        _ = services.AddEventStoreServer(new ConfigurationBuilder().AddInMemoryCollection(settings).Build());
        _ = services.ConfigureHttpClientDefaults(builder => builder.ConfigurePrimaryHttpMessageHandler(() => capture));
        await using ServiceProvider eventStore = services.BuildServiceProvider();
        HttpClient client = eventStore.GetRequiredService<IHttpClientFactory>().CreateClient();

        var query = new Hexalith.EventStore.Contracts.Queries.QueryEnvelope(
            "tenant-a",
            "widget",
            "widget-1",
            "GetWidget",
            [],
            "corr-qf1-roundtrip",
            "admin-user",
            isGlobalAdmin: true)
        {
            OriginalActorId = delegated ? "admin-user" : null,
            IsDelegated = delegated,
            DelegationId = delegated ? "delegation-1" : null,
        };
        using var outbound = new HttpRequestMessage(HttpMethod.Post, "http://127.0.0.1:3501/v1.0/invoke/widget/method/query")
        {
            Content = new StringContent("{}"),
        };
        outbound.Options.Set(QueryActorAuthorityBinding.RequestBindings, QueryActorAuthorityBinding.Bind(query));

        using HttpResponseMessage response = await client.SendAsync(outbound, TestContext.Current.CancellationToken);
        response.StatusCode.ShouldBe(HttpStatusCode.OK);

        string assertion = capture.Assertions.ShouldHaveSingleItem();
        await using ServiceProvider receiver = CreateReceiver(settings, audience: "widget");
        WorkloadAssertionValidator validator = receiver.GetRequiredService<WorkloadAssertionValidator>();
        WorkloadAssertionEvaluation accepted = await validator.ValidateAsync(
            EventStoreWorkloadAuthenticationDefaults.WorkloadScheme,
            assertion,
            EventStoreWorkloadOperations.DomainServiceQuery,
            allowedCallersOverride: null,
            TestContext.Current.CancellationToken);
        accepted.Succeeded.ShouldBeTrue(accepted.ReasonCode);

        IDomainServiceAdministratorVerifier verifier = Substitute.For<IDomainServiceAdministratorVerifier>();
        _ = verifier.IsCurrentGlobalAdministratorAsync(
            Arg.Is<DomainServiceAdministratorClaim>(claim =>
                claim.TenantId == "tenant-a"
                && claim.Domain == "widget"
                && claim.UserId == "admin-user"),
            Arg.Any<CancellationToken>())
            .Returns(true);
        await using ServiceProvider domainServices = new ServiceCollection()
            .AddSingleton<Microsoft.AspNetCore.Http.IHttpContextAccessor>(new Microsoft.AspNetCore.Http.HttpContextAccessor
            {
                HttpContext = new Microsoft.AspNetCore.Http.DefaultHttpContext { User = accepted.Principal! },
            })
            .AddSingleton(verifier)
            .BuildServiceProvider();

        Hexalith.EventStore.Contracts.Queries.QueryEnvelope rebuilt = await DomainServiceAdministratorAssertions.RebuildAsync(
            domainServices,
            query,
            TestContext.Current.CancellationToken);

        rebuilt.IsGlobalAdmin.ShouldBeTrue();
        _ = await verifier.Received(1).IsCurrentGlobalAdministratorAsync(Arg.Any<DomainServiceAdministratorClaim>(), Arg.Any<CancellationToken>());
    }

    /// <summary>
    /// Story 5.5 (BS-C): in authority mode, when EventStore invokes domain service X for operation O, the attached
    /// assertion is the authority token requested for exactly X and O; a broader token from the authority is never sent.
    /// </summary>
    /// <param name="shape">The authority's token shape.</param>
    [Theory]
    [InlineData("exact")]
    [InlineData("extra-audience")]
    [InlineData("all-operations")]
    public async Task EventStoreServerClients_InAuthorityMode_AttachOnlyTheExactAudienceAndOperationToken(string shape)
    {
        var settings = new Dictionary<string, string?>(StringComparer.Ordinal)
        {
            ["Authentication:JwtBearer:Authority"] = ScopedWorkloadTokenEndpoint.Authority,
            ["Authentication:JwtBearer:Issuer"] = ScopedWorkloadTokenEndpoint.Authority,
            ["Authentication:JwtBearer:Audience"] = "hexalith-eventstore",
            ["Authentication:JwtBearer:AllowedAlgorithms:0"] = "RS256",
            ["Authentication:JwtBearer:RequireHttpsMetadata"] = "true",
            ["Authentication:WorkloadIssuer:ClientId"] = "eventstore",
            ["Authentication:WorkloadIssuer:ClientSecret"] = Convert.ToHexString(RandomNumberGenerator.GetBytes(16)),
            ["Authentication:WorkloadIssuer:TokenEndpoint"] = ScopedWorkloadTokenEndpoint.Authority + "/protocol/openid-connect/token",
        };
        var capture = new CapturingHandler();
        var authority = new ScopedWorkloadTokenEndpoint(shape);
        IServiceCollection services = CreateHostServices(settings, Environments.Production);
        _ = services.AddEventStoreServer(new ConfigurationBuilder().AddInMemoryCollection(settings).Build());
        _ = services.ConfigureHttpClientDefaults(builder => builder.ConfigurePrimaryHttpMessageHandler(() => capture));
        _ = services.AddHttpClient(JwtWorkloadAssertionIssuer.HttpClientName).ConfigurePrimaryHttpMessageHandler(() => authority);
        await using ServiceProvider eventStore = services.BuildServiceProvider();
        HttpClient client = eventStore.GetRequiredService<IHttpClientFactory>().CreateClient();

        using HttpResponseMessage process = await client.PostAsync(
            "http://127.0.0.1:3501/v1.0/invoke/sample/method/process",
            new StringContent("{}"),
            TestContext.Current.CancellationToken);
        IReadOnlyList<string> processAssertions = capture.Assertions;
        using HttpResponseMessage query = await client.PostAsync(
            "http://127.0.0.1:3501/v1.0/invoke/tenants/method/query",
            new StringContent("{}"),
            TestContext.Current.CancellationToken);
        IReadOnlyList<string> queryAssertions = capture.Assertions;

        authority.Scopes.ShouldBe(
        [
            "eventstore-audience.sample eventstore-operation.domain-service.process",
            "eventstore-audience.tenants eventstore-operation.domain-service.query",
        ]);
        if (shape == "exact")
        {
            ScopedWorkloadTokenEndpoint.AssertExactlyScoped(processAssertions.ShouldHaveSingleItem(), "sample", EventStoreWorkloadOperations.DomainServiceProcess);
            ScopedWorkloadTokenEndpoint.AssertExactlyScoped(queryAssertions.ShouldHaveSingleItem(), "tenants", EventStoreWorkloadOperations.DomainServiceQuery);
        }
        else
        {
            // The receiver denies the unasserted call; a broader token never leaves EventStore.
            processAssertions.ShouldBeEmpty();
            queryAssertions.ShouldBeEmpty();
        }
    }

    /// <summary>
    /// A host may replace <see cref="TimeProvider"/> for business time. Workload-assertion security uses its own wall
    /// clock, so a host clock frozen far in the past changes neither the issued assertion's times and lifetime nor the
    /// receiver's acceptance of it.
    /// </summary>
    [Fact]
    public async Task HostTimeProviderFrozenInThePast_DoesNotChangeIssuedLifetimesOrReceiverAcceptance()
    {
        var frozen = new FakeTimeProvider(new DateTimeOffset(2001, 1, 1, 0, 0, 0, TimeSpan.Zero));
        Dictionary<string, string?> settings = SymmetricContract();
        var capture = new CapturingHandler();
        IServiceCollection services = CreateHostServices(settings);
        _ = services.AddSingleton<TimeProvider>(frozen);
        _ = services.AddEventStoreServer(new ConfigurationBuilder().AddInMemoryCollection(settings).Build());
        _ = services.ConfigureHttpClientDefaults(builder => builder.ConfigurePrimaryHttpMessageHandler(() => capture));
        await using ServiceProvider eventStore = services.BuildServiceProvider();
        DateTimeOffset before = DateTimeOffset.UtcNow;

        using HttpResponseMessage response = await eventStore.GetRequiredService<IHttpClientFactory>().CreateClient().PostAsync(
            "http://127.0.0.1:3501/v1.0/invoke/sample/method/process",
            new StringContent("{}"),
            TestContext.Current.CancellationToken);

        var token = new Microsoft.IdentityModel.JsonWebTokens.JsonWebToken(capture.Assertions.ShouldHaveSingleItem());
        eventStore.GetRequiredService<TimeProvider>().ShouldBeSameAs(frozen);
        token.IssuedAt.ShouldBeGreaterThanOrEqualTo(before.UtcDateTime.AddSeconds(-1));
        token.IssuedAt.ShouldBeLessThanOrEqualTo(DateTime.UtcNow.AddSeconds(1));
        (token.ValidTo - token.IssuedAt).ShouldBe(TimeSpan.FromSeconds(WorkloadAssertionIssuerOptions.DefaultLifetimeSeconds));

        var receiverSettings = new Dictionary<string, string?>(settings, StringComparer.Ordinal)
        {
            ["Authentication:Workload:Audience"] = "sample",
            ["Authentication:Workload:AllowedCallers:0"] = "eventstore",
        };
        IServiceCollection receiverServices = CreateHostServices(receiverSettings);
        _ = receiverServices.AddSingleton<TimeProvider>(frozen);
        _ = receiverServices.AddAuthentication().AddEventStoreWorkloadScheme(
            EventStoreWorkloadAuthenticationDefaults.WorkloadScheme,
            "Authentication:Workload");
        await using ServiceProvider receiver = receiverServices.BuildServiceProvider();
        WorkloadAssertionEvaluation accepted = await receiver.GetRequiredService<WorkloadAssertionValidator>().ValidateAsync(
            EventStoreWorkloadAuthenticationDefaults.WorkloadScheme,
            token.EncodedToken,
            EventStoreWorkloadOperations.DomainServiceProcess,
            allowedCallersOverride: null,
            TestContext.Current.CancellationToken);
        accepted.Succeeded.ShouldBeTrue(accepted.ReasonCode);
    }

    private static ServiceProvider IssuerProvider(IWorkloadAssertionIssuer issuer)
        => new ServiceCollection().AddSingleton(issuer).BuildServiceProvider();

    private static Dictionary<string, string?> SymmetricContract()
        => new(StringComparer.Ordinal)
        {
            ["Authentication:JwtBearer:Issuer"] = "hexalith-dev",
            ["Authentication:JwtBearer:Audience"] = "hexalith-eventstore",
            ["Authentication:JwtBearer:SigningKey"] = AuthenticationTestEnvironment.SigningKey,
            ["Authentication:JwtBearer:AllowedAlgorithms:0"] = "HS256",
            ["Authentication:JwtBearer:RequireHttpsMetadata"] = "false",
        };

    private static IServiceCollection CreateHostServices(Dictionary<string, string?> settings, string environmentName = "Development")
    {
        var services = new ServiceCollection();
        // Preserve this suite's original authentication assertions under explicit catalog-only isolation.
        services.AddSingleton<Microsoft.Extensions.Http.IHttpMessageHandlerBuilderFilter, WorkloadProtocolCatalogIsolation>();
        _ = services.AddLogging();
        _ = services.AddSingleton<IConfiguration>(new ConfigurationBuilder().AddInMemoryCollection(settings).Build());
        IHostEnvironment environment = Substitute.For<IHostEnvironment>();
        environment.EnvironmentName.Returns(environmentName);
        environment.ApplicationName.Returns("Hexalith.EventStore");
        _ = services.AddSingleton(environment);
        _ = services.AddSingleton(Substitute.For<DaprClient>());
        return services;
    }

    private static ServiceProvider CreateReceiver(Dictionary<string, string?> settings, string audience)
    {
        var receiverSettings = new Dictionary<string, string?>(settings, StringComparer.Ordinal)
        {
            ["Authentication:Workload:Audience"] = audience,
            ["Authentication:Workload:AllowedCallers:0"] = "eventstore",
        };
        IServiceCollection services = CreateHostServices(receiverSettings);
        _ = services.AddAuthentication().AddEventStoreWorkloadScheme(
            EventStoreWorkloadAuthenticationDefaults.WorkloadScheme,
            "Authentication:Workload");
        return services.BuildServiceProvider();
    }

    private sealed class CapturingHandler : HttpMessageHandler
    {
        public string? Authorization { get; private set; }

        public IReadOnlyList<string> Assertions { get; private set; } = [];

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Authorization = request.Headers.TryGetValues("Authorization", out IEnumerable<string>? authorization)
                ? authorization.Single()
                : null;
            Assertions = request.Headers.TryGetValues(EventStoreWorkloadAuthenticationDefaults.AssertionHeaderName, out IEnumerable<string>? values)
                ? [.. values]
                : [];
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK));
        }
    }
}
