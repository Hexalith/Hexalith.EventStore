using System.Text;

namespace Hexalith.EventStore.DomainService.DurableTasks;

/// <summary>An owner-neutral request to verify one candidate target against a committed Durable Task's active pending step.</summary>
/// <param name="TaskId">The admitted task identifier.</param>
/// <param name="StepKey">The canonical numbered step key (<c>{taskId}/step/{number}</c>).</param>
/// <param name="AdmissionOperation">The versioned admission operation bound to the task.</param>
/// <param name="RequestSha256">The canonical lowercase SHA-256 digest of the normalized admitted request.</param>
/// <param name="TenantId">The committed tenant identifier.</param>
/// <param name="OriginalActorId">The committed original actor identifier.</param>
/// <param name="TargetDomain">The target resource domain evaluated by the host callback.</param>
/// <param name="TargetId">The single candidate target identifier evaluated by the host callback.</param>
/// <param name="Fence">The positive active lease generation.</param>
/// <param name="LeaseOwner">The EventStore-generated lease owner identifier.</param>
/// <param name="WorkerId">The authenticated worker identifier bound to the lease.</param>
/// <param name="Action">Optional opaque owner action evaluated by the host callback.</param>
/// <param name="Phase">Optional opaque workflow phase or pass identifier evaluated by the host callback.</param>
public sealed record DurableTaskTargetVerificationRequest(
    string TaskId,
    string StepKey,
    string AdmissionOperation,
    string RequestSha256,
    string TenantId,
    string OriginalActorId,
    string TargetDomain,
    string TargetId,
    long Fence,
    string LeaseOwner,
    string WorkerId,
    string? Action = null,
    string? Phase = null)
{
    private bool PrintMembers(StringBuilder builder)
    {
        builder.Append("TaskId = ");
        builder.Append(TaskId);
        builder.Append(", StepKey = ");
        builder.Append(StepKey);
        builder.Append(", AdmissionOperation = ");
        builder.Append(AdmissionOperation);
        builder.Append(", HasRequestSha256 = ");
        builder.Append(!string.IsNullOrEmpty(RequestSha256));
        builder.Append(", TenantId = ");
        builder.Append(TenantId);
        builder.Append(", OriginalActorId = ");
        builder.Append(OriginalActorId);
        builder.Append(", TargetDomain = ");
        builder.Append(TargetDomain);
        builder.Append(", TargetId = ");
        builder.Append(TargetId);
        builder.Append(", Fence = ");
        builder.Append(Fence);
        builder.Append(", HasLeaseOwner = ");
        builder.Append(!string.IsNullOrEmpty(LeaseOwner));
        builder.Append(", WorkerId = ");
        builder.Append(WorkerId);
        builder.Append(", Action = ");
        builder.Append(Action);
        builder.Append(", Phase = ");
        builder.Append(Phase);
        return true;
    }
}
