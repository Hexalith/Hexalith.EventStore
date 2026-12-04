using Hexalith.EventStore.Client.Subscriptions;

using Shouldly;

namespace Hexalith.EventStore.Client.Tests.Subscriptions;

public sealed class EventStoreSubscriberDeliveryTests
{
    private const string MessageId = "01ARZ3NDEKTSV4RRFFQ69G5FAV";

    [Theory]
    [InlineData("id")]
    [InlineData("source")]
    [InlineData("envelope")]
    [InlineData("domain")]
    [InlineData("payload")]
    [InlineData("timestamp")]
    [InlineData("sequence")]
    [InlineData("message-id")]
    [InlineData("component")]
    [InlineData("topic")]
    [InlineData("route")]
    [InlineData("app")]
    public void IsValid_RejectsAmbiguousIdentity(string invalidField)
    {
        var envelope = new EventStoreDomainEventEnvelope(MessageId, "order-1", "demo", "OrderPlaced",
            1, DateTimeOffset.UnixEpoch, "correlation-1", "json", "{}"u8.ToArray()) { Domain = "orders" };
        var delivery = new EventStoreSubscriberDelivery("pubsub", "orders.events", "/orders/events",
            "hexalith-eventstore/demo/orders", MessageId, envelope);
        delivery.IsValid().ShouldBeTrue();
        (delivery with { SubscriberAppId = "orders-subscriber" }).IsValid().ShouldBeTrue();

        EventStoreSubscriberDelivery invalid = invalidField switch
        {
            "id" => delivery with { Id = "01ARZ3NDEKTSV4RRFFQ69G5FAW" },
            "source" => delivery with { Source = "hexalith-eventstore/other/orders" },
            "envelope" => delivery with { Envelope = null! },
            "domain" => delivery with { Envelope = envelope with { Domain = null } },
            "payload" => delivery with { Envelope = envelope with { Payload = null! } },
            "timestamp" => delivery with { Envelope = envelope with { Timestamp = default } },
            "sequence" => delivery with { Envelope = envelope with { SequenceNumber = 0 } },
            "message-id" => delivery with { Id = "invalid", Envelope = envelope with { MessageId = "invalid" } },
            "component" => delivery with { PubSubName = " " },
            "topic" => delivery with { TopicName = null! },
            "route" => delivery with { SubscriptionRoute = string.Empty },
            "app" => delivery with { SubscriberAppId = "\t" },
            _ => throw new ArgumentOutOfRangeException(nameof(invalidField)),
        };

        invalid.IsValid().ShouldBeFalse();
    }
}
