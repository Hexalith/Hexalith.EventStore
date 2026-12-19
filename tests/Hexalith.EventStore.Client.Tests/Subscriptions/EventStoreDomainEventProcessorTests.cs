using System.Globalization;
using System.Text;
using System.Text.Json;

using Dapr;
using Dapr.Client;

using Grpc.Core;

using Hexalith.Commons.UniqueIds;
using Hexalith.EventStore.Client.Events;
using Hexalith.EventStore.Client.Projections.Checkpointed;
using Hexalith.EventStore.Client.Subscriptions;
using Hexalith.EventStore.Client.Tests.Events;
using Hexalith.EventStore.Contracts.Events;
using Hexalith.EventStore.Contracts.Streams;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

using NSubstitute;

using Shouldly;

namespace Hexalith.EventStore.Client.Tests.Subscriptions;

public class EventStoreDomainEventProcessorTests {
    private static readonly string s_messageId = UniqueIdHelper.GenerateSortableUniqueStringId();
    private static readonly string s_secondMessageId = UniqueIdHelper.GenerateSortableUniqueStringId();
    private static readonly string s_duplicateMessageId = UniqueIdHelper.GenerateSortableUniqueStringId();

    public sealed record TestEvent(string TenantId, int Value) : IEventPayload;

    public sealed record MultiIdentityEvent(string TenantId, string AccountId, int Value) : IEventPayload;

    private sealed class CapturingHandler : IEventStoreDomainEventHandler<TestEvent> {
        public List<(TestEvent Event, EventStoreDomainEventContext Context)> Handled { get; } = [];

        public Task HandleAsync(TestEvent @event, EventStoreDomainEventContext context, CancellationToken cancellationToken = default) {
            Handled.Add((@event, context));
            return Task.CompletedTask;
        }
    }

    private sealed class MultiIdentityCapturingHandler : IEventStoreDomainEventHandler<MultiIdentityEvent> {
        public List<(MultiIdentityEvent Event, EventStoreDomainEventContext Context)> Handled { get; } = [];

        public Task HandleAsync(MultiIdentityEvent @event, EventStoreDomainEventContext context, CancellationToken cancellationToken = default) {
            Handled.Add((@event, context));
            return Task.CompletedTask;
        }
    }

    private sealed class FailingOnceHandler : IEventStoreDomainEventHandler<TestEvent> {
        private bool _shouldFail = true;

        public int InvocationCount { get; private set; }

        public Task HandleAsync(TestEvent @event, EventStoreDomainEventContext context, CancellationToken cancellationToken = default) {
            InvocationCount++;
            if (_shouldFail) {
                _shouldFail = false;
                throw new InvalidOperationException("synthetic handler failure");
            }

            return Task.CompletedTask;
        }
    }

    private sealed class CancellingHandler(CancellationTokenSource source) : IEventStoreDomainEventHandler<TestEvent> {
        public int InvocationCount { get; private set; }

        public Task HandleAsync(TestEvent @event, EventStoreDomainEventContext context, CancellationToken cancellationToken = default) {
            InvocationCount++;
            source.Cancel();
            cancellationToken.ThrowIfCancellationRequested();
            return Task.CompletedTask;
        }
    }

    private sealed class SyntheticNoEffectException(string message)
        : InvalidOperationException(message), IEventStoreNoEffectDeliveryException;

    private sealed class SyntheticCanceledNoEffectException(string message)
        : OperationCanceledException(message), IEventStoreNoEffectDeliveryException;

    private sealed class NoEffectFailingOnceHandler : IEventStoreDomainEventHandler<TestEvent> {
        private bool _shouldFail = true;

        public int InvocationCount { get; private set; }

        public Task HandleAsync(TestEvent @event, EventStoreDomainEventContext context, CancellationToken cancellationToken = default) {
            InvocationCount++;
            if (_shouldFail) {
                _shouldFail = false;
                throw new SyntheticNoEffectException("confirmed optimistic concurrency conflict with no side effect");
            }

            return Task.CompletedTask;
        }
    }

    private sealed class CanceledNoEffectHandler(CancellationTokenSource? source, bool throwOperationCanceled)
        : IEventStoreDomainEventHandler<TestEvent> {
        public int InvocationCount { get; private set; }

        public Task HandleAsync(TestEvent @event, EventStoreDomainEventContext context, CancellationToken cancellationToken = default) {
            InvocationCount++;
            if (source is not null) {
                source.Cancel();
            }

            if (throwOperationCanceled) {
                throw new SyntheticCanceledNoEffectException("canceled no-effect exception");
            }

            throw new SyntheticNoEffectException("no-effect exception after cancellation");
        }
    }

    private sealed class FencedDurableStyleMarkerStore : IEventStoreDomainEventMarkerStore {
        private readonly Dictionary<string, EventStoreDomainEventMarkerRecord> _records = new(StringComparer.Ordinal);

        public bool SupportsContentBoundAdmission => true;

        public bool IsDurable => true;

        public int ReleaseFenceCount { get; private set; }

        public List<EventStoreDomainEventMarkerLease> ReleasedLeases { get; } = [];

        public Task<EventStoreDomainEventMarkerAdmission> TryAcquireContentAsync(
            string messageId,
            string fingerprint,
            CancellationToken cancellationToken = default) {
            if (_records.TryGetValue(messageId, out EventStoreDomainEventMarkerRecord? existing)) {
                if (existing.Fingerprint != fingerprint || existing.Fence == Guid.Empty) {
                    return Task.FromResult(new EventStoreDomainEventMarkerAdmission(
                        EventStoreDomainEventMarkerAcquisitionResult.ContentConflict));
                }

                if (existing.State != EventStoreDomainEventMarkerState.Released) {
                    return Task.FromResult(existing.State switch {
                        EventStoreDomainEventMarkerState.Completed => new EventStoreDomainEventMarkerAdmission(
                            EventStoreDomainEventMarkerAcquisitionResult.Completed),
                        EventStoreDomainEventMarkerState.Dispatched => new EventStoreDomainEventMarkerAdmission(
                            EventStoreDomainEventMarkerAcquisitionResult.CompletionPending,
                            new EventStoreDomainEventMarkerLease(messageId, fingerprint, existing.Fence)),
                        _ => new EventStoreDomainEventMarkerAdmission(
                            EventStoreDomainEventMarkerAcquisitionResult.InProgress),
                    });
                }
            }

            var lease = new EventStoreDomainEventMarkerLease(messageId, fingerprint, Guid.NewGuid());
            _records[messageId] = EventStoreDomainEventMarkerRecord.InProgress(DateTimeOffset.UtcNow) with {
                Fingerprint = fingerprint,
                Fence = lease.Fence,
            };
            return Task.FromResult(new EventStoreDomainEventMarkerAdmission(
                EventStoreDomainEventMarkerAcquisitionResult.Acquired,
                lease));
        }

        public Task<bool> MarkFencedDispatchedAsync(
            EventStoreDomainEventMarkerLease lease,
            CancellationToken cancellationToken = default) {
            EventStoreDomainEventMarkerRecord current = _records[lease.MessageId];
            if (current.State != EventStoreDomainEventMarkerState.InProgress
                || current.Fingerprint != lease.Fingerprint
                || current.Fence != lease.Fence) {
                throw new InvalidOperationException("Invalid fenced dispatch transition.");
            }

            _records[lease.MessageId] = current with {
                State = EventStoreDomainEventMarkerState.Dispatched,
                UpdatedAt = DateTimeOffset.UtcNow,
            };
            return Task.FromResult(true);
        }

        public Task MarkFencedCompletedAsync(
            EventStoreDomainEventMarkerLease lease,
            CancellationToken cancellationToken = default) {
            EventStoreDomainEventMarkerRecord current = _records[lease.MessageId];
            if (current.State != EventStoreDomainEventMarkerState.Dispatched
                || current.Fingerprint != lease.Fingerprint
                || current.Fence != lease.Fence) {
                throw new InvalidOperationException("Invalid fenced completion transition.");
            }

            _records[lease.MessageId] = current with {
                State = EventStoreDomainEventMarkerState.Completed,
                UpdatedAt = DateTimeOffset.UtcNow,
            };
            return Task.CompletedTask;
        }

        public Task ReleaseFenceAsync(
            EventStoreDomainEventMarkerLease lease,
            CancellationToken cancellationToken = default) {
            if (_records.TryGetValue(lease.MessageId, out EventStoreDomainEventMarkerRecord? current)
                && current.State == EventStoreDomainEventMarkerState.InProgress
                && current.Fingerprint == lease.Fingerprint
                && current.Fence == lease.Fence) {
                _records[lease.MessageId] = current with {
                    State = EventStoreDomainEventMarkerState.Released,
                    UpdatedAt = DateTimeOffset.UtcNow,
                };
                ReleaseFenceCount++;
                ReleasedLeases.Add(lease);
            }

            return Task.CompletedTask;
        }

        public Task<EventStoreDomainEventMarkerAcquisitionResult> TryAcquireAsync(
            string messageId,
            CancellationToken cancellationToken = default)
            => throw new NotSupportedException("Content-bound admission is required.");

        public Task MarkCompletedAsync(string messageId, CancellationToken cancellationToken = default)
            => throw new NotSupportedException("Fenced completion is required.");

        public Task ReleaseAsync(string messageId, CancellationToken cancellationToken = default)
            => throw new NotSupportedException("Fenced release is required.");
    }

    private sealed class ThrowingReleaseFenceMarkerStore : IEventStoreDomainEventMarkerStore {
        public bool SupportsContentBoundAdmission => true;

        public bool IsDurable => true;

        public int ReleaseFenceAttempts { get; private set; }

        public Task<EventStoreDomainEventMarkerAdmission> TryAcquireContentAsync(
            string messageId,
            string fingerprint,
            CancellationToken cancellationToken = default)
            => Task.FromResult(new EventStoreDomainEventMarkerAdmission(
                EventStoreDomainEventMarkerAcquisitionResult.Acquired,
                new EventStoreDomainEventMarkerLease(messageId, fingerprint, Guid.NewGuid())));

        public Task<bool> MarkFencedDispatchedAsync(EventStoreDomainEventMarkerLease lease, CancellationToken cancellationToken = default)
            => Task.FromResult(true);

        public Task MarkFencedCompletedAsync(EventStoreDomainEventMarkerLease lease, CancellationToken cancellationToken = default)
            => Task.CompletedTask;

        public Task ReleaseFenceAsync(EventStoreDomainEventMarkerLease lease, CancellationToken cancellationToken = default) {
            ReleaseFenceAttempts++;
            throw new IOException("simulated marker store release failure");
        }

        public Task<EventStoreDomainEventMarkerAcquisitionResult> TryAcquireAsync(string messageId, CancellationToken cancellationToken = default)
            => throw new NotSupportedException();

        public Task MarkCompletedAsync(string messageId, CancellationToken cancellationToken = default)
            => throw new NotSupportedException();

        public Task ReleaseAsync(string messageId, CancellationToken cancellationToken = default)
            => throw new NotSupportedException();
    }

