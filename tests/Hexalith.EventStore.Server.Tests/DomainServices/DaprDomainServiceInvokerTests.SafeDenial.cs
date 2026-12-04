using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;

using Dapr.Client;

using Hexalith.EventStore.Contracts.Results;
using Hexalith.EventStore.Server.DomainServices;
using Hexalith.EventStore.Testing.Http;

using NSubstitute;

using Shouldly;

namespace Hexalith.EventStore.Server.Tests.DomainServices;

public partial class DaprDomainServiceInvokerTests
{
    private const string SafeDenialHeader = "X-Hexalith-Authorization-Denial";

    /// <summary>Verifies that exact owner denials surface only safe metadata without reading the body.</summary>
    /// <param name="status">The admitted HTTP status.</param>
    /// <param name="safeCode">The expected safe result code.</param>
    [Theory]
    [InlineData(HttpStatusCode.Unauthorized, "domain_service_safe_denial_401")]
    [InlineData(HttpStatusCode.Forbidden, "domain_service_safe_denial_403")]
    [InlineData(HttpStatusCode.NotFound, "domain_service_safe_denial_404")]
    [InlineData(HttpStatusCode.ServiceUnavailable, "domain_service_safe_denial_503")]
    public async Task InvokeAsync_ExactFoldersDenialReturnsOnlySafeMetadata(HttpStatusCode status, string safeCode)
    {
        Exception failure = await ObserveFailedInvocationAsync("folders", status, ["v1"], metadataOnly: true);
        DomainServiceSafeDenialException denial = failure.ShouldBeOfType<DomainServiceSafeDenialException>();
        denial.StatusCode.ShouldBe((int)status);
        denial.SafeResultCode.ShouldBe(safeCode);
        denial.Message.ShouldBe("The domain service denied authorization.");
        denial.InnerException.ShouldBeNull();
    }

    /// <summary>Verifies that invalid owners, statuses, and header values use ordinary HTTP failure handling.</summary>
    /// <param name="domain">The command domain.</param>
    /// <param name="status">The downstream response status.</param>
    /// <param name="marker">The first response marker, when present.</param>
    /// <param name="otherMarker">The second response marker, when present.</param>
    [Theory]
    [InlineData("projects", HttpStatusCode.Forbidden, "v1")]
    [InlineData("folders-extra", HttpStatusCode.Forbidden, "v1")]
    [InlineData("folders", HttpStatusCode.BadRequest, "v1")]
    [InlineData("folders", HttpStatusCode.Conflict, "v1")]
    [InlineData("folders", HttpStatusCode.TooManyRequests, "v1")]
    [InlineData("folders", HttpStatusCode.InternalServerError, "v1")]
    [InlineData("folders", HttpStatusCode.BadGateway, "v1")]
    [InlineData("folders", HttpStatusCode.GatewayTimeout, "v1")]
    [InlineData("folders", HttpStatusCode.Forbidden, null)]
    [InlineData("folders", HttpStatusCode.ServiceUnavailable, null)]
    [InlineData("folders", HttpStatusCode.Forbidden, "")]
    [InlineData("folders", HttpStatusCode.Forbidden, "V1")]
    [InlineData("folders", HttpStatusCode.Forbidden, "v2")]
    [InlineData("folders", HttpStatusCode.Forbidden, "v1,v2")]
    [InlineData("folders", HttpStatusCode.Forbidden, "v1", "v1")]
    [InlineData("folders", HttpStatusCode.Forbidden, "v1", "v2")]
    [InlineData("folders", HttpStatusCode.Forbidden, "v2", "v1")]
    public async Task InvokeAsync_DenialNearMissIsAnOrdinaryHttpFailure(
        string domain, HttpStatusCode status, string? marker, string? otherMarker = null)
        {
        string[] values = marker is null ? [] : otherMarker is null ? [marker] : [marker, otherMarker];
        Exception failure = await ObserveFailedInvocationAsync(domain, status, values);
        failure.ShouldBeOfType<DomainServiceException>().InnerException.ShouldBeOfType<HttpRequestException>().StatusCode.ShouldBe(status);
    }

    /// <summary>Verifies that only response headers can carry a safe denial marker.</summary>
    [Fact]
    public async Task InvokeAsync_ContentHeaderCannotSupplyTheDenialMarker()
    {
        Exception failure = await ObserveFailedInvocationAsync("folders", HttpStatusCode.Forbidden, ["v1"], contentHeader: true);
        failure.ShouldBeOfType<DomainServiceException>().InnerException.ShouldBeOfType<HttpRequestException>()
            .StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    /// <summary>Verifies that the marker does not change successful wire results.</summary>
    [Fact]
    public async Task InvokeAsync_MarkedSuccessStillUsesItsNormalWireResult()
    {
        using DaprClient daprClient = new DaprClientBuilder().Build();
        var command = CreateTestEnvelope(domain: "folders");
        using var handler = new MockHttpMessageHandler(_ =>
        {
            var response = new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(JsonSerializer.Serialize(new DomainServiceWireResult(false, []), JsonSerializerOptions.Web)),
            };
            response.Headers.TryAddWithoutValidation(SafeDenialHeader, "v1").ShouldBeTrue();
            return response;
        });
        using var client = new HttpClient(handler);
        DaprDomainServiceInvoker invoker = CreateSafeDenialInvoker(command.Domain, command.TenantId, daprClient, client);

        var result = await invoker.InvokeAsync(command, null, TestContext.Current.CancellationToken);

        result.IsNoOp.ShouldBeTrue();
        handler.CallCount.ShouldBe(1);
    }

    private async Task<Exception> ObserveFailedInvocationAsync(
        string domain, HttpStatusCode status, string[] markers, bool contentHeader = false, bool metadataOnly = false)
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
        DaprDomainServiceInvoker invoker = CreateSafeDenialInvoker(domain, command.TenantId, daprClient, client);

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

    private DaprDomainServiceInvoker CreateSafeDenialInvoker(string domain, string tenant, DaprClient daprClient, HttpClient client)
    {
        _ = _resolver.ResolveAsync(tenant, domain, Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(new DomainServiceRegistration("folders", "process", tenant, domain, null));
        IHttpClientFactory factory = Substitute.For<IHttpClientFactory>();
        _ = factory.CreateClient(DaprDomainServiceInvoker.HttpClientName).Returns(client);
        return new DaprDomainServiceInvoker(daprClient, factory, _resolver, _options, TimeProvider.System, _logger);
    }
}
