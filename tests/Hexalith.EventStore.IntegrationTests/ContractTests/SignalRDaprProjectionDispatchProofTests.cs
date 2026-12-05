using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using System.Threading.Channels;

using Hexalith.Commons.UniqueIds;
using Hexalith.EventStore.IntegrationTests.Fixtures;
using Hexalith.EventStore.IntegrationTests.Helpers;

using Microsoft.AspNetCore.Http.Connections;
using Microsoft.AspNetCore.SignalR;
using Microsoft.AspNetCore.SignalR.Client;

using Shouldly;

namespace Hexalith.EventStore.IntegrationTests.ContractTests;

/// <summary>Proves real projection dispatch with the supported Direct transport and persisted actor readback.</summary>
[Trait("Category", "E2E")]
[Trait("Tier", "3")]
[Collection("AspireDirectProjectionProofTests")]
public sealed class SignalRDaprProjectionDispatchProofTests(AspirePubSubProofTestFixture aspire)
{
    /// <summary>Checks that a real command emits local, tenant-isolated hints and persists the projection.</summary>
    [Fact]
    public async Task IncrementCounter_DirectNotification_EmitsScopedHintWithPersistedReadback()
    {
        // The owned catalog and domain-event topology admit the tenant-a Counter stream.
        const string tenant = "tenant-a";
        const string otherTenant = "tenant-b";
        const string projection = "counter";
        const string scope = "counter-status";
        string aggregateId = $"direct-projection-{Guid.NewGuid():N}";
        using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        cancellation.CancelAfter(TimeSpan.FromMinutes(3));
        CancellationToken token = cancellation.Token;

        HttpClient client = aspire.EventStoreClient;
        Uri endpoint = client.BaseAddress.ShouldNotBeNull();
        aspire.ReadCommittedCatalog().Serving.ShouldBeTrue();
        var signals = Channel.CreateUnbounded<(string Projection, string Tenant)>();
        var otherSignals = Channel.CreateUnbounded<(string Projection, string Tenant)>();
        var details = Channel.CreateUnbounded<(string Projection, string Tenant, string? Scope, IReadOnlyDictionary<string, string> Metadata)>();
        var otherDetails = Channel.CreateUnbounded<(string Projection, string Tenant, string? Scope, IReadOnlyDictionary<string, string> Metadata)>();
        await using HubConnection authorized = CreateConnection(endpoint, tenant, signals.Writer, details.Writer);
        await using HubConnection foreign = CreateConnection(endpoint, otherTenant, otherSignals.Writer, otherDetails.Writer);
        await authorized.StartAsync(token).ConfigureAwait(true);
        await foreign.StartAsync(token).ConfigureAwait(true);
        await authorized.InvokeAsync("JoinGroup", projection, tenant, token).ConfigureAwait(true);
        await authorized.InvokeAsync("JoinGroupScoped", projection, tenant, scope, token).ConfigureAwait(true);
        await foreign.InvokeAsync("JoinGroup", projection, otherTenant, token).ConfigureAwait(true);
        await foreign.InvokeAsync("JoinGroupScoped", projection, otherTenant, scope, token).ConfigureAwait(true);
        await Should.ThrowAsync<HubException>(() => foreign.InvokeAsync("JoinGroup", projection, tenant, token)).ConfigureAwait(true);
        await Should.ThrowAsync<HubException>(() => foreign.InvokeAsync("JoinGroupScoped", projection, tenant, scope, token)).ConfigureAwait(true);

        JsonElement status = await SubmitCounterAndWaitAsync(client, tenant, aggregateId, token).ConfigureAwait(true);
        status.GetProperty("status").GetString().ShouldBe("Completed", status.ToString());
        status.GetProperty("eventCount").GetInt32().ShouldBeGreaterThan(0);

        (await ReadNoticeAsync(signals.Reader, token).ConfigureAwait(true)).ShouldBe((projection, tenant));
        var detail = await ReadNoticeAsync(details.Reader, token).ConfigureAwait(true);
        detail.Projection.ShouldBe(projection);
        detail.Tenant.ShouldBe(tenant);
        detail.Scope.ShouldBe(scope);
        detail.Metadata.Count.ShouldBe(1);
        detail.Metadata["change-kind"].ShouldBe("counter-projection-updated");
        JsonSerializer.SerializeToUtf8Bytes(detail.Metadata).Length.ShouldBeLessThanOrEqualTo(2_048);

        bool[] deniedDelivery = await Task.WhenAll(
            ReceivedWithinAsync(otherSignals.Reader, TimeSpan.FromSeconds(1), token),
            ReceivedWithinAsync(otherDetails.Reader, TimeSpan.FromSeconds(1), token)).ConfigureAwait(true);
        deniedDelivery.Any(static received => received).ShouldBeFalse("the other tenant must not receive the projection dispatch");

        (int count, string etag) = await PollQueryAsync(client, tenant, aggregateId, token).ConfigureAwait(true);
        count.ShouldBe(1);
        etag.ShouldNotBeNullOrWhiteSpace();
    }

