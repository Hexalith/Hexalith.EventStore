using Hexalith.EventStore.Client.Subscriptions;
using Hexalith.EventStore.Contracts.Events;

using Shouldly;

namespace Hexalith.EventStore.Client.Tests.Subscriptions;

public sealed class EventStorePayloadFingerprintTests
{
    private static readonly EventStoreDomainEventEnvelope s_envelope = new("01ARZ3NDEKTSV4RRFFQ69G5FAV",
        "order-1", "demo", "OrderPlaced", 1, DateTimeOffset.UnixEpoch, "correlation-1", "json", [1, 2, 3])
        { Domain = "orders" };

    [Fact]
    public void ComputeDelivery_BindsNonPayloadMetadata()
    {
        EventStoreDomainEventEnvelope original = s_envelope;
        EventStoreDomainEventEnvelope[] changedEnvelopes =
        [
            original with { MessageId = "01ARZ3NDEKTSV4RRFFQ69G5FAW" },
            original with { TenantId = "other" },
            original with { Domain = "other" },
            original with { AggregateId = "order-2" },
            original with { AggregateType = "order" },
            original with { EventTypeName = "OrderCanceled" },
            original with { SequenceNumber = 2 },
            original with { GlobalPosition = 3 },
            original with { Timestamp = original.Timestamp.AddTicks(1) },
            original with { CorrelationId = "correlation-2" },
            original with { CausationId = "causation-2" },
            original with { UserId = "subject" },
            original with { DomainServiceVersion = "1" },
            original with { MetadataVersion = 2 },
            original with { PayloadVersion = 2 },
            original with { SerializationFormat = "binary" },
            original with { ReadableExtensions = new Dictionary<string, string>(StringComparer.Ordinal) { ["hint"] = "value" } },
        ];

        string fingerprint = EventStorePayloadFingerprint.ComputeDelivery(original);
        changedEnvelopes.ShouldAllBe(envelope => EventStorePayloadFingerprint.ComputeDelivery(envelope) != fingerprint);
    }

    [Fact]
    public void ComputeDelivery_NormalizesTimestampVersionsAndExtensionOrder()
    {
        EventStoreDomainEventEnvelope first = s_envelope with
        {
            ReadableExtensions = new Dictionary<string, string>(StringComparer.Ordinal) { ["a"] = "first", ["b"] = "second" },
        };
        EventStoreDomainEventEnvelope equivalent = first with
        {
            Timestamp = first.Timestamp.ToOffset(TimeSpan.FromHours(-5)),
            MetadataVersion = 1,
            PayloadVersion = 1,
            ReadableExtensions = new Dictionary<string, string>(StringComparer.Ordinal) { ["b"] = "second", ["a"] = "first" },
        };

        EventStorePayloadFingerprint.ComputeDelivery(equivalent).ShouldBe(EventStorePayloadFingerprint.ComputeDelivery(first));
        EventStorePayloadFingerprint.ComputeDelivery(s_envelope with { Payload = null! })
            .ShouldNotBe(EventStorePayloadFingerprint.ComputeDelivery(s_envelope with { Payload = [] }));
    }

    [Theory]
    [InlineData("digest")]
    [InlineData("payload")]
    [InlineData("claim")]
    [InlineData("signature")]
    public void ComputeDelivery_HashesEveryVerifiedEffectiveEventByteArray(string changed)
    {
        static VerifiedEffectiveEventView View(byte[] digest, byte[] payload, byte[] claim, byte[] signature)
            => new(1, digest, "orders-placed", 1, "json", payload, claim, "route-key", signature);

        var storedDigest = new byte[32];
        byte[] effectivePayload = [10, 20];
        byte[] routeClaim = [30, 40];
        var routeSignature = new byte[64];
        EventStoreDomainEventEnvelope original = s_envelope with
        {
            VerifiedEffectiveEvent = View(storedDigest, effectivePayload, routeClaim, routeSignature),
        };
        string fingerprint = EventStorePayloadFingerprint.ComputeDelivery(original);
        // The preimage uses lowercase SHA-256 text for all four arrays, not their JSON base64 representation.
        fingerprint.ShouldBe("c2232ce7d15513e5d7705dafdd19025323863c8a3777deae4b500a92c8f58d31");

        byte[] mutated = changed switch
        {
            "digest" => storedDigest,
            "payload" => effectivePayload,
            "claim" => routeClaim,
            "signature" => routeSignature,
            _ => throw new ArgumentOutOfRangeException(nameof(changed)),
        };
        mutated[0] ^= 1;
        EventStorePayloadFingerprint.ComputeDelivery(original with
        {
            VerifiedEffectiveEvent = View(storedDigest, effectivePayload, routeClaim, routeSignature),
        }).ShouldNotBe(fingerprint);
    }
}
