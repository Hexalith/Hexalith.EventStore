namespace Hexalith.EventStore.Server.Governed;

/// <summary>The owner-derived canonical aggregate audit entry. The digest covers this exact structure.</summary>
internal sealed record GovernedAuditEntry(string Tenant, string Domain, string AggregateId, string CommandType,
    string Contract, string Actor, string ActorType, string Origin, string MessageId, string CorrelationId,
    string OperationIndex, string Intent, long BeforeDomainRevision, long AfterDomainRevision,
    long Sequence, string PreviousDigest, DateTimeOffset CommittedAt, long FirstEventSequence,
    long LastEventSequence, string[] EventDigests, string ResultDigest, string EvidenceDigest, string MetadataDigest);
