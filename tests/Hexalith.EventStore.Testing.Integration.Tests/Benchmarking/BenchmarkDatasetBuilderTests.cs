using System.Text.Json;

using Hexalith.EventStore.Contracts.Identity;
using Hexalith.EventStore.Contracts.Security;
using Hexalith.EventStore.Server.Actors;
using Hexalith.EventStore.Server.Events;
using Hexalith.EventStore.Testing.Integration.Benchmarking;

using Shouldly;

namespace Hexalith.EventStore.Testing.Integration.Tests.Benchmarking;

public class BenchmarkDatasetBuilderTests {
    private static readonly DateTimeOffset _timestamp = new(2026, 7, 14, 10, 0, 0, TimeSpan.Zero);

    [Theory]
    [InlineData(2, 4)]
    [InlineData(3, 2)]
    [InlineData(5, 1)]
    public async Task SeedAsync_EachTransactionAdvancesExactlyItsOwnInterval(int maxOperations, int expectedSaves) {
        var handler = new RecordingActorStateHttpMessageHandler();
        using var http = new HttpClient(handler);
        var identity = new AggregateIdentity("tenant-a", "counter", "bounded");
        var saves = new List<AggregateMetadata>();
        handler.UpsertJsonTransform = (key, json) => {
            if (key == identity.MetadataKey) {
                saves.Add(JsonSerializer.Deserialize<AggregateMetadata>(json, JsonSerializerOptions.Web).ShouldNotBeNull());
            }
            return json;
        };
        using var builder = new BenchmarkDatasetBuilder(http, new Uri("http://localhost:3500"),
            new RecordingGlobalPositionAllocator(1), "AggregateActor", new RecordingBenchmarkActorLifecycle(),
            new BenchmarkDatasetBuilderOptions { MaxOperationsPerTransaction = maxOperations });

        await builder.SeedAsync(CreateDefinition(identity, 3, includeSnapshot: true), TestContext.Current.CancellationToken);

        saves.Count.ShouldBe(expectedSaves);
        handler.TransactionKeys.Count.ShouldBe(expectedSaves);
        long head = 0;
        for (int i = 0; i < saves.Count; i++) {
            var keys = handler.TransactionKeys[i];
            keys.Last().ShouldBe(identity.MetadataKey);
            foreach (string key in keys.Where(key => key.StartsWith(identity.EventStreamKeyPrefix, StringComparison.Ordinal))) {
                key.ShouldBe($"{identity.EventStreamKeyPrefix}{++head}");
            }
            saves[i].StateRevision.ShouldBe(i + 1);
            saves[i].CurrentSequence.ShouldBe(head);
        }
        head.ShouldBe(3);
    }

    [Fact]
    public async Task SeedAsync_ReservesMetadataWithinTheByteLimitBeforeAllocatingPositions() {
        var identity = new AggregateIdentity("tenant-a", "counter", "byte-bound");
        var definition = CreateDefinition(identity, 2, includeSnapshot: false);
        var token = TestContext.Current.CancellationToken;
        var sizing = new RecordingActorStateHttpMessageHandler();
        using var sizingClient = new HttpClient(sizing);
        using var sizingBuilder = new BenchmarkDatasetBuilder(sizingClient, new Uri("http://localhost:3500"),
            new RecordingGlobalPositionAllocator(long.MaxValue - 10), "AggregateActor", new RecordingBenchmarkActorLifecycle(),
            new BenchmarkDatasetBuilderOptions { MaxOperationsPerTransaction = 2 });
        await sizingBuilder.SeedAsync(definition, token);

        int limit = sizing.TransactionBytes.Max();
        foreach (int bound in new[] { limit, limit - 1 }) {
            var handler = new RecordingActorStateHttpMessageHandler();
            using var client = new HttpClient(handler);
            var allocator = new RecordingGlobalPositionAllocator(long.MaxValue - 10);
            using var builder = new BenchmarkDatasetBuilder(client, new Uri("http://localhost:3500"), allocator,
                "AggregateActor", new RecordingBenchmarkActorLifecycle(),
                new BenchmarkDatasetBuilderOptions { MaxTransactionBytes = bound });
            if (bound == limit) {
                await builder.SeedAsync(definition, token);
                handler.TransactionBytes.ShouldBe(sizing.TransactionBytes);
                handler.TransactionKeys.Count.ShouldBe(2);
                handler.TransactionKeys.All(keys => keys.Last() == identity.MetadataKey).ShouldBeTrue();
            }
            else {
                await Should.ThrowAsync<ArgumentException>(() => builder.SeedAsync(definition, token));
                allocator.AllocationCount.ShouldBe(0);
                handler.GetCount.ShouldBe(0);
                handler.PostCount.ShouldBe(0);
            }
        }
    }

