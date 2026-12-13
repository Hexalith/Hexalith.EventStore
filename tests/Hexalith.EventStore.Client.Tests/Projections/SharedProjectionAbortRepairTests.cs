using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

using Hexalith.EventStore.Client.Projections;
using Hexalith.EventStore.Testing.Fakes;

using Shouldly;

namespace Hexalith.EventStore.Client.Tests.Projections;

/// <summary>Checks certified repair against effective COW storage and interrupted normal drain.</summary>
public sealed class SharedProjectionAbortRepairTests
{
    private static readonly SharedProjectionScope s_scope = new("statestore", "tenant", "widget", "repair", ["writer"]);

    /// <summary>Completed repair survives a prepared or committed ordinary journal interruption.</summary>
    /// <param name="committed">Whether interruption follows the actual catch-up commit.</param>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task CompletedRepairResumesAfterPreparedOrCommittedCatchUp(bool committed)
    {
        var store = new InMemoryReadModelStore();
        var states = new AbortRepairFaultStore(store);
        var batches = new AbortRepairBatchFaultStore(store);
        var coordinator = new SharedProjectionEpochCoordinator(states, batches);
        store.SeedRaw(s_scope.StoreName, s_scope.PhysicalKey(0, "index"), Value(7));
        long epoch = await BeginAbortAsync(coordinator, s_scope, 2);
        store.SeedRaw(s_scope.StoreName, s_scope.PhysicalKey(0, "metadata"), Value(99));
        var request = await RequestAsync(coordinator, s_scope, epoch, 0);
        await coordinator.RepairAbortMetadataAsync(s_scope, request);
        if (committed)
        {
            batches.AfterExecute = batch =>
            {
                if (batch.Operations.Any(operation => operation.Key == s_scope.PhysicalKey(0, "index")))
                {
                    batches.AfterExecute = null;
                    throw new IOException("Interrupted after committed catch-up");
                }
            };
        }
        else
        {
            states.InterruptAfterSave = value => value is SharedProjectionEpochState state
                && state.Journal.Any(item => item.Prepared is not null || item.PreparedChunks is not null);
        }
        if (committed)
            await Should.ThrowAsync<SharedProjectionWriteUnavailableException>(() => coordinator.AbortAsync(s_scope, "repair", Fold(coordinator, s_scope)));
        else
            await Should.ThrowAsync<IOException>(() => coordinator.AbortAsync(s_scope, "repair", Fold(coordinator, s_scope)));
        (await coordinator.GetStatusAsync(s_scope)).PendingDeliveryCount.ShouldBe(2);
        var cold = new SharedProjectionEpochCoordinator(store, store);
        await cold.RepairAbortMetadataAsync(s_scope, request);
        await Should.ThrowAsync<InvalidOperationException>(() => cold.RepairAbortMetadataAsync(s_scope, request with { CertificateId = "foreign" }));
        await cold.AbortAsync(s_scope, "repair", Fold(cold, s_scope));
        (await cold.GetStatusAsync(s_scope)).PendingDeliveryCount.ShouldBe(0);
        (await cold.ReadAsync<Dictionary<string, int>>(s_scope, "index")).Value!["value"].ShouldBe(9);
    }

    /// <summary>Nonzero selected generations hide repaired inherited metadata after process recreation.</summary>
    /// <param name="inherited">Whether metadata is inherited from the earlier generation.</param>
    /// <param name="jsonNull">Whether the physically present metadata is JSON null.</param>
    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public async Task CopyOnWriteRepairDeletesEffectiveMetadataAndPreservesNullEvidence(bool inherited, bool jsonNull)
    {
        SharedProjectionScope scope = s_scope with { CopyOnWrite = true };
        var store = new InMemoryReadModelStore();
        var batches = new AbortRepairBatchFaultStore(store);
        var coordinator = new SharedProjectionEpochCoordinator(store, batches);
        _ = await coordinator.RegisterWriterAsync(scope, "writer");
        _ = await coordinator.BeginAsync(scope, "seed", "seed", new Dictionary<string, long>());
        _ = await coordinator.StageStreamingAsync(scope, "seed", Stream([Write("index", 7),
            ReadModelBatchOperation.Write("metadata", JsonDocument.Parse(jsonNull ? "null" : "{\"bad\":1}"), ReadModelBatchConcurrency.LastWrite)]));
        await coordinator.CommitAsync(scope, "seed");
        _ = await coordinator.CatchUpAsync(scope, Fold(coordinator, scope));
        _ = await coordinator.BeginAsync(scope, "advance", "advance", new Dictionary<string, long>());
        _ = await coordinator.StageStreamingAsync(scope, "advance", Stream(inherited ? [Write("other", 1)] :
            [Write("other", 1), ReadModelBatchOperation.Write("metadata", JsonDocument.Parse(jsonNull ? "null" : "{\"bad\":2}"), ReadModelBatchConcurrency.LastWrite)]));
        await coordinator.CommitAsync(scope, "advance");
        _ = await coordinator.CatchUpAsync(scope, Fold(coordinator, scope));
        long epoch = await BeginAbortAsync(coordinator, scope, 1);
        var request = await RequestAsync(coordinator, scope, epoch, 2);
        request.Values[0].SourceGeneration.ShouldBe(inherited ? 1 : 2);
        request.Values[0].OriginalJson.ShouldBe(jsonNull ? "null" : inherited ? "{\"bad\":1}" : "{\"bad\":2}");
        batches.FailRepair = true;
        await Should.ThrowAsync<IOException>(() => coordinator.RepairAbortMetadataAsync(scope, request));
        var cold = new SharedProjectionEpochCoordinator(store, store);
        await cold.RepairAbortMetadataAsync(scope, request);
        (await cold.ReadGenerationJsonAsync(scope, 2, "metadata")).ETag.ShouldBeNull();
        await cold.AbortAsync(scope, "repair", Fold(cold, scope));
        (await new SharedProjectionEpochCoordinator(store, store).ReadGenerationAsync<Dictionary<string, int>>(scope, 2, "metadata")).Value.ShouldBeNull();
        (await cold.ReadAsync<Dictionary<string, int>>(scope, "index")).Value!["value"].ShouldBe(8);
        (await cold.GetAbortRepairAsync(scope)).ShouldNotBeNull().Request.Values[0].OriginalJson.ShouldBe(request.Values[0].OriginalJson);
    }

