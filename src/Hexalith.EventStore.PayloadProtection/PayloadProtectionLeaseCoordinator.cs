// Approved on-premises supplement: 43fc3400f9e01662eac5ad945407711d0d24a744685e92cef203c2162106e2d3; sections 1-7.
// Effective authority: eb45653553efe53ba83e6dd6c9796b47dfb6fb0bba0628ff95f6bc1b96b054c9; base sections 9-10, 13 and 15; amendment sections 1-4.
// Approved Dapr Kubernetes cryptography supplement: 0c1bc65cbeea308997922c1bc8374a34c103bd952d1dd53c7940279da4d71f2a; section 6.
using Hexalith.EventStore.Contracts.Identity;
using Hexalith.EventStore.Contracts.Security;

namespace Hexalith.EventStore.PayloadProtection;

/// <summary>CAS-binds capability and operation leases to enrolled roots, serving members and current durable epochs.</summary>
internal sealed class PayloadProtectionLeaseCoordinator
{
    private readonly IPayloadProtectionStateStore _store;
    private readonly PayloadProtectionScopeRegistry _roots;
    private readonly PayloadProtectionInstanceProfile _profile;
    private readonly TimeProvider _clock;
    private readonly PayloadProtectionCatalogs _catalogs;
    private readonly Func<TimeSpan, CancellationToken, ValueTask>? _delay;
    private readonly Dictionary<string, long> _renewed = new(StringComparer.Ordinal);
    private readonly object _gate = new();

    /// <summary>Creates a fresh process-incarnation identity. Restarted coordinators never inherit another process's membership.</summary>
    internal PayloadProtectionLeaseCoordinator(IPayloadProtectionStateStore store, PayloadProtectionScopeRegistry roots,
        PayloadProtectionInstanceProfile profile, TimeProvider? timeProvider = null, IPayloadProtectionEntropy? entropy = null,
        Func<TimeSpan, CancellationToken, ValueTask>? delay = null, PayloadProtectionAuthorityProfile? authorityProfile = null,
        PayloadLocalOperations? localOperations = null)
    {
        AuthorityProfile = authorityProfile ?? PayloadProtectionAuthorityProfile.Predecessor;
        _store = store;
        _roots = roots;
        _profile = profile with { ReadFormats = profile.ReadFormats.ToArray(), WriteModes = profile.WriteModes.ToArray() };
        _clock = timeProvider ?? TimeProvider.System;
        _catalogs = new(store, _clock);
        _delay = delay;
        LocalOperations = localOperations ?? new();
        InstanceId = (entropy ?? new CryptographicPayloadProtectionEntropy()).CreateKeyReference();
        if (!CanonicalUlid.IsValid(InstanceId)) { throw Mismatch(); }
        // Supplement section 6: the V2 key reader capability is mandatory under its authority and unknown to every other authority.
        bool readsV2Keys = _profile.ReadFormats.Contains("wrapped-dek-v2", StringComparer.Ordinal);
        if (readsV2Keys != (AuthorityProfile.KeyRecordSchemaVersion == 2)
            || (readsV2Keys && !_profile.ReadFormats.Contains("json+pdenc-v2", StringComparer.Ordinal))) { throw Mismatch(); }
    }

    /// <summary>Gets the explicit closed authority selected for this process.</summary>
    internal PayloadProtectionAuthorityProfile AuthorityProfile { get; }

    /// <summary>Gets the fresh per-incarnation canonical member identity, confined to state coordination.</summary>
    internal string InstanceId { get; }

    /// <summary>Gets the common process-local operation lifetime used by drains, reads and writes.</summary>
    internal PayloadLocalOperations LocalOperations { get; }

