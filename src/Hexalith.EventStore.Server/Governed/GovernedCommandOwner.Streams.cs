using System.Security.Cryptography;

using Hexalith.EventStore.Contracts.Identity;
using Hexalith.EventStore.Server.Events;

using EventEnvelope = Hexalith.EventStore.Server.Events.EventEnvelope;

namespace Hexalith.EventStore.Server.Governed;

public sealed partial class GovernedCommandOwner
{
    internal async Task<GovernedStreamState?> ReadTailAsync(AggregateIdentity identity, CancellationToken cancellationToken = default)
    {
        using var budget = CreateBudget(cancellationToken);
        var installation = await RequireInstallationAsync(identity, budget.Token).ConfigureAwait(false);
        byte[] key = await _authority.RentIndexKeyAsync(installation, budget.Token).ConfigureAwait(false);
        try
        {
            var tail = await _store.ReadAsync<GovernedStreamState>(installation, StreamKey(installation, identity, key), budget.Token)
                .ConfigureAwait(false);
            if (!await IsCurrentAsync(installation, budget.Token).ConfigureAwait(false))
                throw new InvalidOperationException("The governed stream is unavailable.");
            return tail.Value;
        }
        finally
        {
            CryptographicOperations.ZeroMemory(key);
        }
    }

    internal async Task<EventEnvelope[]> ReadStreamAsync(AggregateIdentity identity, CancellationToken cancellationToken = default)
    {
        using var budget = CreateBudget(cancellationToken);
        CancellationToken token = budget.Token;
        var installation = await RequireInstallationAsync(identity, token).ConfigureAwait(false);
        byte[] indexKey = await _authority.RentIndexKeyAsync(installation, token).ConfigureAwait(false);
        try
        {
            byte[] key = await _authority.RentProtectionKeyAsync(installation, token).ConfigureAwait(false);
            try
            {
                string address = StreamKey(installation, identity, indexKey);
                var tail = await _store.ReadAsync<GovernedStreamState>(installation, address, token).ConfigureAwait(false);
                var events = await ReadVerifiedStreamAsync(installation, identity, tail.Value, key, token).ConfigureAwait(false);
                var current = await _store.ReadAsync<GovernedStreamState>(installation, address, token).ConfigureAwait(false);
                if (current.ETag != tail.ETag || !await IsCurrentAsync(installation, token).ConfigureAwait(false))
                    throw new InvalidOperationException("The governed stream changed during the read.");
                return events;
            }
            finally
            {
                CryptographicOperations.ZeroMemory(key);
            }
        }
        finally
        {
            CryptographicOperations.ZeroMemory(indexKey);
        }
    }

    private async Task<GovernedCommandInstallation> RequireInstallationAsync(AggregateIdentity identity, CancellationToken token)
    {
        var installation = _domains.Contains(identity.Domain) ? await ResolveAsync(identity.TenantId, token).ConfigureAwait(false) : null;
        if (installation is null || (await ReadAnchorAsync(installation, token).ConfigureAwait(false)).Value is null)
            throw new InvalidOperationException("The governed stream is unavailable.");
        return installation;
    }

