using System.Security.Cryptography;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Hexalith.EventStore.Client.Projections;

public sealed partial class SharedProjectionEpochCoordinator
{
    private const int MaxAbortRepairTokenBytes = 512;
    private const int MaxAbortRepairValues = 8;
    private const int MaxAbortRepairSourceGuards = 4096;
    private const int MaxAbortRepairRequestBytes = 256 * 1024;
    private const int AbortRepairContentDigestLength = 64;
    /// <summary>Reads the validated immutable repair binding for process-restart recovery.</summary>
    public async Task<SharedProjectionAbortRepairReceipt?> GetAbortRepairAsync(SharedProjectionScope scope,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(scope);
        scope.Validate();
        SharedProjectionEpochState state = await RequireStateAsync(scope, cancellationToken).ConfigureAwait(false);
        ValidateBoundary(state, scope);
        return state.AbortRepair;
    }

    /// <summary>Restores certified original absence while retaining the abort fence and immutable evidence.</summary>
    public async Task<SharedProjectionAbortRepairReceipt> RepairAbortMetadataAsync(
        SharedProjectionScope scope, SharedProjectionAbortRepairRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(scope);
        scope.Validate();
        ArgumentNullException.ThrowIfNull(request);
        if (!TryNormalizeAbortRepairRequest(request, out request, out string fingerprint))
        {
            throw new ArgumentException("The bounded certified metadata repair request is invalid.", nameof(request));
        }

        var receipt = new SharedProjectionAbortRepairReceipt(fingerprint, request);
        SharedProjectionEpochState reservedState;
        for (int attempt = 0; ; attempt++)
        {
            if (attempt >= MaxRetries) throw RetryExhausted();
            ReadModelEntry<SharedProjectionEpochState> entry = await ReadStateAsync(scope, cancellationToken).ConfigureAwait(false);
            SharedProjectionEpochState state = entry.Value ?? throw new InvalidOperationException("The abort epoch is unavailable.");
            ValidateState(state);
            ValidateBoundary(state, scope);
            ThrowIfOffboarded(state);
            RequireOperation(state, request.OperationId, SharedProjectionEpochPhase.Aborting);
            if (state.Epoch != request.Epoch || state.ActiveGeneration != request.ActiveGeneration
                || state.InventoryFingerprint != request.InventoryFingerprint || state.ActiveGeneration >= state.Epoch)
                throw new InvalidOperationException("The certified abort repair binding is unavailable.");
            if (state.AbortRepair is { } reserved)
            {
                if (reserved.Fingerprint != fingerprint)
                    throw new InvalidOperationException("Another immutable repair owns this abort epoch.");
                // Once repair completed, normal journal drain may have prepared work or changed v6 rows.
                // Only the exact durable identity authorizes this resume; pre-repair guards no longer apply.
                if (state.AbortRepairCompleted) return reserved;
                reservedState = state;
                await VerifyRepairSourceAsync(scope, request, cancellationToken).ConfigureAwait(false);
                break;
            }
            if (state.Journal.Any(item => item.Prepared is not null || item.PreparedChunks is not null))
                throw new InvalidOperationException("Prepared journal work prevents a new repair reservation.");
            await VerifyRepairSourceAsync(scope, request, cancellationToken).ConfigureAwait(false);
            foreach (SharedProjectionAbortRepairValue value in request.Values)
            {
                ReadModelEntry<JsonNode> current = await ReadGenerationJsonAsync(scope,
                    state.ActiveGeneration, value.LogicalKey, cancellationToken).ConfigureAwait(false);
                if (!MatchesRepairObservation(current, value.ExpectedETag, value.OriginalJson,
                    value.SourceGeneration, value.PointerETag, scope.CopyOnWrite))
                    throw new InvalidOperationException("The original repair evidence changed before reservation.");
            }
            reservedState = state with { AbortRepair = receipt };
            if (await SaveAsync(scope, reservedState, entry.ETag, cancellationToken).ConfigureAwait(false)) break;
        }
        await EnsureAbortRepairEvidenceRetainedAsync(scope, receipt, cancellationToken).ConfigureAwait(false);
        for (int ordinal = 0; ordinal < request.Values.Length; ordinal++)
        {
            await VerifyRepairSourceAsync(scope, request, cancellationToken).ConfigureAwait(false);
            SharedProjectionAbortRepairValue value = request.Values[ordinal];
            if (value.OriginalJson is null) continue;
            var mutation = SharedProjectionMutation.FromOperation(ReadModelBatchOperation.Delete(
                value.LogicalKey, ReadModelBatchConcurrency.IdempotentAbsent));
            ReadModelBatch logical = await BuildCopyOnWriteBatchAsync(scope, request.ActiveGeneration,
                "abort-repair:" + request.Epoch + ":" + fingerprint + ":" + ordinal, [mutation],
                request.ActiveGeneration, reservedState.CopyOnWriteAnchorGeneration, cancellationToken).ConfigureAwait(false);
            var operations = logical.Operations.Select(operation => operation.Key == scope.PhysicalKey(request.ActiveGeneration, value.LogicalKey)
                && (!scope.CopyOnWrite || value.SourceGeneration == request.ActiveGeneration)
                    ? operation.WithConcurrency(ReadModelBatchConcurrency.Match(value.ExpectedETag))
                    : operation.Key == scope.CopyOnWritePointerKey(value.LogicalKey)
                        ? operation.WithConcurrency(value.PointerETag is null ? ReadModelBatchConcurrency.CreateOnly
                            : ReadModelBatchConcurrency.Match(value.PointerETag))
                        : operation).ToList();
            if (scope.CopyOnWrite && value.SourceGeneration is { } source && source != request.ActiveGeneration)
            {
                operations.Add(ReadModelBatchOperation.WriteCanonical(scope.PhysicalKey(source, value.LogicalKey),
                    typeof(JsonNode).FullName!, Encoding.UTF8.GetBytes(value.OriginalJson), null, null)
                    .WithConcurrency(ReadModelBatchConcurrency.Match(value.ExpectedETag)));
            }
            ReadModelBatchResult result = await _batches.ExecuteAsync(new ReadModelBatch(logical.Scope, operations), cancellationToken).ConfigureAwait(false);
            if (!result.IsSuccess) throw new InvalidOperationException("Certified metadata repair refused: " + result.Status);
        }
        for (int attempt = 0; attempt < MaxRetries; attempt++)
        {
            ReadModelEntry<SharedProjectionEpochState> entry = await ReadStateAsync(scope, cancellationToken).ConfigureAwait(false);
            SharedProjectionEpochState state = entry.Value ?? throw new InvalidOperationException("The repair reservation disappeared.");
            ValidateState(state);
            RequireOperation(state, request.OperationId, SharedProjectionEpochPhase.Aborting);
            if (state.AbortRepair?.Fingerprint != fingerprint)
                throw new InvalidOperationException("The certified repair reservation changed.");
            await VerifyRepairSourceAsync(scope, request, cancellationToken).ConfigureAwait(false);
            foreach (SharedProjectionAbortRepairValue value in request.Values)
                if (!string.IsNullOrEmpty((await ReadGenerationJsonAsync(scope,
                    request.ActiveGeneration, value.LogicalKey, cancellationToken).ConfigureAwait(false)).ETag))
                    throw new InvalidOperationException("Certified absence has not been restored.");
            if (await SaveAsync(scope, state with { AbortRepairCompleted = true }, entry.ETag, cancellationToken).ConfigureAwait(false)) return receipt;
        }
        throw RetryExhausted();
    }

