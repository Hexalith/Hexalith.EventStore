using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

using Hexalith.EventStore.Client.Projections;
using Hexalith.EventStore.Contracts.Projections;
using Hexalith.EventStore.Testing.Fakes;

using Microsoft.Extensions.DependencyInjection;

using Shouldly;

namespace Hexalith.EventStore.DomainService.Tests;

/// <summary>
/// Regression tests verifying incremental event-count and decoded-byte admission in
/// <see cref="DomainProjectionRebuildTransport"/> before full array materialization.
/// </summary>
public sealed class DomainProjectionRebuildTransportTests
{
    private static readonly DomainProjectionIdentityOptions s_identity = new()
    {
        AppId = "widget-service",
        ServiceVersion = "v1",
    };

    private static readonly string s_fingerprint = ProjectionRouteCatalogFingerprint.Compute(
        s_identity.AppId,
        s_identity.ServiceVersion,
        [new("widget", "detail")]);

    /// <summary>
    /// Verifies that a multi-part transport exceeding <see cref="ProjectionDispatchOptions.MaxRebuildEventCount"/>
    /// fails closed immediately before reading subsequent parts or materializing the full array.
    /// </summary>
    [Fact]
    public async Task ResolveAsync_EventCountExceedingMax_FailsClosedBeforeReadingLaterParts()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        var inner = new InMemoryReadModelStore();
        var tracking = new TrackingReadModelStore(inner);
        var handler = new NonStreamedRebuildHandler();
        using ServiceProvider services = BuildProvider(tracking, handler);
        var options = new ProjectionDispatchOptions { MaxRebuildEventCount = 2 };

        // Part 0 already holds three complete events (exceeding MaxRebuildEventCount = 2);
        // parts 1 and 2 hold additional events and must never be fetched.
        ProjectionEventDto[] allEvents =
        [
            CreateEvent(1, [1, 2, 3]),
            CreateEvent(2, [4, 5, 6]),
            CreateEvent(3, [7, 8, 9]),
            CreateEvent(4, [10, 11, 12]),
            CreateEvent(5, [13, 14, 15]),
        ];
        byte[] part0 = Encoding.UTF8.GetBytes(
            "[" + SerializeEvent(allEvents[0]) + "," + SerializeEvent(allEvents[1]) + "," + SerializeEvent(allEvents[2]) + ",");
        byte[] part1 = Encoding.UTF8.GetBytes(SerializeEvent(allEvents[3]) + ",");
        byte[] part2 = Encoding.UTF8.GetBytes(SerializeEvent(allEvents[4]) + "]");

        ProjectionDispatchRequest header = await StorePartsAsync(
            services,
            options,
            [part0, part1, part2],
            headSequence: allEvents.Length,
            ct);
        tracking.ResetReads();

        ProjectionDispatchValidationException exception = await Should.ThrowAsync<ProjectionDispatchValidationException>(
            () => DomainProjectionRebuildTransport.ResolveAsync(services, header, options, s_identity, ct));