    [Fact]
    public async Task SeedAsync_WritesBoundedTransactionsWithMetadataLastThenCleanupRemovesState() {
        var handler = new RecordingActorStateHttpMessageHandler();
        using var httpClient = new HttpClient(handler);
        var allocator = new RecordingGlobalPositionAllocator(501);
        var lifecycle = new RecordingBenchmarkActorLifecycle();
        var options = new BenchmarkDatasetBuilderOptions {
            MaxOperationsPerTransaction = 2,
            MaxTransactionBytes = 4096,
            MaxConcurrentActors = 1,
        };
        using var builder = new BenchmarkDatasetBuilder(
            httpClient,
            new Uri("http://localhost:3500"),
            allocator,
            "AggregateActor",
            lifecycle,
            options);
        AggregateIdentity identity = new("tenant-a", "counter", "benchmark-a");
        BenchmarkDatasetDefinition definition = CreateDefinition(identity, 3, includeSnapshot: true);

        BenchmarkDatasetReceipt receipt = await builder.SeedAsync(definition, TestContext.Current.CancellationToken)
            .ConfigureAwait(true);

        receipt.DatasetId.ShouldBe("unit-dataset");
        receipt.Fingerprint.Length.ShouldBe(64);
        receipt.EventCount.ShouldBe(3);
        receipt.FirstGlobalPosition.ShouldBe(501);
        receipt.LastGlobalPosition.ShouldBe(503);
        allocator.AllocationCount.ShouldBe(1);
        allocator.RequestedCount.ShouldBe(3);
        lifecycle.ActivationCount.ShouldBe(2);
        lifecycle.DeactivationCount.ShouldBe(2);
        handler.TransactionKeys.Count.ShouldBe(4);
        for (int index = 0; index < 3; index++) {
            handler.TransactionKeys[index].ShouldBe([$"{identity.EventStreamKeyPrefix}{index + 1}", identity.MetadataKey]);
        }
        handler.TransactionKeys[3].ShouldBe([identity.SnapshotKey, identity.MetadataKey]);
        handler.TransactionKeys.SelectMany(static keys => keys).Last().ShouldBe(identity.MetadataKey);
        handler.TransactionKeys.All(keys => keys.Count <= options.MaxOperationsPerTransaction).ShouldBeTrue();
        handler.TransactionBytes.All(bytes => bytes <= options.MaxTransactionBytes).ShouldBeTrue();
        handler.ContainsState(identity, identity.MetadataKey).ShouldBeTrue();
        handler.ContainsState(identity, identity.SnapshotKey).ShouldBeTrue();
        string metadataJson = handler.GetStateJson(identity, identity.MetadataKey).ShouldNotBeNull();
        metadataJson.ShouldContain("\"stateRevision\":4", Case.Sensitive);
        metadataJson.ShouldNotContain("\"StateRevision\"", Case.Sensitive);
        using (JsonDocument metadataDocument = JsonDocument.Parse(metadataJson)) {
            metadataDocument.RootElement.GetProperty("stateRevision").GetInt64().ShouldBe(4);
            metadataDocument.RootElement.GetProperty("currentSequence").GetInt64().ShouldBe(3);
            metadataDocument.RootElement.TryGetProperty("StateRevision", out _).ShouldBeFalse();
        }

        string eventJson = handler.GetStateJson(identity, $"{identity.EventStreamKeyPrefix}1").ShouldNotBeNull();
        eventJson.ShouldNotContain("\"SequenceNumber\"", Case.Sensitive);
        using (JsonDocument eventDocument = JsonDocument.Parse(eventJson)) {
            eventDocument.RootElement.GetProperty("messageId").GetString().ShouldBe("message-1");
            eventDocument.RootElement.GetProperty("sequenceNumber").GetInt64().ShouldBe(1);
            eventDocument.RootElement.TryGetProperty("SequenceNumber", out _).ShouldBeFalse();
            eventDocument.RootElement.TryGetProperty("MessageId", out _).ShouldBeFalse();
        }

        string snapshotJson = handler.GetStateJson(identity, identity.SnapshotKey).ShouldNotBeNull();
        snapshotJson.ShouldNotContain("\"SequenceNumber\"", Case.Sensitive);
        using (JsonDocument snapshotDocument = JsonDocument.Parse(snapshotJson)) {
            snapshotDocument.RootElement.GetProperty("sequenceNumber").GetInt64().ShouldBe(1);
            snapshotDocument.RootElement.GetProperty("createdAt").GetDateTimeOffset().ShouldBe(_timestamp);
            snapshotDocument.RootElement.TryGetProperty("SequenceNumber", out _).ShouldBeFalse();
            snapshotDocument.RootElement.TryGetProperty("CreatedAt", out _).ShouldBeFalse();
        }

        await builder.CleanupAsync(receipt, TestContext.Current.CancellationToken).ConfigureAwait(true);

        handler.ContainsState(identity, identity.MetadataKey).ShouldBeFalse();
        handler.ContainsState(identity, identity.SnapshotKey).ShouldBeFalse();
        for (int sequence = 1; sequence <= 3; sequence++) {
            handler.ContainsState(identity, $"{identity.EventStreamKeyPrefix}{sequence}").ShouldBeFalse();
        }

        allocator.AllocationCount.ShouldBe(1);
        lifecycle.ActivationCount.ShouldBe(3);
        lifecycle.DeactivationCount.ShouldBe(3);
    }

