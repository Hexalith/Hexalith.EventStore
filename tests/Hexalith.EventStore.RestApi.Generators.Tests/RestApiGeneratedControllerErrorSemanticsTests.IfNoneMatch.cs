using System.Net;
using System.Net.Http.Headers;
using System.Net.Sockets;
using System.Reflection;
using System.Security.Claims;
using System.Text;
using System.Text.Json;

using Hexalith.EventStore.Client.Gateway;
using Hexalith.EventStore.Contracts.Queries;
using Hexalith.EventStore.Contracts.Routing;

using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Hexalith.EventStore.RestApi.Generators.Tests;

public sealed partial class RestApiGeneratedControllerErrorSemanticsTests
{
    [Theory]
    [InlineData("\"rev", "1\"")]
    [InlineData("\"rev1\", \"a", "b\"")]
    [InlineData("\"rev1\"", "")]
    [InlineData("\"rev1\"", "   ")]
    [InlineData("\"rev1\"", "W/\"rev2\"")]
    [InlineData("\"rev1\"", "*")]
    [InlineData("\"rev1\"", "\"\"")]
    [InlineData("\"rev1\"", "\"*\"")]
    [InlineData("rev", "1")]
    [InlineData("\"rev1\",", "\"rev2\"")]
    [InlineData("\"rev1\",\"v2\",\"v3\",\"v4\",\"v5\",\"v6\"", "\"v7\",\"v8\",\"v9\",\"v10\",\"v11\"")]
    public async Task QueryAction_HttpRepeatedInvalidIfNoneMatchHeaders_DoesNotJoinAndForwardsNull(
        string firstField,
        string secondField)
    {
        RestApiGeneratedController controller = CreateController();
        string? observedIfNoneMatch = "sentinel";
        controller.Gateway.QueryHandler = (request, ifNoneMatch, gateway) =>
        {
            gateway.LastQueryRequest = request;
            gateway.LastIfNoneMatch = ifNoneMatch;
            observedIfNoneMatch = ifNoneMatch;
            return Task.FromResult(new EventStoreQueryResult(
                "01KTESTQUERY200000000000",
                JsonSerializer.SerializeToElement(new { counterId = "counter-1", value = 7 }),
                IsNotModified: false,
                ETag: "rev,1")
            {
                Metadata = new QueryResponseMetadata(ETag: "rev,1")
                {
                    Provenance = QueryResponseProvenance.ProjectionBacked,
                    Lifecycle = ProjectionLifecycleState.Current,
                },
            });
        };

        await using WebApplication app = await StartGeneratedQueryHostAsync(controller.Assembly, controller.Gateway);
        (int statusCode, _) = await SendRawHttpQueryAsync(
            new Uri(app.Urls.Single()),
            [firstField, secondField],
            TestContext.Current.CancellationToken);

        statusCode.ShouldBe(StatusCodes.Status200OK);
        observedIfNoneMatch.ShouldBeNull();
        controller.Gateway.LastIfNoneMatch.ShouldBeNull();
    }

    [Fact]
    public async Task QueryAction_HttpSplitMalformedIfNoneMatchWithRealGatewayClient_OmitsOutboundHeaderAndReturns200()
    {
        RestApiGeneratedController controller = CreateController();
        HttpRequestMessage? outboundGatewayRequest = null;
        using var handler = new GatewayTestHttpMessageHandler((request, _) =>
        {
            outboundGatewayRequest = request;
            var response = new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(
                    """{"correlationId":"01KTESTQUERY200000000000","payload":{"counterId":"counter-1","value":7},"metadata":{"provenance":"ProjectionBacked"}}""",
                    Encoding.UTF8,
                    "application/json"),
            };
            response.Headers.ETag = new EntityTagHeaderValue("\"rev,1\"");
            response.Headers.Add(QueryResponseProvenancePolicy.HeaderName, "ProjectionBacked");
            return Task.FromResult(response);
        });
        using var httpClient = new HttpClient(handler) { BaseAddress = new Uri("https://gateway.test/") };
        var gatewayClient = new EventStoreGatewayClient(httpClient, Options.Create(new EventStoreGatewayClientOptions()));

        await using WebApplication app = await StartGeneratedQueryHostAsync(controller.Assembly, gatewayClient);
        (int statusCode, string responseHeaders) = await SendRawHttpQueryAsync(
            new Uri(app.Urls.Single()),
            ["\"rev", "1\""],
            TestContext.Current.CancellationToken);

