using System.Text.Json;

using Hexalith.EventStore.Contracts.Commands;
using Hexalith.EventStore.Server.Events;

namespace Hexalith.EventStore.Server.Governed;

/// <summary>The sealed, immutable mutation, receipt, evidence and audit stored together.</summary>
internal sealed record GovernedCommitRecord(GovernedCommandReceipt Receipt, GovernedAuditEntry Audit,
    JsonElement Evidence, Dictionary<string, string>? Metadata, EventEnvelope[] Events);
