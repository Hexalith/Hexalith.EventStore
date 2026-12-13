using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;

using Dapr.Client;

using Hexalith.EventStore.Contracts.Commands;
using Hexalith.EventStore.Contracts.Results;
using Hexalith.EventStore.Contracts.Routing;
using Hexalith.EventStore.Server.DomainServices;
using Hexalith.EventStore.Server.Tests.Routing;
using Hexalith.EventStore.ServiceDefaults.Routing;
using Hexalith.EventStore.Testing.Http;

using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

using NSubstitute;

using Shouldly;

namespace Hexalith.EventStore.Server.Tests.DomainServices;

public partial class DaprDomainServiceInvokerTests
{
    private const string SafeDenialHeader = CommandPreAdmissionAuthorizationContract.DenialHeaderName;

    /// <summary>Verifies that any domain declaring the safe-denial capability surfaces only safe metadata without reading the body.</summary>
    /// <param name="domain">The command domain declaring the capability.</param>
    /// <param name="status">The admitted HTTP status.</param>
    /// <param name="safeCode">The expected safe result code.</param>
    [Theory]
    [InlineData("orders", HttpStatusCode.Unauthorized, "domain_service_safe_denial_401")]
    [InlineData("orders", HttpStatusCode.Forbidden, "domain_service_safe_denial_403")]
    [InlineData("orders", HttpStatusCode.NotFound, "domain_service_safe_denial_404")]
    [InlineData("orders", HttpStatusCode.ServiceUnavailable, "domain_service_safe_denial_503")]
    [InlineData("documents", HttpStatusCode.Unauthorized, "domain_service_safe_denial_401")]
    [InlineData("documents", HttpStatusCode.Forbidden, "domain_service_safe_denial_403")]
    [InlineData("documents", HttpStatusCode.NotFound, "domain_service_safe_denial_404")]
    [InlineData("documents", HttpStatusCode.ServiceUnavailable, "domain_service_safe_denial_503")]
    [InlineData("folders", HttpStatusCode.Unauthorized, "domain_service_safe_denial_401")]
    [InlineData("folders", HttpStatusCode.Forbidden, "domain_service_safe_denial_403")]
    [InlineData("folders", HttpStatusCode.NotFound, "domain_service_safe_denial_404")]
    [InlineData("folders", HttpStatusCode.ServiceUnavailable, "domain_service_safe_denial_503")]
    public async Task InvokeAsync_DeclaredSafeDenialCapabilityReturnsOnlySafeMetadata(
        string domain,
        HttpStatusCode status,
        string safeCode)
    {
        Exception failure = await ObserveFailedInvocationAsync(
            domain,
            status,
            [CommandPreAdmissionAuthorizationContract.DenialHeaderValue],
            supportsSafeDenial: true,
            metadataOnly: true);
        DomainServiceSafeDenialException denial = failure.ShouldBeOfType<DomainServiceSafeDenialException>();
        denial.StatusCode.ShouldBe((int)status);
        denial.SafeResultCode.ShouldBe(safeCode);
        denial.Message.ShouldBe("The domain service denied authorization.");
        denial.InnerException.ShouldBeNull();
    }

    /// <summary>Verifies that domains without the declared safe-denial capability (including folders) fail closed as ordinary HTTP failures.</summary>
    /// <param name="domain">The command domain without the declared capability.</param>
    /// <param name="status">The downstream HTTP status.</param>
    [Theory]
    [InlineData("folders", HttpStatusCode.Unauthorized)]
    [InlineData("folders", HttpStatusCode.Forbidden)]
    [InlineData("folders", HttpStatusCode.NotFound)]
    [InlineData("folders", HttpStatusCode.ServiceUnavailable)]
    [InlineData("orders", HttpStatusCode.Forbidden)]
    [InlineData("projects", HttpStatusCode.Forbidden)]
    [InlineData("folders-extra", HttpStatusCode.Forbidden)]
    public async Task InvokeAsync_UndeclaredSafeDenialCapabilityFailsClosedAsOrdinaryHttpFailure(
        string domain,
        HttpStatusCode status)
    {
        Exception failure = await ObserveFailedInvocationAsync(
            domain,
            status,
            [CommandPreAdmissionAuthorizationContract.DenialHeaderValue],
            supportsSafeDenial: false);
        failure.ShouldBeOfType<DomainServiceException>()
            .InnerException.ShouldBeOfType<HttpRequestException>()
            .StatusCode.ShouldBe(status);
    }