    private async Task EnsureAbortRepairEvidenceRetainedAsync(
        SharedProjectionScope scope,
        SharedProjectionAbortRepairReceipt receipt,
        CancellationToken cancellationToken)
    {
        string evidenceKey = scope.StateKey + ":abort-repair:" + receipt.Request.Epoch;
        ReadModelEntry<SharedProjectionAbortRepairReceipt> evidence = await ReadAbortRepairEvidenceAsync(
            scope, evidenceKey, cancellationToken).ConfigureAwait(false);
        if (evidence.Value is null)
        {
            if (!string.IsNullOrEmpty(evidence.ETag))
            {
                throw new InvalidOperationException("The retained repair certificate conflicts.");
            }

            if (await _store.TrySaveAsync(scope.StoreName, evidenceKey,
                receipt, string.Empty, cancellationToken).ConfigureAwait(false))
            {
                return;
            }

            evidence = await ReadAbortRepairEvidenceAsync(scope, evidenceKey, cancellationToken).ConfigureAwait(false);
            if (evidence.Value is null)
            {
                throw new InvalidOperationException(string.IsNullOrEmpty(evidence.ETag)
                    ? "The immutable abort repair certificate could not be retained."
                    : "The retained repair certificate conflicts.");
            }
        }

        if (!string.Equals(evidence.Value.Fingerprint, receipt.Fingerprint, StringComparison.Ordinal)
            || !IsValidAbortRepairReceipt(evidence.Value))
        {
            throw new InvalidOperationException("The retained repair certificate conflicts.");
        }
    }

