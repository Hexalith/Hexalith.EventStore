using Hexalith.EventStore.Admin.Abstractions.Audit;

namespace Hexalith.EventStore.Admin.Server.Audit;

/// <summary>
/// Result of conditionally advancing a durable Admin audit record under ETag optimistic concurrency.
/// </summary>
/// <param name="Committed"><see langword="true"/> when this caller won the CAS update and read back the new state; <see langword="false"/> when another writer advanced the record first.</param>
/// <param name="Record">The read-back-proven latest persisted audit record.</param>
/// <param name="ETag">The latest persisted ETag.</param>
internal sealed record AdminAuditTransitionOutcome(
    bool Committed,
    AdminAuditRecord Record,
    string ETag);
