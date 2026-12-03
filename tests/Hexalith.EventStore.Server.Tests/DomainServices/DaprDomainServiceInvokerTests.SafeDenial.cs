using System.Net;
using System.Text;
using System.Text.Json;

using Dapr.Client;

using Hexalith.EventStore.Contracts.Commands;
using Hexalith.EventStore.Contracts.Results;
using Hexalith.EventStore.Server.DomainServices;
using Hexalith.EventStore.Server.Tests.Queries;

using NSubstitute;

using Shouldly;

namespace Hexalith.EventStore.Server.Tests.DomainServices;

public partial class DaprDomainServiceInvokerTests
{
    /// <summary>Recognizes only the authorized owner, status, and exact single denial marker.</summary>
    /// <param name="domain">The command domain.</param>
    /// <param name="status">The synthetic owner response status.</param>
    /// <param name="marker">The first denial header value, if present.</param>
    /// <param name="secondMarker">The second denial header value, if present.</param>
    /// <param name="expectedSafeResultCode">The exact result code of an admitted denial, or null for ordinary handling.</param>
    [Theory]
    [InlineData("folders", HttpStatusCode.Unauthorized, "v1", null, "domain_service_safe_denial_401")]
    [InlineData("folders", HttpStatusCode.Forbidden, "v1", null, "domain_service_safe_denial_403")]
    [InlineData("folders", HttpStatusCode.NotFound, "v1", null, "domain_service_safe_denial_404")]
    [InlineData("folders", HttpStatusCode.ServiceUnavailable, "v1", null, "domain_service_safe_denial_503")]
    [InlineData("projects", HttpStatusCode.Forbidden, "v1", null, null)]
    [InlineData("folders", HttpStatusCode.Forbidden, null, null, null)]
    [InlineData("folders", HttpStatusCode.ServiceUnavailable, null, null, null)]
    [InlineData("folders", HttpStatusCode.Forbidden, "V1", null, null)]
    [InlineData("folders", HttpStatusCode.Forbidden, "v2", null, null)]
    [InlineData("folders", HttpStatusCode.Forbidden, "v1", "v1", null)]
    [InlineData("folders", HttpStatusCode.Forbidden, "v1", "v2", null)]
    [InlineData("folders", HttpStatusCode.Forbidden, "v2", "v1", null)]
    [InlineData("folders", HttpStatusCode.BadRequest, "v1", null, null)]
    [InlineData("folders", HttpStatusCode.InternalServerError, "v1", null, null)]
    [InlineData("folders", HttpStatusCode.OK, "v1", null, null)]
    public async Task InvokeAsync_RecognizesOnlyExactFolderSafeDenialAsync(
        string domain, HttpStatusCode status, string? marker, string? secondMarker, string? expectedSafeResultCode)
    {
        const string header = "X-Hexalith-Authorization-Denial";
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        using DaprClient daprClient = new DaprClientBuilder().Build();
        CommandEnvelope command = CreateTestEnvelope(domain: domain);
        _resolver.ResolveAsync(command.TenantId, command.Domain, Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(new DomainServiceRegistration("test-app", "process", command.TenantId, command.Domain, null));
        using var unreadableBody = expectedSafeResultCode is null ? null : new UnreadableDenialResponseContent();
        using var httpClient = new HttpClient(new QueryInvokerResponseHandler(() =>
        {
            var response = new HttpResponseMessage(status)
            {
                Content = unreadableBody is not null ? unreadableBody : new StringContent(
                    status == HttpStatusCode.OK
                        ? JsonSerializer.Serialize(new DomainServiceWireResult(false, []), JsonSerializerOptions.Web)
                        : "synthetic owner details",
                    Encoding.UTF8,
                    "application/json"),
            };
            if (marker is not null)
            {
                response.Headers.Add(header, marker);
            }

            if (secondMarker is not null)
            {
                response.Headers.Add(header, secondMarker);
            }

            return response;
        }));
        IHttpClientFactory factory = Substitute.For<IHttpClientFactory>();
        factory.CreateClient(DaprDomainServiceInvoker.HttpClientName).Returns(httpClient);
        var invoker = new DaprDomainServiceInvoker(daprClient, factory, _resolver, _options, TimeProvider.System, _logger);

        if (expectedSafeResultCode is not null)
        {
            DomainServiceSafeDenialException denial = await Should.ThrowAsync<DomainServiceSafeDenialException>(
                () => invoker.InvokeAsync(command, currentState: null, cancellationToken));
            denial.StatusCode.ShouldBe((int)status);
            denial.SafeResultCode.ShouldBe(expectedSafeResultCode);
            unreadableBody.ShouldNotBeNull().ReadAttempts.ShouldBe(0);
        }
        else if (status == HttpStatusCode.OK)
        {
            DomainResult result = await invoker.InvokeAsync(command, currentState: null, cancellationToken);
            result.IsNoOp.ShouldBeTrue();
        }
        else
        {
            DomainServiceException failure = await Should.ThrowAsync<DomainServiceException>(
                () => invoker.InvokeAsync(command, currentState: null, cancellationToken));
            failure.InnerException.ShouldBeOfType<HttpRequestException>().StatusCode.ShouldBe(status);
        }
    }
}