    [Fact]
    public async Task SeedAsync_InvalidEventFailsBeforePreflightOrRangeAllocation() {
        var handler = new RecordingActorStateHttpMessageHandler();
        using var httpClient = new HttpClient(handler);
        var allocator = new RecordingGlobalPositionAllocator(1);
        var lifecycle = new RecordingBenchmarkActorLifecycle();
        using var builder = new BenchmarkDatasetBuilder(
            httpClient,
            new Uri("http://localhost:3500"),
            allocator,
            "AggregateActor",
            lifecycle);
        AggregateIdentity identity = new("tenant-a", "counter", "invalid-event");
        BenchmarkDatasetDefinition valid = CreateDefinition(identity, 1, includeSnapshot: false);
        BenchmarkEventDefinition source = valid.Aggregates[0].Events[0];
        var definition = valid with {
            Aggregates = [valid.Aggregates[0] with { Events = [source with { MessageId = " " }] }],
        };

        await Should.ThrowAsync<ArgumentException>(
            () => builder.SeedAsync(definition, TestContext.Current.CancellationToken)).ConfigureAwait(true);

        handler.GetCount.ShouldBe(0);
        handler.PostCount.ShouldBe(0);
        allocator.AllocationCount.ShouldBe(0);
        lifecycle.ActivationCount.ShouldBe(0);
    }

