namespace Hexalith.EventStore.Operations.Models;

/// <summary>
/// Stores lightweight query and backlog metadata for one indexed dead-letter item without retaining payload bytes.
/// </summary>
/// <param name="MessageId">The message identifier matching the index slot.</param>
/// <param name="TenantId">The canonical tenant identifier, or null when unidentified.</param>
/// <param name="CapturedAtUtc">The capture timestamp.</param>
/// <param name="FirstFailureAtUtc">The first observed failure timestamp, or the capture timestamp when absent.</param>
/// <param name="State">The durable replay state.</param>
public sealed record DeadLetterIndexEntry(
    string MessageId,
    string? TenantId,
    DateTimeOffset CapturedAtUtc,
    DateTimeOffset FirstFailureAtUtc,
    DeadLetterReplayState State);
