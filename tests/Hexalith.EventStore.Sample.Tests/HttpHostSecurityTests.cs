extern alias BlazorUI;
extern alias SampleApi;
using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using Hexalith.EventStore.Client.Gateway;
using Hexalith.EventStore.Contracts.Queries;
using Hexalith.EventStore.Sample.Tests.SampleApi;
using Hexalith.EventStore.ServiceDefaults.Authentication;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using Shouldly;

namespace Hexalith.EventStore.Sample.Tests;

/// <summary>Exercises generated API classification and credential-kind rejection in the real host.</summary>
public sealed class HttpHostSecurityTests
{
    private const string Key = "story514-sample-api-signing-key-at-least-32-bytes";

    [Fact]
    public async Task InvalidSigningPosturesPreventBothPublicHostsStarting()
    {
        await using var ui = new WebApplicationFactory<BlazorUI::Hexalith.EventStore.Sample.BlazorUI.Services.EventStoreApiAuthorizationHandler>();
        await JwtHostStartupConformance.CheckAsync(ui, "EventStore:Authentication");
        await using var api = new WebApplicationFactory<SampleApi::Program>();
        await JwtHostStartupConformance.CheckAsync(api, "Authentication:JwtBearer");
    }

    [Fact]
    public async Task BlazorUiValidatesInboundCredentials()
    {
        string key = Convert.ToBase64String(System.Security.Cryptography.RandomNumberGenerator.GetBytes(48));
        await using var factory = new WebApplicationFactory<BlazorUI::Hexalith.EventStore.Sample.BlazorUI.Services.EventStoreApiAuthorizationHandler>()
            .WithWebHostBuilder(builder => builder.UseEnvironment("Development")
                .UseSetting("DAPR_HTTP_PORT", "3500")
                .UseSetting("EventStore:Authentication:Issuer", "sample-issuer")
                .UseSetting("EventStore:Authentication:Audience", "sample-ui")
                .UseSetting("EventStore:Authentication:Subject", "sample-user")
                .UseSetting("EventStore:Authentication:AllowedAlgorithms:0", "HS256")
                .UseSetting("EventStore:Authentication:SigningKey", key));
        await JwtHostConformance.CheckHumanAsync(factory.Services, "sample-issuer", "sample-ui", key);
        using var invalid = new HttpRequestMessage(HttpMethod.Get, "https://localhost/");
        invalid.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", Guid.NewGuid().ToString("N"));
        using var browser = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        await CheckAnonymousProbesAsync(browser);
        using var denied = await browser.GetAsync("/");
        denied.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await denied.Content.ReadAsByteArrayAsync()).ShouldBeEmpty();
        using HttpResponseMessage refused = await browser.SendAsync(invalid, TestContext.Current.CancellationToken);
        refused.StatusCode.ShouldBe(System.Net.HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task BlazorUiEmitsHstsOnRejectedProductionHttpsRequests()
    {
        await using var factory = new WebApplicationFactory<BlazorUI::Hexalith.EventStore.Sample.BlazorUI.Services.EventStoreApiAuthorizationHandler>()
            .WithWebHostBuilder(builder => builder.UseEnvironment("Production")
                .UseSetting("DAPR_HTTP_PORT", "3500")
                .UseSetting("EventStore:Authentication:Authority", "https://issuer.example.test/realms/hexalith")
                .UseSetting("EventStore:Authentication:Issuer", "https://issuer.example.test/realms/hexalith")
                .UseSetting("EventStore:Authentication:Audience", "sample-ui")
                .UseSetting("EventStore:Authentication:AllowedAlgorithms:0", "RS256")
                .UseSetting("EventStore:Authentication:SigningKey", string.Empty));
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            BaseAddress = new Uri("https://sample.example.test"),
            AllowAutoRedirect = false,
        });