    [Fact]
    public async Task SeedAsync_PreflightsEveryStreamBeforeAllocatingAndRejectsExistingMetadata() {
        var handler = new RecordingActorStateHttpMessageHandler();
        using var httpClient = new HttpClient(handler);
        var allocator = new RecordingGlobalPositionAllocator(1);
        var lifecycle = new RecordingBenchmarkActorLifecycle();
        var options = new BenchmarkDatasetBuilderOptions { MaxConcurrentActors = 1 };
        using var builder = new BenchmarkDatasetBuilder(
            httpClient,
            new Uri("http://localhost:3500"),
            allocator,
            "AggregateActor",
            lifecycle,
            options);
        AggregateIdentity firstIdentity = new("tenant-a", "counter", "aggregate-a");
        AggregateIdentity existingIdentity = new("tenant-a", "counter", "aggregate-b");
        handler.SeedState(existingIdentity, existingIdentity.MetadataKey, new AggregateMetadata(1, _timestamp, null));
        var definition = new BenchmarkDatasetDefinition(
            "preflight-dataset",
            [
                CreateAggregate(firstIdentity, 1, includeSnapshot: false),
                CreateAggregate(existingIdentity, 1, includeSnapshot: false),
            ]);

        await Should.ThrowAsync<InvalidOperationException>(
            () => builder.SeedAsync(definition, TestContext.Current.CancellationToken)).ConfigureAwait(true);

        handler.GetCount.ShouldBe(2);
        handler.PostCount.ShouldBe(0);
        allocator.AllocationCount.ShouldBe(0);
        lifecycle.ActivationCount.ShouldBe(0);
    }

    [Fact]
    public async Task SeedAsync_ProductionActorVisibilityCheckRejectsRacedStreamBeforeAllocation() {
        var handler = new RecordingActorStateHttpMessageHandler();
        using var httpClient = new HttpClient(handler);
        var allocator = new RecordingGlobalPositionAllocator(1);
        var lifecycle = new RecordingBenchmarkActorLifecycle();
        using var builder = new BenchmarkDatasetBuilder(
            httpClient,
            new Uri("http://localhost:3500"),
            allocator,
            "AggregateActor",
            lifecycle);
        AggregateIdentity identity = new("tenant-a", "counter", "actor-visible-stream");
        lifecycle.SetMetadata(identity, new AggregateStreamMetadata(Exists: true, CurrentSequence: 1));
        BenchmarkDatasetDefinition definition = CreateDefinition(identity, 1, includeSnapshot: false);

        await Should.ThrowAsync<InvalidOperationException>(
            () => builder.SeedAsync(definition, TestContext.Current.CancellationToken)).ConfigureAwait(true);

        handler.GetCount.ShouldBe(1);
        handler.PostCount.ShouldBe(0);
        allocator.AllocationCount.ShouldBe(0);
        lifecycle.ActivationCount.ShouldBe(1);
        lifecycle.DeactivationCount.ShouldBe(1);
    }

    [Fact]
    public async Task SeedAsync_ReactivatesEveryActorImmediatelyForItsWritePhase() {
        var handler = new RecordingActorStateHttpMessageHandler();
        using var httpClient = new HttpClient(handler);
        var allocator = new RecordingGlobalPositionAllocator(10);
        var lifecycle = new RecordingBenchmarkActorLifecycle();
        var options = new BenchmarkDatasetBuilderOptions { MaxConcurrentActors = 1 };
        using var builder = new BenchmarkDatasetBuilder(
            httpClient,
            new Uri("http://localhost:3500"),
            allocator,
            "AggregateActor",
            lifecycle,
            options);
        var definition = new BenchmarkDatasetDefinition(
            "multi-actor-lifecycle",
            [
                CreateAggregate(new AggregateIdentity("tenant-a", "counter", "aggregate-a"), 1, includeSnapshot: false),
                CreateAggregate(new AggregateIdentity("tenant-a", "counter", "aggregate-b"), 1, includeSnapshot: false),
            ]);

        BenchmarkDatasetReceipt receipt = await builder.SeedAsync(
            definition,
            TestContext.Current.CancellationToken).ConfigureAwait(true);

        receipt.AggregateCount.ShouldBe(2);
        lifecycle.ActivationCount.ShouldBe(4);
        lifecycle.DeactivationCount.ShouldBe(4);
    }

