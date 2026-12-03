using System.Text.Json;

namespace Hexalith.EventStore.Contracts.Commands;

/// <summary>The exact committed outcome of a governed command. A replay returns the original receipt unchanged.</summary>
/// <param name="MessageId">The first command's message identifier.</param>
/// <param name="CorrelationId">The first command's correlation identifier.</param>
/// <param name="CommittedAt">UTC chosen by the owner.</param>
/// <param name="FirstEventSequence">The first committed event sequence.</param>
/// <param name="LastEventSequence">The last committed event sequence.</param>
/// <param name="DomainRevision">The new domain concurrency revision.</param>
/// <param name="AuditSequence">The aggregate-local audit sequence.</param>
/// <param name="AuditDigest">The digest of the canonical audit entry.</param>
/// <param name="Result">The contract's validated application result.</param>
public sealed record GovernedCommandReceipt(string MessageId, string CorrelationId, DateTimeOffset CommittedAt,
    long FirstEventSequence, long LastEventSequence, long DomainRevision, long AuditSequence, string AuditDigest, JsonElement Result);
