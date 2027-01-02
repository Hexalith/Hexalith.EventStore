using System.Text;
using System.Text.Json.Serialization;

namespace Hexalith.EventStore.DomainService.DurableTasks;

/// <summary>The committed admission, execution progress and optional private workflow intent visible only to trusted workers.</summary>
/// <param name="Task">The admitted task with its original bindings.</param>
/// <param name="Progress">The committed lifecycle state, checkpoint and owner receipts.</param>
/// <param name="PrivateIntent">The bounded private workflow intent persisted atomically with admission, if present.</param>
public sealed record DurableTaskWorkerSnapshot(
    CommittedDurableTaskAdmission Task,
    DurableTaskProgress Progress,
    string? PrivateIntent)
{
    /// <summary>Gets the bounded opaque non-bearer delegation provenance persisted atomically with admission, when present.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? DelegationProvenance { get; init; }

    private bool PrintMembers(StringBuilder builder)
    {
        builder.Append("Task = ");
        builder.Append(Task);
        builder.Append(", Progress = ");
        builder.Append(Progress);
        builder.Append(", HasPrivateIntent = ");
        builder.Append(PrivateIntent is not null);
        builder.Append(", HasDelegationProvenance = ");
        builder.Append(DelegationProvenance is not null);
        return true;
    }
}