    private async Task<ReadModelEntry<SharedProjectionAbortRepairReceipt>> ReadAbortRepairEvidenceAsync(
        SharedProjectionScope scope,
        string evidenceKey,
        CancellationToken cancellationToken)
    {
        try
        {
            return await _store.GetAsync<SharedProjectionAbortRepairReceipt>(
                scope.StoreName, evidenceKey, cancellationToken).ConfigureAwait(false);
        }
        catch (JsonException exception)
        {
            throw new InvalidOperationException("The retained repair certificate is corrupt.", exception);
        }
    }

    private async Task VerifyRepairSourceAsync(SharedProjectionScope scope,
        SharedProjectionAbortRepairRequest request, CancellationToken cancellationToken)
    {
        foreach (SharedProjectionAbortRepairGuard guard in request.SourceGuards)
        {
            ReadModelEntry<JsonNode> current = await ReadGenerationJsonAsync(scope,
                request.ActiveGeneration, guard.LogicalKey, cancellationToken).ConfigureAwait(false);
            string? digest = string.IsNullOrEmpty(current.ETag) ? null
                : Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(current.Value?.ToJsonString() ?? "null")));
            if ((current.ETag ?? string.Empty) != guard.ExpectedETag || digest != guard.ContentDigest
                || scope.CopyOnWrite && (current.SourceGeneration != guard.SourceGeneration || current.PointerETag != guard.PointerETag))
                throw new InvalidOperationException("The certified complete source changed during abort repair.");
        }
    }

    private static bool MatchesRepairObservation(ReadModelEntry<JsonNode> current, string etag,
        string? json, long? generation, string? pointerETag, bool copyOnWrite)
        => (current.ETag ?? string.Empty) == etag
            && (etag.Length == 0 ? json is null : json is not null
                && JsonNode.DeepEquals(current.Value, JsonNode.Parse(json)))
            && (!copyOnWrite || current.SourceGeneration == generation && current.PointerETag == pointerETag);

    private static bool TryNormalizeAbortRepairRequest(
        SharedProjectionAbortRepairRequest? request,
        out SharedProjectionAbortRepairRequest normalizedRequest,
        out string fingerprint)
    {
        normalizedRequest = null!;
        fingerprint = string.Empty;
        if (!TrySnapshotAndValidateAbortRepairShape(request, out SharedProjectionAbortRepairRequest snapshot))
        {
            return false;
        }

        using var buffer = new BoundedUtf8Stream(MaxAbortRepairRequestBytes);
        if (!TrySerializeBoundedAbortRepairRequest(snapshot, buffer))
        {
            return false;
        }

        ReadOnlySpan<byte> utf8 = buffer.WrittenSpan;
        SharedProjectionAbortRepairRequest? deserialized = JsonSerializer.Deserialize<SharedProjectionAbortRepairRequest>(utf8);
        if (deserialized is null || !HasValidOriginalJson(deserialized.Values))
        {
            return false;
        }

        normalizedRequest = deserialized;
        fingerprint = Convert.ToHexString(SHA256.HashData(utf8));
        return true;
    }

    private static bool IsValidAbortRepairReceipt(SharedProjectionAbortRepairReceipt? receipt)
        => receipt is not null
            && TryValidateAbortRepairRequestFingerprint(receipt.Request, out string fingerprint)
            && string.Equals(receipt.Fingerprint, fingerprint, StringComparison.Ordinal);

    private static bool TryValidateAbortRepairRequestFingerprint(
        SharedProjectionAbortRepairRequest? request,
        out string fingerprint)
    {
        fingerprint = string.Empty;
        if (!TrySnapshotAndValidateAbortRepairShape(request, out SharedProjectionAbortRepairRequest snapshot))
        {
            return false;
        }

        using var buffer = new BoundedUtf8Stream(MaxAbortRepairRequestBytes);
        if (!TrySerializeBoundedAbortRepairRequest(snapshot, buffer))
        {
            return false;
        }

        if (!HasValidOriginalJson(snapshot.Values))
        {
            return false;
        }

        fingerprint = Convert.ToHexString(SHA256.HashData(buffer.WrittenSpan));
        return true;
    }

    private static bool TrySnapshotAndValidateAbortRepairShape(
        SharedProjectionAbortRepairRequest? request,
        out SharedProjectionAbortRepairRequest snapshot)
    {
        snapshot = null!;
        if (request is null
            || request.Epoch <= 0
            || request.ActiveGeneration < 0
            || request.ActiveGeneration >= request.Epoch
            || !IsValidAbortRepairToken(request.OperationId, out int operationIdBytes)
            || !IsValidAbortRepairToken(request.InventoryFingerprint, out int inventoryFingerprintBytes)
            || !IsValidAbortRepairToken(request.CertificateId, out int certificateIdBytes))
        {
            return false;
        }

        SharedProjectionAbortRepairValue[]? rawValues = request.Values;
        SharedProjectionAbortRepairGuard[]? rawGuards = request.SourceGuards;
        if (rawValues is not { Length: > 0 and <= MaxAbortRepairValues }
            || rawGuards is null
            || rawGuards.Length > MaxAbortRepairSourceGuards)
        {
            return false;
        }

        // Snapshot bounded mutable arrays before element inspection so concurrent caller
        // mutation cannot invalidate validation, hashing, or persisted evidence.
        SharedProjectionAbortRepairValue[] values = [.. rawValues];
        SharedProjectionAbortRepairGuard[] guards = [.. rawGuards];

        int minimumBytes = operationIdBytes + inventoryFingerprintBytes + certificateIdBytes;
        var logicalKeys = new HashSet<string>(values.Length + guards.Length, StringComparer.Ordinal);

        foreach (SharedProjectionAbortRepairValue value in values)
        {
            if (value is null
                || !IsValidAbortRepairToken(value.LogicalKey, out int logicalKeyBytes)
                || !IsValidAbortRepairETag(value.ExpectedETag, out int expectedETagBytes)
                || (value.ExpectedETag.Length == 0) != (value.OriginalJson is null)
                || value.SourceGeneration < 0
                || value.SourceGeneration > request.ActiveGeneration)
            {
                return false;
            }

            int pointerETagBytes = 0;
            if (value.PointerETag is not null
                && (value.PointerETag.Length == 0 || !IsValidAbortRepairETag(value.PointerETag, out pointerETagBytes)))
            {
                return false;
            }

            if (!TryAddLowerBoundBytes(ref minimumBytes, logicalKeyBytes + expectedETagBytes + pointerETagBytes))
            {
                return false;
            }

            if (value.OriginalJson is not null
                && !TryAddLowerBoundJsonStringBytes(ref minimumBytes, value.OriginalJson))
            {
                return false;
            }

            if (!logicalKeys.Add(value.LogicalKey))
            {
                return false;
            }
        }

        foreach (SharedProjectionAbortRepairGuard guard in guards)
        {
            if (guard is null
                || !IsValidAbortRepairToken(guard.LogicalKey, out int logicalKeyBytes)
                || !IsValidAbortRepairETag(guard.ExpectedETag, out int expectedETagBytes)
                || (guard.ExpectedETag.Length == 0) != (guard.ContentDigest is null)
                || (guard.ContentDigest is not null
                    && (guard.ContentDigest.Length != AbortRepairContentDigestLength
                        || !guard.ContentDigest.All(Uri.IsHexDigit)))
                || guard.SourceGeneration < 0
                || guard.SourceGeneration > request.ActiveGeneration)
            {
                return false;
            }

            int pointerETagBytes = 0;
            if (guard.PointerETag is not null
                && (guard.PointerETag.Length == 0 || !IsValidAbortRepairETag(guard.PointerETag, out pointerETagBytes)))
            {
                return false;
            }

            int digestBytes = guard.ContentDigest is null ? 0 : AbortRepairContentDigestLength;
            if (!TryAddLowerBoundBytes(ref minimumBytes, logicalKeyBytes + expectedETagBytes + digestBytes + pointerETagBytes))
            {
                return false;
            }

            if (!logicalKeys.Add(guard.LogicalKey))
            {
                return false;
            }
        }

        snapshot = request with { Values = values, SourceGuards = guards };
        return true;
    }

    private static bool IsValidAbortRepairToken(string? value, out int utf8ByteCount)
    {
        utf8ByteCount = 0;
        if (value is null || value.Length == 0 || value.Length > MaxAbortRepairTokenBytes || string.IsNullOrWhiteSpace(value))
        {
            return false;
        }

        utf8ByteCount = Encoding.UTF8.GetByteCount(value);
        return utf8ByteCount <= MaxAbortRepairTokenBytes;
    }

    private static bool IsValidAbortRepairETag(string? value, out int utf8ByteCount)
    {
        utf8ByteCount = 0;
        if (value is null || value.Length > MaxAbortRepairTokenBytes)
        {
            return false;
        }

        utf8ByteCount = Encoding.UTF8.GetByteCount(value);
        return utf8ByteCount <= MaxAbortRepairTokenBytes;
    }

    private static bool TryAddLowerBoundBytes(ref int totalBytes, int additionalBytes)
    {
        if (additionalBytes > MaxAbortRepairRequestBytes - totalBytes)
        {
            return false;
        }

        totalBytes += additionalBytes;
        return true;
    }

    private static bool TryAddLowerBoundJsonStringBytes(ref int totalBytes, string value)
    {
        int remaining = MaxAbortRepairRequestBytes - totalBytes;
        if (value.Length > remaining)
        {
            return false;
        }

        // Compute an exact lower bound on System.Text.Json's default-encoded UTF-8 output
        // so high-expansion strings (quotes, control chars, HTML chars, non-ASCII) are
        // rejected before Utf8JsonWriter allocates an intermediate escaping buffer.
        int encodedBytes = 0;
        foreach (char c in value)
        {
            int charBytes = c switch
            {
                '"' or '\\' or '\b' or '\f' or '\n' or '\r' or '\t' => 2,
                >= (char)0x80 => 6,
                _ => JavaScriptEncoder.Default.WillEncode(c) ? 6 : 1,
            };
            encodedBytes += charBytes;
            if (encodedBytes > remaining)
            {
                return false;
            }
        }

        totalBytes += encodedBytes;
        return true;
    }

    private static bool TrySerializeBoundedAbortRepairRequest(
        SharedProjectionAbortRepairRequest request,
        BoundedUtf8Stream buffer)
    {
        try
        {
            JsonSerializer.Serialize(buffer, request);
            return true;
        }
        catch (BoundedUtf8StreamLimitExceededException)
        {
            return false;
        }
    }

    private static bool HasValidOriginalJson(SharedProjectionAbortRepairValue[] values)
    {
        try
        {
            foreach (SharedProjectionAbortRepairValue value in values)
            {
                if (value.OriginalJson is not null)
                {
                    _ = JsonNode.Parse(value.OriginalJson);
                }
            }

            return true;
        }
        catch (JsonException)
        {
            return false;
        }
    }

    private static void ValidateAbortRepairState(SharedProjectionEpochState state)
    {
        if (state.AbortRepair is null)
        {
            if (state.AbortRepairCompleted) throw new InvalidOperationException("Completed repair evidence is missing.");
            return;
        }
        SharedProjectionAbortRepairReceipt receipt = state.AbortRepair;
        if (!IsValidAbortRepairReceipt(receipt) || receipt.Request.Epoch != state.Epoch
            || receipt.Request.ActiveGeneration != state.ActiveGeneration || receipt.Request.OperationId != state.OperationId
            || receipt.Request.InventoryFingerprint != state.InventoryFingerprint
            || state.CopyOnWriteAnchorGeneration is not null && (receipt.Request.Values.Any(value => value.SourceGeneration is null)
                || receipt.Request.SourceGuards.Any(guard => guard.SourceGeneration is null))
            || state.Phase != SharedProjectionEpochPhase.Aborting && !(state.AbortRepairCompleted && state.Phase == SharedProjectionEpochPhase.Open))
            throw new InvalidOperationException("The durable abort repair evidence is invalid.");
    }

    private static void ThrowIfAbortRepairReserved(SharedProjectionEpochState state)
    {
        if (state.AbortRepair is not null && !state.AbortRepairCompleted)
            throw new InvalidOperationException("Certified abort metadata repair is reserved; resume the identical repair first.");
    }
}