    /// <summary>Verifies that non-denial statuses and invalid header values use ordinary HTTP failure handling even when the capability is declared.</summary>
    /// <param name="domain">The command domain.</param>
    /// <param name="status">The downstream response status.</param>
    /// <param name="marker">The first response marker, when present.</param>
    /// <param name="otherMarker">The second response marker, when present.</param>
    [Theory]
    [InlineData("orders", HttpStatusCode.BadRequest, "v1")]
    [InlineData("orders", HttpStatusCode.Conflict, "v1")]
    [InlineData("orders", HttpStatusCode.TooManyRequests, "v1")]
    [InlineData("orders", HttpStatusCode.InternalServerError, "v1")]
    [InlineData("orders", HttpStatusCode.BadGateway, "v1")]
    [InlineData("orders", HttpStatusCode.GatewayTimeout, "v1")]
    [InlineData("orders", HttpStatusCode.Forbidden, null)]
    [InlineData("orders", HttpStatusCode.ServiceUnavailable, null)]
    [InlineData("orders", HttpStatusCode.Forbidden, "")]
    [InlineData("orders", HttpStatusCode.Forbidden, "V1")]
    [InlineData("orders", HttpStatusCode.Forbidden, "v2")]
    [InlineData("orders", HttpStatusCode.Forbidden, "v1,v2")]
    [InlineData("orders", HttpStatusCode.Forbidden, "v1", "v1")]
    [InlineData("orders", HttpStatusCode.Forbidden, "v1", "v2")]
    [InlineData("orders", HttpStatusCode.Forbidden, "v2", "v1")]
    [InlineData("folders", HttpStatusCode.BadRequest, "v1")]
    [InlineData("folders", HttpStatusCode.InternalServerError, "v1")]
    [InlineData("folders", HttpStatusCode.Forbidden, null)]
    public async Task InvokeAsync_DenialNearMissIsAnOrdinaryHttpFailure(
        string domain,
        HttpStatusCode status,
        string? marker,
        string? otherMarker = null)
    {
        string[] values = marker is null ? [] : otherMarker is null ? [marker] : [marker, otherMarker];
        Exception failure = await ObserveFailedInvocationAsync(domain, status, values, supportsSafeDenial: true);
        failure.ShouldBeOfType<DomainServiceException>()
            .InnerException.ShouldBeOfType<HttpRequestException>()
            .StatusCode.ShouldBe(status);
    }

    /// <summary>Verifies that only response headers can carry a safe denial marker.</summary>
    [Fact]
    public async Task InvokeAsync_ContentHeaderCannotSupplyTheDenialMarker()
    {
        Exception failure = await ObserveFailedInvocationAsync(
            "orders",
            HttpStatusCode.Forbidden,
            [CommandPreAdmissionAuthorizationContract.DenialHeaderValue],
            supportsSafeDenial: true,
            contentHeader: true);
        failure.ShouldBeOfType<DomainServiceException>()
            .InnerException.ShouldBeOfType<HttpRequestException>()
            .StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    /// <summary>Verifies that the marker does not change successful wire results.</summary>
    [Theory]
    [InlineData("orders")]
    [InlineData("folders")]
    public async Task InvokeAsync_MarkedSuccessStillUsesItsNormalWireResult(string domain)
    {
        using DaprClient daprClient = new DaprClientBuilder().Build();
        var command = CreateTestEnvelope(domain: domain);
        using var handler = new MockHttpMessageHandler(_ =>
        {
            var response = new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(JsonSerializer.Serialize(new DomainServiceWireResult(false, []), JsonSerializerOptions.Web)),
            };
            response.Headers.TryAddWithoutValidation(SafeDenialHeader, CommandPreAdmissionAuthorizationContract.DenialHeaderValue).ShouldBeTrue();
            return response;
        });
        using var client = new HttpClient(handler);
        DaprDomainServiceInvoker invoker = CreateSafeDenialInvoker(command.Domain, command.TenantId, daprClient, client, supportsSafeDenial: true);

        DomainResult result = await invoker.InvokeAsync(command, null, TestContext.Current.CancellationToken);

        result.IsNoOp.ShouldBeTrue();
        handler.CallCount.ShouldBe(1);
    }