    /// <summary>Atomically appends permanent membership and creates its exact 60-second capability.</summary>
    internal async ValueTask RegisterAsync(AggregateIdentity identity, CancellationToken cancellationToken = default)
    {
        using var operationBudget = new PayloadOperationBudget(_clock, cancellationToken);
        string root = _roots.Require(identity);
        long started = _clock.GetTimestamp();
        PayloadProtectionStateValue<DeploymentGenerationV1> generation = await DeploymentAsync(identity, cancellationToken).ConfigureAwait(false);
        MemberCatalogSnapshot members = await _catalogs.ReadMembersAsync(root, cancellationToken).ConfigureAwait(false);
        if (_store is DaprPayloadProtectionStateStore) { PayloadProtectionOperationalLimits.RequireClearingCapacity(members, InstanceId, append: true); }
        MemberEntryV1? existing = members.Pages.SelectMany(p => p.Value.Entries).SingleOrDefault(e => e.InstanceId == InstanceId);
        if (existing is not null) { throw Mismatch(); }
        CapabilityLeaseV1 capability = Capability(root, generation.Value.Generation);
        List<PayloadProtectionStateMutation> mutations = [.. _catalogs.AppendMember(members, generation.Value.Generation, InstanceId),
            PayloadProtectionStateMutation.Compare(generation), PayloadProtectionStateMutation.Put(capability, authorityProfile: AuthorityProfile)];
        PayloadStateCommitResult result = await _store.CommitAsync(mutations, cancellationToken).ConfigureAwait(false);
        // The same stable instance identity reconciles an unobserved atomic registration.
        if (result == PayloadStateCommitResult.Unknown)
        {
            members = await _catalogs.ReadMembersAsync(root, cancellationToken).ConfigureAwait(false);
            existing = members.Pages.SelectMany(p => p.Value.Entries).SingleOrDefault(e => e.InstanceId == InstanceId);
            PayloadProtectionStateValue<CapabilityLeaseV1>? found = await PayloadOperationBudget.ReadAsync<CapabilityLeaseV1>(_store, PayloadProtectionStateCodec.KeyFor(capability), cancellationToken).ConfigureAwait(false);
            if (existing?.State != "Serving" || existing.Generation != generation.Value.Generation || found is null
                || !PayloadProtectionStateCodec.Encode(found.Value, AuthorityProfile).AsSpan().SequenceEqual(PayloadProtectionStateCodec.Encode(capability, AuthorityProfile))) { throw Unavailable(); }
        }
        else { RequireCommit(result); }
        if (_clock.GetElapsedTime(started) >= TimeSpan.FromSeconds(40)) { throw Unavailable(); }
        lock (_gate) { _renewed[root] = started; }
    }

    /// <summary>Renews only an unchanged open generation and serving member; no closed or draining authority can revive.</summary>
    internal async ValueTask RenewAsync(AggregateIdentity identity, CancellationToken cancellationToken = default)
    {
        using var operationBudget = new PayloadOperationBudget(_clock, cancellationToken);
        string root = _roots.Require(identity);
        long started = _clock.GetTimestamp();
        for (int attempt = 0; ; attempt++)
        {
            PayloadProtectionStateValue<DeploymentGenerationV1> generation = await DeploymentAsync(identity, cancellationToken).ConfigureAwait(false);
            PayloadProtectionStateValue<MemberPageV1> member = await ServingMemberAsync(root, generation.Value.Generation, cancellationToken).ConfigureAwait(false);
            PayloadProtectionStateValue<CapabilityLeaseV1> previous = await RequiredAsync<CapabilityLeaseV1>(PayloadProtectionStateKeys.Capability(root, generation.Value.Generation, InstanceId), cancellationToken).ConfigureAwait(false);
            ValidateCapability(previous.Value, generation.Value);
            CapabilityLeaseV1 renewed = Capability(root, generation.Value.Generation);
            PayloadStateCommitResult result = await _store.CommitAsync([PayloadProtectionStateMutation.Compare(generation),
                PayloadProtectionStateMutation.Compare(member), PayloadProtectionStateMutation.Put(renewed, previous.ETag, AuthorityProfile)], cancellationToken).ConfigureAwait(false);
            if (result == PayloadStateCommitResult.Unknown)
            {
                PayloadProtectionStateValue<CapabilityLeaseV1>? confirmed = await PayloadOperationBudget.ReadAsync<CapabilityLeaseV1>(_store, PayloadProtectionStateCodec.KeyFor(renewed), cancellationToken).ConfigureAwait(false);
                if (confirmed is not null && confirmed.ETag != previous.ETag
                    && PayloadProtectionStateCodec.Encode(confirmed.Value, AuthorityProfile).AsSpan().SequenceEqual(PayloadProtectionStateCodec.Encode(renewed, AuthorityProfile))) { break; }
                await PayloadStateCasRetry.PauseAsync(attempt, cancellationToken).ConfigureAwait(false); continue;
            }
            if (result == PayloadStateCommitResult.Conflict) { await PayloadStateCasRetry.PauseAsync(attempt, cancellationToken).ConfigureAwait(false); continue; }
            RequireCommit(result); // Uncertainty withholds traffic until a fresh confirmed renewal.
            break;
        }
        if (_clock.GetElapsedTime(started) >= TimeSpan.FromSeconds(40)) { throw Unavailable(); }
        lock (_gate) { _renewed[root] = started; }
    }