    private HubConnection CreateConnection(Uri endpoint, string tenant, ChannelWriter<(string Projection, string Tenant)> sink,
        ChannelWriter<(string Projection, string Tenant, string? Scope, IReadOnlyDictionary<string, string> Metadata)> details)
    {
        string token = TestJwtTokenGenerator.GenerateToken(tenants: [tenant], permissions: ["query:read"], surface: "ui");
        HubConnection connection = new HubConnectionBuilder()
            .WithUrl(new Uri(endpoint, "/hubs/projection-changes"), HttpTransportType.LongPolling, options =>
            {
                options.AccessTokenProvider = () => Task.FromResult<string?>(token);
                options.HttpMessageHandlerFactory = handler =>
                {
                    handler.Dispose();
                    return aspire.CreateGatewayTransportHandler();
                };
            })
            .Build();
        connection.On<string, string>("ProjectionChanged", (projection, tenant) => sink.TryWrite((projection, tenant)));
        connection.On<string, string, string?, IReadOnlyDictionary<string, string>>("ProjectionChangedDetail",
            (projection, tenant, scope, metadata) => details.TryWrite((projection, tenant, scope, metadata)));
        return connection;
    }

    private static async Task<JsonElement> SubmitCounterAndWaitAsync(
        HttpClient client, string tenant, string aggregateId, CancellationToken cancellationToken)
    {
        string messageId = UniqueIdHelper.GenerateSortableUniqueStringId();
        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/v1/commands")
        {
            Content = JsonContent.Create(new
            {
                MessageId = messageId,
                Tenant = tenant,
                Domain = "counter",
                AggregateId = aggregateId,
                CommandType = "IncrementCounter",
                Payload = new { CounterId = aggregateId },
            }),
        };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", TestJwtTokenGenerator.GenerateToken(
            tenants: [tenant], domains: ["counter"], permissions: ["command:submit"], surface: "ui"));
        using HttpResponseMessage accepted = await client.SendAsync(request, cancellationToken).ConfigureAwait(true);
        accepted.StatusCode.ShouldBe(HttpStatusCode.Accepted, await accepted.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(true));
        JsonElement receipt = await accepted.Content.ReadFromJsonAsync<JsonElement>(cancellationToken).ConfigureAwait(true);
        receipt.GetProperty("messageId").GetString().ShouldBe(messageId);

        string readToken = TestJwtTokenGenerator.GenerateToken(
            tenants: [tenant], domains: ["counter"], permissions: ["command:query"], surface: "ui");
        DateTimeOffset deadline = DateTimeOffset.UtcNow.AddSeconds(90);
        string last = "no response";
        while (DateTimeOffset.UtcNow < deadline)
        {
            using var statusRequest = new HttpRequestMessage(HttpMethod.Get, $"/api/v1/commands/status/{Uri.EscapeDataString(messageId)}");
            statusRequest.Headers.Authorization = new AuthenticationHeaderValue("Bearer", readToken);
            statusRequest.Headers.Add("X-Hexalith-Tenant", tenant);
            using HttpResponseMessage response = await client.SendAsync(statusRequest, cancellationToken).ConfigureAwait(true);
            last = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(true);
            if (response.IsSuccessStatusCode)
            {
                using JsonDocument document = JsonDocument.Parse(last);
                if (document.RootElement.GetProperty("status").GetString() is "Completed" or "Rejected" or "PublishFailed" or "TimedOut")
                {
                    return document.RootElement.Clone();
                }
            }

            await Task.Delay(TimeSpan.FromMilliseconds(500), cancellationToken).ConfigureAwait(true);
        }

        throw new TimeoutException($"Counter command {messageId} did not complete. Last status response: {last}");
    }

    private static async Task<T> ReadNoticeAsync<T>(
        ChannelReader<T> reader,
        CancellationToken cancellationToken)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(20));
        try
        {
            return await reader.ReadAsync(timeout.Token).ConfigureAwait(true);
        }
        catch (OperationCanceledException exception) when (!cancellationToken.IsCancellationRequested)
        {
            throw new TimeoutException(
                "The EventStore hub did not deliver the Direct projection hint.",
                exception);
        }
    }

    private static async Task<bool> ReceivedWithinAsync<T>(
        ChannelReader<T> reader,
        TimeSpan window,
        CancellationToken cancellationToken)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(window);
        try
        {
            return await reader.WaitToReadAsync(timeout.Token).ConfigureAwait(true);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return false;
        }
    }

    private static async Task<(int Count, string ETag)> PollQueryAsync(
        HttpClient client,
        string tenant,
        string aggregateId,
        CancellationToken cancellationToken)
    {
        DateTimeOffset deadline = DateTimeOffset.UtcNow.AddSeconds(45);
        string last = "no response";
        while (DateTimeOffset.UtcNow < deadline)
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, "/api/v1/queries");
            request.Headers.Authorization = new AuthenticationHeaderValue(
                "Bearer",
                TestJwtTokenGenerator.GenerateToken(
                    tenants: [tenant], domains: ["counter"], permissions: ["query:read"], surface: "ui"));
            request.Content = new StringContent(JsonSerializer.Serialize(new
            {
                tenant,
                domain = "counter",
                aggregateId,
                projectionType = "counter",
                queryType = "get-counter-status",
                entityId = aggregateId,
                payload = new { id = aggregateId },
            }), Encoding.UTF8, "application/json");
            try
            {
                using HttpResponseMessage response = await client.SendAsync(request, cancellationToken).ConfigureAwait(true);
                string body = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(true);
                last = $"{(int)response.StatusCode} {body}";
                if (response.StatusCode == HttpStatusCode.OK)
                {
                    using JsonDocument document = JsonDocument.Parse(body);
                    JsonElement payload = document.RootElement.GetProperty("payload");
                    int count;
                    if (payload.ValueKind == JsonValueKind.String)
                    {
                        using JsonDocument decoded = JsonDocument.Parse(Convert.FromBase64String(payload.GetString()!));
                        count = decoded.RootElement.GetProperty("count").GetInt32();
                    }
                    else
                    {
                        count = payload.GetProperty("count").GetInt32();
                    }

                    if (count == 1)
                    {
                        response.Headers.GetValues("X-Hexalith-Query-Provenance").Single()
                            .ShouldBe("ProjectionBacked");
                        document.RootElement.GetProperty("metadata").GetProperty("provenance").GetString()
                            .ShouldBe("ProjectionBacked");
                        response.Headers.ETag.ShouldNotBeNull();
                        response.Headers.ETag.IsWeak.ShouldBeFalse();
                        return (count, response.Headers.ETag?.ToString() ?? string.Empty);
                    }
                }
            }
            catch (HttpRequestException exception)
            {
                last = exception.GetType().Name;
            }

            await Task.Delay(500, cancellationToken).ConfigureAwait(true);
        }

        throw new TimeoutException($"EventStore did not query the real projection: {last}");
    }
}
