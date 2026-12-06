using System.Net;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text.Json;

using Dapr;
using Hexalith.EventStore.Controllers;
using Hexalith.EventStore.Extensions;
using Hexalith.EventStore.Server.Tests.TestUtilities;
using Hexalith.EventStore.ServiceDefaults.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Shouldly;

namespace Hexalith.EventStore.Server.Tests.Controllers;

public sealed class ProjectionSubscriptionMetadataTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task PackageComposition_RefusesOnlyTheAuthorizedRetiredActionBeforeCloudEvents(bool tenantQuotaBinds)
    {
        string channelToken = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
        await using WebApplication app = BuildCallbackHost(channelToken, useGatewaySecurity: true, tenantQuotaBinds);
        int cloudEventsEntries = 0;
        app.UseRouting();
        app.UseAuthentication();
        app.UseRateLimiter();
        app.UseEventStoreHttpHostSecurity();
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
        // A verified retired delivery before active callbacks must return empty 404 without consuming the sidecar permit.
        await AssertResponseAsync("/projections/changed", "{", authorized: true, HttpStatusCode.NotFound, string.Empty);
        await AssertResponseAsync("/projections/changed", "{", authorized: false, HttpStatusCode.Unauthorized, string.Empty);
        // Repeated unauthenticated calls to the retired route must still obey the anonymous rate limit.
        using HttpResponseMessage anonymousLimited = await SendAsync("/projections/changed", "{", authorized: false);
        anonymousLimited.StatusCode.ShouldBe(HttpStatusCode.TooManyRequests);
        anonymousLimited.Headers.RetryAfter.ShouldNotBeNull();
        foreach (string conflictingHeader in new[] { "Authorization", EventStoreWorkloadAuthenticationDefaults.AssertionHeaderName })
        {
            using HttpResponseMessage conflicting = await SendAsync("/projections/changed", "{", authorized: true, conflictingHeader);
            conflicting.StatusCode.ShouldBe(HttpStatusCode.TooManyRequests);
            conflicting.Headers.RetryAfter.ShouldNotBeNull();
        }

        Volatile.Read(ref cloudEventsEntries).ShouldBe(0);

        const string cloudEvent = """
            {"specversion":"1.0","id":"test-event","source":"urn:test","type":"test","datacontenttype":"application/json","data":{"marker":"unwrapped-domain-event"}}
            """;
        await AssertResponseAsync("/domain-events", cloudEvent, authorized: true, HttpStatusCode.OK, "unwrapped-domain-event");
        using HttpResponseMessage limited = await SendAsync("/domain-events", cloudEvent, authorized: true);
        limited.StatusCode.ShouldBe(HttpStatusCode.TooManyRequests);
        limited.Headers.RetryAfter.ShouldNotBeNull();
        await AssertResponseAsync("/projections/changed", "{", authorized: true, HttpStatusCode.NotFound, string.Empty);
        Volatile.Read(ref cloudEventsEntries).ShouldBe(1);

        async Task AssertResponseAsync(string path, string body, bool authorized, HttpStatusCode status, string responseBody)
        {
            using HttpResponseMessage response = await SendAsync(path, body, authorized);
            response.StatusCode.ShouldBe(status);
            (await response.Content.ReadAsStringAsync(token)).ShouldBe(responseBody);
            if (status == HttpStatusCode.NotFound)
            {
                response.Headers.RetryAfter.ShouldBeNull();
            }
        }

        async Task<HttpResponseMessage> SendAsync(string path, string body, bool authorized, string? conflictingHeader = null)
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, path)
            {
                Content = new StringContent(body, System.Text.Encoding.UTF8, "application/cloudevents+json"),
            };
            if (authorized)
            {
                request.Headers.Add(DaprAppChannelToken.HeaderName, channelToken);
            }

            if (conflictingHeader is not null)
            {
                string marker = Convert.ToHexString(RandomNumberGenerator.GetBytes(16));
                if (conflictingHeader == "Authorization")
                {
                    request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", marker);
                }
                else
                {
                    request.Headers.Add(conflictingHeader, marker);
                }
            }

            return await client.SendAsync(request, token);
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

    private static WebApplication BuildCallbackHost(string channelToken, bool useGatewaySecurity = false, bool tenantQuotaBinds = true)
    {
        WebApplicationBuilder builder = WebApplication.CreateBuilder(new WebApplicationOptions
        {
            ApplicationName = typeof(ProjectionNotificationController).Assembly.GetName().Name,
            EnvironmentName = Environments.Development,
        });
        builder.WebHost.UseTestServer();
        builder.Configuration[DaprAppChannelToken.ConfigurationKey] = channelToken;
        builder.Services.AddControllers().AddApplicationPart(typeof(ProjectionNotificationController).Assembly);
        if (useGatewaySecurity)
        {
            // This host exercises gateway middleware without providing unused command or query services.
            builder.Host.UseDefaultServiceProvider(options => options.ValidateOnBuild = false);
            builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Authentication:JwtBearer:Issuer"] = "projection-callback-fixture",
                ["Authentication:JwtBearer:Audience"] = "hexalith-eventstore",
                ["Authentication:JwtBearer:SigningKey"] = Convert.ToHexString(RandomNumberGenerator.GetBytes(32)),
                ["Authentication:JwtBearer:AllowedAlgorithms:0"] = "HS256",
                ["EventStore:RateLimiting:PermitLimit"] = tenantQuotaBinds ? "1" : "10",
                ["EventStore:RateLimiting:ConsumerPermitLimit"] = tenantQuotaBinds ? "10" : "1",
                ["EventStore:RateLimiting:SegmentsPerWindow"] = "1",
                ["EventStore:RateLimiting:ConsumerSegmentsPerWindow"] = "1",
                ["EventStore:RateLimiting:ConsumerWindowSeconds"] = "60",
            });
            builder.Services.AddEventStore();
            WebApplicationFactoryServiceOverrides.RemoveAdminOperationalIndexHostedService(builder.Services);
            return builder.Build();
        }

        builder.Services.AddAuthentication().AddEventStoreSidecarChannelScheme();
        builder.Services.AddAuthorizationBuilder().AddPolicy(EventStoreWorkloadAuthenticationDefaults.SidecarChannelPolicy,
            policy => policy.AddAuthenticationSchemes(EventStoreWorkloadAuthenticationDefaults.SidecarChannelScheme).RequireAuthenticatedUser());
        return builder.Build();
    }
}
