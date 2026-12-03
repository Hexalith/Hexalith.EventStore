using System.Security.Cryptography;

using Dapr.Client;

using Hexalith.EventStore.Contracts.Identity;
using Hexalith.EventStore.Server.Events;

namespace Hexalith.EventStore.Server.Governed;

public sealed partial class GovernedCommandOwner
{
    /// <summary>
    /// Erases exactly one aggregate's protected records after independent retention and hold authorization.
    /// The protected operation index and erased stream fence remain non-executable tombstones.
    /// </summary>
    public async Task<bool> EraseAsync(AggregateIdentity identity, string evidence, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(identity);
        if (!Text(evidence, 16_384))
            return false;
        using var budget = CreateBudget(cancellationToken);
        CancellationToken token = budget.Token;
        var installation = await RequireInstallationAsync(identity, token).ConfigureAwait(false);
        if (!await _authority.AuthorizeErasureAsync(installation, identity, evidence, token).ConfigureAwait(false))
            return false;
        byte[] indexKey = await _authority.RentIndexKeyAsync(installation, token).ConfigureAwait(false);
        try
        {
            string stream = StreamKey(installation, identity, indexKey);
            var anchor = await ReadAnchorAsync(installation, token).ConfigureAwait(false);
            var tail = await _store.ReadAsync<GovernedStreamState>(installation, stream, token).ConfigureAwait(false);
            if (tail.Value is { Erased: true })
                return await IsCurrentAsync(installation, token).ConfigureAwait(false)
                    && await _authority.AuthorizeErasureAsync(installation, identity, evidence, token).ConfigureAwait(false);
            if (anchor.Value is null || tail.Value is null || tail.Value.Records.Length > MaximumRecordsPerStream
                || tail.Value.Records.Intersect(anchor.Value.Pending, StringComparer.Ordinal).Any())
                return false;

            byte[] protectionKey = await _authority.RentProtectionKeyAsync(installation, token).ConfigureAwait(false);
            try
            {
                _ = await ReadVerifiedStreamAsync(installation, identity, tail.Value, protectionKey, token).ConfigureAwait(false);
            }
            finally
            {
                CryptographicOperations.ZeroMemory(protectionKey);
            }
            var writes = new List<StateTransactionRequest>
            {
                DaprGovernedCommandStore.Write(installation, Anchor, anchor.Value with { Revision = checked(anchor.Value.Revision + 1) }, anchor.ETag),
                DaprGovernedCommandStore.Write(installation, stream, new GovernedStreamState(0, 0, 0, "", null, [], 0, true), tail.ETag),
            };
            foreach (string address in tail.Value.Records)
            {
                var record = await _store.ReadAsync<byte[]>(installation, address, token).ConfigureAwait(false);
                if (record.ETag is null)
                    return false;
                writes.Add(DaprGovernedCommandStore.Delete(installation, address, record.ETag));
            }

            if (!await IsCurrentAsync(installation, token).ConfigureAwait(false)
                || !await _authority.AuthorizeErasureAsync(installation, identity, evidence, token).ConfigureAwait(false))
                return false;
            await _store.CommitAsync(installation, writes, token).ConfigureAwait(false);
            return (await _store.ReadAsync<GovernedStreamState>(installation, stream, token).ConfigureAwait(false)).Value is { Erased: true };
        }
        finally
        {
            CryptographicOperations.ZeroMemory(indexKey);
        }
    }

    internal IReadOnlyList<string> PublicationTenants => _authority.EnrolledTenants;

    internal async Task DrainAsync(string tenant, IEventPublisher publisher, CancellationToken cancellationToken)
    {
        using var budget = CreateBudget(cancellationToken);
        CancellationToken token = budget.Token;
        var installation = await ResolveAsync(tenant, token).ConfigureAwait(false);
        if (installation is null)
            return;
        var anchor = await ReadAnchorAsync(installation, token).ConfigureAwait(false);
        if (anchor.Value?.Pending.FirstOrDefault() is not string address)
            return;
        byte[] protectionKey = await _authority.RentProtectionKeyAsync(installation, token).ConfigureAwait(false);
        try
        {
            var record = await ReadRecordAsync(installation, address, protectionKey, token).ConfigureAwait(false);
            var identity = new AggregateIdentity(tenant, record.Audit.Domain, record.Audit.AggregateId);
            if (!_domains.Contains(identity.Domain) || !await IsCurrentAsync(installation, token).ConfigureAwait(false))
                return;
            EventPublishResult result = await publisher.PublishEventsAsync(identity, record.Events, record.Receipt.CorrelationId,
                token).ConfigureAwait(false);
            if (!result.Success || result.PublishedCount != record.Events.Length
                || !await IsCurrentAsync(installation, token).ConfigureAwait(false))
                return;
            // Do not republish here on CAS failure. The persistent outbox remains the recovery source.
            var latest = await ReadAnchorAsync(installation, token).ConfigureAwait(false);
            if (latest.Value?.Pending.FirstOrDefault() != address)
                return;
            var next = latest.Value with
            {
                Revision = checked(latest.Value.Revision + 1),
                Pending = latest.Value.Pending[1..],
            };
            await _store.CommitAsync(installation, [DaprGovernedCommandStore.Write(installation, Anchor, next, latest.ETag)],
                token).ConfigureAwait(false);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(protectionKey);
        }
    }
}
