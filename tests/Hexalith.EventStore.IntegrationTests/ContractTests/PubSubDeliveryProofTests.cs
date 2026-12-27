using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;

using Hexalith.Commons.UniqueIds;
using Hexalith.EventStore.Client.Subscriptions;
using Hexalith.EventStore.Contracts.Routing;
using Hexalith.EventStore.IntegrationTests.Fixtures;
using Hexalith.EventStore.IntegrationTests.Helpers;
using Hexalith.EventStore.IntegrationTests.Security;
using Hexalith.EventStore.Sample.Counter.Events;
using Hexalith.EventStore.ServiceDefaults.Routing;

using Shouldly;

using StackExchange.Redis;

namespace Hexalith.EventStore.IntegrationTests.ContractTests;

[Trait("Category", "E2E")]
[Trait("Tier", "3")]
[Collection("AspirePubSubProofTests")]
public sealed class PubSubDeliveryProofTests {
    private const string ProofTopic = AspirePubSubProofTestFixture.LiveTopic;
    private const string ProofSource = "hexalith-eventstore/tenant-a/counter";
    private const string ProofSubscriber = "eventstore-test-subscriber";
    private const string ProofRoute = AspirePubSubProofTestFixture.SubscriberRoute;
    private const string ProofOperations = PrivateAuthenticationInfrastructure.ProofOperations;
    private const string ProofOperatorRoute = PrivateAuthenticationInfrastructure.ProofOperatorRoute;
    private const string ProofOperationsState = ProofOperations + "||EventStoreDeadLetterDrainActor||"
        + PrivateAuthenticationInfrastructure.ProofDeadLetterTopic + "||";
    private static readonly TimeSpan SubscriberTimeout = TimeSpan.FromSeconds(30);

    // Recovery wall-clock budget after the fault flag is removed: drain reminder fires every
    // DrainPeriod=1s up to MaxDrainPeriod=5s, then the published event is observed by the
    // subscriber and the status flips to Completed. 25s gives ~5 drain attempts of head-room
    // for slow CI workers without hiding genuine drain regressions.
    private static readonly TimeSpan RecoveryTimeout = TimeSpan.FromSeconds(25);

    private readonly AspirePubSubProofTestFixture _fixture;

    public PubSubDeliveryProofTests(AspirePubSubProofTestFixture fixture) => _fixture = fixture;

    [Fact]
    public async Task PubSubDelivery_CommandPublished_SubscriberReceivesCloudEvent() {
        // Each test uses a fresh GUID-derived correlation id, so the subscriber's
        // correlation-id-filtered GET starts empty for this run -- no global clear required.
        string aggregateId = $"r4a5-delivery-{Guid.NewGuid():N}";
        (string messageId, string correlationId) = await SubmitCounterAsync(aggregateId);
        JsonElement status = await PollUntilStatusAsync(messageId, "tenant-a", "Completed", TimeSpan.FromSeconds(45));

        status.GetProperty("status").GetString().ShouldBe("Completed");
        status.GetProperty("eventCount").GetInt32().ShouldBeGreaterThan(0);

        JsonElement[] events = await WaitForSubscriberEventsAsync(correlationId, expectedCount: 1,
            extraCondition: entries => entries.Any(item => IsCallback(item, HttpStatusCode.OK)));
        JsonElement received = events.First(item => IsCallback(item, HttpStatusCode.OK));
        received.GetProperty("topic").GetString().ShouldBe(ProofTopic);
        received.GetProperty("type").GetString().ShouldEndWith(".CounterIncremented");
        received.GetProperty("source").GetString().ShouldBe(ProofSource);
        received.GetProperty("id").GetString().ShouldNotBeNullOrWhiteSpace(
            "CloudEvent id carries the persisted event message id; correlation and sequence are separate payload fields.");
        received.GetProperty("correlationId").GetString().ShouldBe(correlationId);
        received.GetProperty("sequenceNumber").GetString().ShouldBe("1");
        received.GetProperty("tenantId").GetString().ShouldBe("tenant-a");
        received.GetProperty("domain").GetString().ShouldBe("counter");
        received.GetProperty("aggregateId").GetString().ShouldBe(aggregateId);

        string eventId = PersistedMessageId(await ReadPersistedEventAsync(aggregateId));
        GetString(received, "id").ShouldBe(eventId);
        GetInt32(await ReadEffectAsync(ProofSource, eventId), "handlerCalls").ShouldBe(1);
        _ = await ReadCompletedMarkerAsync(eventId);
    }