    private static DaprEventStoreDomainEventMarkerStore CreateRealDaprMarkerStore(
        out Dictionary<string, (EventStoreDomainEventMarkerRecord Record, string ETag)> state) {
        var backingState = new Dictionary<string, (EventStoreDomainEventMarkerRecord Record, string ETag)>(StringComparer.Ordinal);
        state = backingState;
        int version = 0;
        const string redisScriptHash = "0123456789abcdef0123456789abcdef01234567";
        DaprClient daprClient = Substitute.For<DaprClient>();
        _ = daprClient.GetMetadataAsync(Arg.Any<CancellationToken>()).Returns(new DaprMetadata(
            "subscriber",
            [],
            new Dictionary<string, string>(),
            [new DaprComponentsMetadata("markers", "state.redis", "v1", ["ETAG"])]));
        _ = daprClient.TrySaveStateAsync(
                "markers",
                Arg.Any<string>(),
                Arg.Any<EventStoreDomainEventMarkerRecord>(),
                Arg.Any<string>(),
                Arg.Any<StateOptions>(),
                Arg.Any<IReadOnlyDictionary<string, string>>(),
                Arg.Any<CancellationToken>())
            .Returns(call => {
                string key = call.ArgAt<string>(1);
                string etag = call.ArgAt<string>(3);
                if (backingState.TryGetValue(key, out var existing)) {
                    if (string.IsNullOrEmpty(etag)) {
                        return Task.FromException<bool>(new DaprException(
                            "State save failed.",
                            new RpcException(new Status(
                                StatusCode.Internal,
                                $"ERR Error running script (call to f_{redisScriptHash}): @user_script:14: user_script:14: failed to set key {key} script: {redisScriptHash}, on @user_script:14."))));
                    }

                    if (!string.Equals(existing.ETag, etag, StringComparison.Ordinal)) {
                        return Task.FromResult(false);
                    }
                }
                else if (!string.IsNullOrEmpty(etag)) {
                    return Task.FromResult(false);
                }

                backingState[key] = (call.ArgAt<EventStoreDomainEventMarkerRecord>(2), (++version).ToString(CultureInfo.InvariantCulture));
                return Task.FromResult(true);
            });
        _ = daprClient.GetStateAndETagAsync<EventStoreDomainEventMarkerRecord?>(
                "markers",
                Arg.Any<string>(),
                Arg.Any<ConsistencyMode?>(),
                Arg.Any<IReadOnlyDictionary<string, string>>(),
                Arg.Any<CancellationToken>())
            .Returns(call => backingState.TryGetValue(call.ArgAt<string>(1), out var current)
                ? ((EventStoreDomainEventMarkerRecord?, string))(current.Record, current.ETag)
                : ((EventStoreDomainEventMarkerRecord?, string))(null, string.Empty));
        _ = daprClient.TryDeleteStateAsync(
                "markers",
                Arg.Any<string>(),
                Arg.Any<string>(),
                Arg.Any<StateOptions>(),
                Arg.Any<IReadOnlyDictionary<string, string>>(),
                Arg.Any<CancellationToken>())
            .Returns(call => backingState.TryGetValue(call.ArgAt<string>(1), out var current)
                && current.ETag == call.ArgAt<string>(2)
                && backingState.Remove(call.ArgAt<string>(1)));

        return new DaprEventStoreDomainEventMarkerStore(
            daprClient,
            Options.Create(new EventStoreDomainEventsOptions {
                MarkerStateStoreName = "markers",
                MarkerKeyPrefix = "domain-event:",
                PubSubName = "pubsub",
                TopicName = "my-domain.events",
                SubscriptionRoute = "/my-domain/events",
            }));
    }

    private sealed class CompletionFailingMarkerStore : IEventStoreDomainEventMarkerStore {
        public int ReleaseCount { get; private set; }

        public Task<EventStoreDomainEventMarkerAcquisitionResult> TryAcquireAsync(
            string messageId,
            CancellationToken cancellationToken = default)
            => Task.FromResult(EventStoreDomainEventMarkerAcquisitionResult.Acquired);

        public Task<bool> MarkDispatchedAsync(string messageId, CancellationToken cancellationToken = default)
            => Task.FromResult(true);

        public Task MarkCompletedAsync(string messageId, CancellationToken cancellationToken = default)
            => throw new InvalidOperationException("synthetic marker completion failure");

        public Task ReleaseAsync(string messageId, CancellationToken cancellationToken = default) {
            ReleaseCount++;
            return Task.CompletedTask;
        }
    }

    private sealed class DispatchThenCompletionFailsOnceMarkerStore : IEventStoreDomainEventMarkerStore {
        private EventStoreDomainEventMarkerAcquisitionResult _acquisition = EventStoreDomainEventMarkerAcquisitionResult.Acquired;

        public int CompletionCount { get; private set; }

        public int DispatchCount { get; private set; }

        public int ReleaseCount { get; private set; }

        public Task<EventStoreDomainEventMarkerAcquisitionResult> TryAcquireAsync(
            string messageId,
            CancellationToken cancellationToken = default)
            => Task.FromResult(_acquisition);

        public Task<bool> MarkDispatchedAsync(string messageId, CancellationToken cancellationToken = default) {
            DispatchCount++;
            _acquisition = EventStoreDomainEventMarkerAcquisitionResult.CompletionPending;
            return Task.FromResult(true);
        }

        public Task MarkCompletedAsync(string messageId, CancellationToken cancellationToken = default) {
            CompletionCount++;
            if (CompletionCount == 1) {
                throw new InvalidOperationException("synthetic first completion failure");
            }

            _acquisition = EventStoreDomainEventMarkerAcquisitionResult.Completed;
            return Task.CompletedTask;
        }

        public Task ReleaseAsync(string messageId, CancellationToken cancellationToken = default) {
            ReleaseCount++;
            return Task.CompletedTask;
        }
    }

    private sealed class CompletionPendingFailingMarkerStore : IEventStoreDomainEventMarkerStore {
        public int CompletionCount { get; private set; }

        public int ReleaseCount { get; private set; }

        public Task<EventStoreDomainEventMarkerAcquisitionResult> TryAcquireAsync(
            string messageId,
            CancellationToken cancellationToken = default)
            => Task.FromResult(EventStoreDomainEventMarkerAcquisitionResult.CompletionPending);

        public Task<bool> MarkDispatchedAsync(string messageId, CancellationToken cancellationToken = default)
            => throw new InvalidOperationException("dispatch must not run");

        public Task MarkCompletedAsync(string messageId, CancellationToken cancellationToken = default) {
            CompletionCount++;
            throw new InvalidOperationException("synthetic persistent completion failure");
        }

        public Task ReleaseAsync(string messageId, CancellationToken cancellationToken = default) {
            ReleaseCount++;
            return Task.CompletedTask;
        }
    }

    private sealed class DispatchFailingMarkerStore : IEventStoreDomainEventMarkerStore {
        public int ReleaseCount { get; private set; }

        public Task<EventStoreDomainEventMarkerAcquisitionResult> TryAcquireAsync(
            string messageId,
            CancellationToken cancellationToken = default)
            => Task.FromResult(EventStoreDomainEventMarkerAcquisitionResult.Acquired);

        public Task<bool> MarkDispatchedAsync(string messageId, CancellationToken cancellationToken = default)
            => throw new InvalidOperationException("synthetic dispatch marker failure");

        public Task MarkCompletedAsync(string messageId, CancellationToken cancellationToken = default)
            => Task.CompletedTask;

        public Task ReleaseAsync(string messageId, CancellationToken cancellationToken = default) {
            ReleaseCount++;
            return Task.CompletedTask;
        }
    }

    private sealed class LegacyCompletionMarkerStore : IEventStoreDomainEventMarkerStore {
        public List<CancellationToken> CompletionTokens { get; } = [];

        public int ReleaseCount { get; private set; }

        public Task<EventStoreDomainEventMarkerAcquisitionResult> TryAcquireAsync(
            string messageId,
            CancellationToken cancellationToken = default)
            => Task.FromResult(EventStoreDomainEventMarkerAcquisitionResult.Acquired);

        public Task MarkCompletedAsync(string messageId, CancellationToken cancellationToken = default) {
            CompletionTokens.Add(cancellationToken);
            return Task.CompletedTask;
        }

        public Task ReleaseAsync(string messageId, CancellationToken cancellationToken = default) {
            ReleaseCount++;
            return Task.CompletedTask;
        }
    }

    private sealed class CapturingLogger<T> : ILogger<T> {
        public List<IReadOnlyDictionary<string, object?>> StructuredEntries { get; } = [];

        public List<LogLevel> StructuredLevels { get; } = [];

        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull
            => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(
            LogLevel logLevel,
            EventId eventId,
            TState state,
            Exception? exception,
            Func<TState, Exception?, string> formatter) {
            if (state is IEnumerable<KeyValuePair<string, object?>> values) {
                StructuredEntries.Add(values.ToDictionary(pair => pair.Key, pair => pair.Value, StringComparer.Ordinal));
                StructuredLevels.Add(logLevel);
            }
        }
    }

    private sealed class FixedAcquisitionMarkerStore : IEventStoreDomainEventMarkerStore {
        private readonly EventStoreDomainEventMarkerAcquisitionResult _result;

        public FixedAcquisitionMarkerStore(EventStoreDomainEventMarkerAcquisitionResult result) => _result = result;

        public int AcquireCount { get; private set; }

        public int MarkCompletedCount { get; private set; }

        public Task<EventStoreDomainEventMarkerAcquisitionResult> TryAcquireAsync(
            string messageId,
            CancellationToken cancellationToken = default) {
            AcquireCount++;
            return Task.FromResult(_result);
        }

        public Task MarkCompletedAsync(string messageId, CancellationToken cancellationToken = default) {
            MarkCompletedCount++;
            return Task.CompletedTask;
        }

        public Task ReleaseAsync(string messageId, CancellationToken cancellationToken = default)
            => Task.CompletedTask;
    }

    private static EventStoreDomainEventEnvelope Envelope(string messageId, string aggregateId, byte[] payload)
        => new(
            messageId,
            aggregateId,
            TenantId: "system",
            EventTypeName: typeof(TestEvent).FullName!,
            SequenceNumber: 1,
            Timestamp: DateTimeOffset.UnixEpoch,
            CorrelationId: "corr-1",
            SerializationFormat: "json",
            Payload: payload);

    private static EventStoreDomainEventEnvelope MultiIdentityEnvelope(string messageId, string aggregateId, byte[] payload)
        => new(
            messageId,
            aggregateId,
            TenantId: "system",
            EventTypeName: typeof(MultiIdentityEvent).FullName!,
            SequenceNumber: 1,
            Timestamp: DateTimeOffset.UnixEpoch,
            CorrelationId: "corr-1",
            SerializationFormat: "json",
            Payload: payload);

