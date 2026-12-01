
using System.Text.Json;
using System.Text.Json.Serialization;

using Dapr.Actors.Runtime;

using Hexalith.EventStore.Contracts.Commands;
using Hexalith.EventStore.Contracts.Events;
using Hexalith.EventStore.Contracts.Identity;
using Hexalith.EventStore.Contracts.Results;
using Hexalith.EventStore.Contracts.Security;
using Hexalith.EventStore.Server.Events;

using Microsoft.Extensions.Logging;

using NSubstitute;

using Shouldly;

using EventEnvelope = Hexalith.EventStore.Server.Events.EventEnvelope;

namespace Hexalith.EventStore.Server.Tests.Events;

public class EventPersisterTests {
    [Fact]
    public async Task PersistEventsAsync_QualifiedEmptySeedSurvivesFirstAppendWithItsOriginalIncarnation()
    {
        (EventPersister persister, IActorStateManager state) = CreatePersister();
        SourceProof seed = SourceProofCodec.CreateSeed(TestIdentity, "01ARZ3NDEKTSV4RRFFQ69G5FAV");
        state.TryGetStateAsync<AggregateMetadata>(TestIdentity.MetadataKey, Arg.Any<CancellationToken>())
            .Returns(new ConditionalValue<AggregateMetadata>(true, new AggregateMetadata(0, DateTimeOffset.UnixEpoch, null) { SourceProof = seed }));
        AggregateMetadata? staged = null;
        state.SetStateAsync(TestIdentity.MetadataKey, Arg.Do<AggregateMetadata>(value => staged = value), Arg.Any<CancellationToken>())
            .Returns(Task.CompletedTask);
        EventPersistResult persisted = await persister.PersistEventsAsync(TestIdentity, "Counter", CreateTestCommand(),
            DomainResult.Success([new TestEvent()]), "v1");
        staged.ShouldNotBeNull().SourceProof.ShouldBe(SourceProofCodec.Extend(seed, persisted.PersistedEnvelopes.Single()));
        staged.SourceProof!.SourceIncarnation.ShouldBe(seed.SourceIncarnation);
    }

