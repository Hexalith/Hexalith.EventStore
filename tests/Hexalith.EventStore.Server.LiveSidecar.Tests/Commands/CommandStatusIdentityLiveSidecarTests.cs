extern alias eventstore;

using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

using Dapr.Client;

using Hexalith.EventStore.Contracts.Commands;
using Hexalith.EventStore.Models;
using Hexalith.EventStore.Server.Commands;
using Hexalith.EventStore.Server.LiveSidecar.Tests.Fixtures;

using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

using Shouldly;

namespace Hexalith.EventStore.Server.LiveSidecar.Tests.Commands;

/// <summary>Verifies the real gateway's status lookup against data persisted by Dapr.</summary>
[Collection("DaprTestContainer")]
[Trait("Category", "LiveSidecar")]
public sealed class CommandStatusIdentityLiveSidecarTests(DaprTestContainerFixture fixture)
{
    /// <summary>A persisted correlation mapping does not resolve status for the authenticated caller.</summary>
    [Fact]
    public async Task GatewayStatus_UsesExactMessageIdRoundTrippedThroughDapr()
    {
        const string tenant = "tenant-a";
        const string issuer = "live-status-test";
        const string audience = "live-status-gateway";
        string suffix = Guid.NewGuid().ToString("N");
        string messageId = $"message-{suffix}";
        string correlationId = $"correlation-{suffix}";
        string statusKey = CommandStatusConstants.BuildKey(tenant, messageId);
        string indexKey = CommandCorrelationIndexConstants.BuildKey(tenant, correlationId);
        string signingKey = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        DaprClient daprClient = fixture.Services.GetRequiredService<DaprClient>();
        await using var entryPoint = new WebApplicationFactory<eventstore::Program>();
        await using WebApplicationFactory<eventstore::Program> gateway = entryPoint.WithWebHostBuilder(builder =>
        {
            _ = builder.UseEnvironment("Development");
            _ = builder.ConfigureAppConfiguration((_, configuration) => configuration.AddInMemoryCollection(
                new Dictionary<string, string?>
                {
                    ["Authentication:JwtBearer:Issuer"] = issuer,
                    ["Authentication:JwtBearer:Audience"] = audience,
                    ["Authentication:JwtBearer:AllowedAlgorithms:0"] = "HS256",
                    ["Authentication:JwtBearer:SigningKey"] = signingKey,
                    ["Authentication:JwtBearer:RequireHttpsMetadata"] = "false",
                }));
            _ = builder.ConfigureTestServices(services =>
                services.Replace(ServiceDescriptor.Singleton(daprClient)));
        });
        using HttpClient client = gateway.CreateClient();
        string bearer = new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor
        {
            Issuer = issuer,
            Audience = audience,
            Expires = DateTime.UtcNow.AddMinutes(5),
            Claims = new Dictionary<string, object> { ["sub"] = "status-reader", ["eventstore:tenant"] = tenant },
            SigningCredentials = new SigningCredentials(
                new SymmetricSecurityKey(Encoding.UTF8.GetBytes(signingKey)), SecurityAlgorithms.HmacSha256),
        });
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", bearer);
        client.DefaultRequestHeaders.Add("X-Hexalith-Tenant", tenant);
        var statusStore = gateway.Services.GetRequiredService<ICommandStatusStore>().ShouldBeOfType<DaprCommandStatusStore>();
        var index = gateway.Services.GetRequiredService<ICommandCorrelationIndex>().ShouldBeOfType<DaprCommandCorrelationIndex>();
        string storeName = gateway.Services.GetRequiredService<IOptions<CommandStatusOptions>>().Value.StateStoreName;

        try
        {
            var record = new CommandStatusRecord(CommandStatus.Received, DateTimeOffset.UtcNow, "live-aggregate",
                null, null, null, null, messageId, correlationId);
            await statusStore.WriteStatusAsync(tenant, messageId, record, cancellationToken);
            (await index.AddAsync(tenant, correlationId, messageId, cancellationToken))
                .ShouldBe(CommandCorrelationIndexAddOutcome.Added);

            using var persistedStatus = JsonDocument.Parse(await fixture.GetGenericStateJsonAsync(statusKey));
            persistedStatus.RootElement.GetProperty("messageId").GetString().ShouldBe(messageId);
            persistedStatus.RootElement.GetProperty("correlationId").GetString().ShouldBe(correlationId);
            using var persistedIndex = JsonDocument.Parse(await fixture.GetGenericStateJsonAsync(indexKey));
            JsonElement mapping = persistedIndex.RootElement.GetProperty("entries").EnumerateArray().ShouldHaveSingleItem();
            mapping.GetProperty("messageId").GetString().ShouldBe(messageId);
            (await index.ResolveAsync(tenant, correlationId, cancellationToken))
                .ShouldBe(new CommandCorrelationResolution(CommandCorrelationResolutionOutcome.Resolved, messageId));

            using HttpResponseMessage byCorrelation = await client.GetAsync($"/api/v1/commands/status/{correlationId}", cancellationToken);
            byCorrelation.StatusCode.ShouldBe(HttpStatusCode.NotFound);
            JsonElement problem = await byCorrelation.Content.ReadFromJsonAsync<JsonElement>(cancellationToken);
            problem.GetProperty("type").GetString().ShouldBe("https://hexalith.io/problems/command-status-not-found");

            using HttpResponseMessage byMessage = await client.GetAsync($"/api/v1/commands/status/{messageId}", cancellationToken);
            byMessage.StatusCode.ShouldBe(HttpStatusCode.OK);
            CommandStatusResponse status = (await byMessage.Content.ReadFromJsonAsync<CommandStatusResponse>(cancellationToken)).ShouldNotBeNull();
            status.MessageId.ShouldBe(messageId);
            status.CorrelationId.ShouldBe(correlationId);
            status.TenantId.ShouldBe(tenant);
            status.Status.ShouldBe("Received");
            status.AggregateId.ShouldBe("live-aggregate");
            byMessage.Headers.RetryAfter?.Delta.ShouldBe(TimeSpan.FromSeconds(1));
        }
        finally
        {
            await Task.WhenAll(daprClient.DeleteStateAsync(storeName, statusKey), daprClient.DeleteStateAsync(storeName, indexKey));
        }
    }
}