        using HttpResponseMessage denied = await client.GetAsync("/", TestContext.Current.CancellationToken);
        denied.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        denied.Headers.Contains("Strict-Transport-Security").ShouldBeTrue();
    }

    private static async Task CheckAnonymousProbesAsync(HttpClient client)
    {
        foreach (string path in new[] { "/alive", "/health", "/ready" })
        {
            using var response = await client.GetAsync("http://localhost" + path);
            if (path == "/alive")
            {
                response.StatusCode.ShouldBe(HttpStatusCode.OK);
                (await response.Content.ReadAsStringAsync()).ShouldBe("Healthy");
                continue;
            }

            ((int)response.StatusCode).ShouldBeOneOf(200, 503);
            using JsonDocument report = JsonDocument.Parse(await response.Content.ReadAsByteArrayAsync());
            report.RootElement.GetProperty("results").TryGetProperty("self", out _).ShouldBe(path == "/health");
        }
    }

    /// <summary>Verifies generated Api Only Admits Human Bearers.</summary>
    [Theory]
    [InlineData("anonymous", HttpStatusCode.Unauthorized)]
    [InlineData("channel", HttpStatusCode.Unauthorized)]
    [InlineData("workload", HttpStatusCode.Forbidden)]
    [InlineData("mixed", HttpStatusCode.Forbidden)]
    [InlineData("human", HttpStatusCode.OK)]
    public async Task GeneratedApiOnlyAdmitsHumanBearers(string credential, HttpStatusCode expected)
    {
        var gateway = new FakeEventStoreGatewayClient
        {
            QueryHandler = static (_, _, _) => Task.FromResult(new EventStoreQueryResult("query", JsonSerializer.SerializeToElement(new { value = 1 }), false, null)),
        };
        await using WebApplicationFactory<SampleApi::Program> factory = new WebApplicationFactory<SampleApi::Program>().WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Development");
            builder.ConfigureAppConfiguration((_, configuration) => configuration.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Authentication:JwtBearer:Authority"] = null, ["Authentication:JwtBearer:Issuer"] = "story514",
                ["Authentication:JwtBearer:AllowedAlgorithms:0"] = "HS256",
                ["Authentication:JwtBearer:Audience"] = "sample-api", ["Authentication:JwtBearer:SigningKey"] = Key,
            }));
            builder.ConfigureTestServices(services => { services.AddSampleApiCommittedCatalog(); services.RemoveAll<IEventStoreGatewayClient>(); services.AddSingleton<IEventStoreGatewayClient>(gateway); });
        });
        using HttpClient client = factory.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost"), AllowAutoRedirect = false });
        if (credential == "anonymous") await CheckAnonymousProbesAsync(client);
        if (credential == "human") await JwtHostConformance.CheckHumanAsync(factory.Services, "story514", "sample-api", Key);
        using var request = new HttpRequestMessage(HttpMethod.Get, "/api/tenant-a/counter/counter-1");
        if (credential is "human" or "workload" or "mixed") request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor
        {
            Issuer = "story514", Audience = "sample-api", Expires = DateTime.UtcNow.AddMinutes(5),
            Claims = credential == "workload" ? new Dictionary<string, object> { [EventStoreWorkloadAuthenticationDefaults.WorkloadClaimType] = "peer" }
                : new Dictionary<string, object> { ["sub"] = "human", ["eventstore:tenant"] = "tenant-a" },
            SigningCredentials = new SigningCredentials(new SymmetricSecurityKey(Encoding.UTF8.GetBytes(Key)), SecurityAlgorithms.HmacSha256),
        }));
        if (credential == "channel") request.Headers.Add(DaprAppChannelToken.HeaderName, "channel");
        if (credential == "mixed") request.Headers.Add(EventStoreWorkloadAuthenticationDefaults.AssertionHeaderName, "assertion");
        using HttpResponseMessage response = await client.SendAsync(request, TestContext.Current.CancellationToken).ConfigureAwait(true);
        response.StatusCode.ShouldBe(expected);
        gateway.QueryCallCount.ShouldBe(credential == "human" ? 1 : 0);
        var endpoints = factory.Services.GetServices<EndpointDataSource>().SelectMany(static source => source.Endpoints).ToArray();
        endpoints.ShouldNotBeEmpty();
        (await EventStoreHttpEndpointInventory.ValidateAsync(endpoints, factory.Services).ConfigureAwait(true)).ShouldBeEmpty();
    }
}