    [Fact]
    public async Task PubSubDelivery_UsesPersistedIdentityAcrossAggregatesAndRedelivery()
    {
        string correlationId = $"shared-{Guid.NewGuid():N}";
        string firstAggregate = $"delivery-first-{Guid.NewGuid():N}";
        string secondAggregate = $"delivery-second-{Guid.NewGuid():N}";

        _ = await SubmitCounterAsync(firstAggregate, correlationId);
        _ = await SubmitCounterAsync(secondAggregate, correlationId);
        JsonElement[] delivered = await WaitForSubscriberEventsAsync(correlationId, expectedCount: 2,
            extraCondition: events => events.Any(item => GetString(item, "aggregateId") == firstAggregate && IsCallback(item, HttpStatusCode.OK))
                && events.Any(item => GetString(item, "aggregateId") == secondAggregate && IsCallback(item, HttpStatusCode.OK)));
        JsonElement first = delivered.First(item => GetString(item, "aggregateId") == firstAggregate && IsCallback(item, HttpStatusCode.OK));
        JsonElement second = delivered.First(item => GetString(item, "aggregateId") == secondAggregate && IsCallback(item, HttpStatusCode.OK));
        JsonElement firstStored = await ReadPersistedEventAsync(firstAggregate);
        JsonElement secondStored = await ReadPersistedEventAsync(secondAggregate);
        string firstId = PersistedMessageId(firstStored);
        string secondId = PersistedMessageId(secondStored);

        firstId.ShouldNotBe(secondId);
        GetString(firstStored, "correlationId").ShouldBe(correlationId);
        GetString(secondStored, "correlationId").ShouldBe(correlationId);
        GetString(first, "id").ShouldBe(firstId);
        GetString(second, "id").ShouldBe(secondId);
        GetString(first, "sequenceNumber").ShouldBe("1");
        GetString(second, "sequenceNumber").ShouldBe("1");

        JsonElement firstEffect = await ReadEffectAsync(ProofSource, firstId);
        JsonElement secondEffect = await ReadEffectAsync(ProofSource, secondId);
        GetString(firstEffect, "aggregateId").ShouldBe(firstAggregate);
        GetString(secondEffect, "aggregateId").ShouldBe(secondAggregate);
        (GetInt32(firstEffect, "handlerCalls") + GetInt32(secondEffect, "handlerCalls")).ShouldBe(2);
        EventStoreDomainEventMarkerRecord firstMarker = await ReadCompletedMarkerAsync(firstId);
        EventStoreDomainEventMarkerRecord secondMarker = await ReadCompletedMarkerAsync(secondId);

        using var restart = new CancellationTokenSource(TimeSpan.FromMinutes(2));
        await _fixture.RestartSubscriberAsync(restart.Token);
        JsonElement[] afterRestart = await GetSubscriberEventsAsync(correlationId);
        int firstDeliveriesAfterRestart = afterRestart.Count(item => GetString(item, "id") == firstId && IsCallback(item, HttpStatusCode.OK));
        (await ReadCompletedMarkerAsync(firstId)).ShouldBe(firstMarker);
        (await ReadCompletedMarkerAsync(secondId)).ShouldBe(secondMarker);
        await AssertNoNewEffectsAsync();

        var eventData = firstStored.EnumerateObject().ToDictionary(property => property.Name, property => property.Value, StringComparer.OrdinalIgnoreCase);
        await PublishAsync(firstId, GetString(first, "type"), eventData);

        JsonElement[] repeated = await WaitForSubscriberEventsAsync(correlationId, expectedCount: firstDeliveriesAfterRestart + 1,
            extraCondition: events => events.Count(item => GetString(item, "id") == firstId && IsCallback(item, HttpStatusCode.OK)) > firstDeliveriesAfterRestart);
        repeated.ShouldAllBe(item => GetString(item, "id") == firstId || GetString(item, "id") == secondId);
        await AssertNoNewEffectsAsync();

        // A broker can re-use the wire identity with conflicting content. The durable marker
        // must not turn it into a successful duplicate and must not be overwritten.
        eventData["aggregateId"] = JsonSerializer.SerializeToElement(secondAggregate);
        await PublishAsync(firstId, GetString(first, "type"), eventData);
        _ = await WaitForSubscriberEventsAsync(correlationId, expectedCount: 1,
            extraCondition: events => events.Any(item => GetString(item, "id") == firstId
                && GetString(item, "aggregateId") == secondAggregate && IsCallback(item, HttpStatusCode.ServiceUnavailable)));
        (await ReadCompletedMarkerAsync(firstId)).ShouldBe(firstMarker);
        (await ReadCompletedMarkerAsync(secondId)).ShouldBe(secondMarker);
        await AssertNoNewEffectsAsync();

        int exactDeliveries = (await GetSubscriberEventsAsync(correlationId)).Count(item =>
            GetString(item, "id") == firstId && GetString(item, "aggregateId") == firstAggregate && IsCallback(item, HttpStatusCode.OK));
        eventData["aggregateId"] = JsonSerializer.SerializeToElement(firstAggregate);
        await PublishAsync(firstId, GetString(first, "type"), eventData);
        _ = await WaitForSubscriberEventsAsync(correlationId, expectedCount: 1, extraCondition: entries =>
            entries.Count(item => GetString(item, "id") == firstId && GetString(item, "aggregateId") == firstAggregate
                && IsCallback(item, HttpStatusCode.OK)) > exactDeliveries);
        await AssertNoNewEffectsAsync();

        async Task AssertNoNewEffectsAsync()
        {
            (await ReadEffectAsync(ProofSource, firstId)).GetRawText().ShouldBe(firstEffect.GetRawText());
            (await ReadEffectAsync(ProofSource, secondId)).GetRawText().ShouldBe(secondEffect.GetRawText());
        }
    }

    private async Task PublishAsync(string messageId, string? eventType, Dictionary<string, JsonElement> eventData)
    {
        using var sidecar = new HttpClient { BaseAddress = _fixture.EventStoreSidecarEndpoint };
        using var republish = new HttpRequestMessage(HttpMethod.Post, $"/v1.0/publish/pubsub/{ProofTopic}")
        {
            Content = JsonContent.Create(new { specversion = "1.0", id = messageId, source = ProofSource, type = eventType, data = eventData },
                new MediaTypeHeaderValue("application/cloudevents+json")),
        };
        using HttpResponseMessage publication = await sidecar.SendAsync(republish);
        _ = publication.EnsureSuccessStatusCode();
    }

