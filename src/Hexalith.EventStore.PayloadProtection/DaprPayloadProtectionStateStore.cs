// Approved on-premises supplement: 43fc3400f9e01662eac5ad945407711d0d24a744685e92cef203c2162106e2d3; sections 1-7.
// Effective authority: eb45653553efe53ba83e6dd6c9796b47dfb6fb0bba0628ff95f6bc1b96b054c9; base section 10; amendment sections 1-4 and 7.
using Dapr.Client;
using Grpc.Core;
using Hexalith.EventStore.Contracts.Security;

namespace Hexalith.EventStore.PayloadProtection;

/// <summary>Issues strong byte reads and qualified ETag transactions without scanning keys or retrying mutations.</summary>
internal sealed class DaprPayloadProtectionStateStore(DaprClient client, string storeName = "statestore", PayloadProtectionAuthorityProfile? authorityProfile = null) : IPayloadProtectionStateStore
{
    private readonly PayloadProtectionAuthorityProfile _authority = authorityProfile ?? PayloadProtectionAuthorityProfile.Predecessor;
    private bool _qualified;
    private readonly PayloadStateReadExecutor _reads = new();

    /// <summary>Gets the selected component name; no partition override is silently introduced.</summary>
    internal string StoreName { get; } = !string.IsNullOrWhiteSpace(storeName) && System.Text.Encoding.UTF8.GetByteCount(storeName) <= 128 ? storeName : throw new PayloadProtectionFormatException();

