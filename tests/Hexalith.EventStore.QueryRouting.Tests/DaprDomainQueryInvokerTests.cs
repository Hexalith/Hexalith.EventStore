using System.Text.Json;

using Dapr.Client;

using Hexalith.EventStore.Contracts.Queries;
using Hexalith.EventStore.Queries;
using Hexalith.EventStore.Server.DomainServices;
using Hexalith.EventStore.ServiceDefaults.Authentication;

using Microsoft.Extensions.Logging.Abstractions;

using NSubstitute;

using Shouldly;

namespace Hexalith.EventStore.QueryRouting.Tests;

public sealed class DaprDomainQueryInvokerTests {
    /// <summary>
    /// FR28: the caller's human bearer never reaches a domain service. The platform outbound handler supplies
    /// EventStore's own workload assertion instead.
    /// </summary>
    [Fact]
    public async Task InvokeAsync_DoesNotForwardInboundBearerCredential() {
        using DaprClient daprClient = new DaprClientBuilder().Build();
        IDomainServiceResolver resolver = Substitute.For<IDomainServiceResolver>();
        _ = resolver
            .ResolveAsync("tenant-a", "projects", Arg.Any<string?>(), Arg.Any<CancellationToken>())
            .Returns(new DomainServiceRegistration("projects-app", "process", "tenant-a", "projects", null));
        var capture = new QueryRequestCaptureHandler();
        using var httpClient = new HttpClient(capture);
        IHttpClientFactory httpClientFactory = Substitute.For<IHttpClientFactory>();
        _ = httpClientFactory.CreateClient(Arg.Any<string>()).Returns(httpClient);
        var invoker = new DaprDomainQueryInvoker(
            daprClient,
            httpClientFactory,
            resolver,
            NullLogger<DaprDomainQueryInvoker>.Instance);

        _ = await invoker.InvokeAsync(Query(), TestContext.Current.CancellationToken);

        capture.Authorization.ShouldBeNull();
        capture.RequestUri!.AbsolutePath.ShouldEndWith("/invoke/projects-app/method/query");
        capture.QueryActorBindings.ShouldBeNull();
        capture.QueryCallerAuthorityBindings.ShouldBeNull();
    }

    /// <summary>
    /// Story 5.5 (QF-1): legacy queries carrying <see cref="QueryEnvelope.IsGlobalAdmin"/> attach
    /// <see cref="QueryActorAuthorityBinding.RequestBindings"/>, while queries with
    /// <see cref="QueryEnvelope.CallerAuthority"/> continue to attach <see cref="QueryCallerAuthorityBinding.RequestBindings"/>.
    /// </summary>
    /// <param name="hasCallerAuthority">Whether the query carries an explicit <see cref="QueryCallerAuthority"/>.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task InvokeAsync_AdminHintQuery_AttachesAppropriateActorOrCallerAuthorityBindings(bool hasCallerAuthority) {
        using DaprClient daprClient = new DaprClientBuilder().Build();
        IDomainServiceResolver resolver = Substitute.For<IDomainServiceResolver>();
        _ = resolver
            .ResolveAsync("tenant-a", "projects", Arg.Any<string?>(), Arg.Any<CancellationToken>())
            .Returns(new DomainServiceRegistration("projects-app", "process", "tenant-a", "projects", null));
        var capture = new QueryRequestCaptureHandler();
        using var httpClient = new HttpClient(capture);
        IHttpClientFactory httpClientFactory = Substitute.For<IHttpClientFactory>();
        _ = httpClientFactory.CreateClient(Arg.Any<string>()).Returns(httpClient);
        var invoker = new DaprDomainQueryInvoker(
            daprClient,
            httpClientFactory,
            resolver,
            NullLogger<DaprDomainQueryInvoker>.Instance);
        QueryEnvelope query = Query() with
        {
            IsGlobalAdmin = true,
            OriginalActorId = hasCallerAuthority ? "actor-1" : null,
            CallerAuthority = hasCallerAuthority ? new QueryCallerAuthority("authenticated-caller", ["Reader"], []) : null,
        };

        _ = await invoker.InvokeAsync(query, TestContext.Current.CancellationToken);

        if (hasCallerAuthority) {
            capture.QueryCallerAuthorityBindings.ShouldNotBeNull();
            capture.QueryCallerAuthorityBindings[QueryCallerAuthorityBinding.DigestClaim].ShouldNotBeNullOrWhiteSpace();
            capture.QueryActorBindings.ShouldBeNull();
        }
        else {
            capture.QueryActorBindings.ShouldNotBeNull();
            capture.QueryActorBindings[EventStoreWorkloadAuthenticationDefaults.TenantBindingClaimType].ShouldBe("tenant-a");
            capture.QueryActorBindings[EventStoreWorkloadAuthenticationDefaults.DomainBindingClaimType].ShouldBe("projects");
            capture.QueryActorBindings[EventStoreWorkloadAuthenticationDefaults.ActorBindingClaimType].ShouldBe("actor-1");
            capture.QueryCallerAuthorityBindings.ShouldBeNull();
        }
    }

    [Fact]
    public async Task DeclaredTenantQueriesUseActualQueryOverrideForEveryWireDiscriminator()
    {
        using DaprClient daprClient = new DaprClientBuilder().Build();
        foreach (var route in Hexalith.Tenants.Contracts.Routing.TenantCatalogDeclarations.Queries)
        {
            IDomainServiceResolver resolver = Substitute.For<IDomainServiceResolver>();
            resolver.ResolveAsync("system", route.Domain, Arg.Any<string>(), Arg.Any<CancellationToken>())
                .Returns(new DomainServiceRegistration("tenants", "different-command-method", "system", route.Domain, "v1"));
            var capture = new QueryRequestCaptureHandler();
            using var http = new HttpClient(capture);
            IHttpClientFactory factory = Substitute.For<IHttpClientFactory>();
            factory.CreateClient(Arg.Any<string>()).Returns(http);
            var invoker = new DaprDomainQueryInvoker(daprClient, factory, resolver, NullLogger<DaprDomainQueryInvoker>.Instance);
            await invoker.InvokeAsync(new QueryEnvelope("system", route.Domain, "target", route.MessageType!, "{}"u8.ToArray(), "correlation", "user"), TestContext.Current.CancellationToken);
            capture.RequestUri!.AbsolutePath.ShouldEndWith("/invoke/tenants/method/query");
        }
    }

    private static QueryEnvelope Query()
        => new(
            "tenant-a",
            "projects",
            "project-1",
            "projects.context.get.v1",
            JsonSerializer.SerializeToUtf8Bytes(new { projectId = "project-1" }),
            "correlation-1",
            "actor-1");
}
