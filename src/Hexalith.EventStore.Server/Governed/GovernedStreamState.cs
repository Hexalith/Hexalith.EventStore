using Hexalith.EventStore.Server.Events;

namespace Hexalith.EventStore.Server.Governed;

/// <summary>The authoritative stream tail and aggregate-local audit high water.</summary>
internal sealed record GovernedStreamState(long EventCount, long DomainRevision, long AuditSequence,
    string AuditDigest, SourceProof? SourceProof, string[] Records, long SealedBytes, bool Erased);
