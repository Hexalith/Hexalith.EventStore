using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

using Dapr.Client;
using Hexalith.EventStore.HealthChecks;
using Hexalith.EventStore.Operations.Security;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;

using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;

using Shouldly;

namespace Hexalith.EventStore.Operations.Tests;

/// <summary>
/// Verifies the executable host exposes the exact Dapr subscription contract.
/// </summary>
public sealed class EventStoreOperationsHostTests
{
    /// <summary>Refuses to start outside Development when the receiver's channel token is unset or blank.</summary>
    [Theory]
    [InlineData("Production", null)]
    [InlineData("Production", "")]
    [InlineData("Production", " ")]
    [InlineData("Staging", null)]
    [InlineData("Staging", "")]
    [InlineData("Staging", " ")]
    public void MissingChannelTokenRefusesHostStartup(string environment, string? token)
    {
        using var factory = new WebApplicationFactory<Program>()
            .WithWebHostBuilder(builder =>
            {
                _ = builder.UseEnvironment(environment);
                OperationsTestCredentials.Configure(builder);
                _ = builder.ConfigureAppConfiguration((_, configuration) => configuration.AddInMemoryCollection(
                    new Dictionary<string, string?> { [DaprAppChannelSecurity.ConfigurationKey] = token }));
            });

        Should.Throw<InvalidOperationException>(() => factory.CreateClient())
            .Message.ShouldBe("The Dapr application-channel token must be configured outside Development.");
    }

    /// <summary>Verifies the sidecar discovers exactly the configured capture subscription.</summary>
    [Fact]
    public async Task SubscribeDocumentContainsExactDeadLetterMapping()
    {
        using var factory = new WebApplicationFactory<Program>()
            .WithWebHostBuilder(builder => { builder.UseEnvironment("Development"); OperationsTestCredentials.Configure(builder); });
        using HttpClient client = factory.CreateClient();
        client.DefaultRequestHeaders.Add("dapr-api-token", OperationsTestCredentials.Channel);

        using HttpResponseMessage response = await client.GetAsync("/dapr/subscribe");

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        JsonElement document = await response.Content.ReadFromJsonAsync<JsonElement>();
        JsonElement subscription = document.EnumerateArray().ShouldHaveSingleItem();
        subscription.EnumerateObject()
            .Single(static property => string.Equals(property.Name, "pubsubname", StringComparison.OrdinalIgnoreCase))
            .Value.GetString().ShouldBe("pubsub");
        subscription.GetProperty("topic").GetString().ShouldBe("deadletter.work.events");
        subscription.GetProperty("route").GetString().ShouldBe("dead-letters/work/events");


        using HttpResponseMessage capture = await client.PostAsync(
            "/dead-letters/work/events",
            new ByteArrayContent([]));
        capture.StatusCode.ShouldBe(HttpStatusCode.ServiceUnavailable);
    }