    /// <summary>Returns immutable authority observations for an enclosing intent/reservation transaction.</summary>
    internal async ValueTask<IReadOnlyList<PayloadProtectionStateMutation>> AdmissionAsync(AggregateIdentity identity,
        LifecycleV1 lifecycle, bool writing, CancellationToken cancellationToken = default)
    {
        using var operationBudget = new PayloadOperationBudget(_clock, cancellationToken);
        string root = _roots.Require(identity);
        AssertTraffic(root);
        LocalOperations.AssertAllowed(identity);
        if (lifecycle.ScopeDigest != PayloadProtectionStateKeys.ScopeDigest(identity) || lifecycle.TenantId != identity.TenantId
            || lifecycle.Domain != identity.Domain || lifecycle.AggregateId != identity.AggregateId) { throw Mismatch(); }
        if (lifecycle.State is not ("Active" or "Pending") || (writing && lifecycle.State != "Active"))
        {
            throw new PayloadProtectionStateException(UnreadableProtectedDataReason.KeyInvalidatedOrDeleted);
        }
        PayloadProtectionStateValue<DeploymentGenerationV1> generation = await DeploymentAsync(identity, cancellationToken).ConfigureAwait(false);
        PayloadProtectionStateValue<MemberPageV1> member = await ServingMemberAsync(root, generation.Value.Generation, cancellationToken).ConfigureAwait(false);
        PayloadProtectionStateValue<CapabilityLeaseV1> capability = await RequiredAsync<CapabilityLeaseV1>(PayloadProtectionStateKeys.Capability(root, generation.Value.Generation, InstanceId), cancellationToken).ConfigureAwait(false);
        ValidateCapability(capability.Value, generation.Value);
        AssertTraffic(root);
        // Do not renew a lease as a side effect of comparison. The generation and serving page fence the transaction.
        return [PayloadProtectionStateMutation.Compare(generation), PayloadProtectionStateMutation.Compare(member)];
    }