    private static (EventStoreDomainEventProcessor Processor, CapturingHandler Handler, InMemoryEventStoreDomainEventMarkerStore MarkerStore) Build(string? payloadIdProperty = null) {
        var handler = new CapturingHandler();
        ServiceProvider provider = new ServiceCollection()
            .AddSingleton<IEventStoreDomainEventHandler<TestEvent>>(handler)
            .BuildServiceProvider();

        var registry = new Dictionary<string, Type>(StringComparer.Ordinal) {
            [typeof(TestEvent).FullName!] = typeof(TestEvent),
        };
        var markerStore = new InMemoryEventStoreDomainEventMarkerStore();

        var processor = new EventStoreDomainEventProcessor(
            provider.GetRequiredService<IServiceScopeFactory>(),
            registry,
            markerStore,
            NullLogger<EventStoreDomainEventProcessor>.Instance,
            payloadIdProperty);

        return (processor, handler, markerStore);
    }

    private static byte[] PayloadFor(string tenantId, int value)
        => JsonSerializer.SerializeToUtf8Bytes(new TestEvent(tenantId, value));

    private static byte[] MultiIdentityPayloadFor(string tenantId, string accountId, int value)
        => JsonSerializer.SerializeToUtf8Bytes(new MultiIdentityEvent(tenantId, accountId, value));

    [Fact]
    public async Task ProcessAsync_KnownEventWithHandler_DispatchesAndReturnsProcessed() {
        (EventStoreDomainEventProcessor processor, CapturingHandler handler, _) = Build();

        EventStoreDomainEventProcessingResult result = await processor
            .ProcessAsync(Envelope(s_messageId, "t1", PayloadFor("t1", 42)));

        result.ShouldBe(EventStoreDomainEventProcessingResult.Processed);
        handler.Handled.Count.ShouldBe(1);
        handler.Handled[0].Event.Value.ShouldBe(42);
        handler.Handled[0].Context.AggregateId.ShouldBe("t1");
        handler.Handled[0].Context.CorrelationId.ShouldBe("corr-1");
    }

    [Fact]
    public async Task ProcessAsync_KnownEventWithHandler_SuppliesExactPayloadFingerprintAndEventType() {
        (EventStoreDomainEventProcessor processor, CapturingHandler handler, _) = Build();
        byte[] payload = PayloadFor("t1", 42);

        EventStoreDomainEventProcessingResult result = await processor
            .ProcessAsync(Envelope(s_messageId, "t1", payload));

        result.ShouldBe(EventStoreDomainEventProcessingResult.Processed);
        EventStoreDomainEventContext context = handler.Handled.ShouldHaveSingleItem().Context;
        context.EventType.ShouldBe(typeof(TestEvent).FullName);
        context.PayloadFingerprint.ShouldBe(Convert.ToHexStringLower(System.Security.Cryptography.SHA256.HashData(payload)));
        context.PayloadFingerprint.ShouldBe(EventStorePayloadFingerprint.Compute(payload));
        context.PayloadFingerprint.ShouldNotBe(EventStorePayloadFingerprint.Compute(PayloadFor("t1", 43)));
    }

    [Fact]
    public async Task ProcessAsync_LegacyMarkerStore_CompletesExactlyOnceWithoutCallerToken() {
        var handler = new CapturingHandler();
        var markerStore = new LegacyCompletionMarkerStore();
        ServiceProvider provider = new ServiceCollection()
            .AddSingleton<IEventStoreDomainEventHandler<TestEvent>>(handler)
            .BuildServiceProvider();
        var processor = new EventStoreDomainEventProcessor(
            provider.GetRequiredService<IServiceScopeFactory>(),
            new Dictionary<string, Type>(StringComparer.Ordinal) {
                [typeof(TestEvent).FullName!] = typeof(TestEvent),
            },
            markerStore,
            NullLogger<EventStoreDomainEventProcessor>.Instance);
        using var cancellation = new CancellationTokenSource();

        EventStoreDomainEventProcessingResult result = await processor.ProcessAsync(
            Envelope(s_messageId, "t1", PayloadFor("t1", 42)),
            cancellation.Token);

        result.ShouldBe(EventStoreDomainEventProcessingResult.Processed);
        handler.Handled.Count.ShouldBe(1);
        markerStore.CompletionTokens.ShouldBe([CancellationToken.None]);
        markerStore.ReleaseCount.ShouldBe(0);
    }

    [Fact]
    public async Task ProcessAsync_ExactRedeliveryIsDuplicateAndConflictingContentRetries()
    {
        (EventStoreDomainEventProcessor processor, CapturingHandler handler, _) = Build();
        EventStoreDomainEventEnvelope first = Envelope(s_duplicateMessageId, "t1", PayloadFor("t1", 1));
        EventStoreDomainEventEnvelope other = first with
        {
            MessageId = s_secondMessageId,
            AggregateId = "t2",
            Payload = PayloadFor("t2", 2),
        };

        (await processor.ProcessAsync(first)).ShouldBe(EventStoreDomainEventProcessingResult.Processed);
        (await processor.ProcessAsync(other)).ShouldBe(EventStoreDomainEventProcessingResult.Processed);
        (await processor.ProcessAsync(first)).ShouldBe(EventStoreDomainEventProcessingResult.Duplicate);
        (await processor.ProcessAsync(first with { Payload = Encoding.UTF8.GetBytes("{ not json") }))
            .ShouldBe(EventStoreDomainEventProcessingResult.RetryableContentConflict);
        handler.Handled.Select(entry => entry.Context.MessageId).ShouldBe([s_duplicateMessageId, s_secondMessageId]);
    }

    [Fact]
    public async Task ProcessAsync_UnknownEventType_ReturnsSkippedUnknownEventType() {
        (EventStoreDomainEventProcessor processor, _, _) = Build();
        EventStoreDomainEventEnvelope envelope = Envelope(s_messageId, "t1", PayloadFor("t1", 1)) with { EventTypeName = "Not.A.Known.Type" };

        EventStoreDomainEventProcessingResult result = await processor.ProcessAsync(envelope);

        result.ShouldBe(EventStoreDomainEventProcessingResult.SkippedUnknownEventType);

        EventStoreDomainEventProcessingResult duplicate = await processor.ProcessAsync(envelope);
        duplicate.ShouldBe(EventStoreDomainEventProcessingResult.SkippedUnknownEventType);
    }

    [Fact]
    public async Task ProcessAsync_UnsupportedFormatDoesNotCreateCompletedMarker() {
        (EventStoreDomainEventProcessor processor, CapturingHandler handler, _) = Build();
        EventStoreDomainEventEnvelope envelope = Envelope(s_messageId, "t1", PayloadFor("t1", 1)) with {
            EventTypeName = "Not.A.Known.Type",
            SerializationFormat = "xml",
        };

        (await processor.ProcessAsync(envelope)).ShouldBe(EventStoreDomainEventProcessingResult.FailedInvalidPayload);
        (await processor.ProcessAsync(envelope with { SerializationFormat = "json" }))
            .ShouldBe(EventStoreDomainEventProcessingResult.SkippedUnknownEventType);
        handler.Handled.ShouldBeEmpty();
    }

    [Theory]
    [InlineData("xml")]
    [InlineData("")]
    public async Task ProcessAsync_RenamedV1Event_UnsupportedFormatRetriesThenReachesCurrentHandler(string unsupportedFormat)
    {
        string oldName = "Historical.VersionedTestEvent";
        string currentName = typeof(VersionedTestEvent).FullName!;
        var handler = Substitute.For<IEventStoreDomainEventHandler<VersionedTestEvent>>();
        EventStoreDomainEventContext? observed = null;
        _ = handler.HandleAsync(Arg.Any<VersionedTestEvent>(), Arg.Do<EventStoreDomainEventContext>(value => observed = value), Arg.Any<CancellationToken>())
            .Returns(Task.CompletedTask);
        using ServiceProvider provider = new ServiceCollection()
            .AddSingleton(handler)
            .BuildServiceProvider();
        var markers = new InMemoryEventStoreDomainEventMarkerStore();
        var evolution = new EventPayloadEvolutionRegistry(
            [typeof(VersionedTestEvent)],
            [new TestPayloadUpcaster(oldName, 1, currentName, payload =>
            {
                payload["Value"] = payload["Amount"]!.GetValue<int>();
                payload.Remove("Amount");
                return payload;
            }),
            new TestPayloadUpcaster(currentName, 2, null, payload =>
            {
                payload["Value"] = payload["Value"]!.GetValue<int>() + 1;
                return payload;
            })]);
        var processor = new EventStoreDomainEventProcessor(
            provider.GetRequiredService<IServiceScopeFactory>(),
            new Dictionary<string, Type> { [currentName] = typeof(VersionedTestEvent) },
            markers,
            NullLogger<EventStoreDomainEventProcessor>.Instance,
            evolution: evolution);
        EventStoreDomainEventEnvelope envelope = Envelope(s_messageId, "t1", "{\"Amount\":4}"u8.ToArray())
            with { Domain = "test", EventTypeName = "VersionedTestEvent", PayloadVersion = 1 };

        (await processor.ProcessAsync(envelope with { SerializationFormat = unsupportedFormat }))
            .ShouldBe(EventStoreDomainEventProcessingResult.RetryableCapabilityMismatch);
        await handler.DidNotReceive().HandleAsync(
            Arg.Any<VersionedTestEvent>(), Arg.Any<EventStoreDomainEventContext>(), Arg.Any<CancellationToken>());
        (await processor.ProcessAsync(envelope)).ShouldBe(EventStoreDomainEventProcessingResult.Processed);
        await handler.Received(1).HandleAsync(
            Arg.Is<VersionedTestEvent>(value => value.Value == 5),
            Arg.Any<EventStoreDomainEventContext>(), Arg.Any<CancellationToken>());
        EventStoreDomainEventContext context = observed.ShouldNotBeNull();
        context.EventType.ShouldBe(envelope.EventTypeName, "the stored alias survives event resolution");
        context.PayloadFingerprint.ShouldBe(EventStorePayloadFingerprint.Compute(envelope.Payload));
        context.PayloadFingerprint.ShouldNotBe(EventStorePayloadFingerprint.Compute("{\"Value\":5}"u8.ToArray()));
        var stream = new CheckpointedProjectionStream(envelope.TenantId, envelope.Domain!, envelope.AggregateId);
        var historical = new StreamReadEvent(envelope.SequenceNumber, envelope.EventTypeName, envelope.Payload,
            envelope.SerializationFormat, 1, envelope.MessageId, envelope.CorrelationId, null, envelope.Timestamp, null);
        CheckpointedProjectionEvent.FromDelivery(new VersionedTestEvent(5), context).Evidence
            .ShouldBe(CheckpointedProjectionEvent.FromHistory(stream, historical).Evidence);
        (await processor.ProcessAsync(envelope)).ShouldBe(EventStoreDomainEventProcessingResult.Duplicate);
    }