    /// <summary>Source mutation during the final metadata deletion cannot complete the reservation.</summary>
    [Fact]
    public async Task SourceMutationDuringFinalDeleteRetainsReservedFence()
    {
        var store = new InMemoryReadModelStore();
        var batches = new AbortRepairBatchFaultStore(store);
        var coordinator = new SharedProjectionEpochCoordinator(store, batches);
        store.SeedRaw(s_scope.StoreName, s_scope.PhysicalKey(0, "index"), JsonDocument.Parse("null"));
        long epoch = await BeginAbortAsync(coordinator, s_scope, 1);
        store.SeedRaw(s_scope.StoreName, s_scope.PhysicalKey(0, "metadata"), Value(99));
        var request = await RequestAsync(coordinator, s_scope, epoch, 0);
        request.SourceGuards[0].ContentDigest.ShouldBe(Convert.ToHexString(SHA256.HashData("null"u8)));
        batches.AfterExecute = _ => store.SeedRaw(s_scope.StoreName, s_scope.PhysicalKey(0, "index"), Value(8));
        await Should.ThrowAsync<InvalidOperationException>(() => coordinator.RepairAbortMetadataAsync(s_scope, request));
        var state = (await store.GetAsync<SharedProjectionEpochState>(s_scope.StoreName, s_scope.StateKey)).Value!;
        state.AbortRepairCompleted.ShouldBeFalse(); state.AbortRepair.ShouldNotBeNull();
        (await coordinator.GetStatusAsync(s_scope)).PendingDeliveryCount.ShouldBe(1);
        await Should.ThrowAsync<InvalidOperationException>(() => coordinator.CatchUpAsync(s_scope, Fold(coordinator, s_scope)));
    }

