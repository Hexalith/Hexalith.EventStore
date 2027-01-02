using System.Text;
using System.Text.Json.Serialization;

namespace Hexalith.EventStore.DomainService.DurableTasks;

/// <summary>The single compare-and-swap boundary for confirmation and task admission.</summary>
/// <param name="Scope">The authority bound to the storage key.</param>
/// <param name="Confirmation">The current or consumed artifact, if the intent requires one.</param>
/// <param name="Task">The committed task admission.</param>
/// <param name="Execution">The fenced execution state, absent on an admission that has never been leased.</param>
/// <param name="PrivateIntent">The bounded private workflow intent persisted atomically with the admission, absent when omitted.</param>
/// <param name="DelegationProvenance">The bounded opaque non-bearer delegation provenance persisted atomically with the admission, absent when omitted.</param>
internal sealed record DurableTaskAdmissionState(
    DurableTaskScope Scope,
    DurableTaskConfirmationState? Confirmation,
    CommittedDurableTaskAdmission? Task,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] DurableTaskExecutionState? Execution = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? PrivateIntent = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? DelegationProvenance = null)
{
    private bool PrintMembers(StringBuilder builder)
    {
        builder.Append("Scope = ");
        builder.Append(Scope);
        builder.Append(", Confirmation = ");
        builder.Append(Confirmation);
        builder.Append(", Task = ");
        builder.Append(Task);
        builder.Append(", Execution = ");
        builder.Append(Execution);
        builder.Append(", HasPrivateIntent = ");
        builder.Append(PrivateIntent is not null);
        builder.Append(", HasDelegationProvenance = ");
        builder.Append(DelegationProvenance is not null);
        return true;
    }
}
