using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text.Json;

using Aspire.Hosting;
using Aspire.Hosting.Testing;
using Hexalith.EventStore.AppHost;
using Hexalith.EventStore.Contracts.Commands;
using Hexalith.EventStore.IntegrationTests.Fixtures;
using Hexalith.EventStore.IntegrationTests.Helpers;
using Hexalith.EventStore.IntegrationTests.Security;
using Hexalith.EventStore.Server.Commands;
using Shouldly;
using StackExchange.Redis;
using CommandStatus = Hexalith.EventStore.Contracts.Commands.CommandStatus;

namespace Hexalith.EventStore.IntegrationTests.ContractTests;

/// <summary>Proves startup granted the configured administrator access and completed the bootstrap command.</summary>
[Trait("Category", "E2E")]
[Trait("Tier", "3")]
[Collection<TenantBootstrapCollection>]
public class TenantBootstrapHealthTests
{
    private const string GlobalAdministrators = "global-administrators";
    private static readonly TimeSpan s_observationWindow = TimeSpan.FromSeconds(60);
    private static readonly TimeSpan s_pollInterval = TimeSpan.FromMilliseconds(500);

    [Fact]
    public async Task TenantBootstrap_AdministratorCanReadMembershipAndCommandCompletes()
    {
        CancellationToken testCancellation = TestContext.Current.CancellationToken;
        using var startup = CancellationTokenSource.CreateLinkedTokenSource(testCancellation);
        startup.CancelAfter(TimeSpan.FromMinutes(3));
        string administrator = Guid.NewGuid().ToString("D");
        using var credentials = LocalAuthenticationCredentials.RegisterTestInvocation(TestJwtTokenGenerator.SigningKey, administrator);
        credentials.Activate();
        await using var infrastructure = new PrivateAuthenticationInfrastructure();
        await infrastructure.StartAsync(startup.Token);
        await using var builder = await DistributedApplicationTestingBuilder.CreateAsync<Projects.Hexalith_EventStore_AppHost>(
            ["--environment=Development", "--EnableKeycloak=false", $"--OpenBaoHttpPort={OwnedAuthenticationContainer.CandidatePort()}"]);
        string receipt = infrastructure.ConfigureTenantBootstrap(builder);
        await using var app = await builder.BuildAsync(startup.Token);
        await app.StartAsync(startup.Token);
        using HttpClient eventStore = infrastructure.CreateClient(app.GetEndpoint("eventstore", "https"));
        var lease = new ProjectionDeliveryWriterProtocolTestLease(infrastructure.RedisEndpoint);
        try
        {
            await lease.ActivateAsync(eventStore, TestJwtTokenGenerator.GenerateToken(subject: "fixture-admin", globalAdministrator: true),
                await ProjectionDeliveryWriterProtocolTestLease.ReadExactSourceCommitAsync(startup.Token),
                "disposable-tenant-bootstrap-backup", startup.Token);
            await app.ResourceNotifications.WaitForResourceHealthyAsync("eventstore", startup.Token);
            using HttpClient tenantsApi = infrastructure.CreateClient(app.GetEndpoint("tenants-api", "https"));
            var (messageId, correlationId) = await ReadBootstrapAttemptAsync(receipt, administrator, infrastructure, startup.Token);
            await VerifyBootstrapAsync(messageId, correlationId, administrator, eventStore, tenantsApi, testCancellation);
            using HttpClient provisioning = infrastructure.CreateClient(app.GetEndpoint("tenants-api", "https"));
            await VerifyProvisioningAsync(provisioning, eventStore, administrator, infrastructure.RedisEndpoint,
                app.GetEndpoint("eventstore-dapr-cli", "http"), testCancellation);
        }
        finally
        {
            await lease.RestoreAsync();
        }
    }