    /// <summary>Admits a read only by CAS with the allowed lifecycle and serving member before cache access.</summary>
    internal async ValueTask<PayloadProtectionLease> AcquireReadAsync(AggregateIdentity identity, string keyRef, uint version,
        string operationId, PayloadProtectionStateValue<LifecycleV1> lifecycle, CancellationToken cancellationToken = default,
        TimeSpan? readLeaseDuration = null)
    {
        TimeSpan duration = readLeaseDuration ?? TimeSpan.FromSeconds(45);
        if (duration <= TimeSpan.Zero || duration > TimeSpan.FromSeconds(45)) { throw new PayloadProtectionFormatException(); }
        using var operationBudget = new PayloadOperationBudget(_clock, cancellationToken);
        long started = _clock.GetTimestamp();
        LifecycleV1 observed = lifecycle.Value;
        DateTimeOffset issued = _clock.GetUtcNow();
        var lease = new ReadLeaseV1(operationId, PayloadProtectionStateKeys.ScopeDigest(identity), keyRef, version, InstanceId,
            observed.Epoch, PayloadProtectionStateCodec.Timestamp(issued), PayloadProtectionStateCodec.Timestamp(issued.Add(duration)));
        for (int attempt = 0; ; attempt++)
        {
            lifecycle = await RequiredAsync<LifecycleV1>(PayloadProtectionStateKeys.Lifecycle(observed.ScopeDigest), cancellationToken).ConfigureAwait(false);
            if (lifecycle.Value != observed) { throw Mismatch(); }
            IReadOnlyList<PayloadProtectionStateMutation> authority = await AdmissionAsync(identity, lifecycle.Value, false, cancellationToken).ConfigureAwait(false);
            PayloadStateCommitResult result = await _store.CommitAsync([.. authority, PayloadProtectionStateMutation.Compare(lifecycle), PayloadProtectionStateMutation.Put(lease)], cancellationToken).ConfigureAwait(false);
            if (result is PayloadStateCommitResult.Unknown or PayloadStateCommitResult.Conflict)
            {
                PayloadProtectionStateValue<ReadLeaseV1>? confirmed = await PayloadOperationBudget.ReadAsync<ReadLeaseV1>(_store, PayloadProtectionStateCodec.KeyFor(lease), cancellationToken).ConfigureAwait(false);
                if (confirmed is not null)
                {
                    if (confirmed.Value != lease) { throw Mismatch(); }
                    result = PayloadStateCommitResult.Committed;
                }
                else { await PayloadStateCasRetry.PauseAsync(attempt, cancellationToken).ConfigureAwait(false); continue; }
            }
            RequireCommit(result);
            var admitted = new PayloadProtectionLease(_clock, started, duration, lifecycle.Value.Epoch,
                () => ReleaseReadAsync(lease));
            try { admitted.AssertCurrent(cancellationToken); return admitted; }
            catch { await admitted.DisposeAsync().ConfigureAwait(false); throw; }
        }
    }

    /// <summary>Admits an exact foreground reservation only when its claim protects the full completion-lease interval.</summary>
    internal async ValueTask AcquireCompletionAsync(PayloadProtectionCompletionContext completion,
        PayloadProtectionStateValue<LifecycleV1> lifecycle, CancellationToken cancellationToken = default)
    {
        using var operationBudget = new PayloadOperationBudget(_clock, cancellationToken);
        LifecycleV1 observed = lifecycle.Value;
        if (completion.LifecycleEpoch != observed.Epoch) { throw Mismatch(); }
        string scope = PayloadProtectionStateKeys.ScopeDigest(completion.Identity);
        DateTimeOffset issued = _clock.GetUtcNow();
        var lease = new CompletionLeaseV1(completion.OperationId, scope, completion.KeyReference, completion.DekVersion, InstanceId,
            observed.Epoch, PayloadProtectionStateCodec.Timestamp(issued), PayloadProtectionStateCodec.Timestamp(issued.AddSeconds(60)));
        for (int attempt = 0; ; attempt++)
        {
            lifecycle = await RequiredAsync<LifecycleV1>(PayloadProtectionStateKeys.Lifecycle(observed.ScopeDigest), cancellationToken).ConfigureAwait(false);
            if (lifecycle.Value != observed) { throw Mismatch(); }
            IReadOnlyList<PayloadProtectionStateMutation> authority = await AdmissionAsync(completion.Identity, lifecycle.Value, true, cancellationToken).ConfigureAwait(false);
            PayloadProtectionStateValue<WrappedDekV1> key = await RequiredAsync<WrappedDekV1>(PayloadProtectionStateKeys.Key(scope, completion.KeyReference, completion.DekVersion), cancellationToken).ConfigureAwait(false);
            if (key.Value.State != "Reserved" || key.Value.CreatingOperationId != completion.OperationId || key.Value.LifecycleEpoch != completion.LifecycleEpoch) { throw Mismatch(); }
            PayloadProtectionStateValue<ReconciliationV1> claim = await RequiredAsync<ReconciliationV1>(PayloadProtectionStateKeys.Reconciliation(completion.OperationId), cancellationToken).ConfigureAwait(false);
            DateTimeOffset now = _clock.GetUtcNow();
            if (claim.Value.Kind != "Create" || claim.Value.ScopeDigest != scope || claim.Value.KeyRef != completion.KeyReference
                || claim.Value.DekVersion != completion.DekVersion || claim.Value.Status != "Pending" || claim.Value.Attempt != 0
                || PayloadProtectionStateCodec.ParseTimestamp(claim.Value.NotBeforeUtc) - now < TimeSpan.FromSeconds(60)) { throw Mismatch(); }
            PayloadStateCommitResult result = await _store.CommitAsync([.. authority, PayloadProtectionStateMutation.Compare(lifecycle),
                PayloadProtectionStateMutation.Compare(key), PayloadProtectionStateMutation.Compare(claim), PayloadProtectionStateMutation.Put(lease)], cancellationToken).ConfigureAwait(false);
            if (result is PayloadStateCommitResult.Unknown or PayloadStateCommitResult.Conflict)
            {
                PayloadProtectionStateValue<CompletionLeaseV1>? confirmed = await PayloadOperationBudget.ReadAsync<CompletionLeaseV1>(_store, PayloadProtectionStateCodec.KeyFor(lease), cancellationToken).ConfigureAwait(false);
                if (confirmed is not null)
                {
                    if (confirmed.Value != lease) { throw Mismatch(); }
                    return;
                }
                await PayloadStateCasRetry.PauseAsync(attempt, cancellationToken).ConfigureAwait(false); continue;
            }
            RequireCommit(result);
            return;
        }
    }