        statusCode.ShouldBe(StatusCodes.Status200OK);
        responseHeaders.ShouldContain("ETag: \"rev,1\"");
        outboundGatewayRequest.ShouldNotBeNull();
        outboundGatewayRequest.Headers.Contains("If-None-Match").ShouldBeFalse();
    }

    [Theory]
    [InlineData("\"rev1\"")]
    [InlineData("\"rev,1\"")]
    public async Task QueryAction_HttpSingleValidIfNoneMatchHeader_ForwardsValidatorAndReturns304(string headerValue)
    {
        ArgumentNullException.ThrowIfNull(headerValue);
        RestApiGeneratedController controller = CreateController();
        string rawETag = headerValue.Trim('"');
        controller.Gateway.QueryHandler = (request, ifNoneMatch, gateway) =>
        {
            gateway.LastQueryRequest = request;
            gateway.LastIfNoneMatch = ifNoneMatch;
            return Task.FromResult(new EventStoreQueryResult(
                "01KTESTNOTMODIFIED0000000",
                null,
                IsNotModified: true,
                ETag: rawETag)
            {
                Metadata = new QueryResponseMetadata(ETag: rawETag, IsNotModified: true)
                {
                    Provenance = QueryResponseProvenance.ProjectionBacked,
                    Lifecycle = ProjectionLifecycleState.Current,
                },
            });
        };

        await using WebApplication app = await StartGeneratedQueryHostAsync(controller.Assembly, controller.Gateway);
        (int statusCode, string responseHeaders) = await SendRawHttpQueryAsync(
            new Uri(app.Urls.Single()),
            [headerValue],
            TestContext.Current.CancellationToken);

        statusCode.ShouldBe(StatusCodes.Status304NotModified);
        controller.Gateway.LastIfNoneMatch.ShouldBe(headerValue);
        responseHeaders.ShouldContain($"ETag: {headerValue}");
    }

    [Fact]
    public async Task QueryAction_HttpRepeatedValidStrongIfNoneMatchHeaders_ValidatesEachFieldAndForwardsCanonicalList()
    {
        RestApiGeneratedController controller = CreateController();
        controller.Gateway.QueryHandler = static (request, ifNoneMatch, gateway) =>
        {
            gateway.LastQueryRequest = request;
            gateway.LastIfNoneMatch = ifNoneMatch;
            return Task.FromResult(new EventStoreQueryResult(
                "01KTESTQUERY200000000000",
                JsonSerializer.SerializeToElement(new { counterId = "counter-1", value = 7 }),
                IsNotModified: false,
                ETag: "rev3")
            {
                Metadata = new QueryResponseMetadata(ETag: "rev3")
                {
                    Provenance = QueryResponseProvenance.ProjectionBacked,
                    Lifecycle = ProjectionLifecycleState.Current,
                },
            });
        };

        await using WebApplication app = await StartGeneratedQueryHostAsync(controller.Assembly, controller.Gateway);
        (int statusCode, _) = await SendRawHttpQueryAsync(
            new Uri(app.Urls.Single()),
            ["\"v1\",\"v2\",\"v3\",\"v4\",\"v5\"", "\t\"v6\",\"v7\",\"v8\",\"v9\",\"rev,1\"\t"],
            TestContext.Current.CancellationToken);

        statusCode.ShouldBe(StatusCodes.Status200OK);
        controller.Gateway.LastIfNoneMatch.ShouldBe(
            "\"v1\", \"v2\", \"v3\", \"v4\", \"v5\", \"v6\", \"v7\", \"v8\", \"v9\", \"rev,1\"");
    }

    [Fact]
    public async Task QueryAction_HttpRepeatedValidStrongIfNoneMatchWithRealGatewayClient_DegradesConsistentlyWithGatewayPolicy()
    {
        RestApiGeneratedController controller = CreateController();
        HttpRequestMessage? outboundGatewayRequest = null;
        using var handler = new GatewayTestHttpMessageHandler((request, _) =>
        {
            outboundGatewayRequest = request;
            var response = new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(
                    """{"correlationId":"01KTESTQUERY200000000000","payload":{"counterId":"counter-1","value":7},"metadata":{"provenance":"ProjectionBacked"}}""",
                    Encoding.UTF8,
                    "application/json"),
            };
            response.Headers.ETag = new EntityTagHeaderValue("\"rev1\"");
            response.Headers.Add(QueryResponseProvenancePolicy.HeaderName, "ProjectionBacked");
            return Task.FromResult(response);
        });
        using var httpClient = new HttpClient(handler) { BaseAddress = new Uri("https://gateway.test/") };
        var gatewayClient = new EventStoreGatewayClient(httpClient, Options.Create(new EventStoreGatewayClientOptions()));

        await using WebApplication app = await StartGeneratedQueryHostAsync(controller.Assembly, gatewayClient);
        (int statusCode, _) = await SendRawHttpQueryAsync(
            new Uri(app.Urls.Single()),
            ["\"rev1\"", "\"rev2\""],
            TestContext.Current.CancellationToken);

        statusCode.ShouldBe(StatusCodes.Status200OK);
        outboundGatewayRequest.ShouldNotBeNull();
        outboundGatewayRequest.Headers.Contains("If-None-Match").ShouldBeFalse();
    }

    [Theory]
    [InlineData("\"rev1\"", "\"rev1\"")]
    [InlineData("   ", null)]
    [InlineData(null, null)]
    public void ResolveIfNoneMatch_WithoutHttpContext_FallsBackToBoundParameterWithoutThrowing(
        string? boundParameter,
        string? expected)
    {
        RestApiGeneratedController generated = CreateController();
        generated.Controller.ControllerContext = new ControllerContext();
        MethodInfo resolveMethod = generated.Controller.GetType()
            .GetMethod("ResolveIfNoneMatch", BindingFlags.Instance | BindingFlags.NonPublic)
            .ShouldNotBeNull();

        string? resolved = (string?)resolveMethod.Invoke(generated.Controller, [boundParameter]);

        resolved.ShouldBe(expected);
    }

    private static async Task<WebApplication> StartGeneratedQueryHostAsync(
        Assembly controllerAssembly,
        IEventStoreGatewayClient gatewayClient)
    {
        WebApplicationBuilder builder = WebApplication.CreateBuilder();
        builder.Logging.ClearProviders();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Services.AddAuthentication("fixture")
            .AddScheme<AuthenticationSchemeOptions, CatalogFixtureAuthenticationHandler>("fixture", null);
        builder.Services.AddAuthorization(options =>
            options.AddPolicy("EventStoreHuman", policy => policy.AddAuthenticationSchemes("fixture").RequireAuthenticatedUser()));
        builder.Services.AddSingleton(gatewayClient);
        builder.Services.AddSingleton<ICommandStatusLocationBuilder>(new FakeCommandStatusLocationBuilder(null));
        builder.Services.AddControllers().AddApplicationPart(controllerAssembly);

        WebApplication app = builder.Build();
        app.Use(async (context, next) =>
        {
            context.User = new ClaimsPrincipal(new ClaimsIdentity(
                [new("sub", "test-user"), new("eventstore:tenant", "tenant-a")],
                "fixture"));
            context.Items[RouteCatalogGeneratedAction.ValidatorKey] =
                (Func<Type, string, string, bool>)((_, _, tenant) => tenant == "tenant-a");
            await next().ConfigureAwait(false);
        });
        app.UseAuthorization();
        app.MapControllers();
        await app.StartAsync(TestContext.Current.CancellationToken).ConfigureAwait(false);
        return app;
    }

    private static async Task<(int StatusCode, string HeaderSection)> SendRawHttpQueryAsync(
        Uri baseAddress,
        IReadOnlyList<string> ifNoneMatchHeaderFields,
        CancellationToken cancellationToken)
    {
        var requestBuilder = new StringBuilder();
        requestBuilder.Append("GET /api/tenant-a/counter/counter-1 HTTP/1.1\r\n");
        requestBuilder.Append("Host: ").Append(baseAddress.Authority).Append("\r\n");
        foreach (string field in ifNoneMatchHeaderFields)
        {
            requestBuilder.Append("If-None-Match: ").Append(field).Append("\r\n");
        }

        requestBuilder.Append("Connection: close\r\n\r\n");

        using var connection = new TcpClient();
        await connection.ConnectAsync(baseAddress.Host, baseAddress.Port, cancellationToken).ConfigureAwait(false);
        using NetworkStream stream = connection.GetStream();
        byte[] requestBytes = Encoding.ASCII.GetBytes(requestBuilder.ToString());
        await stream.WriteAsync(requestBytes, cancellationToken).ConfigureAwait(false);

        using var rawResponse = new MemoryStream();
        await stream.CopyToAsync(rawResponse, cancellationToken).ConfigureAwait(false);
        byte[] responseBytes = rawResponse.ToArray();
        int headerEnd = responseBytes.AsSpan().IndexOf("\r\n\r\n"u8);
        headerEnd.ShouldBeGreaterThan(0);

        string headerSection = Encoding.Latin1.GetString(responseBytes, 0, headerEnd);
        string statusLine = headerSection.Split("\r\n", StringSplitOptions.None)[0];
        string[] statusParts = statusLine.Split(' ', 3, StringSplitOptions.RemoveEmptyEntries);
        statusParts.Length.ShouldBeGreaterThanOrEqualTo(2);
        return (int.Parse(statusParts[1], System.Globalization.CultureInfo.InvariantCulture), headerSection);
    }
}