    private static async Task VerifyProvisioningAsync(HttpClient client, HttpClient gateway, string administrator,
        string redisEndpoint, Uri sidecarEndpoint, CancellationToken testCancellation)
    {
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(testCancellation);
        deadline.CancelAfter(s_observationWindow);
        CancellationToken ct = deadline.Token;
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", TestJwtTokenGenerator.GenerateToken(
            subject: administrator, surface: "ui", permissions: ["tenants:create"], useCanonicalGrants: true, globalAdministrator: true));
        client.DefaultRequestHeaders.Add("X-Hexalith-Scope", "platform:tenants");
        using var redis = await ConnectionMultiplexer.ConnectAsync(redisEndpoint);
        IServer server = redis.GetServer(redis.GetEndPoints().Single());

        async Task<string[]> SnapshotAsync()
        {
            // Compare actor, operational and Tenants read-model stores without printing values on failure.
            var entries = new List<string>();
            foreach (int database in new[] { 0, 1, 2 })
            {
                await foreach (RedisKey key in server.KeysAsync(database).WithCancellation(ct))
                {
                    byte[] data = (await redis.GetDatabase(database).KeyDumpAsync(key)).ShouldNotBeNull();
                    entries.Add($"{database}:{key}:{Convert.ToHexString(SHA256.HashData(data))}");
                }
            }

            return entries.Order(StringComparer.Ordinal).ToArray();
        }

        Task<HttpResponseMessage> CreateAsync(string id) => client.PostAsJsonAsync(
            $"/api/tenants/{id}", new { tenantId = id, name = "Example", description = "Provisioning check" }, ct);

        string[] before = await SnapshotAsync();
        before.ShouldContain(entry => entry.Contains("global-administrators", StringComparison.Ordinal));
        foreach (string id in new[] { "system", "SyStEm" })
        {
            using HttpResponseMessage refused = await CreateAsync(id);
            refused.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
            JsonElement problem = await refused.Content.ReadFromJsonAsync<JsonElement>(ct);
            problem.GetProperty("code").GetString().ShouldBe("tenant-id-reserved");
            problem.GetProperty("errors").GetProperty("tenantId")[0].GetString().ShouldBe("This tenant ID cannot be used.");
            (await SnapshotAsync()).ShouldBe(before);
        }

        // A historical refusal is replayable by status. Rejection must leave even the catalog lease counter untouched.
        const string messageId = "archived-reserved-tenant";
        const string correlationId = "historical-creation";
        var now = DateTimeOffset.UtcNow;
        var archive = new ArchivedCommand("system", "tenants", "SyStEm", "create-tenant",
            """{"tenantId":"SyStEm","name":"Example"}"""u8.ToArray(), null, now, messageId, correlationId);
        var status = new CommandStatusRecord(CommandStatus.Rejected, now, "SyStEm", null, null, null, null, messageId, correlationId);
        var index = new CommandCorrelationIndexRecord([new("expired", now.AddMinutes(-1)), new(messageId, now.AddMinutes(5))], false);
        using var sidecar = new HttpClient { BaseAddress = sidecarEndpoint };
        using var seed = await sidecar.PostAsJsonAsync("/v1.0/state/operational-statestore", new object[]
        {
            new { key = CommandArchiveConstants.BuildKey("system", messageId), value = archive },
            new { key = CommandStatusConstants.BuildKey("system", messageId), value = status },
            new { key = CommandCorrelationIndexConstants.BuildKey("system", correlationId), value = index },
        }, ct);
        seed.EnsureSuccessStatusCode();
        string[] beforeReplay = await SnapshotAsync();
        beforeReplay.Count(entry => entry.Contains(messageId, StringComparison.Ordinal)).ShouldBe(2);
        beforeReplay.ShouldContain(entry => entry.Contains(correlationId, StringComparison.Ordinal));
        foreach (string key in new[] { messageId, correlationId })
        {
            using var replay = new HttpRequestMessage(HttpMethod.Post, $"/api/v1/commands/replay/{key}");
            replay.Headers.Authorization = new AuthenticationHeaderValue("Bearer", TestJwtTokenGenerator.GenerateToken(
                subject: administrator, surface: "ui", permissions: ["tenants:read", "tenants:create"],
                useCanonicalGrants: true, globalAdministrator: true));
            replay.Headers.Add("X-Hexalith-Scope", "platform:tenants");
            using var refusal = await gateway.SendAsync(replay, ct);
            refusal.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
            var replayProblem = await refusal.Content.ReadFromJsonAsync<JsonElement>(ct);
            replayProblem.GetProperty("code").GetString().ShouldBe("tenant-id-reserved");
            replayProblem.GetProperty("errors").GetProperty("tenantId")[0].GetString().ShouldBe("This tenant ID cannot be used.");
            (await SnapshotAsync()).ShouldBe(beforeReplay);
        }

        const string eventKey = "eventstore||AggregateActor||system:tenants:system-1||system:tenants:system-1:events:1";
        IDatabase actors = redis.GetDatabase(0);
        (await actors.KeyExistsAsync(eventKey)).ShouldBeFalse();
        using HttpResponseMessage accepted = await CreateAsync("system-1");
        accepted.StatusCode.ShouldBe(HttpStatusCode.Accepted);
        while (!await actors.KeyExistsAsync(eventKey))
        {
            await Task.Delay(s_pollInterval, ct);
        }
    }

    private static async Task VerifyBootstrapAsync(string messageId, string correlationId, string administrator,
        HttpClient eventStore, HttpClient tenantsApi, CancellationToken testCancellation)
    {
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(testCancellation);
        deadline.CancelAfter(s_observationWindow);
        CancellationToken cancellationToken = deadline.Token;
        string token = TestJwtTokenGenerator.GenerateToken(
            subject: administrator, surface: "ui", permissions: ["global-administrators:read"], useCanonicalGrants: true);

        tenantsApi.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        tenantsApi.DefaultRequestHeaders.Add("X-Hexalith-Scope", "platform:global-administrators");
        eventStore.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        eventStore.DefaultRequestHeaders.Add("X-Hexalith-Scope", "platform:global-administrators");

        tenantsApi.Timeout = s_observationWindow;
        string observation = "waiting for command status";
        try
        {
            string statusPath = $"/api/v1/commands/status/{Uri.EscapeDataString(messageId)}";
            while (true)
            {
                using HttpResponseMessage response = await eventStore.GetAsync(statusPath, cancellationToken);
                observation = $"command status returned HTTP {(int)response.StatusCode}";
                if (response.StatusCode is not (HttpStatusCode.NotFound or HttpStatusCode.ServiceUnavailable))
                {
                    response.EnsureSuccessStatusCode();
                    CommandStatusQueryResponse? status =
                        await response.Content.ReadFromJsonAsync<CommandStatusQueryResponse>(cancellationToken);
                    status.ShouldNotBeNull();
                    observation = $"bootstrap command status was {status.Status}";
                    if (status.Status is nameof(CommandStatus.Completed) or nameof(CommandStatus.Rejected)
                        or nameof(CommandStatus.PublishFailed) or nameof(CommandStatus.TimedOut))
                    {
                        status.Status.ShouldBe(nameof(CommandStatus.Completed));
                        status.MessageId.ShouldBe(messageId);
                        status.CorrelationId.ShouldBe(correlationId);
                        status.AggregateId.ShouldBe(GlobalAdministrators);
                        status.EventCount.ShouldBe(1);
                        status.CommittedEventSequence.ShouldBe(1L);
                        break;
                    }
                }

                await Task.Delay(s_pollInterval, cancellationToken);
            }

            observation = "waiting for the Tenants membership projection";
            while (true)
            {
                using HttpResponseMessage response = await tenantsApi.GetAsync("/api/global-administrators", cancellationToken);
                observation = $"Tenants returned HTTP {(int)response.StatusCode}";
                if (response.IsSuccessStatusCode)
                {
                    JsonElement page = await response.Content.ReadFromJsonAsync<JsonElement>(cancellationToken);
                    if (page.GetProperty("items").EnumerateArray().Any(
                        item => string.Equals(item.GetProperty("userId").GetString(), administrator, StringComparison.Ordinal)))
                    {
                        return;
                    }

                    observation = "Tenants did not list the configured administrator";
                }
                else if (response.StatusCode is not (HttpStatusCode.Forbidden or HttpStatusCode.ServiceUnavailable))
                {
                    response.EnsureSuccessStatusCode();
                }

                await Task.Delay(s_pollInterval, cancellationToken);
            }
        }
        catch (OperationCanceledException) when (!testCancellation.IsCancellationRequested)
        {
            throw new ShouldAssertException($"Tenant bootstrap was not verified within {s_observationWindow}: {observation}.");
        }
    }

    // Use the owner receipt only to identify the command. Verify completion and membership over HTTP.
    private static async Task<(string MessageId, string CorrelationId)> ReadBootstrapAttemptAsync(
        string path, string administrator, PrivateAuthenticationInfrastructure infrastructure, CancellationToken cancellationToken)
    {
        while (true)
        {
            await Task.Delay(s_pollInterval, cancellationToken);
            var file = new FileInfo(path);
            if (!file.Exists || file.Length == 0) continue;
            file.LinkTarget.ShouldBeNull();
            file.Length.ShouldBeLessThanOrEqualTo(65536);
            JsonElement receipt;
            try
            {
                receipt = JsonSerializer.Deserialize<JsonElement>(await File.ReadAllBytesAsync(path, cancellationToken));
            }
            catch (JsonException)
            {
                // The initial receipt is written in place before the host submits its command.
                continue;
            }

            if (receipt.GetProperty("Phase").GetString() == "attempted") continue;
            receipt.GetProperty("HttpStatus").GetInt32().ShouldBe((int)HttpStatusCode.Accepted);
            receipt.GetProperty("Phase").GetString().ShouldBe("accepted");
            var catalog = infrastructure.ReadCommittedGateway();
            receipt.GetProperty("RootDigest").GetString().ShouldBe(catalog.RootDigest);
            receipt.GetProperty("AttemptId").GetString().ShouldBe(catalog.AttemptId);
            receipt.GetProperty("PrincipalId").GetString().ShouldBe(administrator);
            string? messageId = receipt.GetProperty("MessageId").GetString();
            string? correlationId = receipt.GetProperty("CorrelationId").GetString();
            messageId.ShouldNotBeNullOrWhiteSpace();
            correlationId.ShouldNotBeNullOrWhiteSpace();
            return (messageId, correlationId);
        }
    }
}
