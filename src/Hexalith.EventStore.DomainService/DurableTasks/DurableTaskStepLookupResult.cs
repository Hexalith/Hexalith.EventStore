using System.Text;
using System.Text.Json.Serialization;

namespace Hexalith.EventStore.DomainService.DurableTasks;

/// <summary>The committed admission and step state visible to the registered owner for the current fence.</summary>
/// <param name="TenantId">The committed Tenant.</param>
/// <param name="OriginalActorId">The committed actor whose current authority the owner must independently evaluate.</param>
/// <param name="AdmissionOperation">The committed versioned admission operation.</param>
/// <param name="RequestSha256">The committed normalized request digest.</param>
/// <param name="TaskId">The committed task identifier.</param>
/// <param name="StepKey">The canonical owner step key, which the owner uses to deduplicate the effect.</param>
/// <param name="Status">The committed lifecycle state.</param>
/// <param name="Receipt">The committed owner receipt identifier for this step, if available.</param>
/// <param name="AcceptsExecution">Whether the persisted task permits execution of a pending step under the presented fence and active lease.</param>
public sealed record DurableTaskStepLookupResult(
    string TenantId,
    string OriginalActorId,
    string AdmissionOperation,
    string RequestSha256,
    string TaskId,
    string StepKey,
    [property: JsonConverter(typeof(JsonStringEnumConverter<DurableTaskStatus>))] DurableTaskStatus Status,
    string? Receipt,
    bool AcceptsExecution)
{
    /// <summary>Gets the bounded private workflow intent persisted atomically with the task admission, when present.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? PrivateIntent { get; init; }

    private bool PrintMembers(StringBuilder builder)
    {
        builder.Append("TenantId = ");
        builder.Append(TenantId);
        builder.Append(", OriginalActorId = ");
        builder.Append(OriginalActorId);
        builder.Append(", AdmissionOperation = ");
        builder.Append(AdmissionOperation);
        builder.Append(", RequestSha256 = ");
        builder.Append(RequestSha256);
        builder.Append(", TaskId = ");
        builder.Append(TaskId);
        builder.Append(", StepKey = ");
        builder.Append(StepKey);
        builder.Append(", Status = ");
        builder.Append(Status);
        builder.Append(", Receipt = ");
        builder.Append(Receipt);
        builder.Append(", AcceptsExecution = ");
        builder.Append(AcceptsExecution);
        builder.Append(", HasPrivateIntent = ");
        builder.Append(PrivateIntent is not null);
        return true;
    }
}
