using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;

using Aspire.Hosting;
using Aspire.Hosting.Testing;
using Hexalith.EventStore.AppHost;
using Hexalith.EventStore.Contracts.Commands;
using Hexalith.EventStore.IntegrationTests.Fixtures;
using Hexalith.EventStore.IntegrationTests.Helpers;
using Hexalith.EventStore.IntegrationTests.Security;
using Shouldly;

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
        }
        finally
        {
            await lease.RestoreAsync();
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