    [Fact]
    public async Task SeedAsync_TransactionFailurePreservesPrimaryErrorAndCanBeCleanedUp() {
        var handler = new RecordingActorStateHttpMessageHandler();
        handler.FailPostAttempt = 2;
        using var httpClient = new HttpClient(handler);
        var allocator = new RecordingGlobalPositionAllocator(1);
        var lifecycle = new RecordingBenchmarkActorLifecycle {
            DeactivationException = new InvalidOperationException("Synthetic deactivation failure."),
            DeactivationFailureAtCount = 2,
        };
        using var builder = new BenchmarkDatasetBuilder(
            httpClient,
            new Uri("http://localhost:3500"),
            allocator,
            "AggregateActor",
            lifecycle,
            new BenchmarkDatasetBuilderOptions { MaxOperationsPerTransaction = 3 });
        BenchmarkDatasetDefinition definition = CreateDefinition(
            new AggregateIdentity("tenant-a", "counter", "transaction-failure"),
            3,
            includeSnapshot: false);

        InvalidOperationException exception = await Should.ThrowAsync<InvalidOperationException>(
            () => builder.SeedAsync(definition, TestContext.Current.CancellationToken)).ConfigureAwait(true);

        exception.Message.ShouldContain("ERR_SYNTHETIC_TRANSACTION_FAILURE");
        exception.Message.ShouldNotContain("Amount");
        exception.Data["BenchmarkActorDeactivationFailure"].ShouldBe(typeof(InvalidOperationException).FullName);
        allocator.AllocationCount.ShouldBe(1);
        lifecycle.ActivationCount.ShouldBe(2);
        lifecycle.DeactivationCount.ShouldBe(2);
        AggregateIdentity identity = definition.Aggregates[0].Identity;
        handler.ContainsState(identity, $"{identity.EventStreamKeyPrefix}1").ShouldBeTrue();
        handler.ContainsState(identity, $"{identity.EventStreamKeyPrefix}2").ShouldBeTrue();
        handler.ContainsState(identity, $"{identity.EventStreamKeyPrefix}3").ShouldBeFalse();
        var prefix = JsonSerializer.Deserialize<AggregateMetadata>(
            handler.GetStateJson(identity, identity.MetadataKey).ShouldNotBeNull(), JsonSerializerOptions.Web).ShouldNotBeNull();
        prefix.CurrentSequence.ShouldBe(2);
        prefix.StateRevision.ShouldBe(1);

        handler.FailPostAttempt = 0;
        await builder.CleanupAsync(definition, TestContext.Current.CancellationToken).ConfigureAwait(true);

        handler.ContainsState(identity, $"{identity.EventStreamKeyPrefix}1").ShouldBeFalse();
        lifecycle.ActivationCount.ShouldBe(3);
        lifecycle.DeactivationCount.ShouldBe(3);
    }

    [Fact]
    public async Task SeedAsync_SnapshotCreatedAtMismatchFailsReadBackValidation() {
        var handler = new RecordingActorStateHttpMessageHandler();
        using var httpClient = new HttpClient(handler);
        var allocator = new RecordingGlobalPositionAllocator(1);
        var lifecycle = new RecordingBenchmarkActorLifecycle();
        AggregateIdentity identity = new("tenant-a", "counter", "snapshot-timestamp-drift");
        handler.UpsertJsonTransform = (key, json) => {
            if (!string.Equals(key, identity.SnapshotKey, StringComparison.Ordinal)) {
                return json;
            }

            SnapshotRecord snapshot = JsonSerializer.Deserialize<SnapshotRecord>(json, JsonSerializerOptions.Web)!;
            return JsonSerializer.Serialize(
                snapshot with { CreatedAt = snapshot.CreatedAt.AddMinutes(1) },
                JsonSerializerOptions.Web);
        };
        using var builder = new BenchmarkDatasetBuilder(
            httpClient,
            new Uri("http://localhost:3500"),
            allocator,
            "AggregateActor",
            lifecycle);
        BenchmarkDatasetDefinition definition = CreateDefinition(identity, 2, includeSnapshot: true);

        InvalidOperationException exception = await Should.ThrowAsync<InvalidOperationException>(
            () => builder.SeedAsync(definition, TestContext.Current.CancellationToken)).ConfigureAwait(true);

        exception.Message.ShouldContain("snapshot read-back validation failed");
        lifecycle.ActivationCount.ShouldBe(2);
        lifecycle.DeactivationCount.ShouldBe(2);

        await builder.CleanupAsync(definition, TestContext.Current.CancellationToken).ConfigureAwait(true);
    }