        exception.ReasonCode.ShouldBe(ProjectionDispatchReasonCodes.MalformedOutcome);
        tracking.GetKeys.ShouldBe([DomainProjectionRebuildTransport.Key(header, 0)]);
    }

    /// <summary>
    /// Verifies that when events are spread one per part, exceeding <see cref="ProjectionDispatchOptions.MaxRebuildEventCount"/>
    /// aborts on element <c>MaxRebuildEventCount + 1</c> without fetching remaining parts.
    /// </summary>
    [Fact]
    public async Task ResolveAsync_EventCountSpreadAcrossParts_StopsAtOverflowElementWithoutReadingTailParts()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        var inner = new InMemoryReadModelStore();
        var tracking = new TrackingReadModelStore(inner);
        var handler = new NonStreamedRebuildHandler();
        using ServiceProvider services = BuildProvider(tracking, handler);
        var options = new ProjectionDispatchOptions { MaxRebuildEventCount = 2 };

        byte[][] parts =
        [
            Encoding.UTF8.GetBytes("[" + SerializeEvent(CreateEvent(1, [1]))),
            Encoding.UTF8.GetBytes("," + SerializeEvent(CreateEvent(2, [2]))),
            Encoding.UTF8.GetBytes("," + SerializeEvent(CreateEvent(3, [3]))),
            Encoding.UTF8.GetBytes("," + SerializeEvent(CreateEvent(4, [4]))),
            Encoding.UTF8.GetBytes("," + SerializeEvent(CreateEvent(5, [5])) + "]"),
        ];

        ProjectionDispatchRequest header = await StorePartsAsync(services, options, parts, headSequence: 5, ct);
        tracking.ResetReads();

        ProjectionDispatchValidationException exception = await Should.ThrowAsync<ProjectionDispatchValidationException>(
            () => DomainProjectionRebuildTransport.ResolveAsync(services, header, options, s_identity, ct));

        exception.ReasonCode.ShouldBe(ProjectionDispatchReasonCodes.MalformedOutcome);
        tracking.GetKeys.ShouldBe(
        [
            DomainProjectionRebuildTransport.Key(header, 0),
            DomainProjectionRebuildTransport.Key(header, 1),
            DomainProjectionRebuildTransport.Key(header, 2),
        ]);
    }

    /// <summary>
    /// Verifies that a multi-part transport at exact <see cref="ProjectionDispatchOptions.MaxRebuildEventCount"/>
    /// and exact <see cref="ProjectionDispatchOptions.MaxRebuildDecodedBytes"/> succeeds and verifies digest.
    /// </summary>
    [Fact]
    public async Task ResolveAsync_ExactEventCountAndDecodedBytesBoundary_SucceedsAndVerifiesDigest()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        var inner = new InMemoryReadModelStore();
        var tracking = new TrackingReadModelStore(inner);
        var handler = new NonStreamedRebuildHandler();
        using ServiceProvider services = BuildProvider(tracking, handler);

        ProjectionEventDto[] events =
        [
            CreateEvent(1, new byte[64]),
            CreateEvent(2, new byte[96]),
            CreateEvent(3, new byte[32]),
        ];
        long exactDecodedBytes = events.Sum(DomainProjectionRebuildTransport.MeasureDecodedBytes);
        var options = new ProjectionDispatchOptions
        {
            MaxRebuildEventCount = 3,
            MaxRebuildDecodedBytes = exactDecodedBytes,
        };

        byte[] fullJson = JsonSerializer.SerializeToUtf8Bytes(events, JsonSerializerOptions.Web);
        int split1 = fullJson.Length / 3;
        int split2 = (fullJson.Length * 2) / 3;
        byte[][] parts =
        [
            fullJson[..split1],
            fullJson[split1..split2],
            fullJson[split2..],
        ];

        ProjectionDispatchRequest header = await StorePartsAsync(services, options, parts, headSequence: 3, ct);
        tracking.ResetReads();

        ProjectionDispatchRequest resolved = await DomainProjectionRebuildTransport.ResolveAsync(
            services, header, options, s_identity, ct);

        resolved.RebuildTransport.ShouldBeNull();
        resolved.Request.Events.Length.ShouldBe(3);
        resolved.Request.Events.Select(static item => item.SequenceNumber).ShouldBe([1, 2, 3]);
        resolved.Request.Events[0].Payload.Length.ShouldBe(64);
        resolved.Request.Events[1].Payload.Length.ShouldBe(96);
        resolved.Request.Events[2].Payload.Length.ShouldBe(32);
        tracking.GetKeys.Count.ShouldBe(3);
    }

    /// <summary>
    /// Verifies that exceeding <see cref="ProjectionDispatchOptions.MaxRebuildDecodedBytes"/> by even one byte
    /// fails closed incrementally before reading remaining parts.
    /// </summary>
    [Fact]
    public async Task ResolveAsync_CumulativeDecodedBytesExceedingMax_FailsClosedBeforeReadingLaterParts()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        var inner = new InMemoryReadModelStore();
        var tracking = new TrackingReadModelStore(inner);
        var handler = new NonStreamedRebuildHandler();
        using ServiceProvider services = BuildProvider(tracking, handler);

        ProjectionEventDto event1 = CreateEvent(1, new byte[120]);
        ProjectionEventDto event2 = CreateEvent(2, new byte[120]);
        ProjectionEventDto event3 = CreateEvent(3, new byte[120]);
        long limitForTwoMinusOne = DomainProjectionRebuildTransport.MeasureDecodedBytes(event1)
            + DomainProjectionRebuildTransport.MeasureDecodedBytes(event2)
            - 1;

        var options = new ProjectionDispatchOptions
        {
            MaxRebuildEventCount = 10,
            MaxRebuildDecodedBytes = limitForTwoMinusOne,
        };

        // Part 0 holds event 1 and event 2 (exceeding decoded byte budget by 1 byte);
        // parts 1 and 2 hold additional events and must never be fetched.
        byte[][] parts =
        [
            Encoding.UTF8.GetBytes("[" + SerializeEvent(event1) + "," + SerializeEvent(event2) + ","),
            Encoding.UTF8.GetBytes(SerializeEvent(event3) + ","),
            Encoding.UTF8.GetBytes(SerializeEvent(CreateEvent(4, new byte[10])) + "]"),
        ];

        ProjectionDispatchRequest header = await StorePartsAsync(services, options, parts, headSequence: 4, ct);
        tracking.ResetReads();

        ProjectionDispatchValidationException exception = await Should.ThrowAsync<ProjectionDispatchValidationException>(
            () => DomainProjectionRebuildTransport.ResolveAsync(services, header, options, s_identity, ct));

        exception.ReasonCode.ShouldBe(ProjectionDispatchReasonCodes.MalformedOutcome);
        tracking.GetKeys.ShouldBe([DomainProjectionRebuildTransport.Key(header, 0)]);
    }

    /// <summary>
    /// Verifies that a multi-part stream whose raw wire bytes exceed the wire ceiling for the configured
    /// decoded-byte budget (such as a single huge payload or whitespace bomb) is rejected on the first
    /// overflowing part before deserialization or reading later parts.
    /// </summary>
    [Theory]
    [InlineData("huge-single-payload")]
    [InlineData("whitespace-bomb")]
    [InlineData("ignored-property-bomb")]
    public async Task ResolveAsync_OversizedRawWireStream_FailsClosedOnPartZeroWithoutReadingLaterParts(string scenario)
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        var inner = new InMemoryReadModelStore();
        var tracking = new TrackingReadModelStore(inner);
        var handler = new NonStreamedRebuildHandler();
        using ServiceProvider services = BuildProvider(tracking, handler);
        var options = new ProjectionDispatchOptions
        {
            MaxRebuildEventCount = 4,
            MaxRebuildDecodedBytes = 1024,
        };

        long wireCeiling = DomainProjectionRebuildTransport.ComputeMaxResolveWireBytes(options);
        int oversizedPartLength = checked((int)wireCeiling + 1024);
        byte[] part0;
        byte[] part1;
        switch (scenario)
        {
            case "huge-single-payload":
            {
                byte[] full = JsonSerializer.SerializeToUtf8Bytes(
                    new[] { CreateEvent(1, new byte[oversizedPartLength]) },
                    JsonSerializerOptions.Web);
                part0 = full[..oversizedPartLength];
                part1 = full[oversizedPartLength..];
                break;
            }

            case "whitespace-bomb":
            {
                part0 = Encoding.UTF8.GetBytes("[" + new string(' ', oversizedPartLength - 1));
                part1 = Encoding.UTF8.GetBytes("]");
                break;
            }

            default:
            {
                part0 = Encoding.UTF8.GetBytes(
                    "[{\"eventTypeName\":\"event\",\"payload\":\"\",\"serializationFormat\":\"json\",\"sequenceNumber\":1,\"timestamp\":\"1970-01-01T00:00:00+00:00\",\"correlationId\":\"corr\",\"ignored\":\""
                    + new string('x', oversizedPartLength));
                part1 = Encoding.UTF8.GetBytes("\"}]");
                break;
            }
        }

        ProjectionDispatchRequest header = await StorePartsAsync(services, options, [part0, part1], headSequence: 1, ct);
        tracking.ResetReads();

        ProjectionDispatchValidationException exception = await Should.ThrowAsync<ProjectionDispatchValidationException>(
            () => DomainProjectionRebuildTransport.ResolveAsync(services, header, options, s_identity, ct));

        exception.ReasonCode.ShouldBe(ProjectionDispatchReasonCodes.MalformedOutcome);
        tracking.GetKeys.ShouldBe([DomainProjectionRebuildTransport.Key(header, 0)]);
    }

    /// <summary>
    /// Verifies that decoded-byte admission also accounts for string metadata fields so empty payloads
    /// with oversized strings cannot bypass <see cref="ProjectionDispatchOptions.MaxRebuildDecodedBytes"/>.
    /// </summary>
    [Fact]
    public async Task ResolveAsync_OversizedStringMetadataWithEmptyPayload_FailsClosed()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        var inner = new InMemoryReadModelStore();
        var tracking = new TrackingReadModelStore(inner);
        var handler = new NonStreamedRebuildHandler();
        using ServiceProvider services = BuildProvider(tracking, handler);
        var options = new ProjectionDispatchOptions
        {
            MaxRebuildEventCount = 4,
            MaxRebuildDecodedBytes = 128,
        };

        ProjectionEventDto bloatedMetadata = new(
            "event",
            [],
            "json",
            1,
            DateTimeOffset.UnixEpoch,
            new string('c', 256),
            "msg-1");
        byte[] bytes = JsonSerializer.SerializeToUtf8Bytes(new[] { bloatedMetadata }, JsonSerializerOptions.Web);

        ProjectionDispatchRequest header = await StorePartsAsync(services, options, [bytes], headSequence: 1, ct);

        ProjectionDispatchValidationException exception = await Should.ThrowAsync<ProjectionDispatchValidationException>(
            () => DomainProjectionRebuildTransport.ResolveAsync(services, header, options, s_identity, ct));

        exception.ReasonCode.ShouldBe(ProjectionDispatchReasonCodes.MalformedOutcome);
    }

    /// <summary>
    /// Verifies that declaring more transport parts than the maximum admitted wire bytes fails closed
    /// before fetching even part 0.
    /// </summary>
    [Fact]
    public async Task ResolveAsync_PartCountExceedingWireCeiling_FailsClosedBeforeReadingAnyPart()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        var inner = new InMemoryReadModelStore();
        var tracking = new TrackingReadModelStore(inner);
        var handler = new NonStreamedRebuildHandler();
        using ServiceProvider services = BuildProvider(tracking, handler);
        var options = new ProjectionDispatchOptions
        {
            MaxRebuildEventCount = 1,
            MaxRebuildDecodedBytes = 64,
        };

        int excessiveParts = checked((int)DomainProjectionRebuildTransport.ComputeMaxResolveWireBytes(options) + 1);
        var header = new ProjectionDispatchRequest(
            new ProjectionRequest("tenant-a", "widget", "owner", []) { RebuildSourceHeadSequence = 1 },
            ["detail"],
            "too-many-parts",
            s_fingerprint)
        {
            RebuildTransport = new ProjectionRebuildTransportReference(excessiveParts, new string('A', 64)),
        };

        ProjectionDispatchValidationException exception = await Should.ThrowAsync<ProjectionDispatchValidationException>(
            () => DomainProjectionRebuildTransport.ResolveAsync(services, header, options, s_identity, ct));

        exception.ReasonCode.ShouldBe(ProjectionDispatchReasonCodes.MalformedOutcome);
        tracking.GetKeys.ShouldBeEmpty();
    }

    /// <summary>
    /// Verifies that a digest mismatch on an otherwise valid, within-bounds multi-part stream
    /// still fails closed with <see cref="ProjectionDispatchReasonCodes.DeliveryIdentityConflict"/>.
    /// </summary>
    [Fact]
    public async Task ResolveAsync_DigestMismatchWithinBounds_FailsClosedWithDeliveryIdentityConflict()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        var inner = new InMemoryReadModelStore();
        var tracking = new TrackingReadModelStore(inner);
        var handler = new NonStreamedRebuildHandler();
        using ServiceProvider services = BuildProvider(tracking, handler);
        var options = new ProjectionDispatchOptions
        {
            MaxRebuildEventCount = 4,
            MaxRebuildDecodedBytes = 4096,
        };

        ProjectionEventDto[] events = [CreateEvent(1, [1, 2, 3]), CreateEvent(2, [4, 5, 6])];
        byte[] fullJson = JsonSerializer.SerializeToUtf8Bytes(events, JsonSerializerOptions.Web);
        int mid = fullJson.Length / 2;
        byte[][] parts = [fullJson[..mid], fullJson[mid..]];

        string wrongDigest = new('F', 64);
        var header = new ProjectionDispatchRequest(
            new ProjectionRequest("tenant-a", "widget", "owner", []) { RebuildSourceHeadSequence = 2 },
            ["detail"],
            "digest-mismatch",
            s_fingerprint)
        {
            RebuildTransport = new ProjectionRebuildTransportReference(parts.Length, wrongDigest),
        };
        for (int ordinal = 0; ordinal < parts.Length; ordinal++)
        {
            await DomainProjectionRebuildTransport.StoreAsync(
                services,
                new ProjectionRebuildTransportPartRequest(header, ordinal, parts[ordinal]),
                options,
                s_identity,
                ct);
        }

        ProjectionDispatchValidationException exception = await Should.ThrowAsync<ProjectionDispatchValidationException>(
            () => DomainProjectionRebuildTransport.ResolveAsync(services, header, options, s_identity, ct));

        exception.ReasonCode.ShouldBe(ProjectionDispatchReasonCodes.DeliveryIdentityConflict);
    }

    /// <summary>
    /// Verifies that an empty JSON array <c>[]</c> with matching digest resolves cleanly.
    /// </summary>
    [Fact]
    public async Task ResolveAsync_EmptyJsonArrayWithValidDigest_ReturnsEmptyEvents()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        var inner = new InMemoryReadModelStore();
        var handler = new NonStreamedRebuildHandler();
        using ServiceProvider services = BuildProvider(inner, handler);
        var options = new ProjectionDispatchOptions();

        byte[] payload = "[]"u8.ToArray();
        ProjectionDispatchRequest header = await StorePartsAsync(
            services,
            options,
            [payload],
            headSequence: 0,
            ct,
            erased: true);

        ProjectionDispatchRequest resolved = await DomainProjectionRebuildTransport.ResolveAsync(
            services, header, options, s_identity, ct);

        resolved.RebuildTransport.ShouldBeNull();
        resolved.Request.Events.ShouldBeEmpty();
    }

    /// <summary>
    /// Verifies that null JSON, non-array roots, null array elements, null payloads, malformed JSON,
    /// whitespace-only payloads, and trailing non-whitespace tokens all fail closed with
    /// <see cref="ProjectionDispatchReasonCodes.MalformedOutcome"/>.
    /// </summary>
    [Theory]
    [InlineData("null")]
    [InlineData("{}")]
    [InlineData("   ")]
    [InlineData("[null]")]
    [InlineData("[{\"eventTypeName\":\"event\",\"payload\":null,\"serializationFormat\":\"json\",\"sequenceNumber\":1,\"timestamp\":\"1970-01-01T00:00:00+00:00\",\"correlationId\":\"corr\"}]")]
    [InlineData("[{\"eventTypeName\":")]
    [InlineData("[] trailing")]
    [InlineData("[123]")]
    public async Task ResolveAsync_InvalidJsonPayloads_FailClosedWithMalformedOutcome(string rawJson)
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        var inner = new InMemoryReadModelStore();
        var handler = new NonStreamedRebuildHandler();
        using ServiceProvider services = BuildProvider(inner, handler);
        var options = new ProjectionDispatchOptions();

        byte[] bytes = Encoding.UTF8.GetBytes(rawJson);
        ProjectionDispatchRequest header = await StorePartsAsync(services, options, [bytes], headSequence: 0, ct);

        ProjectionDispatchValidationException exception = await Should.ThrowAsync<ProjectionDispatchValidationException>(
            () => DomainProjectionRebuildTransport.ResolveAsync(services, header, options, s_identity, ct));

        exception.ReasonCode.ShouldBe(ProjectionDispatchReasonCodes.MalformedOutcome);
    }

    /// <summary>
    /// Verifies that a JSON root of <c>null</c> in part 0 fails immediately before reading part 1,
    /// and that a trailing non-whitespace token in part 1 after <c>[]</c> in part 0 fails closed.
    /// </summary>
    [Fact]
    public async Task ResolveAsync_NullRootInPartZeroAndTrailingGarbageInPartOne_FailClosed()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        var inner = new InMemoryReadModelStore();
        var tracking = new TrackingReadModelStore(inner);
        var handler = new NonStreamedRebuildHandler();
        using ServiceProvider services = BuildProvider(tracking, handler);
        var options = new ProjectionDispatchOptions();

        ProjectionDispatchRequest nullHeader = await StorePartsAsync(
            services,
            options,
            ["null"u8.ToArray(), "   "u8.ToArray()],
            headSequence: 0,
            ct,
            dispatchId: "null-multipart");
        tracking.ResetReads();

        ProjectionDispatchValidationException nullException = await Should.ThrowAsync<ProjectionDispatchValidationException>(
            () => DomainProjectionRebuildTransport.ResolveAsync(services, nullHeader, options, s_identity, ct));
        nullException.ReasonCode.ShouldBe(ProjectionDispatchReasonCodes.MalformedOutcome);
        tracking.GetKeys.ShouldBe([DomainProjectionRebuildTransport.Key(nullHeader, 0)]);

        ProjectionDispatchRequest trailingHeader = await StorePartsAsync(
            services,
            options,
            ["[]"u8.ToArray(), " garbage"u8.ToArray()],
            headSequence: 0,
            ct,
            dispatchId: "trailing-multipart");

        ProjectionDispatchValidationException trailingException = await Should.ThrowAsync<ProjectionDispatchValidationException>(
            () => DomainProjectionRebuildTransport.ResolveAsync(services, trailingHeader, options, s_identity, ct));
        trailingException.ReasonCode.ShouldBe(ProjectionDispatchReasonCodes.MalformedOutcome);

        ProjectionDispatchRequest nullElementHeader = await StorePartsAsync(
            services,
            options,
            [
                Encoding.UTF8.GetBytes("[" + SerializeEvent(CreateEvent(1, [1])) + ",null,"),
                Encoding.UTF8.GetBytes(SerializeEvent(CreateEvent(2, [2])) + "]"),
            ],
            headSequence: 2,
            ct,
            dispatchId: "null-element-multipart");
        tracking.ResetReads();

        ProjectionDispatchValidationException nullElementException = await Should.ThrowAsync<ProjectionDispatchValidationException>(
            () => DomainProjectionRebuildTransport.ResolveAsync(services, nullElementHeader, options, s_identity, ct));
        nullElementException.ReasonCode.ShouldBe(ProjectionDispatchReasonCodes.MalformedOutcome);
        tracking.GetKeys.ShouldBe([DomainProjectionRebuildTransport.Key(nullElementHeader, 0)]);
    }

    /// <summary>
    /// Verifies that when raw wire bytes accumulate past the wire ceiling on an intermediate part,
    /// <see cref="DomainProjectionRebuildTransport.ResolveAsync"/> rejects immediately without fetching later parts.
    /// </summary>
    [Fact]
    public async Task ResolveAsync_WireCeilingExceededOnIntermediatePart_FailsClosedBeforeTailParts()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        var inner = new InMemoryReadModelStore();
        var tracking = new TrackingReadModelStore(inner);
        var handler = new NonStreamedRebuildHandler();
        using ServiceProvider services = BuildProvider(tracking, handler);
        var options = new ProjectionDispatchOptions
        {
            MaxRebuildEventCount = 4,
            MaxRebuildDecodedBytes = 1024,
        };

        long wireCeiling = DomainProjectionRebuildTransport.ComputeMaxResolveWireBytes(options);
        int partLength = checked((int)((wireCeiling / 2) + 512));
        byte[][] parts =
        [
            Encoding.UTF8.GetBytes("[" + new string(' ', partLength - 1)),
            Encoding.UTF8.GetBytes(new string(' ', partLength)),
            Encoding.UTF8.GetBytes("]"),
        ];

        ProjectionDispatchRequest header = await StorePartsAsync(
            services,
            options,
            parts,
            headSequence: 0,
            ct,
            dispatchId: "intermediate-wire-overflow",
            erased: true);
        tracking.ResetReads();

        ProjectionDispatchValidationException exception = await Should.ThrowAsync<ProjectionDispatchValidationException>(
            () => DomainProjectionRebuildTransport.ResolveAsync(services, header, options, s_identity, ct));

        exception.ReasonCode.ShouldBe(ProjectionDispatchReasonCodes.MalformedOutcome);
        tracking.GetKeys.ShouldBe(
        [
            DomainProjectionRebuildTransport.Key(header, 0),
            DomainProjectionRebuildTransport.Key(header, 1),
        ]);
    }

    /// <summary>
    /// Verifies that <see cref="DomainProjectionRebuildTransport.ReadEventsAsync"/> rejects <c>null</c> JSON
    /// even for erased empty rebuilds, translates malformed JSON to <see cref="ProjectionDispatchReasonCodes.MalformedOutcome"/>,
    /// enforces per-event decoded-byte bounds, and still streams multi-event payloads whose cumulative bytes exceed
    /// the single-event cap.
    /// </summary>
    [Fact]
    public async Task ReadEventsAsync_RejectsNullAndMalformedAndOversizedSingleEvent_WhileStreamingMultiEventHistory()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        var inner = new InMemoryReadModelStore();
        var handler = new StreamedRebuildHandler();
        using ServiceProvider services = BuildProvider(inner, handler);

        ProjectionEventDto event1 = CreateEvent(1, new byte[80]);
        ProjectionEventDto event2 = CreateEvent(2, new byte[80]);
        long singleEventBytes = DomainProjectionRebuildTransport.MeasureDecodedBytes(event1);

        var options = new ProjectionDispatchOptions
        {
            MaxRebuildEventCount = 4,
            MaxRebuildDecodedBytes = singleEventBytes,
        };

        // 1. JSON "null" must be rejected even when RebuildSourceErased = true and RebuildSourceHeadSequence = 0.
        ProjectionDispatchRequest nullHeader = await StorePartsAsync(
            services,
            options,
            ["null"u8.ToArray()],
            headSequence: 0,
            ct,
            dispatchId: "stream-null",
            erased: true);
        ProjectionDispatchValidationException nullEx = await Should.ThrowAsync<ProjectionDispatchValidationException>(
            async () =>
            {
                await foreach (ProjectionEventDto _ in DomainProjectionRebuildTransport.ReadEventsAsync(
                    services, nullHeader, options, s_identity, ct))
                {
                }
            });
        nullEx.ReasonCode.ShouldBe(ProjectionDispatchReasonCodes.MalformedOutcome);

        // 2. Malformed JSON translates to ProjectionDispatchValidationException(MalformedOutcome).
        ProjectionDispatchRequest badJsonHeader = await StorePartsAsync(
            services,
            options,
            ["[{"u8.ToArray()],
            headSequence: 1,
            ct,
            dispatchId: "stream-bad-json");
        ProjectionDispatchValidationException badJsonEx = await Should.ThrowAsync<ProjectionDispatchValidationException>(
            async () =>
            {
                await foreach (ProjectionEventDto _ in DomainProjectionRebuildTransport.ReadEventsAsync(
                    services, badJsonHeader, options, s_identity, ct))
                {
                }
            });
        badJsonEx.ReasonCode.ShouldBe(ProjectionDispatchReasonCodes.MalformedOutcome);

        // 3. A single event exceeding MaxRebuildDecodedBytes is rejected.
        ProjectionEventDto oversizedEvent = CreateEvent(1, new byte[81]);
        byte[] oversizedBytes = JsonSerializer.SerializeToUtf8Bytes(new[] { oversizedEvent }, JsonSerializerOptions.Web);
        ProjectionDispatchRequest oversizedHeader = await StorePartsAsync(
            services,
            options,
            [oversizedBytes],
            headSequence: 1,
            ct,
            dispatchId: "stream-oversized-single");
        ProjectionDispatchValidationException oversizedEx = await Should.ThrowAsync<ProjectionDispatchValidationException>(
            async () =>
            {
                await foreach (ProjectionEventDto _ in DomainProjectionRebuildTransport.ReadEventsAsync(
                    services, oversizedHeader, options, s_identity, ct))
                {
                }
            });
        oversizedEx.ReasonCode.ShouldBe(ProjectionDispatchReasonCodes.MalformedOutcome);

        // 4. Multiple events each within MaxRebuildDecodedBytes succeed even though their sum exceeds singleEventBytes.
        byte[] twoEventsBytes = JsonSerializer.SerializeToUtf8Bytes(
            new[] { event1, event2 },
            JsonSerializerOptions.Web);
        ProjectionDispatchRequest twoEventsHeader = await StorePartsAsync(
            services,
            options,
            [twoEventsBytes],
            headSequence: 2,
            ct,
            dispatchId: "stream-multi-ok");
        var streamed = new List<ProjectionEventDto>();
        await foreach (ProjectionEventDto item in DomainProjectionRebuildTransport.ReadEventsAsync(
            services, twoEventsHeader, options, s_identity, ct))
        {
            streamed.Add(item);
        }

        streamed.Count.ShouldBe(2);
    }

    /// <summary>
    /// Verifies that <see cref="DomainProjectionDispatcher.StageRebuildAsync"/> fails closed on an oversized
    /// rebuild transport before invoking the non-streamed rebuild handler or reading later parts.
    /// </summary>
    [Fact]
    public async Task StageRebuildAsync_NonStreamedHandlerWithOversizedTransport_RejectsBeforeHandlerOrTailParts()
    {
        CancellationToken ct = TestContext.Current.CancellationToken;
        var inner = new InMemoryReadModelStore();
        var tracking = new TrackingReadModelStore(inner);
        var handler = new NonStreamedRebuildHandler();
        using ServiceProvider services = BuildProvider(tracking, handler);
        var options = new ProjectionDispatchOptions { MaxRebuildEventCount = 1 };

        byte[][] parts =
        [
            Encoding.UTF8.GetBytes("[" + SerializeEvent(CreateEvent(1, [1])) + "," + SerializeEvent(CreateEvent(2, [2])) + ","),
            Encoding.UTF8.GetBytes(SerializeEvent(CreateEvent(3, [3])) + "]"),
        ];

        ProjectionDispatchRequest header = await StorePartsAsync(services, options, parts, headSequence: 3, ct);
        tracking.ResetReads();

        ProjectionDispatchValidationException exception = await Should.ThrowAsync<ProjectionDispatchValidationException>(
            () => DomainProjectionDispatcher.StageRebuildAsync(services, header, options, s_identity, ct));

        exception.ReasonCode.ShouldBe(ProjectionDispatchReasonCodes.MalformedOutcome);
        handler.PrepareCalls.ShouldBe(0);
        tracking.GetKeys.ShouldBe([DomainProjectionRebuildTransport.Key(header, 0)]);
    }

    private static ServiceProvider BuildProvider(IReadModelStore store, IAsyncDomainProjectionHandler handler)
    {
        var services = new ServiceCollection();
        _ = services.AddSingleton(store);
        if (store is IReadModelBatchStore batchStore)
        {
            _ = services.AddSingleton(batchStore);
        }

        if (store is IReadModelBatchStagingStore stagingStore)
        {
            _ = services.AddSingleton(stagingStore);
        }

        _ = services.AddSingleton(handler);
        return services.BuildServiceProvider();
    }

    private static async Task<ProjectionDispatchRequest> StorePartsAsync(
        IServiceProvider services,
        ProjectionDispatchOptions options,
        byte[][] parts,
        long headSequence,
        CancellationToken ct,
        string dispatchId = "transport-test",
        bool erased = false)
    {
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        foreach (byte[] part in parts)
        {
            hash.AppendData(part);
        }

        string digest = Convert.ToHexString(hash.GetHashAndReset());
        var header = new ProjectionDispatchRequest(
            new ProjectionRequest("tenant-a", "widget", "owner", [])
            {
                RebuildSourceHeadSequence = headSequence,
                RebuildSourceErased = erased,
            },
            ["detail"],
            dispatchId,
            s_fingerprint)
        {
            RebuildTransport = new ProjectionRebuildTransportReference(parts.Length, digest),
        };

        for (int ordinal = 0; ordinal < parts.Length; ordinal++)
        {
            await DomainProjectionRebuildTransport.StoreAsync(
                services,
                new ProjectionRebuildTransportPartRequest(header, ordinal, parts[ordinal]),
                options,
                s_identity,
                ct);
        }

        return header;
    }

    private static ProjectionEventDto CreateEvent(long sequence, byte[] payload)
        => new(
            "widget-updated",
            payload,
            "json",
            sequence,
            DateTimeOffset.UnixEpoch,
            "corr-1",
            $"msg-{sequence}");

    private static string SerializeEvent(ProjectionEventDto item)
        => JsonSerializer.Serialize(item, JsonSerializerOptions.Web);

    private sealed class TrackingReadModelStore(InMemoryReadModelStore inner) : IReadModelStore
    {
        private readonly List<string> _getKeys = [];

        internal IReadOnlyList<string> GetKeys => _getKeys;

        internal void ResetReads() => _getKeys.Clear();

        public Task<ReadModelEntry<TValue>> GetAsync<TValue>(
            string storeName,
            string key,
            CancellationToken cancellationToken = default)
            where TValue : class
        {
            _getKeys.Add(key);
            return inner.GetAsync<TValue>(storeName, key, cancellationToken);
        }

        public Task SaveAsync<TValue>(
            string storeName,
            string key,
            TValue value,
            CancellationToken cancellationToken = default)
            where TValue : class
            => inner.SaveAsync(storeName, key, value, cancellationToken);

        public Task<bool> TrySaveAsync<TValue>(
            string storeName,
            string key,
            TValue value,
            string etag,
            CancellationToken cancellationToken = default)
            where TValue : class
            => inner.TrySaveAsync(storeName, key, value, etag, cancellationToken);
    }

    private sealed class NonStreamedRebuildHandler : IAsyncDomainProjectionRebuildHandler, IAsyncDomainProjectionRebuildTransportHandler
    {
        public string Domain => "widget";

        public string ProjectionType => "detail";

        public bool OrdinaryDeliveryEnabled => true;

        public DomainProjectionRebuildSemantics RebuildSemantics => DomainProjectionRebuildSemantics.FullReplay;

        public string RebuildTransportStoreName => "statestore";

        internal int PrepareCalls { get; private set; }

        public Task<DomainProjectionHandlerResult> ProjectAsync(
            ProjectionRequest request,
            string dispatchId,
            CancellationToken cancellationToken)
            => Task.FromResult(DomainProjectionHandlerResult.Completed());

        public Task<DomainProjectionRebuildPlan> PrepareRebuildAsync(
            ProjectionRequest request,
            string operationId,
            CancellationToken cancellationToken)
        {
            PrepareCalls++;
            return Task.FromResult(new DomainProjectionRebuildPlan(
                "statestore",
                [ReadModelBatchOperation.Write("view-detail", new[] { request.Events.Length }, ReadModelBatchConcurrency.LastWrite)]));
        }
    }

    private sealed class StreamedRebuildHandler : IAsyncDomainProjectionRebuildHandler, IAsyncDomainProjectionStreamedRebuildHandler
    {
        public string Domain => "widget";

        public string ProjectionType => "detail";

        public bool OrdinaryDeliveryEnabled => true;

        public DomainProjectionRebuildSemantics RebuildSemantics => DomainProjectionRebuildSemantics.FullReplay;

        public string RebuildTransportStoreName => "statestore";

        public Task<DomainProjectionHandlerResult> ProjectAsync(
            ProjectionRequest request,
            string dispatchId,
            CancellationToken cancellationToken)
            => Task.FromResult(DomainProjectionHandlerResult.Completed());

        public Task<DomainProjectionRebuildPlan> PrepareRebuildAsync(
            ProjectionRequest request,
            string operationId,
            CancellationToken cancellationToken)
            => Task.FromResult(new DomainProjectionRebuildPlan(
                "statestore",
                [ReadModelBatchOperation.Write("view-detail", new[] { request.Events.Length }, ReadModelBatchConcurrency.LastWrite)]));

        public async Task<DomainProjectionRebuildPlan> PrepareStreamedRebuildAsync(
            ProjectionRequest header,
            IAsyncEnumerable<ProjectionEventDto> events,
            string operationId,
            CancellationToken cancellationToken)
        {
            int count = 0;
            await foreach (ProjectionEventDto _ in events.WithCancellation(cancellationToken).ConfigureAwait(false))
            {
                count++;
            }

            return new DomainProjectionRebuildPlan(
                "statestore",
                [ReadModelBatchOperation.Write("view-detail", new[] { count }, ReadModelBatchConcurrency.LastWrite)]);
        }
    }
}
