using System.Text.Json;

using Dapr.Client;

using Hexalith.Commons.UniqueIds;
using Hexalith.EventStore.Client.Subscriptions;
using Hexalith.EventStore.DomainService;
using Hexalith.EventStore.Sample.Counter.Events;
using Hexalith.EventStore.Server.LiveSidecar.Tests.Fixtures;

using Shouldly;

namespace Hexalith.EventStore.Server.LiveSidecar.Tests.Integration;

/// <summary>Exercises two real Redis pub/sub callbacks using the same message ID with independent content.</summary>
[Collection("DaprTestContainer")]
[Trait("Category", "LiveSidecar")]
public sealed class DomainSubscriptionLiveSidecarTests(DaprTestContainerFixture fixture)
{
    /// <summary>Verifies callback routing, retry and durable deduplication through a host and sidecar restart.</summary>
    [Fact]
    public async Task BrokerDeliversTwoDomainsAndRetainsScopedMarkersAcrossRestart()
    {
        string id = UniqueIdHelper.GenerateSortableUniqueStringId();
        var probe = new LiveDomainSubscriptions(id);
        fixture.Subscriptions = probe;
        try
        {
            await fixture.RestartHostAndSidecarAsync();
            using DaprClient client = new DaprClientBuilder()
                .UseHttpEndpoint(fixture.DaprHttpEndpoint)
                .UseGrpcEndpoint(fixture.DaprGrpcEndpoint)
                .Build();
            var work = new EventStoreDomainEventEnvelope(id, "parent", "tenant-a", typeof(CounterIncremented).FullName!,
                1, DateTimeOffset.UtcNow, "corr", "json", "{}"u8.ToArray()) { Domain = "work" };
            var tree = work with { Domain = "work-tree", AggregateId = "registry", EventTypeName = typeof(CounterReset).FullName! };

            await PublishAsync(work);
            (await probe.NextAsync()).ShouldBe(("/work/events", 200));
            await PublishAsync(tree);
            (await probe.NextAsync()).ShouldBe(("/work-tree/events", 500));
            (await probe.NextAsync()).ShouldBe(("/work-tree/events", 200));
            probe.Attempts.ShouldBe((1, 2));
            EventStoreDomainEventMarkerRecord first = await ReadMarkerAsync(work);
            EventStoreDomainEventMarkerRecord second = await ReadMarkerAsync(tree);
            first.Fence.ShouldNotBe(second.Fence);

            await fixture.RestartHostAndSidecarAsync();
            await PublishAsync(work);
            (await probe.NextAsync()).ShouldBe(("/work/events", 200));
            await PublishAsync(tree);
            (await probe.NextAsync()).ShouldBe(("/work-tree/events", 200));
            probe.Attempts.ShouldBe((1, 2));
            probe.Completed.ShouldBe([
                new EventStoreSubscriptionProcessed("work.events", "/work/events", "tenant-a"),
                new EventStoreSubscriptionProcessed("work-tree.events", "/work-tree/events", "tenant-a"),
            ]);
            (await ReadMarkerAsync(work)).ShouldBe(first);
            (await ReadMarkerAsync(tree)).ShouldBe(second);

            string? evidence = Environment.GetEnvironmentVariable("EVENTSTORE_WORKS_REGISTRY_EVIDENCE_DIRECTORY");
            if (evidence is not null)
            {
                await File.WriteAllTextAsync(Path.Combine(evidence, "subscriber-marker-assertions.json"),
                    JsonSerializer.Serialize(new
                    {
                        completed = probe.Completed,
                        sharedMessageId = true,
                        work = new { attempts = probe.Attempts.Work, markerSha256 = MarkerHash(first) },
                        workTree = new { attempts = probe.Attempts.Tree, markerSha256 = MarkerHash(second) },
                        distinctFences = true,
                        markersUnchangedAcrossHostAndSidecarRestart = true,
                    }, new JsonSerializerOptions { WriteIndented = true }), TestContext.Current.CancellationToken);
            }

            static string MarkerHash(EventStoreDomainEventMarkerRecord record)
                => EventStorePayloadFingerprint.Compute(JsonSerializer.SerializeToUtf8Bytes(record));

            Task PublishAsync(EventStoreDomainEventEnvelope envelope)
                => client.PublishEventAsync("pubsub", $"{envelope.Domain}.events", envelope, new Dictionary<string, string>
                {
                    ["cloudevent.type"] = envelope.EventTypeName,
                    ["cloudevent.source"] = $"hexalith-eventstore/{envelope.TenantId}/{envelope.Domain}",
                    ["cloudevent.id"] = envelope.MessageId,
                }, TestContext.Current.CancellationToken);

            async Task<EventStoreDomainEventMarkerRecord> ReadMarkerAsync(EventStoreDomainEventEnvelope envelope)
            {
                EventStoreDomainEventsOptions options = EventStoreDomainEventsOptions.ForDomain(envelope.Domain!);
                var marker = (await client.GetStateAsync<EventStoreDomainEventMarkerRecord>(options.MarkerStateStoreName,
                    MarkerKey(options), ConsistencyMode.Strong)).ShouldNotBeNull();
                marker.State.ShouldBe(EventStoreDomainEventMarkerState.Completed);
                marker.Fingerprint.ShouldBe(EventStorePayloadFingerprint.ComputeDelivery(envelope));
                marker.Fence.ShouldNotBe(Guid.Empty);
                return marker;
            }
        }
        finally
        {
            try
            {
                using DaprClient cleanup = new DaprClientBuilder()
                    .UseHttpEndpoint(fixture.DaprHttpEndpoint)
                    .UseGrpcEndpoint(fixture.DaprGrpcEndpoint)
                    .Build();
                foreach (string domain in new[] { "work", "work-tree" })
                {
                    EventStoreDomainEventsOptions options = EventStoreDomainEventsOptions.ForDomain(domain);
                    await cleanup.DeleteStateAsync(options.MarkerStateStoreName, MarkerKey(options));
                }
            }
            catch (Exception)
            {
                // Best-effort cleanup; always clear fixture overrides and restart below.
            }

            fixture.Subscriptions = null;
            await fixture.RestartHostAndSidecarAsync();
        }

        string MarkerKey(EventStoreDomainEventsOptions options)
        {
            string hash = EventStorePayloadFingerprint.Compute(JsonSerializer.SerializeToUtf8Bytes(
                new[] { fixture.AppId, options.PubSubName, options.TopicName, options.SubscriptionRoute }));
            return $"{options.MarkerKeyPrefix}v2:{hash}:{id}";
        }
    }
}