    /// <summary>Begins graceful retirement before the full 60-second wait and explicit local clearing.</summary>
    internal async ValueTask RetireAsync(AggregateIdentity identity, PayloadKeyCache cache,
        CancellationToken cancellationToken = default)
    {
        string root = _roots.Require(identity);
        MemberCatalogSnapshot members = await _catalogs.ReadMembersAsync(root, cancellationToken).ConfigureAwait(false);
        MemberEntryV1 member = members.Pages.SelectMany(p => p.Value.Entries).SingleOrDefault(e => e.InstanceId == InstanceId) ?? throw Mismatch();
        if (member.State == "Cleared") { return; }
        if (member.State == "Serving")
        {
            RequireCommit(await _store.CommitAsync(_catalogs.TransitionMember(members, InstanceId, "Draining"), cancellationToken).ConfigureAwait(false));
        }
        lock (_gate) { _renewed.Remove(root); }
        // Restart/uncertainty never reuses an old wall-clock timestamp to shorten the confirmed wait.
        long confirmed = _clock.GetTimestamp();
        await PayloadMonotonicDrain.WaitAsync(_clock, _delay, cancellationToken).ConfigureAwait(false);
        if (_clock.GetElapsedTime(confirmed) < TimeSpan.FromSeconds(60)) { throw Unavailable(); }
        await LocalOperations.DrainRootAsync(root, cancellationToken).ConfigureAwait(false);
        await cache.ClearRootAsync(root, cancellationToken).ConfigureAwait(false);
        members = await _catalogs.ReadMembersAsync(root, cancellationToken).ConfigureAwait(false);
        RequireCommit(await _store.CommitAsync(_catalogs.TransitionMember(members, InstanceId, "Cleared"), cancellationToken).ConfigureAwait(false));
    }

