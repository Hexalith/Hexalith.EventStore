namespace Hexalith.EventStore.Admin.Abstractions.Audit;

/// <summary>
/// Append-only state transition entry preserved inside an <see cref="AdminAuditRecord"/>.
/// </summary>
/// <param name="FromState">Previous audit state, or <see langword="null"/> for initial admission or denial.</param>
/// <param name="ToState">New audit state entered by this transition.</param>
/// <param name="OccurredAtUtc">UTC timestamp when this transition occurred.</param>
/// <param name="ReasonCode">Bounded support-safe kebab-case reason code.</param>
/// <param name="EvidenceReference">Optional bounded authoritative business evidence reference.</param>
public sealed record AdminAuditTransition(
    AdminAuditState? FromState,
    AdminAuditState ToState,
    DateTimeOffset OccurredAtUtc,
    string ReasonCode,
    string? EvidenceReference);