    [Theory]
    [InlineData(0L)]
    [InlineData(2L)]
    public async Task SeedAsync_MetadataStateRevisionMismatchFailsReadBackValidation(long corruptedStateRevision) {
        var handler = new RecordingActorStateHttpMessageHandler();
        using var httpClient = new HttpClient(handler);
        var allocator = new RecordingGlobalPositionAllocator(1);
        var lifecycle = new RecordingBenchmarkActorLifecycle();
        AggregateIdentity identity = new("tenant-a", "counter", $"metadata-revision-drift-{corruptedStateRevision}");
        handler.UpsertJsonTransform = (key, json) => {
            if (!string.Equals(key, identity.MetadataKey, StringComparison.Ordinal)) {
                return json;
            }

            AggregateMetadata metadata = JsonSerializer.Deserialize<AggregateMetadata>(json, JsonSerializerOptions.Web)!;
            return JsonSerializer.Serialize(
                metadata with { StateRevision = corruptedStateRevision },
                JsonSerializerOptions.Web);
        };
        using var builder = new BenchmarkDatasetBuilder(
            httpClient,
            new Uri("http://localhost:3500"),
            allocator,
            "AggregateActor",
            lifecycle);
        BenchmarkDatasetDefinition definition = CreateDefinition(identity, 2, includeSnapshot: false);

        InvalidOperationException exception = await Should.ThrowAsync<InvalidOperationException>(
            () => builder.SeedAsync(definition, TestContext.Current.CancellationToken)).ConfigureAwait(true);

        exception.Message.ShouldContain("metadata read-back validation failed");
        lifecycle.ActivationCount.ShouldBe(2);
        lifecycle.DeactivationCount.ShouldBe(2);

        await builder.CleanupAsync(definition, TestContext.Current.CancellationToken).ConfigureAwait(true);
    }

    [Fact]
    public async Task SeedAsync_SnapshotFinalTransactionOperationBoundFailsBeforePreflightOrAllocation() {
        var handler = new RecordingActorStateHttpMessageHandler();
        using var httpClient = new HttpClient(handler);
        var allocator = new RecordingGlobalPositionAllocator(1);
        var lifecycle = new RecordingBenchmarkActorLifecycle();
        var options = new BenchmarkDatasetBuilderOptions {
            MaxOperationsPerTransaction = 1,
            MaxTransactionBytes = 4096,
        };
        using var builder = new BenchmarkDatasetBuilder(
            httpClient,
            new Uri("http://localhost:3500"),
            allocator,
            "AggregateActor",
            lifecycle,
            options);
        BenchmarkDatasetDefinition definition = CreateDefinition(
            new AggregateIdentity("tenant-a", "counter", "operation-bound"),
            1,
            includeSnapshot: true);

        ArgumentException exception = await Should.ThrowAsync<ArgumentException>(
            () => builder.SeedAsync(definition, TestContext.Current.CancellationToken)).ConfigureAwait(true);

        exception.Message.ShouldContain("visibility barrier");
        exception.Message.ShouldContain("2 operations");
        handler.GetCount.ShouldBe(0);
        handler.PostCount.ShouldBe(0);
        allocator.AllocationCount.ShouldBe(0);
        lifecycle.ActivationCount.ShouldBe(0);
    }