    private async ValueTask ReleaseReadAsync(ReadLeaseV1 lease)
    {
        PayloadProtectionStateValue<ReadLeaseV1>? current = await PayloadOperationBudget.ReadAsync<ReadLeaseV1>(_store, PayloadProtectionStateCodec.KeyFor(lease)).ConfigureAwait(false);
        if (current is null) { return; }
        if (current.Value != lease) { throw Mismatch(); }
        // A failed release cannot prove erasure; the unconditional full drain still covers the maximum lease lifetime.
        _ = await _store.CommitAsync([new(PayloadProtectionStateCodec.KeyFor(lease), null, current.ETag)]).ConfigureAwait(false);
    }
    private async ValueTask<PayloadProtectionStateValue<DeploymentGenerationV1>> DeploymentAsync(AggregateIdentity identity, CancellationToken cancellationToken)
    {
        string root = _roots.Require(identity);
        PayloadProtectionStateValue<DeploymentGenerationV1> value = await RequiredAsync<DeploymentGenerationV1>(PayloadProtectionStateKeys.Deployment(root), cancellationToken).ConfigureAwait(false);
        if (value.Value.TenantId != identity.TenantId || value.Value.Domain != identity.Domain || value.Value.TenantDomainDigest != root
            || value.Value.Status != "Open" || value.Value.ApprovedSpecDigest != AuthorityProfile.Digest
            || value.Value.ApprovedSourceSha != _profile.SourceSha || value.Value.PackageSetSha256 != _profile.PackageSetSha256) { throw Mismatch(); }
        return value;
    }
    private async ValueTask<PayloadProtectionStateValue<MemberPageV1>> ServingMemberAsync(string root, ulong generation, CancellationToken cancellationToken)
    {
        MemberCatalogSnapshot members = await _catalogs.ReadMembersAsync(root, cancellationToken).ConfigureAwait(false);
        if (_store is DaprPayloadProtectionStateStore) { PayloadProtectionOperationalLimits.RequireClearingCapacity(members, InstanceId, append: false); }
        PayloadProtectionStateValue<MemberPageV1> page = members.Pages.SingleOrDefault(p => p.Value.Entries.Any(e => e.InstanceId == InstanceId)) ?? throw Mismatch();
        MemberEntryV1 member = page.Value.Entries.Single(e => e.InstanceId == InstanceId);
        if (member.State != "Serving" || member.Generation != generation) { throw Mismatch(); }
        return page;
    }
    private CapabilityLeaseV1 Capability(string root, ulong generation)
    {
        DateTimeOffset now = _clock.GetUtcNow();
        return new(root, generation, InstanceId, _profile.SourceSha, _profile.PackageSetSha256, AuthorityProfile.Digest,
            _profile.BackendId, _profile.ReadFormats.ToArray(), _profile.WriteModes.ToArray(), PayloadProtectionStateCodec.Timestamp(now), PayloadProtectionStateCodec.Timestamp(now.AddSeconds(60)));
    }
    private void ValidateCapability(CapabilityLeaseV1 value, DeploymentGenerationV1 generation)
    {
        if (value.TenantDomainDigest != generation.TenantDomainDigest || value.Generation != generation.Generation || value.InstanceId != InstanceId
            || value.SourceSha != _profile.SourceSha || value.PackageSetSha256 != _profile.PackageSetSha256 || value.SpecDigest != AuthorityProfile.Digest
            || value.BackendId != _profile.BackendId || !value.ReadFormats.SequenceEqual(_profile.ReadFormats) || !value.WriteModes.SequenceEqual(_profile.WriteModes)
            || PayloadProtectionStateCodec.ParseTimestamp(value.ExpiresAtUtc) <= _clock.GetUtcNow()) { throw Mismatch(); }
    }
    private void AssertTraffic(string root)
    {
        lock (_gate)
        {
            if (!_renewed.TryGetValue(root, out long timestamp) || _clock.GetElapsedTime(timestamp) >= TimeSpan.FromSeconds(40)) { throw Unavailable(); }
        }
    }
    private async ValueTask<PayloadProtectionStateValue<T>> RequiredAsync<T>(string key, CancellationToken cancellationToken) where T : class
        => await PayloadOperationBudget.ReadAsync<T>(_store, key, cancellationToken).ConfigureAwait(false) ?? throw Mismatch();
    private static void RequireCommit(PayloadStateCommitResult result)
    {
        if (result != PayloadStateCommitResult.Committed) { throw new PayloadProtectionStateException(result == PayloadStateCommitResult.Denied
            ? UnreadableProtectedDataReason.ProviderDenied : result == PayloadStateCommitResult.Conflict ? UnreadableProtectedDataReason.ConsistencyMismatch : UnreadableProtectedDataReason.ProviderUnavailable); }
    }
    private static PayloadProtectionStateException Mismatch() => new(UnreadableProtectedDataReason.ConsistencyMismatch);
    private static PayloadProtectionStateException Unavailable() => new(UnreadableProtectedDataReason.ProviderUnavailable);
}