    [Fact]
    public async Task PersistEventsAsync_StagesCompleteSourceAnchorWithEnvelopesWithoutSeparateSave()
    {
        (EventPersister persister, IActorStateManager state) = CreatePersister();
        ConfigureNoMetadata(state);
        AggregateMetadata? staged = null;
        state.SetStateAsync(TestIdentity.MetadataKey, Arg.Do<AggregateMetadata>(value => staged = value), Arg.Any<CancellationToken>())
            .Returns(Task.CompletedTask);
        EventPersistResult result = await persister.PersistEventsAsync(TestIdentity, "Counter", CreateTestCommand(),
            DomainResult.Success([new TestEvent("one"), new TestEvent("two")]), "v1");

        SourceProof actual = staged.ShouldNotBeNull().SourceProof.ShouldNotBeNull();
        SourceProof expected = SourceProofCodec.CreateSeed(TestIdentity, actual.SourceIncarnation);
        foreach (EventEnvelope envelope in result.PersistedEnvelopes) expected = SourceProofCodec.Extend(expected, envelope);
        actual.ShouldBe(expected);
        actual.HeadSequence.ShouldBe(2);
        await state.DidNotReceive().SaveStateAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task PersistEventsAsync_LegacyNonemptyStreamDoesNotInventSourceSeed()
    {
        (EventPersister persister, IActorStateManager state) = CreatePersister();
        state.TryGetStateAsync<AggregateMetadata>(TestIdentity.MetadataKey, Arg.Any<CancellationToken>())
            .Returns(new ConditionalValue<AggregateMetadata>(true, new AggregateMetadata(7, DateTimeOffset.UnixEpoch, null)));
        AggregateMetadata? staged = null;
        state.SetStateAsync(TestIdentity.MetadataKey, Arg.Do<AggregateMetadata>(value => staged = value), Arg.Any<CancellationToken>())
            .Returns(Task.CompletedTask);

        await persister.PersistEventsAsync(TestIdentity, "Counter", CreateTestCommand(),
            DomainResult.Success([new TestEvent()]), "v1");

        staged.ShouldNotBeNull().CurrentSequence.ShouldBe(8);
        staged.SourceProof.ShouldBeNull();
    }

    private static readonly AggregateIdentity TestIdentity = new("test-tenant", "test-domain", "agg-001");

    private sealed record TestEvent(string Name = "test") : IEventPayload;

    private sealed record TestRejectionEvent(string Reason = "rejected") : IRejectionEvent;

    [EventPayloadVersion(2)]
    [JsonConverter(typeof(NonObjectVersionedEventConverter))]
    public sealed record NonObjectVersionedEvent(bool WriteArray) : IEventPayload;

    public sealed class NonObjectVersionedEventConverter : JsonConverter<NonObjectVersionedEvent> {
        public override NonObjectVersionedEvent? Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
            => throw new NotSupportedException();

        public override void Write(Utf8JsonWriter writer, NonObjectVersionedEvent value, JsonSerializerOptions options) {
            ArgumentNullException.ThrowIfNull(writer);
            ArgumentNullException.ThrowIfNull(value);
            if (value.WriteArray) {
                writer.WriteStartArray();
                writer.WriteNumberValue(1);
                writer.WriteEndArray();
            }
            else {
                writer.WriteNumberValue(1);
            }
        }
    }

    private sealed class FakeGlobalPositionAllocator(long nextPosition = 1) : IGlobalPositionAllocator {
        private long _nextPosition = nextPosition;

        public int CallCount { get; private set; }

        public Task<long> AllocateAsync(int count, CancellationToken cancellationToken = default) {
            ArgumentOutOfRangeException.ThrowIfNegativeOrZero(count);
            cancellationToken.ThrowIfCancellationRequested();

            CallCount++;
            long first = _nextPosition;
            _nextPosition = checked(_nextPosition + count);
            return Task.FromResult(first);
        }
    }

    private static CommandEnvelope CreateTestCommand(
        string? correlationId = null,
        string? causationId = null,
        string userId = "user-1") => new(
        MessageId: Guid.NewGuid().ToString(),
        TenantId: "test-tenant",
        Domain: "test-domain",
        AggregateId: "agg-001",
        CommandType: "CreateOrder",
        Payload: [1, 2, 3],
        CorrelationId: correlationId ?? "corr-001",
        CausationId: causationId,
        UserId: userId,
        Extensions: null);

    private static (EventPersister Persister, IActorStateManager StateManager) CreatePersister() {
        (EventPersister persister, IActorStateManager stateManager, _) = CreatePersisterWithAllocator();
        return (persister, stateManager);
    }

    private static (EventPersister Persister, IActorStateManager StateManager, FakeGlobalPositionAllocator Allocator) CreatePersisterWithAllocator(long nextGlobalPosition = 1) {
        IActorStateManager stateManager = Substitute.For<IActorStateManager>();
        ILogger<EventPersister> logger = Substitute.For<ILogger<EventPersister>>();
        var allocator = new FakeGlobalPositionAllocator(nextGlobalPosition);
        return (new EventPersister(stateManager, logger, new NoOpEventPayloadProtectionService(), allocator), stateManager, allocator);
    }

    private static void ConfigureNoMetadata(IActorStateManager stateManager) => stateManager.TryGetStateAsync<AggregateMetadata>(TestIdentity.MetadataKey, Arg.Any<CancellationToken>())
            .Returns(new ConditionalValue<AggregateMetadata>(false, default!));

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task PersistEventsAsync_ConverterProducedNonObjectVersionedPayloadRefusesBeforeEffects(bool writeArray) {
        IActorStateManager state = Substitute.For<IActorStateManager>();
        IEventPayloadProtectionService protection = Substitute.For<IEventPayloadProtectionService>();
        var allocator = new FakeGlobalPositionAllocator();
        ConfigureNoMetadata(state);
        var writer = new EventPersister(state, Substitute.For<ILogger<EventPersister>>(), protection, allocator);

        _ = await Should.ThrowAsync<InvalidOperationException>(() => writer.PersistEventsAsync(
            TestIdentity, "test-domain", CreateTestCommand(),
            DomainResult.Success([new NonObjectVersionedEvent(writeArray)]), "v1"));

        protection.ReceivedCalls().ShouldBeEmpty();
        allocator.CallCount.ShouldBe(0);
        state.ReceivedCalls().Count().ShouldBe(1);
    }

    [Theory]
    [InlineData("CorrelationId")]
    [InlineData("CausationId")]
    public async Task PersistEventsAsync_MalformedIdentityRefusesBeforeStaging(string component) {
        (EventPersister persister, IActorStateManager state, FakeGlobalPositionAllocator allocator) =
            CreatePersisterWithAllocator();
        ConfigureNoMetadata(state);
        CommandEnvelope command = component == "CorrelationId"
            ? CreateTestCommand(correlationId: "bad_id")
            : CreateTestCommand(causationId: "bad/id");

        EventIdentityValidationException failure = await Should.ThrowAsync<EventIdentityValidationException>(() =>
            persister.PersistEventsAsync(TestIdentity, "test-domain", command,
                DomainResult.Success([new TestEvent()]), "v1"));

        failure.ComponentName.ShouldBe(component);
        allocator.CallCount.ShouldBe(0);
        _ = state.DidNotReceiveWithAnyArgs().SetStateAsync(default!, default(EventEnvelope)!, default);
        _ = state.DidNotReceive().SaveStateAsync(Arg.Any<CancellationToken>());
    }

    private static void ConfigureExistingMetadata(IActorStateManager stateManager, long currentSequence) {
        var metadata = new AggregateMetadata(currentSequence, DateTimeOffset.UtcNow, null);
        _ = stateManager.TryGetStateAsync<AggregateMetadata>(TestIdentity.MetadataKey, Arg.Any<CancellationToken>())
            .Returns(new ConditionalValue<AggregateMetadata>(true, metadata));
    }

    [Fact]
    public async Task PersistEventsAsync_PreCanceledRequestDoesNotReadOrStageState() {
        (EventPersister persister, IActorStateManager stateManager, FakeGlobalPositionAllocator allocator) =
            CreatePersisterWithAllocator();
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();

        _ = await Should.ThrowAsync<OperationCanceledException>(() => persister.PersistEventsAsync(
            TestIdentity, "test-domain", CreateTestCommand(), DomainResult.Success([new TestEvent()]),
            "v1", cancellation.Token));

        stateManager.ReceivedCalls().ShouldBeEmpty();
        allocator.CallCount.ShouldBe(0);
    }

    [Fact]
    public async Task PersistEventsAsync_CancellationAfterMetadataReadDoesNotStageState() {
        (EventPersister persister, IActorStateManager stateManager, FakeGlobalPositionAllocator allocator) =
            CreatePersisterWithAllocator();
        using var cancellation = new CancellationTokenSource();
        _ = stateManager.TryGetStateAsync<AggregateMetadata>(TestIdentity.MetadataKey, cancellation.Token)
            .Returns(_ => {
                cancellation.Cancel();
                return new ConditionalValue<AggregateMetadata>(false, default!);
            });

        _ = await Should.ThrowAsync<OperationCanceledException>(() => persister.PersistEventsAsync(
            TestIdentity, "test-domain", CreateTestCommand(), DomainResult.Success([new TestEvent()]),
            "v1", cancellation.Token));

        allocator.CallCount.ShouldBe(0);
        _ = stateManager.DidNotReceive().SetStateAsync(
            Arg.Any<string>(), Arg.Any<EventEnvelope>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task PersistEventsAsync_SequenceOverflowRefusesBeforeReservationOrWrite() {
        (EventPersister persister, IActorStateManager stateManager, FakeGlobalPositionAllocator allocator) =
            CreatePersisterWithAllocator();
        ConfigureExistingMetadata(stateManager, long.MaxValue);

        _ = await Should.ThrowAsync<OverflowException>(() => persister.PersistEventsAsync(
            TestIdentity, "test-domain", CreateTestCommand(), DomainResult.Success([new TestEvent()]), "v1"));

        allocator.CallCount.ShouldBe(0);
        _ = stateManager.DidNotReceive().SetStateAsync(
            Arg.Any<string>(), Arg.Any<EventEnvelope>(), Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData(0)]
    [InlineData(14)]
    public async Task PersistEventsAsync_InvalidRetainedFloorRefusesBeforeEffects(long floor)
    {
        IActorStateManager state = Substitute.For<IActorStateManager>();
        IEventPayloadProtectionService protection = Substitute.For<IEventPayloadProtectionService>();
        var allocator = new FakeGlobalPositionAllocator();
        var metadata = new AggregateMetadata(12, DateTimeOffset.UnixEpoch, "original", floor);
        _ = state.TryGetStateAsync<AggregateMetadata>(TestIdentity.MetadataKey, Arg.Any<CancellationToken>())
            .Returns(new ConditionalValue<AggregateMetadata>(true, metadata));
        var writer = new EventPersister(state, Substitute.For<ILogger<EventPersister>>(), protection, allocator);

        _ = await Should.ThrowAsync<InvalidOperationException>(() => writer.PersistEventsAsync(
            TestIdentity, "test-domain", CreateTestCommand(), DomainResult.Success([new TestEvent()]), "v1"));

        allocator.CallCount.ShouldBe(0);
        protection.ReceivedCalls().ShouldBeEmpty();
        state.ReceivedCalls().Count().ShouldBe(1);
    }

    [Fact]
    public async Task PersistEventsAsync_PresentZeroHeadRefusesBeforeEffects()
    {
        IActorStateManager state = Substitute.For<IActorStateManager>();
        IEventPayloadProtectionService protection = Substitute.For<IEventPayloadProtectionService>();
        var allocator = new FakeGlobalPositionAllocator();
        _ = state.TryGetStateAsync<AggregateMetadata>(TestIdentity.MetadataKey, Arg.Any<CancellationToken>())
            .Returns(new ConditionalValue<AggregateMetadata>(true,
                new AggregateMetadata(0, DateTimeOffset.UnixEpoch, "original", 1)));
        var writer = new EventPersister(state, Substitute.For<ILogger<EventPersister>>(), protection, allocator);

        _ = await Should.ThrowAsync<InvalidOperationException>(() => writer.PersistEventsAsync(
            TestIdentity, "test-domain", CreateTestCommand(), DomainResult.Success([new TestEvent()]), "v1"));

        allocator.CallCount.ShouldBe(0);
        protection.ReceivedCalls().ShouldBeEmpty();
        state.ReceivedCalls().Count().ShouldBe(1);
    }

    [Theory]
    [InlineData("protected+json")]
    [InlineData("json+pdenc-v2")]
    public async Task PersistEventsAsync_NoOpProtectionRefusesProtectedFormatBeforeReservationOrWrite(string format)
    {
        (EventPersister writer, IActorStateManager state, FakeGlobalPositionAllocator allocator) =
            CreatePersisterWithAllocator();
        ConfigureNoMetadata(state);
        var serialized = new SerializedDomainEventPayload("TestEvent", "{}"u8.ToArray(), format,
            MetadataVersion: 1, EventContractType: null, PayloadVersion: null);

        _ = await Should.ThrowAsync<InvalidOperationException>(() => writer.PersistEventsAsync(
            TestIdentity, "test-domain", CreateTestCommand(), DomainResult.Success([serialized]), "v1"));

        allocator.CallCount.ShouldBe(0);
        state.ReceivedCalls().Count().ShouldBe(1);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(5)]
    [InlineData(13)]
    public async Task PersistEventsAsync_PreservesValidRetainedFloorWhenAppendingThirteen(long floor)
    {
        (EventPersister writer, IActorStateManager state, _) = CreatePersisterWithAllocator();
        _ = state.TryGetStateAsync<AggregateMetadata>(TestIdentity.MetadataKey, Arg.Any<CancellationToken>())
            .Returns(new ConditionalValue<AggregateMetadata>(true,
                new AggregateMetadata(12, DateTimeOffset.UnixEpoch, "original", floor)));

        EventPersistResult result = await writer.PersistEventsAsync(
            TestIdentity, "test-domain", CreateTestCommand(), DomainResult.Success([new TestEvent()]), "v1");

        result.PersistedEnvelopes.ShouldHaveSingleItem().SequenceNumber.ShouldBe(13);
        await state.Received(1).SetStateAsync(TestIdentity.MetadataKey,
            Arg.Is<AggregateMetadata>(m => m.CurrentSequence == 13 && m.RetainedFloor == floor),
            Arg.Any<CancellationToken>());
    }

    // === 6.1: New aggregate -- first event gets sequence 1, metadata created with CurrentSequence=1 ===

    [Fact]
    public async Task PersistEventsAsync_NewAggregate_FirstEventGetsSequence1() {
        // Arrange
        (EventPersister persister, IActorStateManager stateManager) = CreatePersister();
        ConfigureNoMetadata(stateManager);
        CommandEnvelope command = CreateTestCommand();
        var domainResult = DomainResult.Success(new IEventPayload[] { new TestEvent() });

        // Act
        _ = await persister.PersistEventsAsync(TestIdentity, aggregateType: "test-domain", command, domainResult, domainServiceVersion: "v1");

        // Assert
        await stateManager.Received(1).SetStateAsync(
            "test-tenant:test-domain:agg-001:events:1",
            Arg.Is<EventEnvelope>(e => e.SequenceNumber == 1),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task PersistEventsAsync_NewAggregate_MetadataCreatedWithSequence1() {
        // Arrange
        (EventPersister persister, IActorStateManager stateManager) = CreatePersister();
        ConfigureNoMetadata(stateManager);
        CommandEnvelope command = CreateTestCommand();
        var domainResult = DomainResult.Success(new IEventPayload[] { new TestEvent() });

        // Act
        _ = await persister.PersistEventsAsync(TestIdentity, aggregateType: "test-domain", command, domainResult, domainServiceVersion: "v1");

        // Assert
        await stateManager.Received(1).SetStateAsync(
            TestIdentity.MetadataKey,
            Arg.Is<AggregateMetadata>(m => m.CurrentSequence == 1),
            Arg.Any<CancellationToken>());
    }

    // === 6.2: Existing aggregate with CurrentSequence=5 -- next event gets sequence 6 ===

    [Fact]
    public async Task PersistEventsAsync_PreservesAuthoritativeRetainedFloor()
    {
        (EventPersister persister, IActorStateManager stateManager) = CreatePersister();
        _ = stateManager.TryGetStateAsync<AggregateMetadata>(TestIdentity.MetadataKey, Arg.Any<CancellationToken>())
            .Returns(new ConditionalValue<AggregateMetadata>(true,
                new AggregateMetadata(5, DateTimeOffset.UnixEpoch, null, RetainedFloor: 4)));

        _ = await persister.PersistEventsAsync(
            TestIdentity, "test-domain", CreateTestCommand(),
            DomainResult.Success(new IEventPayload[] { new TestEvent() }), "v1");

        await stateManager.Received(1).SetStateAsync(
            TestIdentity.MetadataKey,
            Arg.Is<AggregateMetadata>(metadata => metadata.CurrentSequence == 6 && metadata.RetainedFloor == 4),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task PersistEventsAsync_ExistingAggregate_NextEventGetsCorrectSequence() {
        // Arrange
        (EventPersister persister, IActorStateManager stateManager) = CreatePersister();
        ConfigureExistingMetadata(stateManager, 5);
        CommandEnvelope command = CreateTestCommand();
        var domainResult = DomainResult.Success(new IEventPayload[] { new TestEvent() });

        // Act
        _ = await persister.PersistEventsAsync(TestIdentity, aggregateType: "test-domain", command, domainResult, domainServiceVersion: "v1");

        // Assert
        await stateManager.Received(1).SetStateAsync(
            "test-tenant:test-domain:agg-001:events:6",
            Arg.Is<EventEnvelope>(e => e.SequenceNumber == 6),
            Arg.Any<CancellationToken>());
    }

    // === 6.3: Multiple events from single command -- sequences are gapless ===

    [Fact]
    public async Task PersistEventsAsync_MultipleEvents_GaplessSequences() {
        // Arrange
        (EventPersister persister, IActorStateManager stateManager) = CreatePersister();
        ConfigureExistingMetadata(stateManager, 5);
        CommandEnvelope command = CreateTestCommand();
        var domainResult = DomainResult.Success(new IEventPayload[]
        {
            new TestEvent("first"),
            new TestEvent("second"),
            new TestEvent("third"),
        });

        // Act
        _ = await persister.PersistEventsAsync(TestIdentity, aggregateType: "test-domain", command, domainResult, domainServiceVersion: "v1");

        // Assert -- sequences 6, 7, 8
        await stateManager.Received(1).SetStateAsync(
            "test-tenant:test-domain:agg-001:events:6",
            Arg.Is<EventEnvelope>(e => e.SequenceNumber == 6),
            Arg.Any<CancellationToken>());
        await stateManager.Received(1).SetStateAsync(
            "test-tenant:test-domain:agg-001:events:7",
            Arg.Is<EventEnvelope>(e => e.SequenceNumber == 7),
            Arg.Any<CancellationToken>());
        await stateManager.Received(1).SetStateAsync(
            "test-tenant:test-domain:agg-001:events:8",
            Arg.Is<EventEnvelope>(e => e.SequenceNumber == 8),
            Arg.Any<CancellationToken>());
    }

    // === Persisted event metadata fields are populated correctly ===

    [Fact]
    public async Task PersistEventsAsync_PopulatesAllPersistedMetadataFields() {
        // Arrange
        (EventPersister persister, IActorStateManager stateManager) = CreatePersister();
        ConfigureNoMetadata(stateManager);
        CommandEnvelope command = CreateTestCommand(correlationId: "corr-abc", causationId: "cause-xyz", userId: "alice");
        var domainResult = DomainResult.Success(new IEventPayload[] { new TestEvent() });

        // Act
        EventPersistResult result = await persister.PersistEventsAsync(TestIdentity, aggregateType: "test-domain", command, domainResult, domainServiceVersion: "v2");

        // Assert -- verify the persisted envelope exposes the full metadata set plus payload bytes.
        EventEnvelope envelope = result.PersistedEnvelopes.ShouldHaveSingleItem();
        envelope.MessageId.ShouldNotBeNullOrWhiteSpace();       // 1. MessageId (ULID)
        envelope.AggregateId.ShouldBe("agg-001");               // 2. AggregateId
        envelope.AggregateType.ShouldBe("test-domain");        // 3. AggregateType (domain)
        envelope.TenantId.ShouldBe("test-tenant");               // 4. TenantId
        envelope.Domain.ShouldBe("test-domain");                 // 5. Domain
        envelope.SequenceNumber.ShouldBe(1);                     // 6. SequenceNumber
        envelope.GlobalPosition.ShouldBe(1);                     // 7. GlobalPosition
        envelope.Timestamp.ShouldBeGreaterThan(DateTimeOffset.MinValue); // 8. Timestamp
        envelope.CorrelationId.ShouldBe("corr-abc");             // 9. CorrelationId
        envelope.CausationId.ShouldBe("cause-xyz");              // 10. CausationId
        envelope.UserId.ShouldBe("alice");                       // 11. UserId
        envelope.DomainServiceVersion.ShouldBe("v2");            // 12. DomainServiceVersion
        envelope.EventTypeName.ShouldContain("TestEvent");       // 13. EventTypeName
        envelope.MetadataVersion.ShouldBe(1);                    // 14. MetadataVersion
        envelope.SerializationFormat.ShouldBe("json");           // 15. SerializationFormat
        envelope.Payload.Length.ShouldBeGreaterThan(0);          // Payload populated
        envelope.ApplicationPayloadDigest.ShouldNotBeNullOrWhiteSpace();
        envelope.ApplicationPayloadDigest.ShouldBe(EventLogicalDigest.Compute(envelope, "json",
            EventLogicalDigest.HashPayload(envelope.Payload)));
    }

    [Fact]
    public async Task PersistEventsAsync_UnsolicitedV2_RejectsBeforeAnyDurableOrProtectionWork() {
        IActorStateManager stateManager = Substitute.For<IActorStateManager>();
        IEventPayloadProtectionService protection = Substitute.For<IEventPayloadProtectionService>();
        var allocator = new FakeGlobalPositionAllocator();
        var persister = new EventPersister(stateManager, Substitute.For<ILogger<EventPersister>>(), protection, allocator);
        var serialized = new SerializedDomainEventPayload(
            "order-created", "{}"u8.ToArray(), "json", 2, "order-created", 3);

        InvalidOperationException failure = await Should.ThrowAsync<InvalidOperationException>(() => persister.PersistEventsAsync(
            TestIdentity, "order", CreateTestCommand(), DomainResult.Success([serialized]), "v2"));

        failure.Message.ShouldContain("CapabilityMismatch");
        allocator.CallCount.ShouldBe(0);
        stateManager.ReceivedCalls().ShouldBeEmpty();
        protection.ReceivedCalls().ShouldBeEmpty();
    }

    [Theory]
    [InlineData(0, null, null)]
    [InlineData(3, null, null)]
    [InlineData(1, "order-created", null)]
    [InlineData(1, "order-created", 3)]
    [InlineData(2, null, 3)]
    [InlineData(2, "order-created", null)]
    [InlineData(2, "Order-Created", 3)]
    [InlineData(2, "different-type", 3)]
    [InlineData(2, "order-created", 0)]
    [InlineData(2, "order-created", 1025)]
    public async Task PersistEventsAsync_InvalidVersionMetadata_RejectsBeforeReservationOrWrite(
        int metadataVersion,
        string? eventContractType,
        int? payloadVersion) {
        (EventPersister persister, IActorStateManager stateManager, FakeGlobalPositionAllocator allocator) = CreatePersisterWithAllocator();
        ConfigureNoMetadata(stateManager);
        var serialized = new SerializedDomainEventPayload(
            "order-created", "{}"u8.ToArray(), "json", metadataVersion, eventContractType, payloadVersion);

        _ = await Should.ThrowAsync<ArgumentException>(() => persister.PersistEventsAsync(
            TestIdentity,
            "order",
            CreateTestCommand(),
            DomainResult.Success([serialized]),
            "v2"));

        allocator.CallCount.ShouldBe(0);
        _ = stateManager.DidNotReceive().SetStateAsync<EventEnvelope>(Arg.Any<string>(), Arg.Any<EventEnvelope>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task PersistEventsAsync_NullCausationId_UseCorrelationIdAsFallback() {
        // Arrange
        (EventPersister persister, IActorStateManager stateManager) = CreatePersister();
        ConfigureNoMetadata(stateManager);
        CommandEnvelope command = CreateTestCommand(correlationId: "corr-fallback", causationId: null);
        var domainResult = DomainResult.Success(new IEventPayload[] { new TestEvent() });

        // Act
        _ = await persister.PersistEventsAsync(TestIdentity, aggregateType: "test-domain", command, domainResult, domainServiceVersion: "v1");

        // Assert
        await stateManager.Received(1).SetStateAsync(
            Arg.Any<string>(),
            Arg.Is<EventEnvelope>(e => e.CausationId == "corr-fallback"),
            Arg.Any<CancellationToken>());
    }

    // === 6.5: Event payload serialized to JSON bytes ===

    [Fact]
    public async Task PersistEventsAsync_MultipleEvents_AssignsContiguousGlobalPositions() {
        // Arrange
        (EventPersister persister, IActorStateManager stateManager, FakeGlobalPositionAllocator allocator) = CreatePersisterWithAllocator(nextGlobalPosition: 50);
        ConfigureExistingMetadata(stateManager, 10);
        CommandEnvelope command = CreateTestCommand();
        var domainResult = DomainResult.Success(new IEventPayload[]
        {
            new TestEvent("first"),
            new TestEvent("second"),
            new TestEvent("third"),
        });

        // Act
        EventPersistResult result = await persister.PersistEventsAsync(TestIdentity, aggregateType: "test-domain", command, domainResult, domainServiceVersion: "v1");

        // Assert
        allocator.CallCount.ShouldBe(1);
        result.PersistedEnvelopes.Select(e => e.SequenceNumber).ShouldBe([11, 12, 13]);
        result.PersistedEnvelopes.Select(e => e.GlobalPosition).ShouldBe([50, 51, 52]);
    }

    [Fact]
    public async Task PersistEventsAsync_PayloadSerializedToJsonBytes() {
        // Arrange
        (EventPersister persister, IActorStateManager stateManager) = CreatePersister();
        ConfigureNoMetadata(stateManager);
        CommandEnvelope command = CreateTestCommand();
        var domainResult = DomainResult.Success(new IEventPayload[] { new TestEvent("hello") });

        // Act
        _ = await persister.PersistEventsAsync(TestIdentity, aggregateType: "test-domain", command, domainResult, domainServiceVersion: "v1");

        // Assert
        byte[] expectedPayload = """{"Name":"hello"}"""u8.ToArray();
        await stateManager.Received(1).SetStateAsync(
            Arg.Any<string>(),
            Arg.Is<EventEnvelope>(e => e.Payload.SequenceEqual(expectedPayload)),
            Arg.Any<CancellationToken>());
    }

    // === 6.6: Event keys follow write-once pattern ===

    [Fact]
    public async Task PersistEventsAsync_EventKeysFollowPattern() {
        // Arrange
        (EventPersister persister, IActorStateManager stateManager) = CreatePersister();
        ConfigureExistingMetadata(stateManager, 3);
        CommandEnvelope command = CreateTestCommand();
        var domainResult = DomainResult.Success(new IEventPayload[] { new TestEvent(), new TestEvent() });

        // Act
        _ = await persister.PersistEventsAsync(TestIdentity, aggregateType: "test-domain", command, domainResult, domainServiceVersion: "v1");

        // Assert -- keys match {tenant}:{domain}:{aggId}:events:{seq}
        await stateManager.Received(1).SetStateAsync(
            "test-tenant:test-domain:agg-001:events:4",
            Arg.Any<EventEnvelope>(),
            Arg.Any<CancellationToken>());
        await stateManager.Received(1).SetStateAsync(
            "test-tenant:test-domain:agg-001:events:5",
            Arg.Any<EventEnvelope>(),
            Arg.Any<CancellationToken>());
    }

    // === 6.7: AggregateMetadata updated with new CurrentSequence and LastModified ===

    [Fact]
    public async Task PersistEventsAsync_MetadataUpdatedWithCorrectSequence() {
        // Arrange
        (EventPersister persister, IActorStateManager stateManager) = CreatePersister();
        ConfigureExistingMetadata(stateManager, 5);
        CommandEnvelope command = CreateTestCommand();
        var domainResult = DomainResult.Success(new IEventPayload[] { new TestEvent(), new TestEvent(), new TestEvent() });

        // Act
        _ = await persister.PersistEventsAsync(TestIdentity, aggregateType: "test-domain", command, domainResult, domainServiceVersion: "v1");

        // Assert -- 5 + 3 = 8
        await stateManager.Received(1).SetStateAsync(
            TestIdentity.MetadataKey,
            Arg.Is<AggregateMetadata>(m => m.CurrentSequence == 8 && m.LastModified > DateTimeOffset.MinValue),
            Arg.Any<CancellationToken>());
    }

    // === 6.8: No-op result -- no events persisted ===

    [Fact]
    public async Task PersistEventsAsync_NoOpResult_NoEventsPersisted() {
        // Arrange
        (EventPersister persister, IActorStateManager stateManager) = CreatePersister();
        ConfigureNoMetadata(stateManager);
        CommandEnvelope command = CreateTestCommand();
        var domainResult = DomainResult.NoOp();

        // Act
        _ = await persister.PersistEventsAsync(TestIdentity, aggregateType: "test-domain", command, domainResult, domainServiceVersion: "v1");

        // Assert -- no SetStateAsync calls at all
        await stateManager.DidNotReceive().SetStateAsync(
            Arg.Any<string>(),
            Arg.Any<EventEnvelope>(),
            Arg.Any<CancellationToken>());
        await stateManager.DidNotReceive().SetStateAsync(
            Arg.Any<string>(),
            Arg.Any<AggregateMetadata>(),
            Arg.Any<CancellationToken>());
    }

    // === 6.9: SaveStateAsync NOT called by EventPersister ===

    [Fact]
    public async Task PersistEventsAsync_DoesNotCallSaveStateAsync() {
        // Arrange
        (EventPersister persister, IActorStateManager stateManager) = CreatePersister();
        ConfigureNoMetadata(stateManager);
        CommandEnvelope command = CreateTestCommand();
        var domainResult = DomainResult.Success(new IEventPayload[] { new TestEvent() });

        // Act
        _ = await persister.PersistEventsAsync(TestIdentity, aggregateType: "test-domain", command, domainResult, domainServiceVersion: "v1");

        // Assert
        await stateManager.DidNotReceive().SaveStateAsync(Arg.Any<CancellationToken>());
    }

    // === 6.10: EventPersister never calls RemoveStateAsync (immutability, FR9) ===

    [Fact]
    public async Task PersistEventsAsync_NeverCallsRemoveStateAsync() {
        // Arrange
        (EventPersister persister, IActorStateManager stateManager) = CreatePersister();
        ConfigureExistingMetadata(stateManager, 3);
        CommandEnvelope command = CreateTestCommand();
        var domainResult = DomainResult.Success(new IEventPayload[] { new TestEvent(), new TestEvent() });

        // Act
        _ = await persister.PersistEventsAsync(TestIdentity, aggregateType: "test-domain", command, domainResult, domainServiceVersion: "v1");

        // Assert -- immutability: never remove event keys
        await stateManager.DidNotReceive().RemoveStateAsync(Arg.Any<string>(), Arg.Any<CancellationToken>());
    }

    // === 6.11: Rejection events persisted same as regular events (D3) ===

    [Fact]
    public async Task PersistEventsAsync_RejectionEvents_PersistedLikeRegularEvents() {
        // Arrange
        (EventPersister persister, IActorStateManager stateManager) = CreatePersister();
        ConfigureNoMetadata(stateManager);
        CommandEnvelope command = CreateTestCommand();
        var domainResult = DomainResult.Rejection(new IRejectionEvent[] { new TestRejectionEvent() });

        // Act
        _ = await persister.PersistEventsAsync(TestIdentity, aggregateType: "test-domain", command, domainResult, domainServiceVersion: "v1");

        // Assert -- rejection events also get sequence numbers and are persisted
        await stateManager.Received(1).SetStateAsync(
            "test-tenant:test-domain:agg-001:events:1",
            Arg.Is<EventEnvelope>(e => e.SequenceNumber == 1 && e.EventTypeName.Contains("TestRejectionEvent")),
            Arg.Any<CancellationToken>());
        await stateManager.Received(1).SetStateAsync(
            TestIdentity.MetadataKey,
            Arg.Is<AggregateMetadata>(m => m.CurrentSequence == 1),
            Arg.Any<CancellationToken>());
    }

    // === Guard clause tests ===

    [Fact]
    public async Task PersistEventsAsync_NullIdentity_ThrowsArgumentNullException() {
        (EventPersister persister, _) = CreatePersister();
        _ = await Should.ThrowAsync<ArgumentNullException>(() =>
            persister.PersistEventsAsync(identity: null!, aggregateType: "test-domain", CreateTestCommand(), DomainResult.NoOp(), domainServiceVersion: "v1"));
    }

    [Fact]
    public async Task PersistEventsAsync_NullAggregateType_ThrowsArgumentNullException() {
        (EventPersister persister, _) = CreatePersister();
        _ = await Should.ThrowAsync<ArgumentNullException>(() =>
            persister.PersistEventsAsync(TestIdentity, aggregateType: null!, CreateTestCommand(), DomainResult.NoOp(), domainServiceVersion: "v1"));
    }

    [Fact]
    public async Task PersistEventsAsync_EmptyAggregateType_ThrowsArgumentException() {
        (EventPersister persister, _) = CreatePersister();
        _ = await Should.ThrowAsync<ArgumentException>(() =>
            persister.PersistEventsAsync(TestIdentity, aggregateType: string.Empty, CreateTestCommand(), DomainResult.NoOp(), domainServiceVersion: "v1"));
    }

    [Fact]
    public async Task PersistEventsAsync_WhitespaceAggregateType_ThrowsArgumentException() {
        (EventPersister persister, _) = CreatePersister();
        _ = await Should.ThrowAsync<ArgumentException>(() =>
            persister.PersistEventsAsync(TestIdentity, aggregateType: "  ", CreateTestCommand(), DomainResult.NoOp(), domainServiceVersion: "v1"));
    }

    [Fact]
    public async Task PersistEventsAsync_NullCommand_ThrowsArgumentNullException() {
        (EventPersister persister, _) = CreatePersister();
        _ = await Should.ThrowAsync<ArgumentNullException>(() =>
            persister.PersistEventsAsync(TestIdentity, aggregateType: "test-domain", command: null!, DomainResult.NoOp(), domainServiceVersion: "v1"));
    }

    [Fact]
    public async Task PersistEventsAsync_NullDomainResult_ThrowsArgumentNullException() {
        (EventPersister persister, _) = CreatePersister();
        _ = await Should.ThrowAsync<ArgumentNullException>(() =>
            persister.PersistEventsAsync(TestIdentity, aggregateType: "test-domain", CreateTestCommand(), domainResult: null!, domainServiceVersion: "v1"));
    }

    [Fact]
    public async Task PersistEventsAsync_NullVersion_ThrowsArgumentNullException() {
        (EventPersister persister, _) = CreatePersister();
        _ = await Should.ThrowAsync<ArgumentNullException>(() =>
            persister.PersistEventsAsync(TestIdentity, aggregateType: "test-domain", CreateTestCommand(), DomainResult.NoOp(), domainServiceVersion: null!));
    }

    // === M3: Empty/whitespace domainServiceVersion validation ===

    [Fact]
    public async Task PersistEventsAsync_EmptyVersion_ThrowsArgumentException() {
        (EventPersister persister, _) = CreatePersister();
        _ = await Should.ThrowAsync<ArgumentException>(() =>
            persister.PersistEventsAsync(TestIdentity, aggregateType: "test-domain", CreateTestCommand(), DomainResult.NoOp(), domainServiceVersion: ""));
    }

    [Fact]
    public async Task PersistEventsAsync_WhitespaceVersion_ThrowsArgumentException() {
        (EventPersister persister, _) = CreatePersister();
        _ = await Should.ThrowAsync<ArgumentException>(() =>
            persister.PersistEventsAsync(TestIdentity, aggregateType: "test-domain", CreateTestCommand(), DomainResult.NoOp(), domainServiceVersion: "  "));
    }

    // === MessageId uniqueness across multiple events ===

    [Fact]
    public async Task PersistEventsAsync_MultipleEvents_UniqueMessageIds() {
        // Arrange
        (EventPersister persister, IActorStateManager stateManager) = CreatePersister();
        ConfigureNoMetadata(stateManager);
        CommandEnvelope command = CreateTestCommand();
        var domainResult = DomainResult.Success(new IEventPayload[] { new TestEvent("a"), new TestEvent("b"), new TestEvent("c") });

        // Act
        EventPersistResult result = await persister.PersistEventsAsync(TestIdentity, aggregateType: "test-domain", command, domainResult, domainServiceVersion: "v1");

        // Assert -- each event gets a distinct MessageId
        result.PersistedEnvelopes.Count.ShouldBe(3);
        HashSet<string> messageIds = [.. result.PersistedEnvelopes.Select(e => e.MessageId)];
        messageIds.Count.ShouldBe(3, "Each event should have a unique MessageId");
    }

    // === R1-A1: AggregateType is sourced from the parameter, not identity.Domain ===

    [Fact]
    public async Task PersistEventsAsync_PopulatesAggregateTypeFromParameter_NotFromDomain() {
        // Arrange -- identity.Domain and aggregateType deliberately differ so the parameter source is observable
        (EventPersister persister, IActorStateManager stateManager) = CreatePersister();
        ConfigureNoMetadata(stateManager);
        CommandEnvelope command = CreateTestCommand();
        var domainResult = DomainResult.Success(new IEventPayload[] { new TestEvent() });

        // Act
        EventPersistResult result = await persister.PersistEventsAsync(
            identity: TestIdentity,
            aggregateType: "counter",
            command: command,
            domainResult: domainResult,
            domainServiceVersion: "v1");

        // Assert -- envelope.AggregateType reflects the parameter, NOT identity.Domain ("test-domain")
        EventEnvelope envelope = result.PersistedEnvelopes.ShouldHaveSingleItem();
        envelope.AggregateType.ShouldBe("counter");
        envelope.AggregateType.ShouldNotBe(TestIdentity.Domain);
        envelope.Domain.ShouldBe(TestIdentity.Domain); // Domain remains tied to identity
    }

    // === Timestamp is UTC with zero offset ===

    [Fact]
    public async Task PersistEventsAsync_Timestamp_IsUtcWithZeroOffset() {
        // Arrange
        (EventPersister persister, IActorStateManager stateManager) = CreatePersister();
        ConfigureNoMetadata(stateManager);
        CommandEnvelope command = CreateTestCommand();
        DateTimeOffset before = DateTimeOffset.UtcNow;
        var domainResult = DomainResult.Success(new IEventPayload[] { new TestEvent() });

        // Act
        EventPersistResult result = await persister.PersistEventsAsync(TestIdentity, aggregateType: "test-domain", command, domainResult, domainServiceVersion: "v1");
        DateTimeOffset after = DateTimeOffset.UtcNow;

        // Assert -- timestamp should be UTC (offset == TimeSpan.Zero) and within test execution window
        EventEnvelope envelope = result.PersistedEnvelopes.ShouldHaveSingleItem();
        envelope.Timestamp.Offset.ShouldBe(TimeSpan.Zero, "Timestamp should be UTC (offset == TimeSpan.Zero)");
        envelope.Timestamp.ShouldBeGreaterThanOrEqualTo(before);
        envelope.Timestamp.ShouldBeLessThanOrEqualTo(after);
    }

    [Fact]
    public async Task PersistEventsAsync_AdvancesStateRevisionFromZeroToOneOnEmptyAndLegacyMetadata()
    {
        (EventPersister emptyPersister, IActorStateManager emptyState) = CreatePersister();
        ConfigureNoMetadata(emptyState);
        AggregateMetadata? stagedEmpty = null;
        _ = emptyState.SetStateAsync(TestIdentity.MetadataKey, Arg.Do<AggregateMetadata>(m => stagedEmpty = m), Arg.Any<CancellationToken>())
            .Returns(Task.CompletedTask);

        _ = await emptyPersister.PersistEventsAsync(
            TestIdentity, "counter", CreateTestCommand(), DomainResult.Success([new TestEvent()]), "v1", expectedMetadata: null);

        stagedEmpty.ShouldNotBeNull().StateRevision.ShouldBe(1);

        (EventPersister legacyPersister, IActorStateManager legacyState) = CreatePersister();
        var legacyMetadata = new AggregateMetadata(5, DateTimeOffset.UnixEpoch, null);
        _ = legacyState.TryGetStateAsync<AggregateMetadata>(TestIdentity.MetadataKey, Arg.Any<CancellationToken>())
            .Returns(new ConditionalValue<AggregateMetadata>(true, legacyMetadata));
        AggregateMetadata? stagedLegacy = null;
        _ = legacyState.SetStateAsync(TestIdentity.MetadataKey, Arg.Do<AggregateMetadata>(m => stagedLegacy = m), Arg.Any<CancellationToken>())
            .Returns(Task.CompletedTask);

        _ = await legacyPersister.PersistEventsAsync(
            TestIdentity, "counter", CreateTestCommand(), DomainResult.Success([new TestEvent()]), "v1", expectedMetadata: legacyMetadata);

        stagedLegacy.ShouldNotBeNull().StateRevision.ShouldBe(1);
        stagedLegacy.CurrentSequence.ShouldBe(6);
    }

    [Fact]
    public async Task PersistEventsAsync_AdvancesExistingStateRevisionMonotonicallyByOne()
    {
        (EventPersister persister, IActorStateManager state) = CreatePersister();
        var loaded = new AggregateMetadata(3, DateTimeOffset.UnixEpoch, null) { StateRevision = 12 };
        _ = state.TryGetStateAsync<AggregateMetadata>(TestIdentity.MetadataKey, Arg.Any<CancellationToken>())
            .Returns(new ConditionalValue<AggregateMetadata>(true, loaded));
        AggregateMetadata? staged = null;
        _ = state.SetStateAsync(TestIdentity.MetadataKey, Arg.Do<AggregateMetadata>(m => staged = m), Arg.Any<CancellationToken>())
            .Returns(Task.CompletedTask);

        _ = await persister.PersistEventsAsync(
            TestIdentity, "counter", CreateTestCommand(), DomainResult.Success([new TestEvent(), new TestEvent()]), "v1", expectedMetadata: loaded);

        staged.ShouldNotBeNull().StateRevision.ShouldBe(13);
        staged.CurrentSequence.ShouldBe(5);
    }

    [Fact]
    public async Task PersistEventsAsync_RejectsDriftedOrUnexpectedMetadataAgainstExpectedSnapshot()
    {
        (EventPersister persister, IActorStateManager state) = CreatePersister();
        var originallyLoaded = new AggregateMetadata(2, DateTimeOffset.UnixEpoch, null) { StateRevision = 4 };
        var concurrentlyAdvanced = originallyLoaded with { StateRevision = 5 };
        _ = state.TryGetStateAsync<AggregateMetadata>(TestIdentity.MetadataKey, Arg.Any<CancellationToken>())
            .Returns(new ConditionalValue<AggregateMetadata>(true, concurrentlyAdvanced));

        InvalidOperationException drifted = await Should.ThrowAsync<InvalidOperationException>(
            () => persister.PersistEventsAsync(
                TestIdentity, "counter", CreateTestCommand(), DomainResult.Success([new TestEvent()]), "v1", expectedMetadata: originallyLoaded));
        drifted.Message.ShouldContain("SourceHeadChanged");

        InvalidOperationException appeared = await Should.ThrowAsync<InvalidOperationException>(
            () => persister.PersistEventsAsync(
                TestIdentity, "counter", CreateTestCommand(), DomainResult.Success([new TestEvent()]), "v1", expectedMetadata: null));
        appeared.Message.ShouldContain("SourceHeadChanged");
    }

    [Fact]
    public async Task PersistEventsAsync_RejectsNegativeStateRevision()
    {
        (EventPersister persister, IActorStateManager state) = CreatePersister();
        var corrupt = new AggregateMetadata(2, DateTimeOffset.UnixEpoch, null) { StateRevision = -1 };
        _ = state.TryGetStateAsync<AggregateMetadata>(TestIdentity.MetadataKey, Arg.Any<CancellationToken>())
            .Returns(new ConditionalValue<AggregateMetadata>(true, corrupt));

        _ = await Should.ThrowAsync<InvalidOperationException>(
            () => persister.PersistEventsAsync(
                TestIdentity, "counter", CreateTestCommand(), DomainResult.Success([new TestEvent()]), "v1"));

        _ = await Should.ThrowAsync<InvalidOperationException>(
            () => persister.PersistEventsAsync(
                TestIdentity, "counter", CreateTestCommand(), DomainResult.Success([new TestEvent()]), "v1", expectedMetadata: corrupt));
    }
}