    /// <summary>Corrupt durable repair evidence is refused before status reads or phase changes.</summary>
    /// <param name="corruption">The sole corrupt persisted field.</param>
    [Theory]
    [InlineData("fingerprint")]
    [InlineData("epoch")]
    [InlineData("bounds")]
    [InlineData("source")]
    [InlineData("overlap")]
    [InlineData("oversized-original-json")]
    [InlineData("oversized-source-guards")]
    [InlineData("too-many-source-guards")]
    [InlineData("completed-without-receipt")]
    [InlineData("reserved-open")]
    public async Task CorruptPersistedRepairStateFailsClosed(string corruption)
    {
        var store = new InMemoryReadModelStore();
        var coordinator = new SharedProjectionEpochCoordinator(store, store);
        store.SeedRaw(s_scope.StoreName, s_scope.PhysicalKey(0, "index"), Value(7));
        long epoch = await BeginAbortAsync(coordinator, s_scope, 1);
        store.SeedRaw(s_scope.StoreName, s_scope.PhysicalKey(0, "metadata"), Value(99));
        var request = await RequestAsync(coordinator, s_scope, epoch, 0);
        await coordinator.RepairAbortMetadataAsync(s_scope, request);
        var state = (await store.GetAsync<SharedProjectionEpochState>(s_scope.StoreName, s_scope.StateKey)).Value!;
        var receipt = state.AbortRepair!;
        SharedProjectionAbortRepairRequest altered = corruption switch
        {
            "epoch" => request with { Epoch = epoch + 1 },
            "bounds" => request with { Values = Enumerable.Repeat(request.Values[0], 9).ToArray() },
            "source" => request with { SourceGuards = [request.SourceGuards[0] with { ContentDigest = "bad" }] },
            "overlap" => request with
            {
                SourceGuards =
                [
                    .. request.SourceGuards,
                    new(
                        request.Values[0].LogicalKey,
                        request.Values[0].ExpectedETag,
                        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(request.Values[0].OriginalJson!)))),
                ],
            },
            "oversized-original-json" => request with
            {
                Values = [request.Values[0] with { OriginalJson = "{\"v\":\"" + new string('a', 262_200) + "\"}" }],
            },
            "oversized-source-guards" => request with
            {
                SourceGuards = Enumerable.Range(0, 3000)
                    .Select(i => new SharedProjectionAbortRepairGuard($"guard-{i}", string.Empty, null))
                    .ToArray(),
            },
            "too-many-source-guards" => request with
            {
                SourceGuards = Enumerable.Range(0, 4097)
                    .Select(i => new SharedProjectionAbortRepairGuard($"guard-{i}", string.Empty, null))
                    .ToArray(),
            },
            _ => request
        };
        receipt = new(Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(altered))), altered);
        state = state with { AbortRepair = corruption == "fingerprint" ? receipt with { Fingerprint = "wrong" } : receipt };
        if (corruption == "completed-without-receipt") state = state with { AbortRepair = null };
        if (corruption == "reserved-open") state = state with { AbortRepairCompleted = false, Phase = SharedProjectionEpochPhase.Open };
        store.SeedRaw(s_scope.StoreName, s_scope.StateKey, state);
        string? etag = (await store.GetAsync<SharedProjectionEpochState>(s_scope.StoreName, s_scope.StateKey)).ETag;
        await Should.ThrowAsync<InvalidOperationException>(() => coordinator.GetStatusAsync(s_scope));
        await Should.ThrowAsync<InvalidOperationException>(() => coordinator.GetAbortRepairAsync(s_scope));
        await Should.ThrowAsync<InvalidOperationException>(() => coordinator.ReadAsync<Dictionary<string, int>>(s_scope, "index"));
        await Should.ThrowAsync<InvalidOperationException>(() => coordinator.BeginAsync(s_scope, "other", "other", new Dictionary<string, long>()));
        (await store.GetAsync<SharedProjectionEpochState>(s_scope.StoreName, s_scope.StateKey)).ETag.ShouldBe(etag);
    }

    /// <summary>Overlap between certified repair values and source guards is rejected before epoch reservation.</summary>
    /// <param name="scenario">The overlap configuration between Values and SourceGuards.</param>
    [Theory]
    [InlineData("present-present")]
    [InlineData("absent-absent")]
    [InlineData("present-absent")]
    [InlineData("absent-present")]
    [InlineData("non-first-ordinal")]
    public async Task OverlappingValuesAndSourceGuardsAreRejectedBeforeEpochReservation(string scenario)
    {
        var store = new InMemoryReadModelStore();
        var states = new AbortRepairFaultStore(store);
        var batches = new AbortRepairBatchFaultStore(store);
        var coordinator = new SharedProjectionEpochCoordinator(states, batches);
        store.SeedRaw(s_scope.StoreName, s_scope.PhysicalKey(0, "index"), Value(7));
        long epoch = await BeginAbortAsync(coordinator, s_scope, 1);
        store.SeedRaw(s_scope.StoreName, s_scope.PhysicalKey(0, "metadata"), Value(99));
        store.SeedRaw(s_scope.StoreName, s_scope.PhysicalKey(0, "metadata-2"), Value(100));

        SharedProjectionAbortRepairRequest validRequest = await RequestAsync(coordinator, s_scope, epoch, 0);
        ReadModelEntry<JsonNode> metadata = await coordinator.ReadGenerationJsonAsync(s_scope, 0, "metadata");
        ReadModelEntry<JsonNode> metadata2 = await coordinator.ReadGenerationJsonAsync(s_scope, 0, "metadata-2");
        string metadataJson = metadata.Value!.ToJsonString();
        string metadataDigest = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(metadataJson)));
        string metadata2Json = metadata2.Value!.ToJsonString();
        string metadata2Digest = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(metadata2Json)));

        SharedProjectionAbortRepairRequest overlapping = scenario switch
        {
            "present-present" => validRequest with
            {
                SourceGuards =
                [
                    .. validRequest.SourceGuards,
                    new("metadata", metadata.ETag!, metadataDigest),
                ],
            },
            "absent-absent" => validRequest with
            {
                Values = [new("absent-meta", string.Empty, null)],
                SourceGuards = [.. validRequest.SourceGuards, new("absent-meta", string.Empty, null)],
            },
            "present-absent" => validRequest with
            {
                SourceGuards = [.. validRequest.SourceGuards, new("metadata", string.Empty, null)],
            },
            "absent-present" => validRequest with
            {
                Values = [new("metadata", string.Empty, null)],
                SourceGuards = [.. validRequest.SourceGuards, new("metadata", metadata.ETag!, metadataDigest)],
            },
            "non-first-ordinal" => validRequest with
            {
                Values =
                [
                    validRequest.Values[0],
                    new("metadata-2", metadata2.ETag!, metadata2Json),
                ],
                SourceGuards =
                [
                    .. validRequest.SourceGuards,
                    new("metadata-2", metadata2.ETag!, metadata2Digest),
                ],
            },
            _ => throw new ArgumentOutOfRangeException(nameof(scenario), scenario, null),
        };

        ReadModelEntry<SharedProjectionEpochState> beforeEpoch = await store.GetAsync<SharedProjectionEpochState>(s_scope.StoreName, s_scope.StateKey);
        beforeEpoch.Value.ShouldNotBeNull();
        beforeEpoch.Value.AbortRepair.ShouldBeNull();
        beforeEpoch.Value.AbortRepairCompleted.ShouldBeFalse();
        string? indexETagBefore = (await coordinator.ReadGenerationJsonAsync(s_scope, 0, "index")).ETag;
        int savesBefore = states.SaveCount;
        int batchesBefore = batches.ExecuteCount;

        ArgumentException ex = await Should.ThrowAsync<ArgumentException>(
            () => coordinator.RepairAbortMetadataAsync(s_scope, overlapping));
        ex.ParamName.ShouldBe("request");

        states.SaveCount.ShouldBe(savesBefore);
        batches.ExecuteCount.ShouldBe(batchesBefore);

        ReadModelEntry<SharedProjectionEpochState> afterEpoch = await store.GetAsync<SharedProjectionEpochState>(s_scope.StoreName, s_scope.StateKey);
        afterEpoch.ETag.ShouldBe(beforeEpoch.ETag);
        afterEpoch.Value.ShouldNotBeNull().AbortRepair.ShouldBeNull();
        afterEpoch.Value.AbortRepairCompleted.ShouldBeFalse();
        afterEpoch.Value.Phase.ShouldBe(SharedProjectionEpochPhase.Aborting);
        (await store.GetAsync<SharedProjectionAbortRepairReceipt>(s_scope.StoreName, s_scope.StateKey + ":abort-repair:" + epoch)).Value.ShouldBeNull();
        (await coordinator.ReadGenerationJsonAsync(s_scope, 0, "metadata")).ETag.ShouldBe(metadata.ETag);
        (await coordinator.ReadGenerationJsonAsync(s_scope, 0, "metadata-2")).ETag.ShouldBe(metadata2.ETag);
        (await coordinator.ReadGenerationJsonAsync(s_scope, 0, "index")).ETag.ShouldBe(indexETagBefore);

        // A valid non-overlapping request for the same unmutated epoch still succeeds and finishes abort cleanly.
        _ = await coordinator.RepairAbortMetadataAsync(s_scope, validRequest);
        await coordinator.AbortAsync(s_scope, "repair", Fold(coordinator, s_scope));
        (await coordinator.GetStatusAsync(s_scope)).PendingDeliveryCount.ShouldBe(0);
        (await coordinator.ReadAsync<Dictionary<string, int>>(s_scope, "index")).Value!["value"].ShouldBe(8);
    }

    /// <summary>Distinct ordinal logical keys (including case-differing keys) between values and source guards succeed.</summary>
    [Fact]
    public async Task OrdinalDistinctCaseKeysBetweenValuesAndSourceGuardsSucceed()
    {
        var store = new InMemoryReadModelStore();
        var coordinator = new SharedProjectionEpochCoordinator(store, store);
        store.SeedRaw(s_scope.StoreName, s_scope.PhysicalKey(0, "index"), Value(7));
        store.SeedRaw(s_scope.StoreName, s_scope.PhysicalKey(0, "Metadata"), Value(42));
        long epoch = await BeginAbortAsync(coordinator, s_scope, 1);
        store.SeedRaw(s_scope.StoreName, s_scope.PhysicalKey(0, "metadata"), Value(99));

        SharedProjectionAbortRepairRequest baseRequest = await RequestAsync(coordinator, s_scope, epoch, 0);
        ReadModelEntry<JsonNode> upperMetadata = await coordinator.ReadGenerationJsonAsync(s_scope, 0, "Metadata");
        string upperDigest = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(upperMetadata.Value!.ToJsonString())));
        SharedProjectionAbortRepairRequest request = baseRequest with
        {
            SourceGuards = [.. baseRequest.SourceGuards, new("Metadata", upperMetadata.ETag!, upperDigest)],
        };

        _ = await coordinator.RepairAbortMetadataAsync(s_scope, request);
        (await coordinator.ReadGenerationJsonAsync(s_scope, 0, "metadata")).ETag.ShouldBeNull();
        (await coordinator.ReadGenerationJsonAsync(s_scope, 0, "Metadata")).ETag.ShouldBe(upperMetadata.ETag);

        await coordinator.AbortAsync(s_scope, "repair", Fold(coordinator, s_scope));
        (await coordinator.GetStatusAsync(s_scope)).PendingDeliveryCount.ShouldBe(0);
        (await coordinator.ReadAsync<Dictionary<string, int>>(s_scope, "index")).Value!["value"].ShouldBe(8);
        (await coordinator.ReadAsync<Dictionary<string, int>>(s_scope, "Metadata")).Value!["value"].ShouldBe(42);
    }

    /// <summary>A failed evidence write leaving the certificate key absent fails closed before deletion and recovers cleanly on retry.</summary>
    [Fact]
    public async Task FailedEvidenceWriteLeavingKeyAbsentFailsClosedBeforeDeletionAndRecoversOnRetry()
    {
        var store = new InMemoryReadModelStore();
        var states = new AbortRepairFaultStore(store);
        var batches = new AbortRepairBatchFaultStore(store);
        var coordinator = new SharedProjectionEpochCoordinator(states, batches);
        store.SeedRaw(s_scope.StoreName, s_scope.PhysicalKey(0, "index"), Value(7));
        long epoch = await BeginAbortAsync(coordinator, s_scope, 1);
        store.SeedRaw(s_scope.StoreName, s_scope.PhysicalKey(0, "metadata"), Value(99));

        SharedProjectionAbortRepairRequest request = await RequestAsync(coordinator, s_scope, epoch, 0);
        string evidenceKey = s_scope.StateKey + ":abort-repair:" + epoch;
        string expectedETag = request.Values[0].ExpectedETag;
        int batchesBefore = batches.ExecuteCount;

        states.RejectEvidenceWrite = true;
        _ = await Should.ThrowAsync<InvalidOperationException>(
            () => coordinator.RepairAbortMetadataAsync(s_scope, request));

        states.EvidenceSaveAttemptCount.ShouldBe(1);
        batches.ExecuteCount.ShouldBe(batchesBefore);

        ReadModelEntry<JsonNode> intactMetadata = await coordinator.ReadGenerationJsonAsync(s_scope, 0, "metadata");
        intactMetadata.ETag.ShouldBe(expectedETag);
        intactMetadata.Value!["value"]!.GetValue<int>().ShouldBe(99);

        ReadModelEntry<SharedProjectionAbortRepairReceipt> absentEvidence = await store
            .GetAsync<SharedProjectionAbortRepairReceipt>(s_scope.StoreName, evidenceKey);
        absentEvidence.Value.ShouldBeNull();
        absentEvidence.ETag.ShouldBeNull();

        SharedProjectionEpochState reservedState = (await store
            .GetAsync<SharedProjectionEpochState>(s_scope.StoreName, s_scope.StateKey)).Value!;
        reservedState.AbortRepair.ShouldNotBeNull();
        reservedState.AbortRepairCompleted.ShouldBeFalse();
        reservedState.Phase.ShouldBe(SharedProjectionEpochPhase.Aborting);

        // Once the transient write failure clears, retrying persists the immutable certificate and completes cleanly.
        states.RejectEvidenceWrite = false;
        SharedProjectionAbortRepairReceipt completed = await coordinator.RepairAbortMetadataAsync(s_scope, request);

        states.EvidenceSaveAttemptCount.ShouldBe(2);
        batches.ExecuteCount.ShouldBe(batchesBefore + 1);
        completed.Fingerprint.ShouldBe(reservedState.AbortRepair.Fingerprint);
        (await coordinator.ReadGenerationJsonAsync(s_scope, 0, "metadata")).ETag.ShouldBeNull();

        ReadModelEntry<SharedProjectionAbortRepairReceipt> persistedEvidence = await store
            .GetAsync<SharedProjectionAbortRepairReceipt>(s_scope.StoreName, evidenceKey);
        persistedEvidence.Value.ShouldNotBeNull().Fingerprint.ShouldBe(completed.Fingerprint);
        persistedEvidence.Value.Request.Values[0].OriginalJson.ShouldBe(request.Values[0].OriginalJson);
        persistedEvidence.ETag.ShouldNotBeNullOrEmpty();

        SharedProjectionEpochState completedState = (await store
            .GetAsync<SharedProjectionEpochState>(s_scope.StoreName, s_scope.StateKey)).Value!;
        completedState.AbortRepairCompleted.ShouldBeTrue();

        await coordinator.AbortAsync(s_scope, "repair", Fold(coordinator, s_scope));
        (await coordinator.GetStatusAsync(s_scope)).PendingDeliveryCount.ShouldBe(0);
        (await coordinator.ReadAsync<Dictionary<string, int>>(s_scope, "index")).Value!["value"].ShouldBe(8);

        // Advancing to a later epoch clears the epoch-state AbortRepair field, while the immutable certificate remains retained.
        _ = await coordinator.BeginAsync(s_scope, "next-epoch", "next-inventory", new Dictionary<string, long> { ["owner"] = 1 });
        (await coordinator.GetAbortRepairAsync(s_scope)).ShouldBeNull();
        ReadModelEntry<SharedProjectionAbortRepairReceipt> retainedAfterAdvance = await store
            .GetAsync<SharedProjectionAbortRepairReceipt>(s_scope.StoreName, evidenceKey);
        retainedAfterAdvance.ETag.ShouldBe(persistedEvidence.ETag);
        retainedAfterAdvance.Value.ShouldNotBeNull().Fingerprint.ShouldBe(completed.Fingerprint);
    }

    /// <summary>A failed evidence write followed by a conflicting certificate fails closed before any deletion.</summary>
    [Fact]
    public async Task FailedEvidenceWriteWithConflictingCertificateFailsClosedBeforeDeletion()
    {
        var store = new InMemoryReadModelStore();
        var states = new AbortRepairFaultStore(store);
        var batches = new AbortRepairBatchFaultStore(store);
        var coordinator = new SharedProjectionEpochCoordinator(states, batches);
        store.SeedRaw(s_scope.StoreName, s_scope.PhysicalKey(0, "index"), Value(7));
        long epoch = await BeginAbortAsync(coordinator, s_scope, 1);
        store.SeedRaw(s_scope.StoreName, s_scope.PhysicalKey(0, "metadata"), Value(99));

        SharedProjectionAbortRepairRequest request = await RequestAsync(coordinator, s_scope, epoch, 0);
        SharedProjectionAbortRepairRequest conflictingRequest = request with { CertificateId = "other-certificate" };
        SharedProjectionAbortRepairReceipt conflictingReceipt = CreateReceipt(conflictingRequest);
        string evidenceKey = s_scope.StateKey + ":abort-repair:" + epoch;
        int batchesBefore = batches.ExecuteCount;

        states.BeforeEvidenceTrySave = key => store.SeedRaw(s_scope.StoreName, key, conflictingReceipt);
        _ = await Should.ThrowAsync<InvalidOperationException>(
            () => coordinator.RepairAbortMetadataAsync(s_scope, request));

        states.EvidenceSaveAttemptCount.ShouldBe(1);
        batches.ExecuteCount.ShouldBe(batchesBefore);

        ReadModelEntry<JsonNode> intactMetadata = await coordinator.ReadGenerationJsonAsync(s_scope, 0, "metadata");
        intactMetadata.ETag.ShouldBe(request.Values[0].ExpectedETag);
        intactMetadata.Value!["value"]!.GetValue<int>().ShouldBe(99);

        SharedProjectionEpochState state = (await store
            .GetAsync<SharedProjectionEpochState>(s_scope.StoreName, s_scope.StateKey)).Value!;
        state.AbortRepairCompleted.ShouldBeFalse();

        ReadModelEntry<SharedProjectionAbortRepairReceipt> retained = await store
            .GetAsync<SharedProjectionAbortRepairReceipt>(s_scope.StoreName, evidenceKey);
        retained.Value.ShouldNotBeNull().Fingerprint.ShouldBe(conflictingReceipt.Fingerprint);
    }

    /// <summary>A failed evidence write caused by an already-persisted identical certificate proceeds idempotently.</summary>
    [Fact]
    public async Task FailedEvidenceWriteWithMatchingCertificateSucceedsIdempotently()
    {
        var store = new InMemoryReadModelStore();
        var states = new AbortRepairFaultStore(store);
        var batches = new AbortRepairBatchFaultStore(store);
        var coordinator = new SharedProjectionEpochCoordinator(states, batches);
        store.SeedRaw(s_scope.StoreName, s_scope.PhysicalKey(0, "index"), Value(7));
        long epoch = await BeginAbortAsync(coordinator, s_scope, 1);
        store.SeedRaw(s_scope.StoreName, s_scope.PhysicalKey(0, "metadata"), Value(99));

        SharedProjectionAbortRepairRequest request = await RequestAsync(coordinator, s_scope, epoch, 0);
        SharedProjectionAbortRepairReceipt expectedReceipt = CreateReceipt(request);
        string evidenceKey = s_scope.StateKey + ":abort-repair:" + epoch;
        int batchesBefore = batches.ExecuteCount;
        string? seededETag = null;

        states.BeforeEvidenceTrySave = key =>
        {
            store.SeedRaw(s_scope.StoreName, key, expectedReceipt);
            seededETag = store.GetAsync<SharedProjectionAbortRepairReceipt>(s_scope.StoreName, key).GetAwaiter().GetResult().ETag;
        };

        SharedProjectionAbortRepairReceipt result = await coordinator.RepairAbortMetadataAsync(s_scope, request);

        states.EvidenceSaveAttemptCount.ShouldBe(1);
        batches.ExecuteCount.ShouldBe(batchesBefore + 1);
        result.Fingerprint.ShouldBe(expectedReceipt.Fingerprint);
        (await coordinator.ReadGenerationJsonAsync(s_scope, 0, "metadata")).ETag.ShouldBeNull();

        ReadModelEntry<SharedProjectionAbortRepairReceipt> retained = await store
            .GetAsync<SharedProjectionAbortRepairReceipt>(s_scope.StoreName, evidenceKey);
        retained.ETag.ShouldBe(seededETag);
        retained.Value.ShouldNotBeNull().Fingerprint.ShouldBe(expectedReceipt.Fingerprint);

        await coordinator.AbortAsync(s_scope, "repair", Fold(coordinator, s_scope));
        (await coordinator.GetStatusAsync(s_scope)).PendingDeliveryCount.ShouldBe(0);
        (await coordinator.ReadAsync<Dictionary<string, int>>(s_scope, "index")).Value!["value"].ShouldBe(8);
    }

    /// <summary>A failed evidence write followed by corrupt persisted evidence fails closed before any deletion.</summary>
    /// <param name="corruption">The kind of corrupt payload observed on re-read.</param>
    [Theory]
    [InlineData("wrong-fingerprint")]
    [InlineData("tampered-request")]
    [InlineData("empty-object")]
    [InlineData("json-null")]
    [InlineData("non-object-json")]
    public async Task FailedEvidenceWriteWithCorruptCertificateFailsClosedBeforeDeletion(string corruption)
    {
        var store = new InMemoryReadModelStore();
        var states = new AbortRepairFaultStore(store);
        var batches = new AbortRepairBatchFaultStore(store);
        var coordinator = new SharedProjectionEpochCoordinator(states, batches);
        store.SeedRaw(s_scope.StoreName, s_scope.PhysicalKey(0, "index"), Value(7));
        long epoch = await BeginAbortAsync(coordinator, s_scope, 1);
        store.SeedRaw(s_scope.StoreName, s_scope.PhysicalKey(0, "metadata"), Value(99));

        SharedProjectionAbortRepairRequest request = await RequestAsync(coordinator, s_scope, epoch, 0);
        SharedProjectionAbortRepairReceipt validReceipt = CreateReceipt(request);
        int batchesBefore = batches.ExecuteCount;

        states.BeforeEvidenceTrySave = key => SeedCorruptEvidence(store, key, validReceipt, corruption);

        _ = await Should.ThrowAsync<InvalidOperationException>(
            () => coordinator.RepairAbortMetadataAsync(s_scope, request));

        states.EvidenceSaveAttemptCount.ShouldBe(1);
        batches.ExecuteCount.ShouldBe(batchesBefore);

        ReadModelEntry<JsonNode> intactMetadata = await coordinator.ReadGenerationJsonAsync(s_scope, 0, "metadata");
        intactMetadata.ETag.ShouldBe(request.Values[0].ExpectedETag);
        intactMetadata.Value!["value"]!.GetValue<int>().ShouldBe(99);

        SharedProjectionEpochState state = (await store
            .GetAsync<SharedProjectionEpochState>(s_scope.StoreName, s_scope.StateKey)).Value!;
        state.AbortRepairCompleted.ShouldBeFalse();
    }

    /// <summary>Pre-existing corrupt or null evidence at the certificate key fails closed before any write or deletion.</summary>
    /// <param name="corruption">The kind of corrupt payload already stored at the evidence key.</param>
    [Theory]
    [InlineData("wrong-fingerprint")]
    [InlineData("json-null")]
    [InlineData("non-object-json")]
    public async Task PreexistingCorruptEvidenceFailsClosedBeforeWriteOrDeletion(string corruption)
    {
        var store = new InMemoryReadModelStore();
        var states = new AbortRepairFaultStore(store);
        var batches = new AbortRepairBatchFaultStore(store);
        var coordinator = new SharedProjectionEpochCoordinator(states, batches);
        store.SeedRaw(s_scope.StoreName, s_scope.PhysicalKey(0, "index"), Value(7));
        long epoch = await BeginAbortAsync(coordinator, s_scope, 1);
        store.SeedRaw(s_scope.StoreName, s_scope.PhysicalKey(0, "metadata"), Value(99));

        SharedProjectionAbortRepairRequest request = await RequestAsync(coordinator, s_scope, epoch, 0);
        SharedProjectionAbortRepairReceipt validReceipt = CreateReceipt(request);
        string evidenceKey = s_scope.StateKey + ":abort-repair:" + epoch;
        SeedCorruptEvidence(store, evidenceKey, validReceipt, corruption);
        int batchesBefore = batches.ExecuteCount;

        _ = await Should.ThrowAsync<InvalidOperationException>(
            () => coordinator.RepairAbortMetadataAsync(s_scope, request));

        states.EvidenceSaveAttemptCount.ShouldBe(0);
        batches.ExecuteCount.ShouldBe(batchesBefore);
        (await coordinator.ReadGenerationJsonAsync(s_scope, 0, "metadata")).ETag.ShouldBe(request.Values[0].ExpectedETag);
    }

    /// <summary>Oversized or malformed-bound abort repair requests are rejected before any store write or epoch mutation.</summary>
    /// <param name="scenario">The oversized payload scenario.</param>
    [Theory]
    [InlineData("oversized-raw-original-json")]
    [InlineData("escaped-quotes-original-json")]
    [InlineData("escaped-html-original-json")]
    [InlineData("escaped-control-original-json")]
    [InlineData("escaped-non-ascii-original-json")]
    [InlineData("too-many-values")]
    [InlineData("too-many-source-guards")]
    [InlineData("source-guards-exceed-serialized-bytes")]
    [InlineData("oversized-operation-id")]
    public async Task OversizedAbortRepairRequestIsRejectedBeforeEpochMutation(string scenario)
    {
        var store = new InMemoryReadModelStore();
        var states = new AbortRepairFaultStore(store);
        var batches = new AbortRepairBatchFaultStore(store);
        var coordinator = new SharedProjectionEpochCoordinator(states, batches);
        store.SeedRaw(s_scope.StoreName, s_scope.PhysicalKey(0, "index"), Value(7));
        long epoch = await BeginAbortAsync(coordinator, s_scope, 1);
        store.SeedRaw(s_scope.StoreName, s_scope.PhysicalKey(0, "metadata"), Value(99));

        SharedProjectionAbortRepairRequest validRequest = await RequestAsync(coordinator, s_scope, epoch, 0);
        SharedProjectionAbortRepairRequest oversized = scenario switch
        {
            "oversized-raw-original-json" => validRequest with
            {
                Values = [validRequest.Values[0] with { OriginalJson = "{\"v\":\"" + new string('a', 2 * 1024 * 1024) + "\"}" }],
            },
            "escaped-quotes-original-json" => validRequest with
            {
                // Under 256 KiB chars, but each \" in JSON string payload expands under default encoding past 256 KiB.
                Values = [validRequest.Values[0] with { OriginalJson = "\"" + string.Concat(Enumerable.Repeat("\\\"", 50_000)) + "\"" }],
            },
            "escaped-html-original-json" => validRequest with
            {
                // 50,000 '<' chars is ~50 KiB raw, but System.Text.Json encodes each as \u003C (~300 KiB > 256 KiB).
                Values = [validRequest.Values[0] with { OriginalJson = "\"" + new string('<', 50_000) + "\"" }],
            },
            "escaped-control-original-json" => validRequest with
            {
                // 50,000 NUL chars inside a raw JSON string expands to 300 KiB as \u0000.
                Values = [validRequest.Values[0] with { OriginalJson = "\"" + new string('\u0000', 50_000) + "\"" }],
            },
            "escaped-non-ascii-original-json" => validRequest with
            {
                // 50,000 'é' chars is 50k chars / 100 KiB UTF-8, but System.Text.Json encodes each as \u00E9 (300 KiB > 256 KiB).
                Values = [validRequest.Values[0] with { OriginalJson = "\"" + new string('é', 50_000) + "\"" }],
            },
            "too-many-values" => validRequest with
            {
                Values = Enumerable.Range(0, 10_000)
                    .Select(i => new SharedProjectionAbortRepairValue($"metadata-{i}", string.Empty, null))
                    .ToArray(),
            },
            "too-many-source-guards" => validRequest with
            {
                SourceGuards = Enumerable.Range(0, 100_000)
                    .Select(i => new SharedProjectionAbortRepairGuard($"guard-{i}", string.Empty, null))
                    .ToArray(),
            },
            "source-guards-exceed-serialized-bytes" => validRequest with
            {
                // Within the 4,096 count limit and well under 256 KiB of raw string bytes,
                // but JSON object serialization exceeds 256 KiB and is stopped by the bounded stream.
                SourceGuards = Enumerable.Range(0, 3_000)
                    .Select(i => new SharedProjectionAbortRepairGuard($"g-{i}", string.Empty, null))
                    .ToArray(),
            },
            "oversized-operation-id" => validRequest with
            {
                OperationId = new string('x', 1024 * 1024),
            },
            _ => throw new ArgumentOutOfRangeException(nameof(scenario), scenario, null),
        };

        ReadModelEntry<SharedProjectionEpochState> beforeEpoch = await store.GetAsync<SharedProjectionEpochState>(s_scope.StoreName, s_scope.StateKey);
        string? metadataETagBefore = (await coordinator.ReadGenerationJsonAsync(s_scope, 0, "metadata")).ETag;
        string? indexETagBefore = (await coordinator.ReadGenerationJsonAsync(s_scope, 0, "index")).ETag;
        int savesBefore = states.SaveCount;
        int batchesBefore = batches.ExecuteCount;

        ArgumentException ex = await Should.ThrowAsync<ArgumentException>(
            () => coordinator.RepairAbortMetadataAsync(s_scope, oversized));
        ex.ParamName.ShouldBe("request");

        states.SaveCount.ShouldBe(savesBefore);
        batches.ExecuteCount.ShouldBe(batchesBefore);

        ReadModelEntry<SharedProjectionEpochState> afterEpoch = await store.GetAsync<SharedProjectionEpochState>(s_scope.StoreName, s_scope.StateKey);
        afterEpoch.ETag.ShouldBe(beforeEpoch.ETag);
        afterEpoch.Value.ShouldNotBeNull().AbortRepair.ShouldBeNull();
        afterEpoch.Value.AbortRepairCompleted.ShouldBeFalse();
        afterEpoch.Value.Phase.ShouldBe(SharedProjectionEpochPhase.Aborting);
        (await store.GetAsync<SharedProjectionAbortRepairReceipt>(s_scope.StoreName, s_scope.StateKey + ":abort-repair:" + epoch)).Value.ShouldBeNull();
        (await coordinator.ReadGenerationJsonAsync(s_scope, 0, "metadata")).ETag.ShouldBe(metadataETagBefore);
        (await coordinator.ReadGenerationJsonAsync(s_scope, 0, "index")).ETag.ShouldBe(indexETagBefore);

        // The unmutated epoch still accepts a valid repair request and completes abort cleanly.
        _ = await coordinator.RepairAbortMetadataAsync(s_scope, validRequest);
        await coordinator.AbortAsync(s_scope, "repair", Fold(coordinator, s_scope));
        (await coordinator.GetStatusAsync(s_scope)).PendingDeliveryCount.ShouldBe(0);
        (await coordinator.ReadAsync<Dictionary<string, int>>(s_scope, "index")).Value!["value"].ShouldBe(8);
    }

    /// <summary>Requests serialized at exactly 256 KiB are accepted while 256 KiB + 1 byte is rejected before any store write.</summary>
    [Fact]
    public async Task Exact256KiBSerializedBoundaryIsAcceptedAndOneByteOverIsRejected()
    {
        const int maxBytes = 256 * 1024;
        var store = new InMemoryReadModelStore();
        var states = new AbortRepairFaultStore(store);
        var batches = new AbortRepairBatchFaultStore(store);
        var coordinator = new SharedProjectionEpochCoordinator(states, batches);
        store.SeedRaw(s_scope.StoreName, s_scope.PhysicalKey(0, "index"), Value(7));
        long epoch = await BeginAbortAsync(coordinator, s_scope, 1);

        // Build a metadata JSON payload sized so the full serialized request is exactly 256 KiB.
        store.SeedRaw(s_scope.StoreName, s_scope.PhysicalKey(0, "metadata"), new Dictionary<string, string> { ["pad"] = string.Empty });
        SharedProjectionAbortRepairRequest probe = await RequestAsync(coordinator, s_scope, epoch, 0);
        int baseBytes = JsonSerializer.SerializeToUtf8Bytes(probe).Length;
        int padLength = maxBytes - baseBytes;
        padLength.ShouldBeGreaterThan(0);

        store.SeedRaw(s_scope.StoreName, s_scope.PhysicalKey(0, "metadata"), new Dictionary<string, string> { ["pad"] = new string('a', padLength) });
        SharedProjectionAbortRepairRequest exactRequest = await RequestAsync(coordinator, s_scope, epoch, 0);
        byte[] exactSerialized = JsonSerializer.SerializeToUtf8Bytes(exactRequest);
        exactSerialized.Length.ShouldBe(maxBytes);

        SharedProjectionAbortRepairRequest oneByteOver = exactRequest with
        {
            Values =
            [
                exactRequest.Values[0] with
                {
                    OriginalJson = "{\"pad\":\"" + new string('a', padLength + 1) + "\"}",
                },
            ],
        };
        JsonSerializer.SerializeToUtf8Bytes(oneByteOver).Length.ShouldBe(maxBytes + 1);

        int savesBefore = states.SaveCount;
        int batchesBefore = batches.ExecuteCount;
        ArgumentException ex = await Should.ThrowAsync<ArgumentException>(
            () => coordinator.RepairAbortMetadataAsync(s_scope, oneByteOver));
        ex.ParamName.ShouldBe("request");
        states.SaveCount.ShouldBe(savesBefore);
        batches.ExecuteCount.ShouldBe(batchesBefore);

        SharedProjectionAbortRepairReceipt receipt = await coordinator.RepairAbortMetadataAsync(s_scope, exactRequest);
        receipt.Fingerprint.ShouldBe(Convert.ToHexString(SHA256.HashData(exactSerialized)));
        (await coordinator.ReadGenerationJsonAsync(s_scope, 0, "metadata")).ETag.ShouldBeNull();

        SharedProjectionAbortRepairReceipt? persisted = await coordinator.GetAbortRepairAsync(s_scope);
        persisted.ShouldNotBeNull().Fingerprint.ShouldBe(receipt.Fingerprint);

        await coordinator.AbortAsync(s_scope, "repair", Fold(coordinator, s_scope));
        (await coordinator.GetStatusAsync(s_scope)).PendingDeliveryCount.ShouldBe(0);
        (await coordinator.ReadAsync<Dictionary<string, int>>(s_scope, "index")).Value!["value"].ShouldBe(8);
    }

    /// <summary>Mutating caller-owned request arrays after calling RepairAbortMetadataAsync does not corrupt persisted evidence.</summary>
    [Fact]
    public async Task CallerMutationOfRequestArraysAfterRepairDoesNotCorruptPersistedReceipt()
    {
        var store = new InMemoryReadModelStore();
        var coordinator = new SharedProjectionEpochCoordinator(store, store);
        store.SeedRaw(s_scope.StoreName, s_scope.PhysicalKey(0, "index"), Value(7));
        long epoch = await BeginAbortAsync(coordinator, s_scope, 1);
        store.SeedRaw(s_scope.StoreName, s_scope.PhysicalKey(0, "metadata"), Value(99));

        SharedProjectionAbortRepairRequest request = await RequestAsync(coordinator, s_scope, epoch, 0);
        string originalJson = request.Values[0].OriginalJson!;
        string originalGuardKey = request.SourceGuards[0].LogicalKey;

        SharedProjectionAbortRepairReceipt receipt = await coordinator.RepairAbortMetadataAsync(s_scope, request);

        request.Values[0] = new("tampered-value", string.Empty, null);
        request.SourceGuards[0] = new("tampered-guard", string.Empty, null);

        receipt.Request.Values[0].LogicalKey.ShouldBe("metadata");
        receipt.Request.Values[0].OriginalJson.ShouldBe(originalJson);
        receipt.Request.SourceGuards[0].LogicalKey.ShouldBe(originalGuardKey);

        SharedProjectionAbortRepairReceipt? stored = await coordinator.GetAbortRepairAsync(s_scope);
        stored.ShouldNotBeNull().Fingerprint.ShouldBe(receipt.Fingerprint);
        stored.Request.Values[0].LogicalKey.ShouldBe("metadata");
        stored.Request.SourceGuards[0].LogicalKey.ShouldBe(originalGuardKey);
    }

    private static SharedProjectionAbortRepairReceipt CreateReceipt(SharedProjectionAbortRepairRequest request)
    {
        byte[] bytes = JsonSerializer.SerializeToUtf8Bytes(request);
        SharedProjectionAbortRepairRequest normalized = JsonSerializer.Deserialize<SharedProjectionAbortRepairRequest>(bytes)!;
        return new(Convert.ToHexString(SHA256.HashData(bytes)), normalized);
    }

    private static void SeedCorruptEvidence(
        InMemoryReadModelStore store,
        string evidenceKey,
        SharedProjectionAbortRepairReceipt validReceipt,
        string corruption)
    {
        switch (corruption)
        {
            case "wrong-fingerprint":
                store.SeedRaw(s_scope.StoreName, evidenceKey, validReceipt with { Fingerprint = "wrong" });
                break;
            case "tampered-request":
                store.SeedRaw(
                    s_scope.StoreName,
                    evidenceKey,
                    new SharedProjectionAbortRepairReceipt(
                        validReceipt.Fingerprint,
                        validReceipt.Request with { CertificateId = "tampered" }));
                break;
            case "empty-object":
                store.SeedRaw(s_scope.StoreName, evidenceKey, JsonDocument.Parse("{}"));
                break;
            case "json-null":
                store.SeedRaw(s_scope.StoreName, evidenceKey, JsonDocument.Parse("null"));
                break;
            case "non-object-json":
                store.SeedRaw(s_scope.StoreName, evidenceKey, JsonDocument.Parse("42"));
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(corruption), corruption, null);
        }
    }

    private static async IAsyncEnumerable<ReadModelBatchOperation> Stream(IEnumerable<ReadModelBatchOperation> operations)
    {
        foreach (ReadModelBatchOperation operation in operations) yield return operation;
        await Task.CompletedTask;
    }

    private static Dictionary<string, int> Value(int value) => new() { ["value"] = value };
    private static ReadModelBatchOperation Write(string key, int value) => ReadModelBatchOperation.Write(key, Value(value), ReadModelBatchConcurrency.LastWrite);

    private static async Task<long> BeginAbortAsync(SharedProjectionEpochCoordinator coordinator, SharedProjectionScope scope, int deliveries)
    {
        _ = await coordinator.RegisterWriterAsync(scope, "writer");
        long epoch = await coordinator.BeginAsync(scope, "repair", "inventory", new Dictionary<string, long>());
        SharedProjectionLease lease = await coordinator.RefreshLeaseAsync(scope, "writer");
        for (int position = 1; position <= deliveries; position++)
            _ = await coordinator.JournalAsync(scope, lease, new("owner", position, [(byte)position], []));
        await Should.ThrowAsync<IOException>(() => coordinator.AbortAsync(scope, "repair", (_, _, _) => throw new IOException("metadata")));
        return epoch;
    }

    private static async Task<SharedProjectionAbortRepairRequest> RequestAsync(SharedProjectionEpochCoordinator coordinator,
        SharedProjectionScope scope, long epoch, long generation)
    {
        var metadata = await coordinator.ReadGenerationJsonAsync(scope, generation, "metadata");
        var source = await coordinator.ReadGenerationJsonAsync(scope, generation, "index");
        return new("repair", "inventory", epoch, generation, "certificate",
            [new("metadata", metadata.ETag!, metadata.Value?.ToJsonString() ?? "null")
                { SourceGeneration = metadata.SourceGeneration, PointerETag = metadata.PointerETag }])
        {
            SourceGuards = [new("index", source.ETag ?? string.Empty, string.IsNullOrEmpty(source.ETag) ? null
                : Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(source.Value?.ToJsonString() ?? "null"))))
                { SourceGeneration = source.SourceGeneration, PointerETag = source.PointerETag }]
        };
    }

    private static Func<SharedProjectionDelivery, long, CancellationToken, Task<IReadOnlyList<ReadModelBatchOperation>>> Fold(
        SharedProjectionEpochCoordinator coordinator, SharedProjectionScope scope)
        => async (_, generation, token) => [Write("index", (await coordinator.ReadGenerationAsync<Dictionary<string, int>>(scope, generation, "index", token)).Value!["value"] + 1)];
}