    [Fact]
    public async Task ProcessAsync_NoHandlerRegistered_ReturnsSkippedNoHandlers() {
        ServiceProvider provider = new ServiceCollection().BuildServiceProvider();
        var registry = new Dictionary<string, Type>(StringComparer.Ordinal) {
            [typeof(TestEvent).FullName!] = typeof(TestEvent),
        };
        var processor = new EventStoreDomainEventProcessor(
            provider.GetRequiredService<IServiceScopeFactory>(),
            registry,
            new InMemoryEventStoreDomainEventMarkerStore(),
            NullLogger<EventStoreDomainEventProcessor>.Instance);

        EventStoreDomainEventProcessingResult result = await processor.ProcessAsync(Envelope(s_messageId, "t1", PayloadFor("t1", 1)));

        result.ShouldBe(EventStoreDomainEventProcessingResult.SkippedNoHandlers);
    }

    [Fact]
    public async Task ProcessAsync_MalformedPayload_RemainsRetryableForCorrectedRedelivery() {
        (EventStoreDomainEventProcessor processor, CapturingHandler handler, _) = Build();
        byte[] garbage = Encoding.UTF8.GetBytes("{ not json");
        EventStoreDomainEventEnvelope envelope = Envelope(s_messageId, "t1", garbage);

        EventStoreDomainEventProcessingResult first = await processor.ProcessAsync(envelope);
        first.ShouldBe(EventStoreDomainEventProcessingResult.RetryableCapabilityMismatch);

        EventStoreDomainEventProcessingResult retry = await processor.ProcessAsync(envelope with { Payload = PayloadFor("t1", 7) });
        retry.ShouldBe(EventStoreDomainEventProcessingResult.Processed);
        handler.Handled.Count.ShouldBe(1);
    }

    [Fact]
    public async Task ProcessAsync_PayloadIdCheckEnabled_MismatchSkipped() {
        (EventStoreDomainEventProcessor processor, CapturingHandler handler, _) = Build(payloadIdProperty: "TenantId");

        // Envelope aggregate id "t1" but payload TenantId "other" — the event belongs to a different
        // aggregate (e.g. another aggregate type sharing the topic). It is skipped and acknowledged, not
        // dispatched and not retried.
        EventStoreDomainEventProcessingResult result = await processor
            .ProcessAsync(Envelope(s_messageId, "t1", PayloadFor("other", 1)));

        result.ShouldBe(EventStoreDomainEventProcessingResult.SkippedAggregateMismatch);
        handler.Handled.ShouldBeEmpty();
    }

    [Fact]
    public async Task ProcessAsync_PayloadIdPropertyMissing_WarnsOncePerEventTypeAndKeepsSkipping() {
        var logger = new CapturingLogger<EventStoreDomainEventProcessor>();
        EventStoreDomainEventProcessor processor = BuildWithLogger(logger, "TenantIdentifier");

        EventStoreDomainEventProcessingResult first = await processor
            .ProcessAsync(Envelope(UniqueIdHelper.GenerateSortableUniqueStringId(), "t1", PayloadFor("t1", 1)));
        EventStoreDomainEventProcessingResult second = await processor
            .ProcessAsync(Envelope(UniqueIdHelper.GenerateSortableUniqueStringId(), "t1", PayloadFor("t1", 2)));
        EventStoreDomainEventProcessingResult other = await processor
            .ProcessAsync(MultiIdentityEnvelope(UniqueIdHelper.GenerateSortableUniqueStringId(), "t1", MultiIdentityPayloadFor("t1", "a1", 3)));

        first.ShouldBe(EventStoreDomainEventProcessingResult.SkippedAggregateMismatch);
        second.ShouldBe(EventStoreDomainEventProcessingResult.SkippedAggregateMismatch);
        other.ShouldBe(EventStoreDomainEventProcessingResult.SkippedAggregateMismatch);
        IReadOnlyDictionary<string, object?>[] warnings = WarningsWith(logger, "EventClrType");
        warnings.Select(static warning => warning["EventClrType"]).ShouldBe(
            [typeof(TestEvent).FullName, typeof(MultiIdentityEvent).FullName],
            ignoreOrder: true);
        warnings.ShouldAllBe(warning => Equals(warning["PropertyName"], "TenantIdentifier"));
        logger.StructuredEntries.Count(static entry => entry.ContainsKey("MessageId") && entry.ContainsKey("EventClrType"))
            .ShouldBe(3);
    }

    [Fact]
    public void Constructor_PayloadIdPropertyOnNoRegisteredType_WarnsAtStartup() {
        var logger = new CapturingLogger<EventStoreDomainEventProcessor>();

        _ = BuildWithLogger(logger, "TenantIdentifier");

        IReadOnlyDictionary<string, object?> warning = WarningsWith(logger, "PropertyName").ShouldHaveSingleItem();
        warning["PropertyName"].ShouldBe("TenantIdentifier");
        warning.ContainsKey("EventClrType").ShouldBeFalse();
    }

    [Fact]
    public void Constructor_PayloadIdPropertyOnARegisteredType_DoesNotWarn() {
        var logger = new CapturingLogger<EventStoreDomainEventProcessor>();

        _ = BuildWithLogger(logger, "AccountId");

        logger.StructuredLevels.ShouldNotContain(LogLevel.Warning);
    }

    [Fact]
    public async Task ProcessAsync_PayloadIdPropertyNotAString_IsReportedAsMisconfigured() {
        var logger = new CapturingLogger<EventStoreDomainEventProcessor>();
        EventStoreDomainEventProcessor processor = BuildWithLogger(logger, "Value");

        EventStoreDomainEventProcessingResult result = await processor
            .ProcessAsync(Envelope(s_messageId, "t1", PayloadFor("t1", 1)));

        result.ShouldBe(EventStoreDomainEventProcessingResult.SkippedAggregateMismatch);
        WarningsWith(logger, "EventClrType").ShouldHaveSingleItem()["EventClrType"].ShouldBe(typeof(TestEvent).FullName);
    }

    [Fact]
    public async Task ProcessAsync_HiddenPayloadIdPropertyIsReportedAndNeverDispatched() {
        using ServiceProvider provider = new ServiceCollection().BuildServiceProvider();
        var logger = new CapturingLogger<EventStoreDomainEventProcessor>();
        Type eventType = typeof(HiddenPayloadIdentityEvent);
        var processor = new EventStoreDomainEventProcessor(
            provider.GetRequiredService<IServiceScopeFactory>(),
            new Dictionary<string, Type>(StringComparer.Ordinal) { [eventType.FullName!] = eventType },
            logger,
            nameof(HiddenPayloadIdentityEvent.TenantId));
        WarningsWith(logger, "PropertyName").ShouldHaveSingleItem();

        EventStoreDomainEventEnvelope envelope = Envelope(s_messageId, "t1", """{"baseTenantId":"t1","tenantId":1}"""u8.ToArray())
            with { EventTypeName = eventType.FullName! };

        (await processor.ProcessAsync(envelope)).ShouldBe(EventStoreDomainEventProcessingResult.SkippedAggregateMismatch);
        (await processor.ProcessAsync(envelope)).ShouldBe(EventStoreDomainEventProcessingResult.SkippedAggregateMismatch);
        WarningsWith(logger, "EventClrType").ShouldHaveSingleItem()["EventClrType"].ShouldBe(eventType.FullName);
    }

    [Theory]
    [InlineData("other")]
    [InlineData(null)]
    public async Task ProcessAsync_PayloadIdValueMismatch_DoesNotReportMisconfiguration(string? payloadTenantId) {
        var logger = new CapturingLogger<EventStoreDomainEventProcessor>();
        EventStoreDomainEventProcessor processor = BuildWithLogger(logger, "TenantId");

        EventStoreDomainEventProcessingResult result = await processor
            .ProcessAsync(Envelope(s_messageId, "t1", PayloadFor(payloadTenantId!, 1)));

        result.ShouldBe(EventStoreDomainEventProcessingResult.SkippedAggregateMismatch);
        logger.StructuredLevels.ShouldNotContain(LogLevel.Warning);
    }

    private static EventStoreDomainEventProcessor BuildWithLogger(
        CapturingLogger<EventStoreDomainEventProcessor> logger,
        string payloadIdProperty) {
        ServiceProvider provider = new ServiceCollection()
            .AddSingleton<IEventStoreDomainEventHandler<TestEvent>>(new CapturingHandler())
            .BuildServiceProvider();
        return new EventStoreDomainEventProcessor(
            provider.GetRequiredService<IServiceScopeFactory>(),
            new Dictionary<string, Type>(StringComparer.Ordinal) {
                [typeof(TestEvent).FullName!] = typeof(TestEvent),
                [typeof(MultiIdentityEvent).FullName!] = typeof(MultiIdentityEvent),
            },
            new InMemoryEventStoreDomainEventMarkerStore(),
            logger,
            payloadIdProperty);
    }

    private static IReadOnlyDictionary<string, object?>[] WarningsWith(
        CapturingLogger<EventStoreDomainEventProcessor> logger,
        string key)
        => Enumerable.Range(0, logger.StructuredLevels.Count)
            .Where(index => logger.StructuredLevels[index] == LogLevel.Warning && logger.StructuredEntries[index].ContainsKey(key))
            .Select(index => logger.StructuredEntries[index])
            .ToArray();

    [Fact]
    public async Task ProcessAsync_PayloadIdCheckEnabled_MatchAccepted() {
        (EventStoreDomainEventProcessor processor, CapturingHandler handler, _) = Build(payloadIdProperty: "TenantId");

        EventStoreDomainEventProcessingResult result = await processor
            .ProcessAsync(Envelope(s_messageId, "t1", PayloadFor("t1", 1)));

        result.ShouldBe(EventStoreDomainEventProcessingResult.Processed);
        handler.Handled.Count.ShouldBe(1);
    }

    [Fact]
    public async Task ProcessAsync_AmbiguousHandlerExceptionKeepsMarkerOwned() {
        var handler = new FailingOnceHandler();
        ServiceProvider provider = new ServiceCollection()
            .AddSingleton<IEventStoreDomainEventHandler<TestEvent>>(handler)
            .BuildServiceProvider();
        var registry = new Dictionary<string, Type>(StringComparer.Ordinal) {
            [typeof(TestEvent).FullName!] = typeof(TestEvent),
        };
        var processor = new EventStoreDomainEventProcessor(
            provider.GetRequiredService<IServiceScopeFactory>(),
            registry,
            new InMemoryEventStoreDomainEventMarkerStore(),
            NullLogger<EventStoreDomainEventProcessor>.Instance);
        EventStoreDomainEventEnvelope envelope = Envelope(s_messageId, "t1", PayloadFor("t1", 7));

        _ = await Should.ThrowAsync<InvalidOperationException>(() => processor.ProcessAsync(envelope));
        EventStoreDomainEventProcessingResult retry = await processor.ProcessAsync(envelope);

        retry.ShouldBe(EventStoreDomainEventProcessingResult.RetryableInProgress);
        handler.InvocationCount.ShouldBe(1);
    }

