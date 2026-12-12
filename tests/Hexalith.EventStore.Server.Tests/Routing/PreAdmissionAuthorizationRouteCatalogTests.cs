using System.Net;

using Hexalith.EventStore.Contracts.Commands;
using Hexalith.EventStore.ServiceDefaults.Routing;
using Hexalith.EventStore.Testing.Http;

using Microsoft.Extensions.Options;

using Shouldly;

namespace Hexalith.EventStore.Server.Tests.Routing;

public sealed class PreAdmissionAuthorizationRouteCatalogTests
{
    [Fact]
    public async Task RouteCatalogInvocationHandler_PermitsProcessAuthorizeWhenProcessRouteIsCommitted()
    {
        var fixture = new RouteCatalogTestFixture();
        await fixture.ActivateAsync(fixture.Candidate());
        string processAppId = fixture.Envelope.Routes.First(static route => route.Method == "process").AppId;

        using var ordinaryTransport = new MockHttpMessageHandler(_ => throw new InvalidOperationException("Ordinary transport must not be used."));
        using var invocationTransport = new MockHttpMessageHandler(request =>
        {
            request.Headers.Contains(RouteCatalogInvocationHandler.RootHeader).ShouldBeTrue();
            request.Headers.Contains(RouteCatalogInvocationHandler.EpochHeader).ShouldBeTrue();
            var response = new HttpResponseMessage(HttpStatusCode.NoContent);
            response.Headers.TryAddWithoutValidation(
                CommandPreAdmissionAuthorizationContract.DecisionHeaderName,
                CommandPreAdmissionAuthorizationContract.AllowedDecisionValue);
            return response;
        });
        IOptions<RouteCatalogHostOptions> options = Options.Create(new RouteCatalogHostOptions
        {
            InvocationTransportFactory = _ => invocationTransport,
        });
        using var handler = new RouteCatalogInvocationHandler(fixture.Authorities[0], ordinaryTransport, options);
        using var client = new HttpClient(handler);

        using var request = new HttpRequestMessage(
            HttpMethod.Post,
            $"http://127.0.0.1:3500/v1.0/invoke/{processAppId}/method/process/authorize");
        using HttpResponseMessage response = await client.SendAsync(request, TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        invocationTransport.CallCount.ShouldBe(1);
    }

    [Fact]
    public async Task RouteCatalogInvocationHandler_RefusesProcessAuthorizeForUncommittedApp()
    {
        var fixture = new RouteCatalogTestFixture();
        await fixture.ActivateAsync(fixture.Candidate());
        using var ordinaryTransport = new MockHttpMessageHandler(_ => throw new InvalidOperationException("Must not invoke."));
        using var invocationTransport = new MockHttpMessageHandler(_ => throw new InvalidOperationException("Must not invoke."));
        IOptions<RouteCatalogHostOptions> options = Options.Create(new RouteCatalogHostOptions
        {
            InvocationTransportFactory = _ => invocationTransport,
        });
        using var handler = new RouteCatalogInvocationHandler(fixture.Authorities[0], ordinaryTransport, options);
        using var client = new HttpClient(handler);

        using var request = new HttpRequestMessage(
            HttpMethod.Post,
            "http://127.0.0.1:3500/v1.0/invoke/uncommitted-app/method/process/authorize");

        await Should.ThrowAsync<RouteCatalogUnavailableException>(
            () => client.SendAsync(request, TestContext.Current.CancellationToken));
        invocationTransport.CallCount.ShouldBe(0);
    }
}