    private async Task<(string MessageId, string CorrelationId)> SubmitCounterAsync(string aggregateId, string? correlationId = null)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/v1/commands")
        {
            Content = JsonContent.Create(new
            {
                MessageId = UniqueIdHelper.GenerateSortableUniqueStringId(),
                Tenant = "tenant-a",
                Domain = "counter",
                AggregateId = aggregateId,
                CommandType = "IncrementCounter",
                CorrelationId = correlationId,
                Payload = new { CounterId = aggregateId },
            }),
        };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", TestJwtTokenGenerator.GenerateToken(
            tenants: ["tenant-a"], domains: ["counter"], permissions: ["command:submit"], surface: "ui"));

        using HttpResponseMessage response = await _fixture.EventStoreClient.SendAsync(request);
        response.StatusCode.ShouldBe(HttpStatusCode.Accepted, await response.Content.ReadAsStringAsync());
        JsonElement receipt = await response.Content.ReadFromJsonAsync<JsonElement>();
        return (receipt.GetProperty("messageId").GetString().ShouldNotBeNull(),
            receipt.GetProperty("correlationId").GetString().ShouldNotBeNull());
    }

    private async Task<JsonElement> ReadPersistedEventAsync(string aggregateId)
    {
        string actorId = $"tenant-a:counter:{aggregateId}";
        string key = $"eventstore||{_fixture.AggregateActorTypeName}||{actorId}||{actorId}:events:1";
        return await TryReadPersistedJsonAsync(key) ?? throw new ShouldAssertException($"Persisted event was not found for {aggregateId}.");
    }

    private async Task<EventStoreDomainEventMarkerRecord> ReadCompletedMarkerAsync(string messageId)
    {
        EventStoreDomainEventMarkerRecord result = await ReadMarkerAsync(messageId);
        result.State.ShouldBe(EventStoreDomainEventMarkerState.Completed);
        result.Fence.ShouldNotBe(Guid.Empty);
        return result;
    }

    private async Task<EventStoreDomainEventMarkerRecord> ReadMarkerAsync(string messageId)
    {
        // statestore-subscriber-proof.yaml isolates subscriber records from gateway actor state.
        IDatabase subscriber = _fixture.RedisDatabase.Multiplexer.GetDatabase(3);
        JsonElement marker = await TryReadPersistedJsonAsync(MarkerKey(messageId), subscriber)
            ?? throw new ShouldAssertException($"Persisted marker was not found for {messageId}.");
        var result = marker.Deserialize<EventStoreDomainEventMarkerRecord>(JsonSerializerOptions.Web).ShouldNotBeNull();
        result.Fingerprint.ShouldNotBeNullOrWhiteSpace();
        return result;
    }

    private static string MarkerKey(string messageId)
    {
        string scope = EventStorePayloadFingerprint.Compute(JsonSerializer.SerializeToUtf8Bytes(new[] { ProofSubscriber, "pubsub", ProofTopic, ProofRoute }));
        return $"{ProofSubscriber}||eventstore:domain-events:markers:v2:{scope}:{Uri.EscapeDataString(messageId)}";
    }

    private async Task<RedisValue[]> ReadBrokerEntryIdsAsync(string messageId)
    {
        StreamEntry[] messages = await _fixture.RedisDatabase.StreamRangeAsync(ProofTopic);
        return messages.Where(message => message.Values.Any(field => field.Name == "data" && ContainsMessageId(field.Value, messageId)))
            .Select(message => message.Id).ToArray();

        static bool ContainsMessageId(RedisValue body, string expectedMessageId)
        {
            using JsonDocument cloudEvent = JsonDocument.Parse((string)body!);
            return GetString(cloudEvent.RootElement, "id") == expectedMessageId;
        }
    }

    private async Task<RedisResult[]> ReadPendingEntriesAsync(RedisValue streamId)
    {
        RedisResult pending = await _fixture.RedisDatabase.ExecuteAsync("XPENDING", ProofTopic, ProofSubscriber, streamId, streamId, 1);
        return (RedisResult[])pending!;
    }

    private static string PersistedMessageId(JsonElement stored)
    {
        string? messageId = GetString(stored, "messageId");
        messageId.ShouldNotBeNullOrWhiteSpace();
        return messageId!;
    }

    private async Task<JsonElement> ReadEffectAsync(string source, string id)
        => await _fixture.SubscriberClient.GetFromJsonAsync<JsonElement>(
            $"/effects?source={Uri.EscapeDataString(source)}&id={Uri.EscapeDataString(id)}");

    [Theory]
    [InlineData("skip")]
    [InlineData("archive")]
    public async Task PubSubDelivery_AttemptExhaustionRetainsPoisonAndOperatorActionPreservesEvent(string operation)
    {
        string aggregateId = $"attempt-limit-{Guid.NewGuid():N}";
        string correlationId = AspirePubSubProofTestFixture.NoEffectCorrelationPrefix + Guid.NewGuid().ToString("N");
        _ = await SubmitCounterAsync(aggregateId, correlationId);
        JsonElement[] delivered = await WaitForSubscriberEventsAsync(correlationId, expectedCount: 2,
            extraCondition: entries => entries.Any(item => IsCallback(item, HttpStatusCode.OK)));
        JsonElement original = await ReadPersistedEventAsync(aggregateId);
        string messageId = PersistedMessageId(original);
        delivered.ShouldAllBe(item => GetString(item, "id") == messageId);
        IsCallback(delivered[0], HttpStatusCode.ServiceUnavailable).ShouldBeTrue();
        IsCallback(delivered[1], HttpStatusCode.OK).ShouldBeTrue();

        string itemKey = ProofOperationsState + "item:" + messageId;
        JsonElement retained = (await TryReadPersistedJsonAsync(itemKey)).ShouldNotBeNull();
        string bodyHash = GetString(retained, "bodySha256").ShouldNotBeNull();
        JsonElement index = (await TryReadPersistedJsonAsync(ProofOperationsState + "index")).ShouldNotBeNull();
        index.GetProperty("messageIds").EnumerateArray().Count(id => id.GetString() == messageId).ShouldBe(1);
        await WaitForBrokerAckAsync((await ReadBrokerEntryIdsAsync(messageId)).ShouldHaveSingleItem());

        EventStoreDomainEventMarkerRecord released = await ReadMarkerAsync(messageId);
        released.State.ShouldBe(EventStoreDomainEventMarkerState.Released);
        released.Fence.ShouldNotBe(Guid.Empty);

        const string subject = "proof-attempt-limit-operator";
        string token = TestJwtTokenGenerator.GenerateToken(subject: subject, tenants: ["tenant-a"],
            permissions: ["command:replay"], useCanonicalGrants: true);
        JsonElement listing = await ReadOperationsWhenReadyAsync("/list?tenantId=tenant-a", token);
        JsonElement evidence = listing.GetProperty("items").EnumerateArray()
            .Single(item => GetString(item, "messageId") == messageId);
        GetInt32(evidence, "deliveryAttempts").ShouldBe(2);
        GetString(evidence, "failureCategory").ShouldBe("ProcessingFailure");
        evidence.GetProperty("retryable").GetBoolean().ShouldBeTrue();
        evidence.GetProperty("lastFailureAtUtc").GetDateTimeOffset()
            .ShouldBeGreaterThan(evidence.GetProperty("firstFailureAtUtc").GetDateTimeOffset());

        var action = new { tenantId = "tenant-a", messageIds = new[] { messageId }, actionId = $"attempt-limit-{operation}" };
        using HttpResponseMessage response = await SendOperationsAsync(HttpMethod.Post, $"/{operation}", token, action);
        JsonElement completed = await ReadSuccessfulJsonAsync(response);
        string operationId = GetString(completed, "operationId").ShouldNotBeNull();
        GetString(completed, "state").ShouldBe("completed");
        JsonElement audit = (await TryReadPersistedJsonAsync(ProofOperationsState + "action:" + operationId)).ShouldNotBeNull();
        GetString(audit, "subject").ShouldBe(subject);
        GetString(audit, "tenantId").ShouldBe("tenant-a");
        GetString(audit, "operation").ShouldBe($"operator-{operation}");
        GetString(audit.GetProperty("result"), "state").ShouldBe("completed");
        audit.GetProperty("messageIds").EnumerateArray().ShouldHaveSingleItem().GetString().ShouldBe(messageId);

        using HttpResponseMessage repeat = await SendOperationsAsync(HttpMethod.Post, $"/{operation}", token, action);
        JsonElement repeated = await ReadSuccessfulJsonAsync(repeat);
        GetString(repeated, "operationId").ShouldBe(operationId);
        GetString(repeated, "state").ShouldBe("completed");
        JsonElement archived = (await TryReadPersistedJsonAsync(itemKey)).ShouldNotBeNull();
        GetString(archived, "lastReasonCode").ShouldBe($"operator-{operation}");
        GetString(archived, "bodySha256").ShouldBe(bodyHash);
        (await ReadPersistedEventAsync(aggregateId)).GetRawText().ShouldBe(original.GetRawText());
        (await ReadMarkerAsync(messageId)).ShouldBe(released);
        using HttpResponseMessage noEffect = await _fixture.SubscriberClient.GetAsync(
            $"/effects?source={Uri.EscapeDataString(ProofSource)}&id={messageId}");
        noEffect.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task PubSubDelivery_ExpiredDeliveryWaitsForDurableTransferAndRecovery()
    {
        string eventType = typeof(CounterIncremented).FullName!;
        string messageId = UniqueIdHelper.GenerateSortableUniqueStringId();
        string correlationId = $"poison-{Guid.NewGuid():N}";
        string aggregateId = $"poison-counter-{Guid.NewGuid():N}";
        string causationId = UniqueIdHelper.GenerateSortableUniqueStringId();
        var envelope = new EventStoreDomainEventEnvelope(messageId, aggregateId, "tenant-a",
            eventType, 1, DateTimeOffset.UtcNow.AddHours(-1), correlationId, "json", "{}"u8.ToArray())
            { Domain = "counter", CausationId = causationId };
        Dictionary<string, JsonElement> data = JsonSerializer.SerializeToElement(envelope, JsonSerializerOptions.Web)
            .EnumerateObject().ToDictionary(property => property.Name, property => property.Value, StringComparer.Ordinal);

        using var lifecycle = new CancellationTokenSource(TimeSpan.FromMinutes(3));
        RedisValue streamId;
        await _fixture.SetOperationsRunningAsync(false, lifecycle.Token);
        try
        {
            await PublishAsync(messageId, eventType, data);
            _ = await WaitForSubscriberEventsAsync(correlationId, expectedCount: 1,
                extraCondition: entries => entries.Any(item => IsCallback(item, HttpStatusCode.ServiceUnavailable)));
            streamId = (await ReadBrokerEntryIdsAsync(messageId)).ShouldHaveSingleItem();
            (await ReadPendingEntriesAsync(streamId)).ShouldHaveSingleItem();
            (await TryReadPersistedJsonAsync(ProofOperationsState + "item:" + messageId)).ShouldBeNull();
        }
        finally
        {
            await _fixture.SetOperationsRunningAsync(true, lifecycle.Token);
        }

        JsonElement[] delivered = await WaitForSubscriberEventsAsync(correlationId, expectedCount: 2,
            extraCondition: entries => entries.Any(item => IsCallback(item, HttpStatusCode.OK)));
        delivered.ShouldAllBe(item => GetString(item, "id") == messageId);
        string itemKey = ProofOperationsState + "item:" + messageId;
        JsonElement retained = (await TryReadPersistedJsonAsync(itemKey)).ShouldNotBeNull();
        JsonElement retainedIndex = (await TryReadPersistedJsonAsync(ProofOperationsState + "index")).ShouldNotBeNull();
        retainedIndex.GetProperty("messageIds").EnumerateArray().Count(id => id.GetString() == messageId).ShouldBe(1);
        string? bodyHash = GetString(retained, "bodySha256");
        bodyHash.ShouldNotBeNullOrWhiteSpace();
        await WaitForBrokerAckAsync(streamId);

        using HttpResponseMessage noEffect = await _fixture.SubscriberClient.GetAsync(
            $"/effects?source={Uri.EscapeDataString(ProofSource)}&id={messageId}");
        noEffect.StatusCode.ShouldBe(HttpStatusCode.NotFound);

        // Restart the Operations host after the broker has acknowledged the transferred delivery.
        await _fixture.SetOperationsRunningAsync(false, lifecycle.Token);
        await _fixture.SetOperationsRunningAsync(true, lifecycle.Token);
        (await TryReadPersistedJsonAsync(itemKey)).ShouldNotBeNull().GetProperty("bodySha256").GetString().ShouldBe(bodyHash);
        (await ReadPendingEntriesAsync(streamId)).ShouldBeEmpty();
        await PublishAsync(messageId, eventType, data);
        JsonElement[] redelivered = await WaitForSubscriberEventsAsync(correlationId, expectedCount: delivered.Length + 1,
            extraCondition: entries => entries.Count(item => IsCallback(item, HttpStatusCode.OK))
                > delivered.Count(item => IsCallback(item, HttpStatusCode.OK)));
        RedisValue duplicateStreamId = (await ReadBrokerEntryIdsAsync(messageId)).Where(id => id != streamId).ShouldHaveSingleItem();
        await WaitForBrokerAckAsync(duplicateStreamId);
        JsonElement duplicateIndex = (await TryReadPersistedJsonAsync(ProofOperationsState + "index")).ShouldNotBeNull();
        duplicateIndex.GetProperty("messageIds").EnumerateArray().Count(id => id.GetString() == messageId).ShouldBe(1);

        // Even the catalog-selected caller cannot replay without the current generation binding.
        using (var unboundReplay = new HttpClient { BaseAddress = _fixture.OperationsSidecarEndpoint })
        using (var request = new HttpRequestMessage(HttpMethod.Post, $"/v1.0/invoke/{ProofSubscriber}/method{ProofRoute}"))
        {
            request.Headers.Add("X-EventStore-Subscriber-Replay", messageId);
            request.Content = JsonContent.Create(new { specversion = "1.0", id = messageId, source = ProofSource, type = eventType,
                topic = ProofTopic, pubsubname = "pubsub", data }, new MediaTypeHeaderValue("application/cloudevents+json"));
            using HttpResponseMessage response = await unboundReplay.SendAsync(request);
            response.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
            response.Headers.Contains("X-EventStore-Subscriber-Outcome").ShouldBeFalse();
        }

        const string subject = "proof-tenant-a-operator";
        string operatorToken = TestJwtTokenGenerator.GenerateToken(subject: subject, tenants: ["tenant-a"],
            permissions: ["command:replay"], useCanonicalGrants: true);
        string otherTenantToken = TestJwtTokenGenerator.GenerateToken(subject: "proof-tenant-b-operator", tenants: ["tenant-b"],
            permissions: ["command:replay"], useCanonicalGrants: true);
        using HttpResponseMessage forbidden = await SendOperationsAsync(HttpMethod.Get, "/list?tenantId=tenant-a", otherTenantToken);
        forbidden.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await forbidden.Content.ReadAsStringAsync()).ShouldNotContain(messageId);
        using HttpResponseMessage deniedAction = await SendOperationsAsync(HttpMethod.Post, "/retry", otherTenantToken,
            new { tenantId = "tenant-a", messageIds = new[] { messageId }, actionId = "cross-tenant-attempt" });
        deniedAction.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        JsonElement otherCount = await ReadOperationsWhenReadyAsync("/count?tenantId=tenant-b&detailed=true", otherTenantToken);
        otherCount.GetProperty("count").GetInt32().ShouldBe(0);

        using HttpResponseMessage tenantCount = await SendOperationsAsync(HttpMethod.Get, "/count?tenantId=tenant-a&detailed=true", operatorToken);
        JsonElement summary = await ReadSuccessfulJsonAsync(tenantCount);
        summary.GetProperty("count").GetInt32().ShouldBe(1);
        TimeSpan.Parse(summary.GetProperty("oldestAge").GetString()!, System.Globalization.CultureInfo.InvariantCulture)
            .ShouldBeGreaterThan(TimeSpan.Zero);
        using HttpResponseMessage tenantList = await SendOperationsAsync(HttpMethod.Get, "/list?tenantId=tenant-a", operatorToken);
        JsonElement listing = await ReadSuccessfulJsonAsync(tenantList);
        JsonElement evidence = listing.GetProperty("items").EnumerateArray().ShouldHaveSingleItem();
        GetString(evidence, "messageId").ShouldBe(messageId);
        GetString(evidence, "tenantId").ShouldBe("tenant-a");
        GetString(evidence, "aggregateId").ShouldBe(aggregateId);
        GetString(evidence, "correlationId").ShouldBe(correlationId);
        GetString(evidence, "causationId").ShouldBe(causationId);
        GetInt64(evidence, "sequenceNumber").ShouldBe(1);
        GetString(evidence, "originalTopic").ShouldBe(ProofTopic);
        evidence.GetProperty("originalTimestampUtc").GetDateTimeOffset().ShouldBe(envelope.Timestamp);
        GetInt32(evidence, "deliveryAttempts").ShouldBe(1);
        GetString(evidence, "failureCategory").ShouldBe("DeliveryAgeExceeded");
        evidence.GetProperty("retryable").GetBoolean().ShouldBeFalse();
        evidence.GetProperty("lastFailureAtUtc").GetDateTimeOffset().ShouldBe(evidence.GetProperty("firstFailureAtUtc").GetDateTimeOffset());
        evidence.TryGetProperty("body", out _).ShouldBeFalse();
        evidence.TryGetProperty("deliveryFingerprint", out _).ShouldBeFalse();

        var action = new { tenantId = "tenant-a", messageIds = new[] { messageId }, actionId = "replay-expired-delivery" };
        using HttpResponseMessage accepted = await SendOperationsAsync(HttpMethod.Post, "/retry", operatorToken, action);
        accepted.StatusCode.ShouldBe(HttpStatusCode.Accepted);
        JsonElement pending = await ReadSuccessfulJsonAsync(accepted);
        GetString(pending, "state").ShouldBe("pending");
        pending.GetProperty("success").GetBoolean().ShouldBeFalse();
        string operationId = GetString(pending, "operationId").ShouldNotBeNull();

        _ = await WaitForSubscriberEventsAsync(correlationId, expectedCount: redelivered.Length + 1,
            extraCondition: entries => entries.Count(item => IsCallback(item, HttpStatusCode.OK))
                > redelivered.Count(item => IsCallback(item, HttpStatusCode.OK)));
        DateTimeOffset completionDeadline = DateTimeOffset.UtcNow.Add(SubscriberTimeout);
        JsonElement? actionReadback;
        do
        {
            actionReadback = await TryReadPersistedJsonAsync(ProofOperationsState + "action:" + operationId);
            if (actionReadback is { } audit && GetString(audit.GetProperty("result"), "state") == "completed") break;
            await Task.Delay(TimeSpan.FromMilliseconds(250), lifecycle.Token);
        }
        while (DateTimeOffset.UtcNow < completionDeadline);

        JsonElement completed = actionReadback.ShouldNotBeNull();
        GetString(completed.GetProperty("result"), "state").ShouldBe("completed");
        GetString(completed, "subject").ShouldBe(subject);
        GetString(completed, "tenantId").ShouldBe("tenant-a");
        GetString(completed, "operation").ShouldBe("retry");
        completed.GetProperty("messageIds").EnumerateArray().ShouldHaveSingleItem().GetString().ShouldBe(messageId);
        (await TryReadPersistedJsonAsync(itemKey)).ShouldNotBeNull().GetProperty("bodySha256").GetString().ShouldBe(bodyHash);
        GetInt32(await ReadEffectAsync(ProofSource, messageId), "handlerCalls").ShouldBe(1);
        _ = await ReadCompletedMarkerAsync(messageId);

        using HttpResponseMessage repeated = await SendOperationsAsync(HttpMethod.Post, "/retry", operatorToken, action);
        var repeatedAction = await ReadSuccessfulJsonAsync(repeated);
        GetString(repeatedAction, "operationId").ShouldBe(operationId);
        GetString(repeatedAction, "state").ShouldBe("completed");
        GetInt32(await ReadEffectAsync(ProofSource, messageId), "handlerCalls").ShouldBe(1);
    }

    private async Task WaitForBrokerAckAsync(RedisValue streamId)
    {
        DateTimeOffset deadline = DateTimeOffset.UtcNow.Add(SubscriberTimeout);
        do
        {
            if ((await ReadPendingEntriesAsync(streamId)).Length == 0) return;
            await Task.Delay(TimeSpan.FromMilliseconds(250), TestContext.Current.CancellationToken);
        }
        while (DateTimeOffset.UtcNow < deadline);
        throw new TimeoutException("The private broker delivery did not leave its pending queue after transfer.");
    }

    private async Task<HttpResponseMessage> SendOperationsAsync(HttpMethod method, string suffix, string token, object? body = null)
    {
        using var sidecar = new HttpClient { BaseAddress = _fixture.EventStoreSidecarEndpoint };
        using var request = new HttpRequestMessage(method, $"/v1.0/invoke/{ProofOperations}/method{ProofOperatorRoute}{suffix}");
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        if (body is not null) request.Content = JsonContent.Create(body);
        RouteCatalogGenerationReadback catalog = _fixture.ReadCommittedCatalog();
        request.Headers.Add(RouteCatalogInvocationHandler.RootHeader, catalog.RootDigest);
        request.Headers.Add(RouteCatalogInvocationHandler.EpochHeader, catalog.Epoch.ToString(System.Globalization.CultureInfo.InvariantCulture));
        request.Headers.Add(RouteCatalogInvocationHandler.BindingHeader, catalog.ActivationBindingDigest);
        return await sidecar.SendAsync(request);
    }

    private static async Task<JsonElement> ReadSuccessfulJsonAsync(HttpResponseMessage response)
    {
        _ = response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<JsonElement>();
    }

    private async Task<JsonElement> ReadOperationsWhenReadyAsync(string suffix, string token)
    {
        // HTTP readiness and catalog commit do not independently imply that actor placement
        // has converged after a restart. Read-only evidence can be safely polled.
        DateTimeOffset deadline = DateTimeOffset.UtcNow.Add(SubscriberTimeout);
        do
        {
            using HttpResponseMessage response = await SendOperationsAsync(HttpMethod.Get, suffix, token);
            if (response.StatusCode != HttpStatusCode.ServiceUnavailable)
                return await ReadSuccessfulJsonAsync(response);
            await Task.Delay(TimeSpan.FromMilliseconds(250), TestContext.Current.CancellationToken);
        }
        while (DateTimeOffset.UtcNow < deadline);
        throw new TimeoutException("Operations actor evidence remained unavailable after restart.");
    }

    [Fact]
    public async Task PubSubDrain_PublishFailsThenRecovers_DrainsPersistedEvents() {
        string aggregateId = $"r4a5-drain-{Guid.NewGuid():N}";
        TryWriteFaultFile();
        try {
            (string messageId, string correlationId) = await SubmitCounterAsync(aggregateId);

            JsonElement publishFailedStatus = await PollUntilStatusAsync(messageId, "tenant-a", "PublishFailed", TimeSpan.FromSeconds(45));

            publishFailedStatus.GetProperty("status").GetString().ShouldBe("PublishFailed");
            publishFailedStatus.GetProperty("eventCount").GetInt32().ShouldBe(1);

            JsonElement drainRecord = await ReadDrainRecordAsync(aggregateId, messageId);
            GetString(drainRecord, "correlationId").ShouldBe(correlationId);
            GetInt64(drainRecord, "startSequence").ShouldBe(1);
            GetInt64(drainRecord, "endSequence").ShouldBe(1);
            GetInt32(drainRecord, "eventCount").ShouldBe(1);
            GetString(drainRecord, "commandType").ShouldBe("IncrementCounter");
            // retryCount may be >= 0: with InitialDrainDelay=1s the drain reminder can fire
            // between PublishFailed terminal-status poll and this read. At-least-once drain
            // semantics make any non-negative count valid; the assertion below proves the
            // counter is bounded and not pathologically growing.
            GetInt32(drainRecord, "retryCount").ShouldBeGreaterThanOrEqualTo(0);
            GetInt32(drainRecord, "retryCount").ShouldBeLessThan(20);
            string? failureReason = GetString(drainRecord, "lastFailureReason");
            _ = failureReason.ShouldNotBeNull();
            failureReason.ShouldContain("Configured test publish fault");

            TryDeleteFaultFile();

            JsonElement completedStatus = await PollUntilStatusAsync(messageId, "tenant-a", "Completed", RecoveryTimeout)
                .ConfigureAwait(true);
            completedStatus.GetProperty("eventCount").GetInt32().ShouldBe(1);

            JsonElement[] events = await WaitForSubscriberEventsAsync(correlationId, expectedCount: 1,
                extraCondition: entries => entries.Any(item => IsCallback(item, HttpStatusCode.OK)));
            events.Select(e => e.GetProperty("sequenceNumber").GetString()).ShouldContain("1");
            events.ShouldAllBe(e => e.GetProperty("correlationId").GetString() == correlationId);

            DrainRecordPresence absence = await CheckDrainRecordAbsentAsync(aggregateId, messageId);
            absence.ShouldBe(DrainRecordPresence.Absent, $"drain record should be removed after successful recovery publish (probe outcome: {absence})");
        }
        finally {
            TryDeleteFaultFile();
        }
    }

    private async Task<JsonElement[]> WaitForSubscriberEventsAsync(string correlationId, int expectedCount,
        Func<JsonElement[], bool>? extraCondition = null) {
        DateTimeOffset deadline = DateTimeOffset.UtcNow.Add(SubscriberTimeout);
        JsonElement[] lastEvents = [];

        while (DateTimeOffset.UtcNow < deadline) {
            lastEvents = await GetSubscriberEventsAsync(correlationId).ConfigureAwait(false);
            if (lastEvents.Length >= expectedCount && (extraCondition is null || extraCondition(lastEvents))) {
                return lastEvents;
            }

            await Task.Delay(TimeSpan.FromMilliseconds(250)).ConfigureAwait(false);
        }

        throw new TimeoutException(
            $"Subscriber did not receive {expectedCount} event(s) for correlation id {correlationId}. Last count: {lastEvents.Length}.");
    }

    private async Task<JsonElement[]> GetSubscriberEventsAsync(string correlationId) {
        using HttpResponseMessage response = await _fixture.SubscriberClient
            .GetAsync($"/events?correlationId={Uri.EscapeDataString(correlationId)}")
            .ConfigureAwait(false);
        _ = response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<JsonElement[]>().ConfigureAwait(false) ?? [];
    }

    private async Task<JsonElement> PollUntilStatusAsync(
        string messageId,
        string tenant,
        string expectedStatus,
        TimeSpan timeout) {
        string token = TestJwtTokenGenerator.GenerateToken(
            tenants: [tenant],
            domains: ["counter"],
            permissions: ["command:query"]);

        DateTimeOffset deadline = DateTimeOffset.UtcNow.Add(timeout);
        JsonElement lastStatus = default;
        HttpStatusCode lastCode = default;

        while (DateTimeOffset.UtcNow < deadline) {
            using var statusRequest = new HttpRequestMessage(HttpMethod.Get, $"/api/v1/commands/status/{Uri.EscapeDataString(messageId)}");
            statusRequest.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
            statusRequest.Headers.Add("X-Hexalith-Tenant", tenant);

            using HttpResponseMessage statusResponse = await _fixture.EventStoreClient.SendAsync(statusRequest).ConfigureAwait(false);
            lastCode = statusResponse.StatusCode;
            if (statusResponse.StatusCode == HttpStatusCode.OK) {
                lastStatus = await statusResponse.Content.ReadFromJsonAsync<JsonElement>().ConfigureAwait(false);
                if (lastStatus.GetProperty("status").GetString() == expectedStatus) {
                    return lastStatus;
                }
            }

            await Task.Delay(TimeSpan.FromMilliseconds(500)).ConfigureAwait(false);
        }

        throw new TimeoutException(
            $"Command {messageId} did not reach {expectedStatus} within {timeout}. Last HTTP {(int)lastCode}, last body: {lastStatus}.");
    }

    private async Task<JsonElement> ReadDrainRecordAsync(string aggregateId, string correlationId) {
        JsonElement? record = await TryReadDrainRecordAsync(aggregateId, correlationId).ConfigureAwait(false);
        return record ?? throw new ShouldAssertException($"Expected drain record for {correlationId}.");
    }

    private Task<JsonElement?> TryReadDrainRecordAsync(string aggregateId, string messageId)
        => TryReadPersistedJsonAsync(BuildDrainKey(aggregateId, messageId));

    private async Task<JsonElement?> TryReadPersistedJsonAsync(string key, IDatabase? database = null) {
        IDatabase db = database ?? _fixture.RedisDatabase;

        // DAPR Redis state-store actor records can be stored either as plain string keys or as
        // hashes (depending on DAPR version / cluster topology). Try string first, then hash.
        // If the key is genuinely absent both probes return IsNull; any other failure is allowed
        // to surface so we never collapse "read failure" into "key absent" (R2-A6).
        RedisValue stringValue;
        try {
            stringValue = await db.StringGetAsync(key).ConfigureAwait(false);
        }
        catch (RedisServerException ex) when (ex.Message.StartsWith("WRONGTYPE", StringComparison.Ordinal)) {
            stringValue = RedisValue.Null;
        }

        if (!stringValue.IsNull) {
            return ParseJson(stringValue!);
        }

        RedisValue hashValue = await db.HashGetAsync(key, "data").ConfigureAwait(false);
        return hashValue.IsNull ? null : ParseJson(hashValue!);

        static JsonElement ParseJson(string json) {
            using var document = JsonDocument.Parse(json);
            return document.RootElement.Clone();
        }
    }

    private static bool IsCallback(JsonElement item, HttpStatusCode status)
        => GetInt32(item, "statusCode") == (int)status;

    private async Task<DrainRecordPresence> CheckDrainRecordAbsentAsync(string aggregateId, string correlationId) {
        string key = BuildDrainKey(aggregateId, correlationId);
        IDatabase db = _fixture.RedisDatabase;
        try {
            bool keyExists = await db.KeyExistsAsync(key).ConfigureAwait(false);
            return keyExists ? DrainRecordPresence.Present : DrainRecordPresence.Absent;
        }
        catch (RedisException) {
            return DrainRecordPresence.ProbeFailed;
        }
    }

    private string BuildDrainKey(string aggregateId, string correlationId) {
        string actorId = $"tenant-a:counter:{aggregateId}";
        return $"eventstore||{_fixture.AggregateActorTypeName}||{actorId}||drain:{correlationId}";
    }

    private void TryWriteFaultFile() {
        Exception? lastError = null;
        for (int attempt = 0; attempt < 5; attempt++) {
            try {
                File.WriteAllText(_fixture.FaultFilePath, "fault");
                return;
            }
            catch (IOException ex) {
                lastError = ex;
            }
            catch (UnauthorizedAccessException ex) {
                lastError = ex;
            }

            Thread.Sleep(50);
        }

        throw new InvalidOperationException(
            $"Failed to write fault file at {_fixture.FaultFilePath} after retries.", lastError);
    }

    private void TryDeleteFaultFile() {
        for (int attempt = 0; attempt < 5; attempt++) {
            try {
                if (!File.Exists(_fixture.FaultFilePath)) {
                    return;
                }

                File.Delete(_fixture.FaultFilePath);
                return;
            }
            catch (IOException) {
            }
            catch (UnauthorizedAccessException) {
            }

            Thread.Sleep(50);
        }
        // Ignore final failure: the fixture's TryDeleteFaultFile in DisposeAsync will retry,
        // and even if it lingers it only affects the next run if env vars also leak.
    }

    private static string? GetString(JsonElement element, string propertyName) {
        if (TryGetProperty(element, propertyName, out JsonElement property)) {
            return property.ValueKind == JsonValueKind.String ? property.GetString() : property.ToString();
        }

        return null;
    }

    private static int GetInt32(JsonElement element, string propertyName) {
        if (TryGetProperty(element, propertyName, out JsonElement property)) {
            return property.GetInt32();
        }

        throw new InvalidOperationException($"Property '{propertyName}' was not found.");
    }

    private static long GetInt64(JsonElement element, string propertyName) {
        if (TryGetProperty(element, propertyName, out JsonElement property)) {
            return property.GetInt64();
        }

        throw new InvalidOperationException($"Property '{propertyName}' was not found.");
    }

    private static bool TryGetProperty(JsonElement element, string propertyName, out JsonElement value) {
        if (element.ValueKind == JsonValueKind.Object && element.TryGetProperty(propertyName, out value)) {
            return true;
        }

        if (string.IsNullOrEmpty(propertyName)) {
            value = default;
            return false;
        }

        string pascalName = char.ToUpperInvariant(propertyName[0]) + propertyName[1..];
        if (element.ValueKind == JsonValueKind.Object && element.TryGetProperty(pascalName, out value)) {
            return true;
        }

        value = default;
        return false;
    }

    private enum DrainRecordPresence {
        Absent,
        Present,
        ProbeFailed,
    }
}