    [Fact]
    public async Task ProcessAsync_CancellationBeforeHandlerStart_ReleasesMarkerForRedelivery() {
        using var cancellation = new CancellationTokenSource();
        var handler = new CapturingHandler();
        ServiceProvider provider = new ServiceCollection()
            .AddSingleton<IEventStoreDomainEventHandler<TestEvent>>(_ => {
                // Cancellation lands after marker admission and before any handler starts, so no effect can exist.
                cancellation.Cancel();
                return handler;
            })
            .BuildServiceProvider();
        var registry = new Dictionary<string, Type>(StringComparer.Ordinal) {
            [typeof(TestEvent).FullName!] = typeof(TestEvent),
        };
        var processor = new EventStoreDomainEventProcessor(
            provider.GetRequiredService<IServiceScopeFactory>(),
            registry,
            new InMemoryEventStoreDomainEventMarkerStore(),
            NullLogger<EventStoreDomainEventProcessor>.Instance);
        EventStoreDomainEventEnvelope envelope = Envelope(s_messageId, "t1", PayloadFor("t1", 7));

        _ = await Should.ThrowAsync<OperationCanceledException>(() => processor.ProcessAsync(envelope, cancellation.Token));
        handler.Handled.ShouldBeEmpty();

        EventStoreDomainEventProcessingResult redelivery = await processor.ProcessAsync(envelope);

        redelivery.ShouldBe(EventStoreDomainEventProcessingResult.Processed);
        handler.Handled.Count.ShouldBe(1);
    }

    [Fact]
    public async Task ProcessAsync_CancellationAfterHandlerStart_KeepsMarkerOwnedWithoutRedispatch() {
        using var cancellation = new CancellationTokenSource();
        var handler = new CancellingHandler(cancellation);
        ServiceProvider provider = new ServiceCollection()
            .AddSingleton<IEventStoreDomainEventHandler<TestEvent>>(handler)
            .BuildServiceProvider();
        var registry = new Dictionary<string, Type>(StringComparer.Ordinal) {
            [typeof(TestEvent).FullName!] = typeof(TestEvent),
        };
        var processor = new EventStoreDomainEventProcessor(
            provider.GetRequiredService<IServiceScopeFactory>(),
            registry,
            new InMemoryEventStoreDomainEventMarkerStore(),
            NullLogger<EventStoreDomainEventProcessor>.Instance);
        EventStoreDomainEventEnvelope envelope = Envelope(s_messageId, "t1", PayloadFor("t1", 7));

        // The handler started, so its effect is unknown: the marker stays owned and no redelivery redispatches.
        _ = await Should.ThrowAsync<OperationCanceledException>(() => processor.ProcessAsync(envelope, cancellation.Token));
        EventStoreDomainEventProcessingResult retry = await processor.ProcessAsync(envelope);

        retry.ShouldBe(EventStoreDomainEventProcessingResult.RetryableInProgress);
        handler.InvocationCount.ShouldBe(1);
    }

    [Fact]
    public async Task ProcessAsync_DispatchNotAllowed_ReleasesWithoutInvokingKnownHandler() {
        var handler = new CapturingHandler();
        ServiceProvider provider = new ServiceCollection()
            .AddSingleton<IEventStoreDomainEventHandler<TestEvent>>(handler)
            .BuildServiceProvider();
        var registry = new Dictionary<string, Type>(StringComparer.Ordinal) {
            [typeof(TestEvent).FullName!] = typeof(TestEvent),
        };
        var processor = new EventStoreDomainEventProcessor(
            provider.GetRequiredService<IServiceScopeFactory>(),
            registry,
            new InMemoryEventStoreDomainEventMarkerStore(),
            NullLogger<EventStoreDomainEventProcessor>.Instance);
        EventStoreDomainEventEnvelope envelope = Envelope(s_messageId, "t1", PayloadFor("t1", 7));

        // A known, registered type proves the age guard itself stops dispatch, not a missing registration.
        EventStoreDomainEventProcessingResult expired = await processor.ProcessAsync(envelope, dispatchAllowed: false, CancellationToken.None);

        expired.ShouldBe(EventStoreDomainEventProcessingResult.DeliveryAgeExceeded);
        handler.Handled.ShouldBeEmpty();
        (await processor.ProcessAsync(envelope)).ShouldBe(EventStoreDomainEventProcessingResult.Processed);
        handler.Handled.Count.ShouldBe(1);
    }

    [Theory]
    [InlineData(EventStoreDomainEventMarkerState.InProgress, EventStoreDomainEventProcessingResult.RetryableInProgress)]
    [InlineData(EventStoreDomainEventMarkerState.Dispatched, EventStoreDomainEventProcessingResult.Duplicate)]
    [InlineData(EventStoreDomainEventMarkerState.Completed, EventStoreDomainEventProcessingResult.Duplicate)]
    public async Task ProcessAsync_DispatchNotAllowed_RespectsExistingMarkerEvidence(
        EventStoreDomainEventMarkerState initial, EventStoreDomainEventProcessingResult expected)
    {
        var handler = new CapturingHandler();
        using ServiceProvider provider = new ServiceCollection()
            .AddSingleton<IEventStoreDomainEventHandler<TestEvent>>(handler)
            .BuildServiceProvider();
        var registry = new Dictionary<string, Type>(StringComparer.Ordinal) { [typeof(TestEvent).FullName!] = typeof(TestEvent) };
        var store = new InMemoryEventStoreDomainEventMarkerStore();
        var logger = new CapturingLogger<EventStoreDomainEventProcessor>();
        var processor = new EventStoreDomainEventProcessor(provider.GetRequiredService<IServiceScopeFactory>(), registry, store, logger);
        EventStoreDomainEventEnvelope envelope = Envelope(s_messageId, "t1", PayloadFor("t1", 7));
        string fingerprint = EventStorePayloadFingerprint.ComputeDelivery(envelope);
        EventStoreDomainEventMarkerLease lease = (await store.TryAcquireContentAsync(envelope.MessageId, fingerprint)).Lease.ShouldNotBeNull();
        if (initial is EventStoreDomainEventMarkerState.Dispatched or EventStoreDomainEventMarkerState.Completed)
        {
            (await store.MarkFencedDispatchedAsync(lease)).ShouldBeTrue();
        }

        if (initial == EventStoreDomainEventMarkerState.Completed)
        {
            await store.MarkFencedCompletedAsync(lease);
        }

        (await processor.ProcessAsync(envelope, dispatchAllowed: false, CancellationToken.None)).ShouldBe(expected);
        (await store.TryAcquireContentAsync(envelope.MessageId, fingerprint)).Result.ShouldBe(
            initial == EventStoreDomainEventMarkerState.InProgress
                ? EventStoreDomainEventMarkerAcquisitionResult.InProgress
                : EventStoreDomainEventMarkerAcquisitionResult.Completed);

        EventStoreDomainEventEnvelope conflicting = envelope with { Payload = PayloadFor("t1", 99) };
        (await processor.ProcessAsync(conflicting, dispatchAllowed: false, CancellationToken.None))
            .ShouldBe(EventStoreDomainEventProcessingResult.RetryableContentConflict);
        handler.Handled.ShouldBeEmpty();
        Enumerable.Range(0, logger.StructuredEntries.Count).Count(index => logger.StructuredLevels[index] == LogLevel.Warning
            && Equals(logger.StructuredEntries[index].GetValueOrDefault("MessageId"), envelope.MessageId)
            && Equals(logger.StructuredEntries[index].GetValueOrDefault("{OriginalFormat}"),
                "Marker content does not match event {MessageId}; keeping delivery retryable.")).ShouldBe(1);
    }

