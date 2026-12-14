using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.RegularExpressions;

using Aspire.Hosting.ApplicationModel;
using Aspire.Hosting.Testing;
using Hexalith.EventStore.Contracts.Commands;
using Hexalith.EventStore.IntegrationTests.Fixtures;
using Hexalith.EventStore.IntegrationTests.Helpers;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;

namespace Hexalith.EventStore.IntegrationTests.ContractTests;

/// <summary>Proves startup granted the configured administrator access and completed the bootstrap command.</summary>
[Trait("Category", "E2E")]
[Trait("Tier", "3")]
[Collection("AspireContractTests")]
public class TenantBootstrapHealthTests(AspireContractTestFixture fixture)
{
    private const string GlobalAdministrators = "global-administrators";
    private static readonly TimeSpan s_observationWindow = TimeSpan.FromSeconds(60);
    private static readonly TimeSpan s_pollInterval = TimeSpan.FromMilliseconds(500);
    private static readonly Regex s_bootstrapAttempt = new(
        @"Bootstrap command dispatch attempt: MessageId=(?<messageId>[A-Za-z0-9-]+), CorrelationId=(?<correlationId>[A-Za-z0-9-]+)\.",
        RegexOptions.CultureInvariant,
        TimeSpan.FromSeconds(1));

    [Fact]
    public async Task TenantBootstrap_AdministratorCanReadMembershipAndCommandCompletes()
    {
        CancellationToken testCancellation = TestContext.Current.CancellationToken;
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(testCancellation);
        deadline.CancelAfter(s_observationWindow);
        CancellationToken cancellationToken = deadline.Token;
        string administrator = fixture.AdminUserId;
        string token = TestJwtTokenGenerator.GenerateToken(
            subject: administrator, permissions: ["global-administrators:read"], useCanonicalGrants: true);

        using HttpClient tenantsApi = fixture.App.CreateHttpClient("tenants-api");
        tenantsApi.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        using HttpClient eventStore = fixture.App.CreateHttpClient("eventstore");
        eventStore.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        eventStore.DefaultRequestHeaders.Add("X-Hexalith-Scope", "platform:global-administrators");

        string observation = "Tenants API has not been queried";
        try
        {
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
                        break;
                    }

                    observation = "Tenants did not list the configured administrator";
                }
                else if (response.StatusCode is not (HttpStatusCode.Forbidden or HttpStatusCode.ServiceUnavailable))
                {
                    response.EnsureSuccessStatusCode();
                }

                await Task.Delay(s_pollInterval, cancellationToken);
            }

            observation = "the Tenants host did not report the bootstrap command identity";
            // The hosted service emits this operator diagnostic specifically for status recovery.
            // Use it only to identify the command. The status API, not the log, proves completion.
            (string messageId, string correlationId) = await ReadBootstrapAttemptAsync(cancellationToken);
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
                        return;
                    }
                }

                await Task.Delay(s_pollInterval, cancellationToken);
            }
        }
        catch (OperationCanceledException) when (!testCancellation.IsCancellationRequested)
        {
            throw new ShouldAssertException($"Tenant bootstrap was not verified within {s_observationWindow}: {observation}.");
        }
    }

    private async Task<(string MessageId, string CorrelationId)> ReadBootstrapAttemptAsync(CancellationToken cancellationToken)
    {
        ResourceLoggerService logs = fixture.App.Services.GetRequiredService<ResourceLoggerService>();
        while (true)
        {
            await foreach (var batch in logs.GetAllAsync("tenants").WithCancellation(cancellationToken))
            {
                foreach (LogLine line in batch)
                {
                    Match match = s_bootstrapAttempt.Match(line.Content);
                    if (match.Success)
                    {
                        return (match.Groups["messageId"].Value, match.Groups["correlationId"].Value);
                    }
                }
            }

            await Task.Delay(s_pollInterval, cancellationToken);
        }
    }
}
