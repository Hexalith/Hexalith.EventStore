using System.Net;
using System.Text.Json;

using Hexalith.EventStore.IntegrationTests.Fixtures;

using Shouldly;

namespace Hexalith.EventStore.IntegrationTests.ContractTests;

/// <summary>Checks live receivers after catalog activation and writer cutover in the private topology.</summary>
/// <param name="fixture">The isolated Aspire deployment with the subscriber and Operations enabled.</param>
[Trait("Category", "E2E")]
[Trait("Tier", "3")]
[Collection("AspirePubSubProofTests")]
public sealed class ReceiverHealthTests(AspirePubSubProofTestFixture fixture)
{
    /// <summary>Checks actual Dapr metadata, direct anonymous probes and denial on a classified operation.</summary>
    [Theory]
    [InlineData("eventstore", "/api/v1/commands")]
    [InlineData("sample", "/process")]
    [InlineData("eventstore-test-subscriber", "/events/tenant-a-counter-events")]
    [InlineData("eventstore-operations", "/dead-letters/proof-broker")]
    public async Task ReceiverIsReadyAndRejectsAnonymousDeliveryAsync(string appId, string protectedPath)
    {
        CancellationToken token = TestContext.Current.CancellationToken;
        using var client = new HttpClient(new HttpClientHandler { AllowAutoRedirect = false })
        {
            BaseAddress = fixture.GetHttpEndpoint(appId),
            Timeout = TimeSpan.FromSeconds(10),
        };
        var metadata = new Uri(fixture.GetHttpEndpoint(appId + "-dapr-cli"), "/v1.0/metadata");
        using var document = JsonDocument.Parse(await client.GetByteArrayAsync(metadata, token));
        document.RootElement.GetProperty("id").GetString().ShouldBe(appId);
        JsonElement channel = document.RootElement.GetProperty("appConnectionProperties");
        channel.GetProperty("port").GetInt32().ShouldBe(client.BaseAddress.Port);
        channel.GetProperty("protocol").GetString().ShouldBe("http");
        JsonElement health = channel.GetProperty("health");
        health.GetProperty("healthCheckPath").GetString().ShouldBe("/alive");
        health.GetProperty("healthProbeInterval").GetString().ShouldBe("5s");
        health.GetProperty("healthProbeTimeout").GetString().ShouldBe("500ms");
        health.GetProperty("healthThreshold").GetInt32().ShouldBe(3);

        (await client.GetStringAsync("/alive", token)).ShouldBe("Healthy");
        foreach (string path in new[] { "/ready", "/health" })
        {
            using var response = await client.GetAsync(path, token);
            response.StatusCode.ShouldBe(HttpStatusCode.OK);
            using var report = JsonDocument.Parse(await response.Content.ReadAsByteArrayAsync(token));
            var checks = report.RootElement.GetProperty("results").EnumerateObject().ToArray();
            checks.ShouldNotBeEmpty();
            checks.Any(check => check.Name == "self").ShouldBe(path == "/health");
            foreach (var check in checks)
            {
                check.Value.EnumerateObject().Select(field => field.Name).Order().ShouldBe(["duration", "reason", "status"]);
            }
        }

        using var denied = await client.PostAsync(protectedPath, null, token);
        denied.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }
}