    /// <summary>
    /// Verifies the token boundary rejects untokened operator traffic while health probes still pass.
    /// </summary>
    /// <remarks>
    /// The Dapr sidecar app health check and the orchestrator probe never carry the app token. If they were
    /// guarded, the workload would never report healthy in exactly the environments where the token is required,
    /// and the admin console that waits on it would never start.
    /// </remarks>
    [Theory]
    [InlineData("/alive", HttpStatusCode.OK)]
    [InlineData("/health", HttpStatusCode.OK)]
    [InlineData("/ready", HttpStatusCode.OK)]
    [InlineData("/internal/dead-letters/count", HttpStatusCode.Unauthorized)]
    public async Task UntokenedProductionRequestsAreGuardedExceptHealthProbes(string path, HttpStatusCode expected)
    {
        var placement = Substitute.For<IDaprActorPlacementProbe>();
        placement.CheckAsync(Arg.Any<CancellationToken>()).Returns(new DaprActorPlacementStatus(true, true, null, null));
        var daprClient = Substitute.For<DaprClient>();
        var outbound = new OutboundTransport();
        using var factory = new WebApplicationFactory<Program>()
            .WithWebHostBuilder(builder =>
            {
                _ = builder.UseEnvironment("Production");
                OperationsTestCredentials.Configure(builder);
                _ = builder.UseSetting(DaprAppChannelSecurity.ConfigurationKey, "sidecar-secret");
                _ = builder.UseSetting("EventStore:Actors:StateStoreName", " ");
                builder.ConfigureTestServices(services =>
                {
                    services.AddSingleton(placement);
                    services.AddSingleton(daprClient);
                    services.AddKeyedSingleton("EventStore.Readiness", (_, _) => new HttpClient(outbound));
                });
            });
        using HttpClient client = factory.CreateClient();

        using HttpResponseMessage response = await client.GetAsync(path);
        response.StatusCode.ShouldBe(expected);
        placement.CheckAsync(Arg.Any<CancellationToken>()).Returns(new DaprActorPlacementStatus(true, false, null, null));
        using var disconnected = await client.GetAsync(path);
        disconnected.StatusCode.ShouldBe(path is "/ready" or "/health" ? HttpStatusCode.ServiceUnavailable : expected);
        placement.CheckAsync(Arg.Any<CancellationToken>()).Returns(new DaprActorPlacementStatus(true, true, null, null));
        using var recovered = await client.GetAsync(path);
        recovered.StatusCode.ShouldBe(expected);

        daprClient.GetStateAsync<string>("operations-statestore", "__health_check__", cancellationToken: Arg.Any<CancellationToken>())
            .Returns(Task.FromException<string>(new InvalidOperationException("store-secret-error")));
        using var storeDown = await client.GetAsync(path);
        storeDown.StatusCode.ShouldBe(path is "/ready" or "/health" ? HttpStatusCode.ServiceUnavailable : expected);
        (await storeDown.Content.ReadAsStringAsync()).ShouldNotContain("store-secret-error");
        daprClient.GetStateAsync<string>("operations-statestore", "__health_check__", cancellationToken: Arg.Any<CancellationToken>())
            .Returns(Task.FromResult("ok"));
        using var storeRecovered = await client.GetAsync(path);
        storeRecovered.StatusCode.ShouldBe(expected);

        outbound.Status = HttpStatusCode.ServiceUnavailable;
        using var sidecarDown = await client.GetAsync(path);
        sidecarDown.StatusCode.ShouldBe(path is "/ready" or "/health" ? HttpStatusCode.ServiceUnavailable : expected);
        outbound.Status = HttpStatusCode.NoContent;
        using var sidecarRecovered = await client.GetAsync(path);
        sidecarRecovered.StatusCode.ShouldBe(expected);
    }

    private sealed class OutboundTransport : HttpMessageHandler
    {
        internal HttpStatusCode Status { get; set; } = HttpStatusCode.NoContent;

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            => Task.FromResult(new HttpResponseMessage(request.RequestUri!.AbsolutePath == "/v1.0/healthz/outbound"
                ? Status : HttpStatusCode.NotFound));
    }

    /// <summary>Verifies sidecar-token requests can reach every application-channel surface in Production.</summary>
    [Theory]
    [InlineData("GET", "/alive")]
    [InlineData("GET", "/dapr/subscribe")]
    [InlineData("GET", "/internal/dead-letters/count")]
    [InlineData("POST", "/dead-letters/work/events")]
    [InlineData("POST", "/actors/EventStoreDeadLetterDrainActor/topic/method/ListAsync")]
    public async Task ConfiguredSidecarTokenPassesApplicationChannelMiddleware(string method, string path)
    {
        using var factory = new WebApplicationFactory<Program>()
            .WithWebHostBuilder(builder =>
            {
                _ = builder.UseEnvironment("Production");
                OperationsTestCredentials.Configure(builder);
                _ = builder.UseSetting(DaprAppChannelSecurity.ConfigurationKey, "sidecar-secret");
            });
        using HttpClient client = factory.CreateClient();
        using var request = new HttpRequestMessage(new HttpMethod(method), path);
        request.Headers.TryAddWithoutValidation("dapr-api-token", "sidecar-secret")
            .ShouldBeTrue();
        if (string.Equals(method, "POST", StringComparison.Ordinal))
        {
            request.Content = new ByteArrayContent([]);
        }

        using HttpResponseMessage response = await client.SendAsync(request);

        if (path == "/internal/dead-letters/count")
        {
            response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        }
        else
        {
            response.StatusCode.ShouldNotBe(HttpStatusCode.Unauthorized);
        }
    }
}