    private async Task<EventEnvelope[]> ReadVerifiedStreamAsync(GovernedCommandInstallation installation, AggregateIdentity target,
        GovernedStreamState? tail, byte[] key, CancellationToken token)
    {
        if (tail is null || tail.Erased)
            return [];
        if (tail.Records is not { Length: > 0 and <= MaximumRecordsPerStream } || tail.SealedBytes is <= 0 or > MaximumStreamBytes
            || tail.AuditSequence != tail.Records.Length || tail.EventCount <= 0 || tail.DomainRevision <= 0
            || tail.SourceProof is null || !SourceProofCodec.IsValid(tail.SourceProof, target, tail.EventCount, 1))
            throw new InvalidOperationException("The governed stream head is inconsistent.");
        var events = new List<EventEnvelope>();
        SourceProof reconstructed = SourceProofCodec.CreateSeed(target, tail.SourceProof.SourceIncarnation);
        string predecessor = "";
        long domainRevision = 0;
        long auditSequence = 0;
        foreach (string address in tail.Records)
        {
            var record = await ReadRecordAsync(installation, address, key, token).ConfigureAwait(false);
            var entry = record.Audit;
            if (entry.Tenant != target.TenantId || entry.Domain != target.Domain || entry.AggregateId != target.AggregateId
                || entry.Sequence != ++auditSequence || entry.FirstEventSequence != events.Count + 1
                || entry.PreviousDigest != predecessor || entry.BeforeDomainRevision != domainRevision)
                throw new InvalidOperationException("The governed stream audit chain is inconsistent.");
            predecessor = record.Receipt.AuditDigest;
            domainRevision = entry.AfterDomainRevision;
            foreach (var item in record.Events)
            {
                reconstructed = SourceProofCodec.Extend(reconstructed, item);
                events.Add(item);
            }
        }

        if (tail.AuditDigest != predecessor || tail.DomainRevision != domainRevision || tail.EventCount != events.Count
            || tail.SourceProof != reconstructed)
            throw new InvalidOperationException("The governed stream tail is inconsistent.");
        return [.. events];
    }

    private async Task<GovernedCommitRecord> ReadRecordAsync(GovernedCommandInstallation target, string address,
        byte[] protectionKey, CancellationToken token)
    {
        byte[]? stored = (await _store.ReadAsync<byte[]>(target, address, token).ConfigureAwait(false)).Value;
        if (stored is null)
            throw new InvalidOperationException("The governed record is unavailable.");
        var record = GovernedRecordCodec.Open(stored, protectionKey, target, address);
        var audit = record.Audit;
        var receipt = record.Receipt;
        if (address != "record/" + audit.OperationIndex || audit.Tenant != target.Tenant
            || receipt.AuditDigest != GovernedRecordCodec.Digest(audit) || receipt.AuditSequence != audit.Sequence
            || receipt.FirstEventSequence != audit.FirstEventSequence || receipt.LastEventSequence != audit.LastEventSequence
            || audit.FirstEventSequence <= 0 || audit.LastEventSequence < audit.FirstEventSequence
            || receipt.DomainRevision != audit.AfterDomainRevision || audit.AfterDomainRevision <= audit.BeforeDomainRevision
            || receipt.MessageId != audit.MessageId || receipt.CorrelationId != audit.CorrelationId || receipt.CommittedAt != audit.CommittedAt
            || audit.ResultDigest != GovernedRecordCodec.Digest(receipt.Result)
            || audit.EvidenceDigest != GovernedRecordCodec.Digest(record.Evidence)
            || audit.MetadataDigest != GovernedRecordCodec.Digest(record.Metadata)
            || record.Events.Length != audit.LastEventSequence - audit.FirstEventSequence + 1
            || record.Events.Length != audit.EventDigests.Length)
            throw new InvalidOperationException("The governed audit record is inconsistent.");

        for (int i = 0; i < record.Events.Length; i++)
        {
            EventEnvelope envelope = record.Events[i];
            if (envelope.TenantId != audit.Tenant || envelope.Domain != audit.Domain || envelope.AggregateId != audit.AggregateId
                || envelope.SequenceNumber != audit.FirstEventSequence + i || envelope.Timestamp != audit.CommittedAt
                || envelope.CorrelationId != audit.CorrelationId || envelope.CausationId != audit.MessageId || envelope.UserId != audit.Actor
                || envelope.ApplicationPayloadDigest != audit.EventDigests[i]
                || envelope.ApplicationPayloadDigest != EventLogicalDigest.Compute(envelope, "json", EventLogicalDigest.HashPayload(envelope.Payload)))
                throw new InvalidOperationException("The governed event lineage is inconsistent.");
        }

        return record;
    }
}