    /// <summary>Reads one closed value under strong consistency after qualification.</summary>
    public async ValueTask<PayloadProtectionStateValue<T>?> ReadAsync<T>(string key, CancellationToken cancellationToken = default) where T : class
    {
        RequireQualification();
        using var budget = new PayloadOperationBudget(TimeProvider.System, cancellationToken);
        return await _reads.ExecuteAsync(token => ReadQualifiedAsync<T>(key, token), cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Submits the exact transaction once and conservatively distinguishes an unobserved result.</summary>
    public async ValueTask<PayloadStateCommitResult> CommitAsync(IReadOnlyList<PayloadProtectionStateMutation> mutations, CancellationToken cancellationToken = default)
    {
        RequireQualification();
        foreach (PayloadProtectionStateMutation mutation in mutations)
        {
            ValidateMutation(mutation);
        }

        return await CommitQualifiedAsync(mutations, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Reads through the same production primitive during isolated capability qualification.</summary>
    internal async ValueTask<PayloadProtectionStateValue<T>?> ReadQualifiedAsync<T>(string key, CancellationToken cancellationToken) where T : class
    {
        cancellationToken.ThrowIfCancellationRequested();
        try
        {
            PayloadOperationBudget.ChargeRead(PayloadProtectionStateCodec.MaximumBytes, operation: true);
            (ReadOnlyMemory<byte> bytes, string etag) = await client.GetByteStateAndETagAsync(
                StoreName, key, ConsistencyMode.Strong, cancellationToken: cancellationToken).ConfigureAwait(false);
            cancellationToken.ThrowIfCancellationRequested();
            PayloadOperationBudget.ChargeRead(bytes.Length - PayloadProtectionStateCodec.MaximumBytes);
            if (bytes.Length > PayloadProtectionStateCodec.MaximumBytes) { throw new PayloadProtectionFormatException(); }
            if (bytes.IsEmpty && string.IsNullOrEmpty(etag)) { return null; }
            if (bytes.IsEmpty || string.IsNullOrWhiteSpace(etag)) { throw new PayloadProtectionFormatException(); }
            T record = PayloadProtectionStateCodec.Decode<T>(bytes, _authority);
            if (PayloadProtectionStateCodec.KeyFor(record) != key) { throw new PayloadProtectionFormatException(); }
            return new(record, etag, bytes.ToArray());
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) { throw; }
        catch (PayloadProtectionFormatException) { throw new PayloadProtectionStateException(UnreadableProtectedDataReason.ConsistencyMismatch); }
        catch (PayloadProtectionStateException) { throw; }
        catch (Exception exception)
        {
            cancellationToken.ThrowIfCancellationRequested();
            throw new PayloadProtectionStateException(IsDenied(exception)
                ? UnreadableProtectedDataReason.ProviderDenied : UnreadableProtectedDataReason.ProviderUnavailable);
        }
    }

    /// <summary>Submits qualified create-only, ETag or unchanged-value CAS requests during startup qualification.</summary>
    internal async ValueTask<PayloadStateCommitResult> CommitQualifiedAsync(IReadOnlyList<PayloadProtectionStateMutation> mutations, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        PayloadProtectionOperationalLimits.RequireTransactionCapacity(mutations);
        if (mutations.Count == 0 || mutations.Select(m => m.Key).Distinct(StringComparer.Ordinal).Count() != mutations.Count)
        {
            throw new PayloadProtectionFormatException();
        }

        var requests = new List<StateTransactionRequest>(mutations.Count);
        foreach (PayloadProtectionStateMutation mutation in mutations)
        {
            if (!mutation.Key.StartsWith("eventstore:pp:v2:", StringComparison.Ordinal)
                || mutation.Bytes is { Length: > PayloadProtectionStateCodec.MaximumBytes }
                || mutation.ExpectedETag is "" || (mutation.Bytes is null && mutation.ExpectedETag is null)
                || mutation.TtlSeconds is < 1 or > 60)
            {
                throw new PayloadProtectionFormatException();
            }

            IReadOnlyDictionary<string, string>? metadata = mutation.TtlSeconds is { } ttl
                ? new Dictionary<string, string> { ["ttlInSeconds"] = ttl.ToString(System.Globalization.CultureInfo.InvariantCulture) }
                : null;
            requests.Add(new(mutation.Key, mutation.Bytes?.ToArray(),
                mutation.Bytes is null ? StateOperationType.Delete : StateOperationType.Upsert, mutation.ExpectedETag, metadata,
                new StateOptions { Concurrency = ConcurrencyMode.FirstWrite, Consistency = ConsistencyMode.Strong }));
        }

        try
        {
            using var budget = new PayloadOperationBudget(TimeProvider.System, cancellationToken);
            _ = await PayloadOperationBudget.AwaitAsync(async ct =>
            {
                await client.ExecuteStateTransactionAsync(StoreName, requests, cancellationToken: ct).ConfigureAwait(false);
                return true;
            }, cancellationToken).ConfigureAwait(false);
            cancellationToken.ThrowIfCancellationRequested();
            return PayloadStateCommitResult.Committed;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) { throw; }
        catch (PayloadProtectionStateException exception) when (exception.Reason == UnreadableProtectedDataReason.ProviderUnavailable) { return PayloadStateCommitResult.Unknown; }
        catch (Exception exception)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (IsDenied(exception)) { return PayloadStateCommitResult.Denied; }
            RpcException? rpc = exception as RpcException ?? exception.InnerException as RpcException;
            return rpc?.StatusCode is StatusCode.Aborted or StatusCode.FailedPrecondition or StatusCode.AlreadyExists
                ? PayloadStateCommitResult.Conflict : PayloadStateCommitResult.Unknown;
        }
    }

    /// <summary>Confirms metadata capabilities for the exact selected component without granting readiness.</summary>
    internal async ValueTask<string> InspectCapabilitiesAsync(CancellationToken cancellationToken)
    {
        try
        {
            DaprMetadata metadata = await client.GetMetadataAsync(cancellationToken).ConfigureAwait(false);
            cancellationToken.ThrowIfCancellationRequested();
            DaprComponentsMetadata[] components = metadata.Components.Where(c => c.Name == StoreName).ToArray();
            if (components.Length != 1 || !new[] { "ETAG", "TRANSACTIONAL", "TTL" }.All(required => components[0].Capabilities.Contains(required, StringComparer.Ordinal)))
            {
                throw new PayloadProtectionFormatException();
            }

            return components[0].Type + ":" + components[0].Version;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) { throw; }
        catch { cancellationToken.ThrowIfCancellationRequested(); throw new PayloadProtectionStateException(UnreadableProtectedDataReason.ProviderUnavailable); }
    }

    /// <summary>Gets whether the store currently holds a confirmed startup capability qualification.</summary>
    internal bool IsQualified => Volatile.Read(ref _qualified);

    /// <summary>Publishes readiness only after the full isolated probe confirms all persisted assertions.</summary>
    internal void ConfirmQualification() => Volatile.Write(ref _qualified, true);

    /// <summary>Withholds readiness before a fresh capability qualification attempt.</summary>
    internal void RevokeQualification() => Volatile.Write(ref _qualified, false);

    private void RequireQualification()
    {
        if (!Volatile.Read(ref _qualified)) { throw new PayloadProtectionStateException(UnreadableProtectedDataReason.ProviderUnavailable); }
    }

    private void ValidateMutation(PayloadProtectionStateMutation mutation)
    {
        // Raw mutations exist for unchanged bytes and delete CAS. They must not bypass the closed schemas.
        if (!mutation.Key.StartsWith("eventstore:pp:v2:", StringComparison.Ordinal)) { throw new PayloadProtectionFormatException(); }
        string[] parts = mutation.Key["eventstore:pp:v2:".Length..].Split(':');
        if (parts.Length < 2) { throw new PayloadProtectionFormatException(); }
        if (mutation.Bytes is null)
        {
            // Deletes require an explicit ETag and the exact closed key grammar.
            if (mutation.ExpectedETag is null) { throw new PayloadProtectionFormatException(); }
            string canonicalKey = parts[0] switch
            {
                "lease" when parts.Length == 3 => PayloadProtectionStateKeys.Lease(parts[1], parts[2]),
                "completion" when parts.Length == 5 => PayloadProtectionStateKeys.Completion(parts[1], parts[2], ParseVersion(parts[3]), parts[4]),
                "capability" when parts.Length == 4 => PayloadProtectionStateKeys.Capability(parts[1], ParseGeneration(parts[2]), parts[3]),
                "key" when parts.Length == 4 => PayloadProtectionStateKeys.Key(parts[1], parts[2], ParseVersion(parts[3])),
                _ => throw new PayloadProtectionFormatException(),
            };
            if (canonicalKey != mutation.Key) { throw new PayloadProtectionFormatException(); }
            if (mutation.TtlSeconds is not null) { throw new PayloadProtectionFormatException(); }
            return;
        }

        object value = parts[0] switch
        {
            "key" => PayloadProtectionStateCodec.Decode<WrappedDekV1>(mutation.Bytes, _authority),
            "index-head" => PayloadProtectionStateCodec.Decode<ScopeIndexHeadV1>(mutation.Bytes, _authority),
            "index" => PayloadProtectionStateCodec.Decode<ScopeIndexPageV1>(mutation.Bytes, _authority),
            "kek-index-head" => PayloadProtectionStateCodec.Decode<KekInventoryHeadV1>(mutation.Bytes, _authority),
            "kek-index" => PayloadProtectionStateCodec.Decode<KekInventoryPageV1>(mutation.Bytes, _authority),
            "lifecycle" => PayloadProtectionStateCodec.Decode<LifecycleV1>(mutation.Bytes, _authority),
            "fence" => PayloadProtectionStateCodec.Decode<FenceV1>(mutation.Bytes, _authority),
            "deployment" => PayloadProtectionStateCodec.Decode<DeploymentGenerationV1>(mutation.Bytes, _authority),
            "capability" => PayloadProtectionStateCodec.Decode<CapabilityLeaseV1>(mutation.Bytes, _authority),
            "operation" => PayloadProtectionStateCodec.Decode<OperationV1>(mutation.Bytes, _authority),
            "lease" => PayloadProtectionStateCodec.Decode<ReadLeaseV1>(mutation.Bytes, _authority),
            "completion" => PayloadProtectionStateCodec.Decode<CompletionLeaseV1>(mutation.Bytes, _authority),
            "reconcile" => PayloadProtectionStateCodec.Decode<ReconciliationV1>(mutation.Bytes, _authority),
            "audit" => PayloadProtectionStateCodec.Decode<PayloadProtectionAuditRecord>(mutation.Bytes, _authority),
            "member-head" => PayloadProtectionStateCodec.Decode<MemberHeadV1>(mutation.Bytes, _authority),
            "members" => PayloadProtectionStateCodec.Decode<MemberPageV1>(mutation.Bytes, _authority),
            "work-head" => PayloadProtectionStateCodec.Decode<WorkHeadV1>(mutation.Bytes, _authority),
            "work" => PayloadProtectionStateCodec.Decode<WorkPageV1>(mutation.Bytes, _authority),
            "drain" => PayloadProtectionStateCodec.Decode<InvalidationDrainV1>(mutation.Bytes, _authority),
            "clear-ack" => PayloadProtectionStateCodec.Decode<CacheClearAckV1>(mutation.Bytes, _authority),
            _ => throw new PayloadProtectionFormatException(),
        };
        if (value is CacheClearAckV1 && mutation.ExpectedETag is not null) { throw new PayloadProtectionFormatException(); }
        if (PayloadProtectionStateCodec.KeyFor(value) != mutation.Key) { throw new PayloadProtectionFormatException(); }
        int? expectedTtl = value switch
        {
            ReadLeaseV1 v => checked((int)Math.Ceiling((PayloadProtectionStateCodec.ParseTimestamp(v.ExpiresAtUtc) - PayloadProtectionStateCodec.ParseTimestamp(v.IssuedAtUtc)).TotalSeconds)),
            CapabilityLeaseV1 or CompletionLeaseV1 => 60,
            _ => null,
        };
        if (mutation.TtlSeconds != expectedTtl) { throw new PayloadProtectionFormatException(); }
    }

    private static uint ParseVersion(string value) => uint.TryParse(value, System.Globalization.NumberStyles.None,
        System.Globalization.CultureInfo.InvariantCulture, out uint version) ? version : throw new PayloadProtectionFormatException();

    private static ulong ParseGeneration(string value) => ulong.TryParse(value, System.Globalization.NumberStyles.None,
        System.Globalization.CultureInfo.InvariantCulture, out ulong generation) ? generation : throw new PayloadProtectionFormatException();

    private static bool IsDenied(Exception exception)
    {
        RpcException? rpc = exception as RpcException ?? exception.InnerException as RpcException;
        return rpc?.StatusCode is StatusCode.PermissionDenied or StatusCode.Unauthenticated;
    }
}
