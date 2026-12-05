using System.Net;
using System.Security.Cryptography;
using System.Text.Json;

using Dapr;
using Hexalith.EventStore.Controllers;
using Hexalith.EventStore.Extensions;
using Hexalith.EventStore.ServiceDefaults.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;

namespace Hexalith.EventStore.Server.Tests.Controllers;

public sealed class ProjectionSubscriptionMetadataTests
{
    [Fact]
    public async Task PackageComposition_RefusesOnlyTheAuthorizedRetiredActionBeforeCloudEvents()
    {
        string channelToken = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
        await using WebApplication app = BuildCallbackHost(channelToken);
        int cloudEventsEntries = 0;
        app.UseRouting();
        app.UseAuthentication();
        app.UseAuthorization();
        app.UseRetiredProjectionNotificationRefusal();
        app.Use((HttpContext context, RequestDelegate next) =>
        {
            Interlocked.Increment(ref cloudEventsEntries);
            return next(context);
        });
        app.UseCloudEvents();
        app.MapControllers();
        app.MapPost("/domain-events", (JsonElement payload) => Results.Text(payload.GetProperty("marker").GetString()))
            .WithMetadata(new TopicAttribute("domain-events", "domain-event"))
            .RequireAuthorization(EventStoreWorkloadAuthenticationDefaults.SidecarChannelPolicy);

        CancellationToken token = TestContext.Current.CancellationToken;
        await app.StartAsync(token);
        using HttpClient client = app.GetTestClient();
        await AssertResponseAsync("/projections/changed", "{", authorized: true, HttpStatusCode.NotFound, string.Empty);
        await AssertResponseAsync("/projections/changed", "{", authorized: false, HttpStatusCode.Unauthorized, string.Empty);
        Volatile.Read(ref cloudEventsEntries).ShouldBe(0);

        const string cloudEvent = """
            {"specversion":"1.0","id":"test-event","source":"urn:test","type":"test","datacontenttype":"application/json","data":{"marker":"unwrapped-domain-event"}}
            """;
        await AssertResponseAsync("/domain-events", cloudEvent, authorized: true, HttpStatusCode.OK, "unwrapped-domain-event");
        Volatile.Read(ref cloudEventsEntries).ShouldBe(1);

        async Task AssertResponseAsync(string path, string body, bool authorized, HttpStatusCode status, string responseBody)
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, path)
            {
                Content = new StringContent(body, System.Text.Encoding.UTF8, "application/cloudevents+json"),
            };
            if (authorized)
            {
                request.Headers.Add(DaprAppChannelToken.HeaderName, channelToken);
            }
            using HttpResponseMessage response = await client.SendAsync(request, token);
            response.StatusCode.ShouldBe(status);
            (await response.Content.ReadAsStringAsync(token)).ShouldBe(responseBody);
        }
    }

    [Theory]
    [InlineData(true, HttpStatusCode.NotFound)]
    [InlineData(false, HttpStatusCode.Unauthorized)]
    public async Task MvcFallback_RefusesMalformedBodyWithoutEarlyMiddleware(bool authorized, HttpStatusCode expectedStatus)
    {
        string channelToken = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
        await using WebApplication app = BuildCallbackHost(channelToken);
        app.UseRouting();
        app.UseAuthentication();
        app.UseAuthorization();
        app.MapControllers();

        CancellationToken token = TestContext.Current.CancellationToken;
        await app.StartAsync(token);
        using HttpClient client = app.GetTestClient();
        using var request = new HttpRequestMessage(HttpMethod.Post, "/projections/changed")
        {
            Content = new StringContent("{", System.Text.Encoding.UTF8, "application/json"),
        };
        if (authorized)
        {
            request.Headers.Add(DaprAppChannelToken.HeaderName, channelToken);
        }

        using HttpResponseMessage response = await client.SendAsync(request, token);
        response.StatusCode.ShouldBe(expectedStatus);
        (await response.Content.ReadAsStringAsync(token)).ShouldBeEmpty();
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task RetiredCallbackNeverAdvertisesItsTopicAndDoesNotAffectOtherSubscriptions(bool declarative)
    {
        WebApplicationBuilder builder = WebApplication.CreateBuilder();
        builder.WebHost.UseTestServer();
        builder.Services.AddControllers().AddApplicationPart(typeof(ProjectionNotificationController).Assembly).AddDapr();
        await using WebApplication app = builder.Build();
        app.MapControllers().WithEventStoreProjectionNotifications(app.Services, declarative);
        app.MapPost("/domain-events", () => "subscribed").WithMetadata(new TopicAttribute("domain-events", "domain-event"));
        if (!declarative)
        {
            app.MapSubscribeHandler();
        }

        await app.StartAsync();
        using HttpClient client = app.GetTestClient();
        using HttpResponseMessage response = await client.GetAsync("/dapr/subscribe", TestContext.Current.CancellationToken);
        RouteEndpoint receiver = ((IEndpointRouteBuilder)app).DataSources.SelectMany(source => source.Endpoints)
            .OfType<RouteEndpoint>().Single(endpoint => endpoint.RoutePattern.RawText == "projections/changed");
        receiver.Metadata.GetMetadata<ITopicMetadata>().ShouldBeNull();
        receiver.Metadata.GetMetadata<IOriginalTopicMetadata>().ShouldBeNull();
        receiver.Metadata.GetMetadata<IAuthorizeData>()!.Policy.ShouldBe(EventStoreWorkloadAuthenticationDefaults.SidecarChannelPolicy);
        receiver.Metadata.GetMetadata<IAllowAnonymous>().ShouldBeNull();

        if (declarative)
        {
            response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
            return;
        }

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        using JsonDocument subscriptions = JsonDocument.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        JsonElement only = subscriptions.RootElement.EnumerateArray().ShouldHaveSingleItem();
        only.GetProperty("topic").GetString().ShouldBe("domain-event");
    }

    private static WebApplication BuildCallbackHost(string channelToken)
    {
        WebApplicationBuilder builder = WebApplication.CreateBuilder();
        builder.WebHost.UseTestServer();
        builder.Configuration[DaprAppChannelToken.ConfigurationKey] = channelToken;
        builder.Services.AddControllers().AddApplicationPart(typeof(ProjectionNotificationController).Assembly);
        builder.Services.AddAuthentication().AddEventStoreSidecarChannelScheme();
        builder.Services.AddAuthorizationBuilder().AddPolicy(EventStoreWorkloadAuthenticationDefaults.SidecarChannelPolicy,
            policy => policy.AddAuthenticationSchemes(EventStoreWorkloadAuthenticationDefaults.SidecarChannelScheme).RequireAuthenticatedUser());
        return builder.Build();
    }
}