    [Fact]
    public async Task SeedAsync_SnapshotFinalTransactionByteBoundFailsBeforePreflightOrAllocation() {
        var handler = new RecordingActorStateHttpMessageHandler();
        using var httpClient = new HttpClient(handler);
        var allocator = new RecordingGlobalPositionAllocator(1);
        var lifecycle = new RecordingBenchmarkActorLifecycle();
        var options = new BenchmarkDatasetBuilderOptions {
            MaxOperationsPerTransaction = 2,
            MaxTransactionBytes = 2000,
        };
        using var builder = new BenchmarkDatasetBuilder(
            httpClient,
            new Uri("http://localhost:3500"),
            allocator,
            "AggregateActor",
            lifecycle,
            options);
        AggregateIdentity identity = new("tenant-a", "counter", "byte-bound");
        BenchmarkAggregateDefinition aggregate = CreateAggregate(identity, 1, includeSnapshot: false) with {
            Snapshot = new BenchmarkSnapshotDefinition(
                1,
                JsonSerializer.SerializeToElement(new { Value = new string('x', 1500) }),
                _timestamp,
                EventStorePayloadProtectionMetadata.Unprotected()),
        };
        var definition = new BenchmarkDatasetDefinition("byte-bound-dataset", [aggregate]);

        ArgumentException exception = await Should.ThrowAsync<ArgumentException>(
            () => builder.SeedAsync(definition, TestContext.Current.CancellationToken)).ConfigureAwait(true);

        exception.Message.ShouldContain("visibility barrier");
        exception.Message.ShouldContain("bytes");
        handler.GetCount.ShouldBe(0);
        handler.PostCount.ShouldBe(0);
        allocator.AllocationCount.ShouldBe(0);
        lifecycle.ActivationCount.ShouldBe(0);
    }

    [Fact]
    public async Task SeedAsync_OversizedEventFailsBeforePreflightOrRangeAllocation() {
        var handler = new RecordingActorStateHttpMessageHandler();
        using var httpClient = new HttpClient(handler);
        var allocator = new RecordingGlobalPositionAllocator(1);
        var lifecycle = new RecordingBenchmarkActorLifecycle();
        var options = new BenchmarkDatasetBuilderOptions { MaxTransactionBytes = 256 };
        using var builder = new BenchmarkDatasetBuilder(
            httpClient,
            new Uri("http://localhost:3500"),
            allocator,
            "AggregateActor",
            lifecycle,
            options);
        AggregateIdentity identity = new("tenant-a", "counter", "oversized-event");
        BenchmarkDatasetDefinition source = CreateDefinition(identity, 1, includeSnapshot: false);
        BenchmarkEventDefinition sourceEvent = source.Aggregates[0].Events[0];
        var definition = source with {
            Aggregates = [source.Aggregates[0] with { Events = [sourceEvent with { Payload = new byte[4096] }] }],
        };

        await Should.ThrowAsync<ArgumentException>(
            () => builder.SeedAsync(definition, TestContext.Current.CancellationToken)).ConfigureAwait(true);

        handler.GetCount.ShouldBe(0);
        handler.PostCount.ShouldBe(0);
        allocator.AllocationCount.ShouldBe(0);
        lifecycle.ActivationCount.ShouldBe(0);
    }

    private static BenchmarkAggregateDefinition CreateAggregate(
        AggregateIdentity identity,
        int eventCount,
        bool includeSnapshot) {
        BenchmarkEventDefinition[] events = [
            .. Enumerable.Range(1, eventCount).Select(sequence => new BenchmarkEventDefinition(
                $"message-{sequence}",
                _timestamp.AddSeconds(sequence),
                $"correlation-{sequence}",
                $"causation-{sequence}",
                "benchmark-user",
                "1.0.0",
                "CounterIncremented",
                1,
                "application/json",
                JsonSerializer.SerializeToUtf8Bytes(new { Amount = sequence }),
                EventStorePayloadProtectionMetadata.Unprotected())),
        ];
        BenchmarkSnapshotDefinition? snapshot = includeSnapshot
            ? new BenchmarkSnapshotDefinition(
                1,
                JsonSerializer.SerializeToElement(new { Count = 1 }),
                _timestamp,
                EventStorePayloadProtectionMetadata.Unprotected())
            : null;
        return new BenchmarkAggregateDefinition(identity, "Counter", events, snapshot);
    }

    private static BenchmarkDatasetDefinition CreateDefinition(
        AggregateIdentity identity,
        int eventCount,
        bool includeSnapshot) =>
        new("unit-dataset", [CreateAggregate(identity, eventCount, includeSnapshot)]);
}