    /// <summary>Verifies that adding SupportsSafeDenial to DomainServiceRegistration preserves existing constructor, deconstruction, and JSON compatibility.</summary>
    [Fact]
    public void DomainServiceRegistration_SupportsSafeDenial_PreservesBinaryAndSourceCompatibility()
    {
        Type[] originalSignature = [typeof(string), typeof(string), typeof(string), typeof(string), typeof(string)];
        typeof(DomainServiceRegistration).GetConstructor(originalSignature).ShouldNotBeNull();
        typeof(DomainServiceRegistration)
            .GetMethod("Deconstruct", originalSignature.Select(static type => type.MakeByRefType()).ToArray())
            .ShouldNotBeNull();
        typeof(DomainServiceRegistration).GetConstructors().ShouldHaveSingleItem().GetParameters().Length.ShouldBe(5);

        var defaultRegistration = new DomainServiceRegistration("orders-app", "process", "tenant-a", "orders", "v1");
        defaultRegistration.SupportsSafeDenial.ShouldBeFalse();

        (string appId, string methodName, string tenantId, string domain, string? version) = defaultRegistration;
        appId.ShouldBe("orders-app");
        methodName.ShouldBe("process");
        tenantId.ShouldBe("tenant-a");
        domain.ShouldBe("orders");
        version.ShouldBe("v1");

        const string legacyJson = """{"AppId":"orders-app","MethodName":"process","TenantId":"tenant-a","Domain":"orders","Version":"v1"}""";
        DomainServiceRegistration deserializedLegacy = JsonSerializer.Deserialize<DomainServiceRegistration>(legacyJson).ShouldNotBeNull();
        deserializedLegacy.SupportsSafeDenial.ShouldBeFalse();
        deserializedLegacy.ShouldBe(defaultRegistration);

        DomainServiceRegistration optedIn = defaultRegistration with { SupportsSafeDenial = true };
        optedIn.SupportsSafeDenial.ShouldBeTrue();
        (optedIn with { TenantId = "tenant-b" }).SupportsSafeDenial.ShouldBeTrue();

        DomainServiceRegistration roundTripped = JsonSerializer.Deserialize<DomainServiceRegistration>(
            JsonSerializer.Serialize(optedIn)).ShouldNotBeNull();
        roundTripped.ShouldBe(optedIn);
        roundTripped.SupportsSafeDenial.ShouldBeTrue();
    }

