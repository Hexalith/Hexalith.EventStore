namespace Hexalith.EventStore.Server.Projections;

/// <summary>Independently authenticated installation cut and currently authorized recovery operation.</summary>
/// <param name="Scope">Exact tenant and domain covered by the scan.</param>
/// <param name="StorageIdentity">Deployment-bound identity of the authoritative actor store.</param>
/// <param name="CoverageReceipt">Immutable receipt for a complete fenced metadata scan.</param>
/// <param name="WriterEnforcementReceipt">Independent receipt covering every source writer.</param>
/// <param name="InitialOwnerCount">Number of distinct streams at installation.</param>
/// <param name="InitialOwnersDigest">Uppercase SHA-256 of ordinal actor IDs joined by LF.</param>
/// <param name="ValidFrom">Inclusive start of current authorization.</param>
/// <param name="ValidUntil">Exclusive expiry of current authorization.</param>
/// <param name="AllowInstallation">Whether the original installation fence is still held.</param>
/// <param name="CaptureOperationId">Exact current operation, or null when capture is prohibited.</param>
public sealed record SharedProjectionCoverageGrant(SharedProjectionSourceScope Scope, string StorageIdentity,
    string CoverageReceipt, string WriterEnforcementReceipt, int InitialOwnerCount, string InitialOwnersDigest,
    DateTimeOffset ValidFrom, DateTimeOffset ValidUntil, bool AllowInstallation, string? CaptureOperationId);