    [Theory]
    [InlineData(EventStoreDomainEventMarkerAcquisitionResult.Acquired)]
    [InlineData(EventStoreDomainEventMarkerAcquisitionResult.CompletionPending)]
    public async Task ProcessAsync_ContentBoundAdmissionWithoutLeaseDoesNotDispatchOrAdvance(EventStoreDomainEventMarkerAcquisitionResult result)
    {
        var handler = new CapturingHandler();
        using ServiceProvider provider = new ServiceCollection()
            .AddSingleton<IEventStoreDomainEventHandler<TestEvent>>(handler)
            .BuildServiceProvider();
        var registry = new Dictionary<string, Type>(StringComparer.Ordinal) { [typeof(TestEvent).FullName!] = typeof(TestEvent) };
        IEventStoreDomainEventMarkerStore store = Substitute.For<IEventStoreDomainEventMarkerStore>();
        store.SupportsContentBoundAdmission.Returns(true);
        store.TryAcquireContentAsync(Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(new EventStoreDomainEventMarkerAdmission(result));
        var logger = new CapturingLogger<EventStoreDomainEventProcessor>();
        var processor = new EventStoreDomainEventProcessor(provider.GetRequiredService<IServiceScopeFactory>(), registry, store, logger);
        EventStoreDomainEventEnvelope envelope = Envelope(s_messageId, "t1", PayloadFor("t1", 7));

        (await processor.ProcessAsync(envelope)).ShouldBe(EventStoreDomainEventProcessingResult.RetryableInProgress);

        handler.Handled.ShouldBeEmpty();
        await store.DidNotReceiveWithAnyArgs().MarkFencedCompletedAsync(default!, default);
        await store.DidNotReceiveWithAnyArgs().MarkCompletedAsync(default!, default);
        logger.StructuredLevels.ShouldBe([LogLevel.Warning]);
        logger.StructuredEntries.ShouldHaveSingleItem().GetValueOrDefault("MessageId").ShouldBe(envelope.MessageId);
    }

    [Fact]
    public async Task ProcessAsync_CompletionFailureAfterHandlerSuccess_ThrowsAndDoesNotReleaseMarker() {
        var handler = new CapturingHandler();
        var markerStore = new CompletionFailingMarkerStore();
        ServiceProvider provider = new ServiceCollection()
            .AddSingleton<IEventStoreDomainEventHandler<TestEvent>>(handler)
            .BuildServiceProvider();
        var registry = new Dictionary<string, Type>(StringComparer.Ordinal) {
            [typeof(TestEvent).FullName!] = typeof(TestEvent),
        };
        var processor = new EventStoreDomainEventProcessor(
            provider.GetRequiredService<IServiceScopeFactory>(),
            registry,
            markerStore,
            NullLogger<EventStoreDomainEventProcessor>.Instance);

        _ = await Should.ThrowAsync<InvalidOperationException>(
            () => processor.ProcessAsync(Envelope(s_messageId, "t1", PayloadFor("t1", 7))));

        handler.Handled.Count.ShouldBe(1);
        markerStore.ReleaseCount.ShouldBe(0);
    }

    [Fact]
    public async Task ProcessAsync_CompletionFailureRedelivery_CompletesWithoutDecodeOrRedispatch() {
        var handler = new CapturingHandler();
        var markerStore = new DispatchThenCompletionFailsOnceMarkerStore();
        ServiceProvider provider = new ServiceCollection()
            .AddSingleton<IEventStoreDomainEventHandler<TestEvent>>(handler)
            .BuildServiceProvider();
        var registry = new Dictionary<string, Type>(StringComparer.Ordinal) {
            [typeof(TestEvent).FullName!] = typeof(TestEvent),
        };
        var processor = new EventStoreDomainEventProcessor(
            provider.GetRequiredService<IServiceScopeFactory>(),
            registry,
            markerStore,
            NullLogger<EventStoreDomainEventProcessor>.Instance);
        EventStoreDomainEventEnvelope envelope = Envelope(s_messageId, "t1", PayloadFor("t1", 7));

        _ = await Should.ThrowAsync<InvalidOperationException>(() => processor.ProcessAsync(envelope));
        EventStoreDomainEventProcessingResult redelivery = await processor.ProcessAsync(envelope with {
            SerializationFormat = " ",
            Payload = [],
        });

        redelivery.ShouldBe(EventStoreDomainEventProcessingResult.Duplicate);
        handler.Handled.Count.ShouldBe(1);
        markerStore.DispatchCount.ShouldBe(1);
        markerStore.CompletionCount.ShouldBe(2);
        markerStore.ReleaseCount.ShouldBe(0);
    }

    [Fact]
    public async Task ProcessAsync_CompletionPendingPersistentFailure_ThrowsWithoutDecodeOrRelease() {
        var markerStore = new CompletionPendingFailingMarkerStore();
        ServiceProvider provider = new ServiceCollection().BuildServiceProvider();
        var processor = new EventStoreDomainEventProcessor(
            provider.GetRequiredService<IServiceScopeFactory>(),
            new Dictionary<string, Type>(StringComparer.Ordinal),
            markerStore,
            NullLogger<EventStoreDomainEventProcessor>.Instance);
        EventStoreDomainEventEnvelope envelope = Envelope(s_messageId, "t1", []) with {
            SerializationFormat = " ",
        };

        _ = await Should.ThrowAsync<InvalidOperationException>(() => processor.ProcessAsync(envelope));

        markerStore.CompletionCount.ShouldBe(1);
        markerStore.ReleaseCount.ShouldBe(0);
    }

    [Fact]
    public async Task ProcessAsync_DispatchMarkerFailure_ThrowsWithoutReleaseAndLogsStructuredContext() {
        var handler = new CapturingHandler();
        var markerStore = new DispatchFailingMarkerStore();
        var logger = new CapturingLogger<EventStoreDomainEventProcessor>();
        ServiceProvider provider = new ServiceCollection()
            .AddSingleton<IEventStoreDomainEventHandler<TestEvent>>(handler)
            .BuildServiceProvider();
        var processor = new EventStoreDomainEventProcessor(
            provider.GetRequiredService<IServiceScopeFactory>(),
            new Dictionary<string, Type>(StringComparer.Ordinal) {
                [typeof(TestEvent).FullName!] = typeof(TestEvent),
            },
            markerStore,
            logger);

        _ = await Should.ThrowAsync<InvalidOperationException>(
            () => processor.ProcessAsync(Envelope(s_messageId, "t1", PayloadFor("t1", 7))));

        handler.Handled.Count.ShouldBe(1);
        markerStore.ReleaseCount.ShouldBe(0);
        logger.StructuredEntries.ShouldContain(entry =>
            Equals(entry["MessageId"], s_messageId)
            && Equals(entry["ExceptionType"], nameof(InvalidOperationException)));
    }

    [Fact]
    public async Task ProcessAsync_PayloadIdentityCache_IsScopedByEventTypeAndPropertyName() {
        var firstHandler = new MultiIdentityCapturingHandler();
        var secondHandler = new MultiIdentityCapturingHandler();
        var registry = new Dictionary<string, Type>(StringComparer.Ordinal) {
            [typeof(MultiIdentityEvent).FullName!] = typeof(MultiIdentityEvent),
        };
        ServiceProvider firstProvider = new ServiceCollection()
            .AddSingleton<IEventStoreDomainEventHandler<MultiIdentityEvent>>(firstHandler)
            .BuildServiceProvider();
        ServiceProvider secondProvider = new ServiceCollection()
            .AddSingleton<IEventStoreDomainEventHandler<MultiIdentityEvent>>(secondHandler)
            .BuildServiceProvider();
        var firstProcessor = new EventStoreDomainEventProcessor(
            firstProvider.GetRequiredService<IServiceScopeFactory>(),
            registry,
            new InMemoryEventStoreDomainEventMarkerStore(),
            NullLogger<EventStoreDomainEventProcessor>.Instance,
            "TenantId");
        var secondProcessor = new EventStoreDomainEventProcessor(
            secondProvider.GetRequiredService<IServiceScopeFactory>(),
            registry,
            new InMemoryEventStoreDomainEventMarkerStore(),
            NullLogger<EventStoreDomainEventProcessor>.Instance,
            "AccountId");

        EventStoreDomainEventProcessingResult first = await firstProcessor.ProcessAsync(
            MultiIdentityEnvelope(s_messageId, "tenant-1", MultiIdentityPayloadFor("tenant-1", "account-1", 1)));
        EventStoreDomainEventProcessingResult second = await secondProcessor.ProcessAsync(
            MultiIdentityEnvelope(s_secondMessageId, "account-1", MultiIdentityPayloadFor("tenant-1", "account-1", 2)));

        first.ShouldBe(EventStoreDomainEventProcessingResult.Processed);
        second.ShouldBe(EventStoreDomainEventProcessingResult.Processed);
        firstHandler.Handled.Count.ShouldBe(1);
        secondHandler.Handled.Count.ShouldBe(1);
    }

    [Theory]
    [InlineData("MessageId")]
    [InlineData("AggregateId")]
    [InlineData("TenantId")]
    [InlineData("EventTypeName")]
    [InlineData("CorrelationId")]
    [InlineData("SerializationFormat")]
    public async Task ProcessAsync_BlankEnvelopeField_ReturnsRetryableCapabilityMismatch(string propertyName) {
        (EventStoreDomainEventProcessor processor, CapturingHandler handler, _) = Build();
        EventStoreDomainEventEnvelope envelope = propertyName switch {
            "MessageId" => Envelope(" ", "t1", PayloadFor("t1", 1)),
            "AggregateId" => Envelope(s_messageId, " ", PayloadFor("t1", 1)),
            "TenantId" => Envelope(s_messageId, "t1", PayloadFor("t1", 1)) with { TenantId = " " },
            "EventTypeName" => Envelope(s_messageId, "t1", PayloadFor("t1", 1)) with { EventTypeName = " " },
            "CorrelationId" => Envelope(s_messageId, "t1", PayloadFor("t1", 1)) with { CorrelationId = " " },
            _ => Envelope(s_messageId, "t1", PayloadFor("t1", 1)) with { SerializationFormat = " " },
        };

        EventStoreDomainEventProcessingResult result = await processor.ProcessAsync(envelope);

        result.ShouldBe(EventStoreDomainEventProcessingResult.RetryableCapabilityMismatch);
        handler.Handled.ShouldBeEmpty();
    }

    [Fact]
    public async Task ProcessAsync_InvalidIdentityAllowsCorrectedRedelivery() {
        (EventStoreDomainEventProcessor processor, CapturingHandler handler, _) = Build();
        EventStoreDomainEventEnvelope valid = Envelope(s_messageId, "t1", PayloadFor("t1", 1));

        EventStoreDomainEventProcessingResult invalid = await processor.ProcessAsync(valid with { AggregateId = " " });
        EventStoreDomainEventProcessingResult corrected = await processor.ProcessAsync(valid);

        invalid.ShouldBe(EventStoreDomainEventProcessingResult.RetryableCapabilityMismatch);
        corrected.ShouldBe(EventStoreDomainEventProcessingResult.Processed);
        handler.Handled.Count.ShouldBe(1);
    }

    [Theory]
    [InlineData("xml")]
    [InlineData("")]
    public async Task ProcessAsync_KnownUnsupportedSerializationFormat_RetriesWithoutCompletingMarker(string unsupportedFormat) {
        (EventStoreDomainEventProcessor processor, CapturingHandler handler, _) = Build();
        EventStoreDomainEventEnvelope envelope = Envelope(s_messageId, "t1", PayloadFor("t1", 1)) with { SerializationFormat = unsupportedFormat };

        EventStoreDomainEventProcessingResult result = await processor.ProcessAsync(envelope);
        EventStoreDomainEventProcessingResult retry = await processor.ProcessAsync(envelope with { SerializationFormat = "json" });

        result.ShouldBe(EventStoreDomainEventProcessingResult.RetryableCapabilityMismatch);
        retry.ShouldBe(EventStoreDomainEventProcessingResult.Processed);
        handler.Handled.Count.ShouldBe(1);
    }

    [Fact]
    public async Task ProcessAsync_KnownEmptyPayload_RetriesWithoutCompletingMarker() {
        (EventStoreDomainEventProcessor processor, CapturingHandler handler, _) = Build();
        EventStoreDomainEventEnvelope envelope = Envelope(s_messageId, "t1", []);

        (await processor.ProcessAsync(envelope)).ShouldBe(EventStoreDomainEventProcessingResult.RetryableCapabilityMismatch);
        (await processor.ProcessAsync(envelope with { Payload = PayloadFor("t1", 1) }))
            .ShouldBe(EventStoreDomainEventProcessingResult.Processed);
        handler.Handled.Count.ShouldBe(1);
    }

    [Fact]
    public async Task ProcessAsync_SubscriptionKnownTypeRetriesWhenEvolutionRegistryDoesNotListIt() {
        var handler = new CapturingHandler();
        using ServiceProvider provider = new ServiceCollection()
            .AddSingleton<IEventStoreDomainEventHandler<TestEvent>>(handler)
            .BuildServiceProvider();
        var processor = new EventStoreDomainEventProcessor(
            provider.GetRequiredService<IServiceScopeFactory>(),
            new Dictionary<string, Type> { [typeof(TestEvent).FullName!] = typeof(TestEvent) },
            new InMemoryEventStoreDomainEventMarkerStore(),
            NullLogger<EventStoreDomainEventProcessor>.Instance,
            evolution: new EventPayloadEvolutionRegistry([], []));
        EventStoreDomainEventEnvelope envelope = Envelope(s_messageId, "t1", PayloadFor("t1", 1));

        (await processor.ProcessAsync(envelope with { SerializationFormat = "xml" }))
            .ShouldBe(EventStoreDomainEventProcessingResult.RetryableCapabilityMismatch);
        (await processor.ProcessAsync(envelope)).ShouldBe(EventStoreDomainEventProcessingResult.Processed);
        handler.Handled.Count.ShouldBe(1);
    }

    [Fact]
    public async Task ProcessAsync_InvalidMessageId_ReturnsRetryableCapabilityMismatchBeforeMarkerAcquire() {
        var handler = new CapturingHandler();
        var markerStore = new FixedAcquisitionMarkerStore(EventStoreDomainEventMarkerAcquisitionResult.Acquired);
        ServiceProvider provider = new ServiceCollection()
            .AddSingleton<IEventStoreDomainEventHandler<TestEvent>>(handler)
            .BuildServiceProvider();
        var registry = new Dictionary<string, Type>(StringComparer.Ordinal) {
            [typeof(TestEvent).FullName!] = typeof(TestEvent),
        };
        var processor = new EventStoreDomainEventProcessor(
            provider.GetRequiredService<IServiceScopeFactory>(),
            registry,
            markerStore,
            NullLogger<EventStoreDomainEventProcessor>.Instance);

        EventStoreDomainEventProcessingResult result = await processor.ProcessAsync(
            Envelope("not-a-ulid", "t1", PayloadFor("t1", 1)));

        result.ShouldBe(EventStoreDomainEventProcessingResult.RetryableCapabilityMismatch);
        markerStore.AcquireCount.ShouldBe(0);
        handler.Handled.ShouldBeEmpty();
    }

    [Fact]
    public async Task ProcessAsync_UnsupportedMarkerAcquisitionResult_KeepsDeliveryRetryable() {
        var handler = new CapturingHandler();
        var markerStore = new FixedAcquisitionMarkerStore((EventStoreDomainEventMarkerAcquisitionResult)999);
        ServiceProvider provider = new ServiceCollection()
            .AddSingleton<IEventStoreDomainEventHandler<TestEvent>>(handler)
            .BuildServiceProvider();
        var registry = new Dictionary<string, Type>(StringComparer.Ordinal) {
            [typeof(TestEvent).FullName!] = typeof(TestEvent),
        };
        var processor = new EventStoreDomainEventProcessor(
            provider.GetRequiredService<IServiceScopeFactory>(),
            registry,
            markerStore,
            NullLogger<EventStoreDomainEventProcessor>.Instance);

        EventStoreDomainEventProcessingResult result = await processor.ProcessAsync(
            Envelope(s_messageId, "t1", PayloadFor("t1", 1)));

        result.ShouldBe(EventStoreDomainEventProcessingResult.RetryableInProgress);
        markerStore.MarkCompletedCount.ShouldBe(0);
        handler.Handled.ShouldBeEmpty();
    }

    [Fact]
    public async Task ProcessAsync_FirstHandlerNoEffectException_ReleasesInMemoryMarkerAndAllowsExactRedelivery() {
        var handler = new NoEffectFailingOnceHandler();
        using ServiceProvider provider = new ServiceCollection()
            .AddSingleton<IEventStoreDomainEventHandler<TestEvent>>(handler)
            .BuildServiceProvider();
        var registry = new Dictionary<string, Type>(StringComparer.Ordinal) {
            [typeof(TestEvent).FullName!] = typeof(TestEvent),
        };
        var processor = new EventStoreDomainEventProcessor(
            provider.GetRequiredService<IServiceScopeFactory>(),
            registry,
            new InMemoryEventStoreDomainEventMarkerStore(),
            NullLogger<EventStoreDomainEventProcessor>.Instance);
        EventStoreDomainEventEnvelope envelope = Envelope(s_messageId, "t1", PayloadFor("t1", 7));

        _ = await Should.ThrowAsync<SyntheticNoEffectException>(() => processor.ProcessAsync(envelope));
        EventStoreDomainEventProcessingResult retry = await processor.ProcessAsync(envelope);
        EventStoreDomainEventProcessingResult duplicate = await processor.ProcessAsync(envelope);

        retry.ShouldBe(EventStoreDomainEventProcessingResult.Processed);
        duplicate.ShouldBe(EventStoreDomainEventProcessingResult.Duplicate);
        handler.InvocationCount.ShouldBe(2);
    }

    [Fact]
    public async Task ProcessAsync_FirstHandlerNoEffectException_ReleasesDurableFenceWhileRetainingContentConflictProtection() {
        var handler = new NoEffectFailingOnceHandler();
        var markerStore = new FencedDurableStyleMarkerStore();
        using ServiceProvider provider = new ServiceCollection()
            .AddSingleton<IEventStoreDomainEventHandler<TestEvent>>(handler)
            .BuildServiceProvider();
        var registry = new Dictionary<string, Type>(StringComparer.Ordinal) {
            [typeof(TestEvent).FullName!] = typeof(TestEvent),
        };
        var processor = new EventStoreDomainEventProcessor(
            provider.GetRequiredService<IServiceScopeFactory>(),
            registry,
            markerStore,
            NullLogger<EventStoreDomainEventProcessor>.Instance);
        EventStoreDomainEventEnvelope envelope = Envelope(s_messageId, "t1", PayloadFor("t1", 7));
        EventStoreDomainEventEnvelope conflicting = envelope with { Payload = PayloadFor("t1", 99) };

        _ = await Should.ThrowAsync<SyntheticNoEffectException>(() => processor.ProcessAsync(envelope));
        markerStore.ReleaseFenceCount.ShouldBe(1);
        markerStore.ReleasedLeases.ShouldHaveSingleItem().MessageId.ShouldBe(s_messageId);

        // Released durable marker retains the original fingerprint so altered content cannot hijack the slot.
        EventStoreDomainEventProcessingResult conflict = await processor.ProcessAsync(conflicting);
        conflict.ShouldBe(EventStoreDomainEventProcessingResult.RetryableContentConflict);
        handler.InvocationCount.ShouldBe(1);

        // Exact redelivery acquires a fresh fence and completes cleanly.
        EventStoreDomainEventProcessingResult retry = await processor.ProcessAsync(envelope);
        EventStoreDomainEventProcessingResult duplicate = await processor.ProcessAsync(envelope);

        retry.ShouldBe(EventStoreDomainEventProcessingResult.Processed);
        duplicate.ShouldBe(EventStoreDomainEventProcessingResult.Duplicate);
        handler.InvocationCount.ShouldBe(2);
    }

    [Fact]
    public async Task ProcessAsync_SecondHandlerNoEffectExceptionAfterFirstSucceeded_KeepsMarkerOwnedWithoutRedispatch() {
        var firstHandler = new CapturingHandler();
        var secondHandler = new NoEffectFailingOnceHandler();
        var markerStore = new FencedDurableStyleMarkerStore();
        using ServiceProvider provider = new ServiceCollection()
            .AddSingleton<IEventStoreDomainEventHandler<TestEvent>>(firstHandler)
            .AddSingleton<IEventStoreDomainEventHandler<TestEvent>>(secondHandler)
            .BuildServiceProvider();
        var registry = new Dictionary<string, Type>(StringComparer.Ordinal) {
            [typeof(TestEvent).FullName!] = typeof(TestEvent),
        };
        var processor = new EventStoreDomainEventProcessor(
            provider.GetRequiredService<IServiceScopeFactory>(),
            registry,
            markerStore,
            NullLogger<EventStoreDomainEventProcessor>.Instance);
        EventStoreDomainEventEnvelope envelope = Envelope(s_messageId, "t1", PayloadFor("t1", 7));

        _ = await Should.ThrowAsync<SyntheticNoEffectException>(() => processor.ProcessAsync(envelope));
        EventStoreDomainEventProcessingResult retry = await processor.ProcessAsync(envelope);

        retry.ShouldBe(EventStoreDomainEventProcessingResult.RetryableInProgress);
        markerStore.ReleaseFenceCount.ShouldBe(0);
        firstHandler.Handled.Count.ShouldBe(1);
        secondHandler.InvocationCount.ShouldBe(1);
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public async Task ProcessAsync_OperationCanceledOrCanceledTokenNoEffectException_KeepsMarkerOwnedWithoutRedispatch(
        bool throwOperationCanceled,
        bool cancelToken) {
        using var cancellation = new CancellationTokenSource();
        var handler = new CanceledNoEffectHandler(cancelToken ? cancellation : null, throwOperationCanceled);
        var markerStore = new FencedDurableStyleMarkerStore();
        using ServiceProvider provider = new ServiceCollection()
            .AddSingleton<IEventStoreDomainEventHandler<TestEvent>>(handler)
            .BuildServiceProvider();
        var registry = new Dictionary<string, Type>(StringComparer.Ordinal) {
            [typeof(TestEvent).FullName!] = typeof(TestEvent),
        };
        var processor = new EventStoreDomainEventProcessor(
            provider.GetRequiredService<IServiceScopeFactory>(),
            registry,
            markerStore,
            NullLogger<EventStoreDomainEventProcessor>.Instance);
        EventStoreDomainEventEnvelope envelope = Envelope(s_messageId, "t1", PayloadFor("t1", 7));

        _ = await Should.ThrowAsync<Exception>(() => processor.ProcessAsync(envelope, cancellation.Token));
        EventStoreDomainEventProcessingResult retry = await processor.ProcessAsync(envelope);

        retry.ShouldBe(EventStoreDomainEventProcessingResult.RetryableInProgress);
        markerStore.ReleaseFenceCount.ShouldBe(0);
        handler.InvocationCount.ShouldBe(1);
    }

    [Fact]
    public async Task ProcessAsync_RealDaprMarkerStore_FirstHandlerNoEffectException_ReleasesDurableFenceLogsDebugAndAllowsExactRedelivery() {
        var handler = new NoEffectFailingOnceHandler();
        var logger = new CapturingLogger<EventStoreDomainEventProcessor>();
        DaprEventStoreDomainEventMarkerStore markerStore = CreateRealDaprMarkerStore(out Dictionary<string, (EventStoreDomainEventMarkerRecord Record, string ETag)> state);
        using ServiceProvider provider = new ServiceCollection()
            .AddSingleton<IEventStoreDomainEventHandler<TestEvent>>(handler)
            .BuildServiceProvider();
        var registry = new Dictionary<string, Type>(StringComparer.Ordinal) {
            [typeof(TestEvent).FullName!] = typeof(TestEvent),
        };
        var processor = new EventStoreDomainEventProcessor(
            provider.GetRequiredService<IServiceScopeFactory>(),
            registry,
            markerStore,
            logger);
        EventStoreDomainEventEnvelope envelope = Envelope(s_messageId, "t1", PayloadFor("t1", 7));
        EventStoreDomainEventEnvelope conflicting = envelope with { Payload = PayloadFor("t1", 99) };

        _ = await Should.ThrowAsync<SyntheticNoEffectException>(() => processor.ProcessAsync(envelope));

        // Real Dapr marker transitions to Released while preserving fingerprint and fence for conflict detection.
        EventStoreDomainEventMarkerRecord releasedRecord = state.Values.ShouldHaveSingleItem().Record;
        releasedRecord.State.ShouldBe(EventStoreDomainEventMarkerState.Released);
        releasedRecord.Fingerprint.ShouldNotBeNullOrWhiteSpace();
        releasedRecord.Fence.ShouldNotBe(Guid.Empty);

        // Metadata-only Debug log recorded for confirmed no-effect marker release.
        Enumerable.Range(0, logger.StructuredLevels.Count)
            .Where(index => logger.StructuredLevels[index] == LogLevel.Debug
                && Equals(logger.StructuredEntries[index].GetValueOrDefault("MessageId"), s_messageId)
                && Equals(logger.StructuredEntries[index].GetValueOrDefault("ExceptionType"), nameof(SyntheticNoEffectException)))
            .ShouldHaveSingleItem();

        (await processor.ProcessAsync(conflicting)).ShouldBe(EventStoreDomainEventProcessingResult.RetryableContentConflict);
        handler.InvocationCount.ShouldBe(1);

        (await processor.ProcessAsync(envelope)).ShouldBe(EventStoreDomainEventProcessingResult.Processed);
        (await processor.ProcessAsync(envelope)).ShouldBe(EventStoreDomainEventProcessingResult.Duplicate);
        handler.InvocationCount.ShouldBe(2);
        state.Values.ShouldHaveSingleItem().Record.State.ShouldBe(EventStoreDomainEventMarkerState.Completed);
    }

    [Fact]
    public async Task ProcessAsync_FirstHandlerNoEffectException_ShortCircuitsSubsequentHandlerAndAllowsExactRedelivery() {
        var firstHandler = new NoEffectFailingOnceHandler();
        var secondHandler = new CapturingHandler();
        var markerStore = new FencedDurableStyleMarkerStore();
        using ServiceProvider provider = new ServiceCollection()
            .AddSingleton<IEventStoreDomainEventHandler<TestEvent>>(firstHandler)
            .AddSingleton<IEventStoreDomainEventHandler<TestEvent>>(secondHandler)
            .BuildServiceProvider();
        var registry = new Dictionary<string, Type>(StringComparer.Ordinal) {
            [typeof(TestEvent).FullName!] = typeof(TestEvent),
        };
        var processor = new EventStoreDomainEventProcessor(
            provider.GetRequiredService<IServiceScopeFactory>(),
            registry,
            markerStore,
            NullLogger<EventStoreDomainEventProcessor>.Instance);
        EventStoreDomainEventEnvelope envelope = Envelope(s_messageId, "t1", PayloadFor("t1", 7));

        _ = await Should.ThrowAsync<SyntheticNoEffectException>(() => processor.ProcessAsync(envelope));

        // Handler #1 must not run on the failed attempt.
        secondHandler.Handled.ShouldBeEmpty();
        markerStore.ReleaseFenceCount.ShouldBe(1);

        EventStoreDomainEventProcessingResult retry = await processor.ProcessAsync(envelope);
        retry.ShouldBe(EventStoreDomainEventProcessingResult.Processed);
        firstHandler.InvocationCount.ShouldBe(2);
        secondHandler.Handled.Count.ShouldBe(1);
    }

    [Fact]
    public async Task ProcessAsync_RealDaprMarkerStore_FirstHandlerNonNoEffectException_KeepsDurableFenceHeldWithoutDebugReleaseLog() {
        var handler = new FailingOnceHandler();
        var logger = new CapturingLogger<EventStoreDomainEventProcessor>();
        DaprEventStoreDomainEventMarkerStore markerStore = CreateRealDaprMarkerStore(out Dictionary<string, (EventStoreDomainEventMarkerRecord Record, string ETag)> state);
        using ServiceProvider provider = new ServiceCollection()
            .AddSingleton<IEventStoreDomainEventHandler<TestEvent>>(handler)
            .BuildServiceProvider();
        var registry = new Dictionary<string, Type>(StringComparer.Ordinal) {
            [typeof(TestEvent).FullName!] = typeof(TestEvent),
        };
        var processor = new EventStoreDomainEventProcessor(
            provider.GetRequiredService<IServiceScopeFactory>(),
            registry,
            markerStore,
            logger);
        EventStoreDomainEventEnvelope envelope = Envelope(s_messageId, "t1", PayloadFor("t1", 7));

        _ = await Should.ThrowAsync<InvalidOperationException>(() => processor.ProcessAsync(envelope));

        EventStoreDomainEventMarkerRecord retained = state.Values.ShouldHaveSingleItem().Record;
        retained.State.ShouldBe(EventStoreDomainEventMarkerState.InProgress);
        Enumerable.Range(0, logger.StructuredLevels.Count)
            .Where(index => logger.StructuredLevels[index] == LogLevel.Debug
                && logger.StructuredEntries[index].ContainsKey("ExceptionType"))
            .ShouldBeEmpty();

        (await processor.ProcessAsync(envelope)).ShouldBe(EventStoreDomainEventProcessingResult.RetryableInProgress);
        handler.InvocationCount.ShouldBe(1);
    }

    [Fact]
    public async Task ProcessAsync_ReleaseFenceFailureDuringNoEffectRelease_LogsWarningWithoutMaskingOriginalException() {
        var handler = new NoEffectFailingOnceHandler();
        var logger = new CapturingLogger<EventStoreDomainEventProcessor>();
        var markerStore = new ThrowingReleaseFenceMarkerStore();
        using ServiceProvider provider = new ServiceCollection()
            .AddSingleton<IEventStoreDomainEventHandler<TestEvent>>(handler)
            .BuildServiceProvider();
        var registry = new Dictionary<string, Type>(StringComparer.Ordinal) {
            [typeof(TestEvent).FullName!] = typeof(TestEvent),
        };
        var processor = new EventStoreDomainEventProcessor(
            provider.GetRequiredService<IServiceScopeFactory>(),
            registry,
            markerStore,
            logger);
        EventStoreDomainEventEnvelope envelope = Envelope(s_messageId, "t1", PayloadFor("t1", 7));

        _ = await Should.ThrowAsync<SyntheticNoEffectException>(() => processor.ProcessAsync(envelope));

        markerStore.ReleaseFenceAttempts.ShouldBe(1);
        WarningsWith(logger, "ExceptionType").ShouldContain(entry =>
            Equals(entry.GetValueOrDefault("MessageId"), s_messageId)
            && Equals(entry.GetValueOrDefault("ExceptionType"), nameof(IOException)));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("../work")]
    [InlineData("WORK")]
    [InlineData("work-tree\n")]
    public void AddDomainSubscription_RejectsInvalidDomainNames(string? domain) {
        var options = EventStoreDomainEventsOptions.ForDomain("work");

        _ = Should.Throw<ArgumentException>(() => options.AddDomainSubscription(domain!));
    }

    [Fact]
    public void AddDomainSubscription_RejectsDuplicateAndMoreThanSixteenDomains() {
        var options = EventStoreDomainEventsOptions.ForDomain("work");
        options.AddDomainSubscription("work-tree");

        _ = Should.Throw<InvalidOperationException>(() => options.AddDomainSubscription("work-tree"));

        for (int i = 1; i < EventStoreDomainEventsOptions.MaxAdditionalSubscriptions; i++) {
            options.AddDomainSubscription($"extra-{i}");
        }

        _ = Should.Throw<InvalidOperationException>(() => options.AddDomainSubscription("extra-overflow"));
    }

    [Theory]
    [InlineData(null, "/work/events")]
    [InlineData("", "/work/events")]
    [InlineData("WORK.events", "/WORK/events")]
    [InlineData("work.other", "/work/events")]
    [InlineData("work.events", "/other/events")]
    public void GetSubscriptions_RejectsNullOrNonCanonicalPrimary(string? topic, string route) {
        var options = new EventStoreDomainEventsOptions {
            TopicName = topic!,
            SubscriptionRoute = route,
        };
        options.AddDomainSubscription("work-tree");

        _ = Should.Throw<InvalidOperationException>(() => options.GetSubscriptions().ToArray());
    }

    [Fact]
    public void GetSubscriptions_ClonesStayDomainBoundAndIsolatedFromLaterMutations() {
        var options = EventStoreDomainEventsOptions.ForDomain("work");
        options.AddDomainSubscription("work-tree");

        EventStoreDomainEventsOptions[] subscriptions = [.. options.GetSubscriptions()];
        subscriptions.Length.ShouldBe(2);
        EventStoreDomainEventsOptions secondary = subscriptions[1];
        secondary.TopicName.ShouldBe("work-tree.events");
        secondary.SubscriptionRoute.ShouldBe("/work-tree/events");
        secondary.HasAdditionalSubscriptions.ShouldBeTrue();

        options.AddDomainSubscription("work-extra");
        secondary.GetSubscriptions().Select(s => s.TopicName).ShouldBe(["work-tree.events"]);
    }

    [Fact]
    public async Task InMemoryMarkerStore_ForSubscription_PreservesPrimaryBounds() {
        var primaryOptions = new EventStoreDomainEventsOptions {
            DevelopmentMarkerCapacity = 1,
            DevelopmentMarkerRetention = TimeSpan.FromHours(1),
        };
        var primary = new InMemoryEventStoreDomainEventMarkerStore(primaryOptions);
        var secondaryOptions = new EventStoreDomainEventsOptions {
            TopicName = "work-tree.events",
            SubscriptionRoute = "/work-tree/events",
            DevelopmentMarkerCapacity = 1000,
            DevelopmentMarkerRetention = TimeSpan.FromDays(10),
        };
        InMemoryEventStoreDomainEventMarkerStore secondary = primary.ForSubscription(secondaryOptions);

        string fingerprint = EventStorePayloadFingerprint.Compute("payload"u8);
        (await secondary.TryAcquireContentAsync(s_messageId, fingerprint)).Result
            .ShouldBe(EventStoreDomainEventMarkerAcquisitionResult.Acquired);
        (await secondary.TryAcquireContentAsync(s_secondMessageId, fingerprint)).Result
            .ShouldBe(EventStoreDomainEventMarkerAcquisitionResult.InProgress);
    }

    [Fact]
    public async Task ForSubscription_ForwardsPayloadAggregateIdPropertyName() {
        var handler = new CapturingHandler();
        using ServiceProvider provider = new ServiceCollection()
            .AddSingleton<IEventStoreDomainEventHandler<TestEvent>>(handler)
            .BuildServiceProvider();
        var registry = new Dictionary<string, Type>(StringComparer.Ordinal) {
            [typeof(TestEvent).FullName!] = typeof(TestEvent),
        };
        var primary = new EventStoreDomainEventProcessor(
            provider.GetRequiredService<IServiceScopeFactory>(),
            registry,
            new InMemoryEventStoreDomainEventMarkerStore(),
            NullLogger<EventStoreDomainEventProcessor>.Instance,
            payloadAggregateIdPropertyName: nameof(TestEvent.TenantId));
        EventStoreDomainEventProcessor secondary = primary.ForSubscription(EventStoreDomainEventsOptions.ForDomain("work-tree"));

        EventStoreDomainEventEnvelope mismatched = Envelope(s_messageId, "other-aggregate", PayloadFor("tenant-1", 1));
        (await secondary.ProcessAsync(mismatched)).ShouldBe(EventStoreDomainEventProcessingResult.SkippedAggregateMismatch);
        handler.Handled.ShouldBeEmpty();

        EventStoreDomainEventEnvelope matched = Envelope(s_secondMessageId, "tenant-1", PayloadFor("tenant-1", 2));
        (await secondary.ProcessAsync(matched)).ShouldBe(EventStoreDomainEventProcessingResult.Processed);
        handler.Handled.ShouldHaveSingleItem().Event.Value.ShouldBe(2);
    }
}