    /// <summary>Verifies end-to-end resolution from configuration and config store into DaprDomainServiceInvoker.</summary>
    [Theory]
    [InlineData("orders", true)]
    [InlineData("documents", true)]
    [InlineData("invoices", true)]
    [InlineData("audit-config", true)]
    [InlineData("legacy-config", false)]
    [InlineData("folders", false)]
    public async Task InvokeAsync_RealResolverEndToEnd_FlowsDeclaredSafeDenialCapability(
        string domain,
        bool expectedSafeDenial)
    {
        IConfigurationRoot configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["EventStore:DomainServices:ConfigStoreName"] = "configstore",
                ["EventStore:DomainServices:Registrations:tenant-a|orders|v1:AppId"] = "orders-svc",
                ["EventStore:DomainServices:Registrations:tenant-a|orders|v1:MethodName"] = "process",
                ["EventStore:DomainServices:Registrations:tenant-a|orders|v1:TenantId"] = "tenant-a",
                ["EventStore:DomainServices:Registrations:tenant-a|orders|v1:Domain"] = "orders",
                ["EventStore:DomainServices:Registrations:tenant-a|orders|v1:Version"] = "v1",
                ["EventStore:DomainServices:Registrations:tenant-a|orders|v1:SupportsSafeDenial"] = "true",
                ["EventStore:DomainServices:Registrations:*|documents|v1:AppId"] = "documents-svc",
                ["EventStore:DomainServices:Registrations:*|documents|v1:MethodName"] = "process",
                ["EventStore:DomainServices:Registrations:*|documents|v1:TenantId"] = "*",
                ["EventStore:DomainServices:Registrations:*|documents|v1:Domain"] = "documents",
                ["EventStore:DomainServices:Registrations:*|documents|v1:Version"] = "v1",
                ["EventStore:DomainServices:Registrations:*|documents|v1:SupportsSafeDenial"] = "true",
                ["EventStore:DomainServices:Registrations:wildcard_invoices_v1:AppId"] = "invoices-svc",
                ["EventStore:DomainServices:Registrations:wildcard_invoices_v1:MethodName"] = "process",
                ["EventStore:DomainServices:Registrations:wildcard_invoices_v1:TenantId"] = "*",
                ["EventStore:DomainServices:Registrations:wildcard_invoices_v1:Domain"] = "invoices",
                ["EventStore:DomainServices:Registrations:wildcard_invoices_v1:Version"] = "v1",
                ["EventStore:DomainServices:Registrations:wildcard_invoices_v1:SupportsSafeDenial"] = "true",
            })
            .Build();
        var boundOptions = new DomainServiceOptions();
        configuration.GetSection("EventStore:DomainServices").Bind(boundOptions);

        DaprClient resolverDaprClient = Substitute.For<DaprClient>();
        var configItems = new Dictionary<string, ConfigurationItem>
        {
            ["tenant-a:audit-config:v1"] = new(
                JsonSerializer.Serialize(new DomainServiceRegistration("audit-svc", "process", "tenant-a", "audit-config", "v1")
                {
                    SupportsSafeDenial = true,
                }),
                "1",
                new Dictionary<string, string>()),
            ["tenant-a:legacy-config:v1"] = new(
                """{"AppId":"legacy-svc","MethodName":"process","TenantId":"tenant-a","Domain":"legacy-config","Version":"v1"}""",
                "1",
                new Dictionary<string, string>()),
        };
        _ = resolverDaprClient.GetConfiguration(
                "configstore",
                Arg.Any<IReadOnlyList<string>>(),
                Arg.Any<IReadOnlyDictionary<string, string>>(),
                Arg.Any<CancellationToken>())
            .Returns(callInfo =>
            {
                string requestedKey = callInfo.ArgAt<IReadOnlyList<string>>(1)[0];
                var matched = new Dictionary<string, ConfigurationItem>();
                if (configItems.TryGetValue(requestedKey, out ConfigurationItem? item))
                {
                    matched[requestedKey] = item;
                }

                return new GetConfigurationResponse(matched);
            });

        var realResolver = new DomainServiceResolver(
            resolverDaprClient,
            Options.Create(boundOptions),
            NullLogger<DomainServiceResolver>.Instance);

        using DaprClient invokerDaprClient = new DaprClientBuilder().Build();
        using var unreadableBody = new UnreadableDenialResponseContent();
        using var handler = new MockHttpMessageHandler(_ =>
        {
            var response = new HttpResponseMessage(HttpStatusCode.Forbidden)
            {
                Content = unreadableBody,
            };
            response.Headers.TryAddWithoutValidation(SafeDenialHeader, CommandPreAdmissionAuthorizationContract.DenialHeaderValue).ShouldBeTrue();
            return response;
        });
        using var client = new HttpClient(handler);
        IHttpClientFactory factory = Substitute.For<IHttpClientFactory>();
        _ = factory.CreateClient(DaprDomainServiceInvoker.HttpClientName).Returns(client);

        var invoker = new DaprDomainServiceInvoker(
            invokerDaprClient,
            factory,
            realResolver,
            Options.Create(boundOptions),
            TimeProvider.System,
            _logger);
        CommandEnvelope command = CreateTestEnvelope(tenantId: "tenant-a", domain: domain);

        Exception? failure = await Record.ExceptionAsync(() => invoker.InvokeAsync(command, null, TestContext.Current.CancellationToken));

        handler.CallCount.ShouldBe(1);
        unreadableBody.ReadAttempts.ShouldBe(0);
        if (expectedSafeDenial)
        {
            DomainServiceSafeDenialException denial = failure.ShouldBeOfType<DomainServiceSafeDenialException>();
            denial.StatusCode.ShouldBe(403);
            denial.SafeResultCode.ShouldBe("domain_service_safe_denial_403");
        }
        else
        {
            failure.ShouldBeOfType<DomainServiceException>()
                .InnerException.ShouldBeOfType<HttpRequestException>()
                .StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        }
    }

    /// <summary>Verifies that catalog-enforced DaprDomainServiceInvoker recognizes safe denials strictly from the committed route declaration.</summary>
    /// <param name="declareSafeDenial">Whether the committed command route declares SupportsSafeDenial.</param>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task InvokeAsync_CatalogAuthority_RecognizesSafeDenialOnlyWhenCommittedRouteDeclaresCapability(bool declareSafeDenial)
    {
        var fixture = new RouteCatalogTestFixture();
        RouteContractDeclaration original = fixture.Envelope.Declarations.Single(static d => d.RouteId == "counter-increment-counter");
        RouteContractDeclaration updated = declareSafeDenial
            ? original with { Execution = original.Execution! with { SupportsSafeDenial = true } }
            : original;
        RouteCatalogEnvelope envelope = RouteCatalogCodec.Seal(fixture.Envelope with
        {
            Declarations = fixture.Envelope.Declarations.Select(d => d.RouteId == updated.RouteId ? updated : d).ToArray(),
            Routes = fixture.Envelope.Routes.Select(r => r.RouteId == updated.RouteId
                ? r with { DeclarationDigest = RouteCatalogCodec.ComputeDeclarationDigest(updated) }
                : r).ToArray(),
        });
        var snapshot = new CommittedRouteCatalogSnapshot(
            RouteCatalogCodec.Encode(envelope),
            RouteCatalogCodec.ComputeRootDigest(envelope),
            epoch: 9);

        IRouteCatalogAuthority authority = Substitute.For<IRouteCatalogAuthority>();
        _ = authority.AcquireAsync(Arg.Any<CancellationToken>())
            .Returns(_ => new RouteCatalogDispatchLease(snapshot, static () => Task.CompletedTask));

        using DaprClient daprClient = new DaprClientBuilder().Build();
        using var unreadableBody = new UnreadableDenialResponseContent();
        using var handler = new MockHttpMessageHandler(_ =>
        {
            var response = new HttpResponseMessage(HttpStatusCode.Forbidden)
            {
                Content = unreadableBody,
            };
            response.Headers.TryAddWithoutValidation(SafeDenialHeader, CommandPreAdmissionAuthorizationContract.DenialHeaderValue).ShouldBeTrue();
            return response;
        });
        using var client = new HttpClient(handler);
        IHttpClientFactory factory = Substitute.For<IHttpClientFactory>();
        _ = factory.CreateClient(DaprDomainServiceInvoker.HttpClientName).Returns(client);
        IDomainServiceResolver unusedResolver = Substitute.For<IDomainServiceResolver>();

        var invoker = new DaprDomainServiceInvoker(
            authority,
            daprClient,
            factory,
            unusedResolver,
            Options.Create(new DomainServiceOptions()),
            TimeProvider.System,
            _logger);
        CommandEnvelope command = CreateTestEnvelope(tenantId: "tenant-a", domain: "counter") with
        {
            CommandType = "increment-counter",
        };

        Exception? failure = await Record.ExceptionAsync(() => invoker.InvokeAsync(command, null, TestContext.Current.CancellationToken));

        handler.CallCount.ShouldBe(1);
        unreadableBody.ReadAttempts.ShouldBe(0);
        unusedResolver.ReceivedCalls().ShouldBeEmpty();
        if (declareSafeDenial)
        {
            DomainServiceSafeDenialException denial = failure.ShouldBeOfType<DomainServiceSafeDenialException>();
            denial.StatusCode.ShouldBe(403);
            denial.SafeResultCode.ShouldBe("domain_service_safe_denial_403");
        }
        else
        {
            failure.ShouldBeOfType<DomainServiceException>()
                .InnerException.ShouldBeOfType<HttpRequestException>()
                .StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        }
    }

    /// <summary>Verifies that catalog-enforced DomainServiceResolver propagates SupportsSafeDenial only when all matched command declarations opt in.</summary>
    /// <param name="mode">The declaration opt-in mode: none, partial, or all.</param>
    /// <param name="expectedSupportsSafeDenial">The expected domain-level SupportsSafeDenial value.</param>
    [Theory]
    [InlineData("none", false)]
    [InlineData("partial", false)]
    [InlineData("all", true)]
    public async Task DomainServiceResolver_CatalogAuthority_PropagatesSafeDenialCapabilityFailClosed(
        string mode,
        bool expectedSupportsSafeDenial)
    {
        var fixture = new RouteCatalogTestFixture();
        RouteContractDeclaration[] counterCommands = fixture.Envelope.Declarations
            .Where(static d => d.Kind == "command" && d.Domain == "counter")
            .ToArray();
        counterCommands.Length.ShouldBeGreaterThan(1);

        HashSet<string> optedInRouteIds = mode switch
        {
            "all" => counterCommands.Select(static d => d.RouteId).ToHashSet(StringComparer.Ordinal),
            "partial" => [counterCommands[0].RouteId],
            _ => [],
        };

        RouteContractDeclaration[] declarations = fixture.Envelope.Declarations
            .Select(d => optedInRouteIds.Contains(d.RouteId)
                ? d with { Execution = d.Execution! with { SupportsSafeDenial = true } }
                : d)
            .ToArray();
        Dictionary<string, RouteContractDeclaration> declarationMap = declarations.ToDictionary(static d => d.RouteId, StringComparer.Ordinal);
        RouteCatalogEnvelope envelope = RouteCatalogCodec.Seal(fixture.Envelope with
        {
            Declarations = declarations,
            Routes = fixture.Envelope.Routes
                .Select(r => r with { DeclarationDigest = RouteCatalogCodec.ComputeDeclarationDigest(declarationMap[r.RouteId]) })
                .ToArray(),
        });
        var snapshot = new CommittedRouteCatalogSnapshot(
            RouteCatalogCodec.Encode(envelope),
            RouteCatalogCodec.ComputeRootDigest(envelope),
            epoch: 11);

        IRouteCatalogAuthority authority = Substitute.For<IRouteCatalogAuthority>();
        _ = authority.AcquireAsync(Arg.Any<CancellationToken>())
            .Returns(_ => new RouteCatalogDispatchLease(snapshot, static () => Task.CompletedTask));

        var resolver = new DomainServiceResolver(
            authority,
            Substitute.For<DaprClient>(),
            Options.Create(new DomainServiceOptions()),
            NullLogger<DomainServiceResolver>.Instance);

        DomainServiceRegistration? registration = await resolver.ResolveAsync("tenant-a", "counter", "v1", TestContext.Current.CancellationToken);

        registration.ShouldNotBeNull();
        registration.AppId.ShouldBe("sample");
        registration.Domain.ShouldBe("counter");
        registration.SupportsSafeDenial.ShouldBe(expectedSupportsSafeDenial);
    }

    private async Task<Exception> ObserveFailedInvocationAsync(
        string domain,
        HttpStatusCode status,
        string[] markers,
        bool supportsSafeDenial,
        bool contentHeader = false,
        bool metadataOnly = false)
    {
        using DaprClient daprClient = new DaprClientBuilder().Build();
        var command = CreateTestEnvelope(domain: domain);
        using Stream protectedBody = Substitute.For<Stream>();
        using var unreadableBody = metadataOnly ? new UnreadableDenialResponseContent() : null;
        protectedBody.CanRead.Returns(true);
        using var handler = new MockHttpMessageHandler(request =>
        {
            request.Method.ShouldBe(HttpMethod.Post);
            var response = new HttpResponseMessage(status)
            {
                Content = unreadableBody is not null ? unreadableBody : new StreamContent(protectedBody),
                ReasonPhrase = "Untrusted downstream diagnostic",
            };
            if (markers.Length > 0)
            {
                HttpHeaders headers = contentHeader ? response.Content.Headers : response.Headers;
                headers.TryAddWithoutValidation(SafeDenialHeader, markers).ShouldBeTrue();
            }

            return response;
        });
        using var client = new HttpClient(handler);
        DaprDomainServiceInvoker invoker = CreateSafeDenialInvoker(domain, command.TenantId, daprClient, client, supportsSafeDenial);

        Exception? failure = await Record.ExceptionAsync(() => invoker.InvokeAsync(command, null, TestContext.Current.CancellationToken));

        handler.CallCount.ShouldBe(1);
        protectedBody.ReceivedCalls().Select(call => call.GetMethodInfo().Name).ShouldNotContain(
            name => name.StartsWith("Read", StringComparison.Ordinal) || name.StartsWith("CopyTo", StringComparison.Ordinal));
        if (unreadableBody is not null)
        {
            unreadableBody.ReadAttempts.ShouldBe(0);
        }

        return failure.ShouldNotBeNull();
    }

    private DaprDomainServiceInvoker CreateSafeDenialInvoker(
        string domain,
        string tenant,
        DaprClient daprClient,
        HttpClient client,
        bool supportsSafeDenial)
    {
        _ = _resolver.ResolveAsync(tenant, domain, Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(new DomainServiceRegistration(domain, "process", tenant, domain, null)
            {
                SupportsSafeDenial = supportsSafeDenial,
            });
        IHttpClientFactory factory = Substitute.For<IHttpClientFactory>();
        _ = factory.CreateClient(DaprDomainServiceInvoker.HttpClientName).Returns(client);
        return new DaprDomainServiceInvoker(daprClient, factory, _resolver, _options, TimeProvider.System, _logger);
    }
}
