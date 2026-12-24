using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

using Dapr.Client;

using Hexalith.EventStore.Server.LiveSidecar.Tests.Fixtures;
using Hexalith.EventStore.Server.Tests.TestUtilities;

using Microsoft.Extensions.DependencyInjection;

using Shouldly;

using StackExchange.Redis;

namespace Hexalith.EventStore.Server.LiveSidecar.Tests.Integration;

/// <summary>Verifies that refused provisioning leaves all fixture state, including the dispatch receipt, unchanged.</summary>
[Trait("Category", "LiveSidecar")]
public sealed class TenantProvisioningLiveSidecarTests
{
    /// <summary>Exercises the Admin and direct gateway boundaries with a real bearer and live Redis readback.</summary>
    [Fact]
    public async Task ReservedTargetsDoNotChangeDurableState()
    {
        var ct = TestContext.Current.CancellationToken;
        await using var fixture = new DaprTestContainerFixture();
        await fixture.InitializeAsync();
        var state = fixture.Services.GetRequiredService<DaprClient>();
        await using var owner = new ActivityOwnerFactory(state);
        await using var adminHost = new ProvisioningAdminFactory(state, owner.Settings);
        using var admin = adminHost.CreateClient();
        using var gateway = owner.CreateClient();
        admin.DefaultRequestHeaders.Authorization = gateway.DefaultRequestHeaders.Authorization =
            new("Bearer", owner.Human(global: true, permission: "tenants:create", domain: "tenants"));
        using var redis = await ConnectionMultiplexer.ConnectAsync(DaprTestContainerFixture.RedisEndpoint);
        var server = redis.GetServer(redis.GetEndPoints().Single());

        async Task<string[]> SnapshotAsync()
        {
            var entries = new List<string>();
            await foreach (RedisKey key in server.KeysAsync(pattern: fixture.AppId + "||*").WithCancellation(ct))
            {
                byte[] bytes = (await redis.GetDatabase().KeyDumpAsync(key)).ShouldNotBeNull();
                entries.Add(key.ToString() + ":" + Convert.ToBase64String(bytes));
            }

            // The fixture activates a warm-up actor. A refused request must leave each type's count unchanged.
            var metadata = await state.GetMetadataAsync(ct);
            entries.AddRange(metadata.Actors.Select(actor => $"actor:{actor.Type}:{actor.Count}"));
            return entries.Order(StringComparer.Ordinal).ToArray();
        }

        const string path = "/api/v1/admin/tenants";
        // Positive control proves the production service and the observation point are connected.
        using var accepted = await admin.PostAsJsonAsync(path, new { tenantId = "System-1", name = "Example" }, ct);
        accepted.StatusCode.ShouldBe(HttpStatusCode.Accepted);
        var receipt = await state.GetStateAsync<JsonElement>("statestore", "provisioning-receipt", cancellationToken: ct);
        receipt.GetProperty("aggregateId").GetString().ShouldBe("system-1");
        receipt.GetProperty("tenant").GetString().ShouldBe("platform:tenants");
        string[] before = await SnapshotAsync();
        before.ShouldContain(entry => entry.Contains("provisioning-receipt", StringComparison.Ordinal));

        foreach (string id in new[] { "system", "SYSTEM", "SyStEm" })
        {
            var payload = new { tenantId = id, name = "Example" };
            using var refused = await admin.PostAsJsonAsync(path, payload, ct);
            await AssertRefusalAsync(refused, ct);
            (await SnapshotAsync()).ShouldBe(before);
            using var direct = await gateway.PostAsJsonAsync("/api/v1/commands", new
            {
                messageId = "01JAAAAAAAAAAAAAAAAAAAAAAA", tenant = "platform:tenants", domain = "tenants",
                aggregateId = id, commandType = "create-tenant", payload,
            }, ct);
            await AssertRefusalAsync(direct, ct);
            fixture.DomainServiceInvoker.Invocations.ShouldBeEmpty();
            fixture.CommandStatusStore.GetStatusCount().ShouldBe(0);
            fixture.EventPublisher.PublishCalls.ShouldBeEmpty();
            fixture.EventPublisher.GetPublishedTopics().ShouldBeEmpty();
            fixture.DeadLetterPublisher.AssertNoDeadLetters();
            (await SnapshotAsync()).ShouldBe(before);
        }
    }

    private static async Task AssertRefusalAsync(HttpResponseMessage response, CancellationToken ct)
    {
        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>(ct);
        problem.GetProperty("code").GetString().ShouldBe("tenant-id-reserved");
        problem.GetProperty("errors").GetProperty("tenantId")[0].GetString().ShouldBe("This tenant ID cannot be used.");
    }
}
