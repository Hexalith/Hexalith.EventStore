using System.Text;

namespace Hexalith.EventStore.DomainService.DurableTasks;

/// <summary>Authoritative, trusted-host-only context supplied in-process to a local single-target membership callback.</summary>
/// <param name="Task">The verified committed Durable Task admission.</param>
/// <param name="PrivateIntent">The bounded private workflow intent persisted atomically with admission, supplied only in trusted host memory.</param>
/// <param name="DelegationProvenance">The bounded non-bearer delegation provenance persisted atomically with admission, supplied only in trusted host memory.</param>
/// <param name="Progress">The authoritative committed task progress (checkpoint and prior receipts).</param>
/// <param name="StepNumber">The parsed canonical one-based pending step number.</param>
/// <param name="StepKey">The canonical step key.</param>
/// <param name="Fence">The verified active lease generation.</param>
/// <param name="LeaseOwner">The verified EventStore-generated lease owner identifier.</param>
/// <param name="WorkerId">The verified authenticated worker identifier bound to the lease.</param>
/// <param name="LeaseExpiresAt">The authoritative exclusive UTC lease expiry.</param>
/// <param name="TargetDomain">The single candidate target domain.</param>
/// <param name="TargetId">The single candidate target identifier.</param>
/// <param name="Action">The optional opaque owner action from the verification request.</param>
/// <param name="Phase">The optional opaque workflow phase or pass identifier from the verification request.</param>
/// <remarks>Callbacks receiving this context must perform local validation only (no recursive owner calls) and must never serialize or return <see cref="PrivateIntent"/>, <see cref="DelegationProvenance"/>, <see cref="LeaseOwner"/>, or prior receipts.</remarks>
public sealed record DurableTaskTargetVerificationContext(
    CommittedDurableTaskAdmission Task,
    string? PrivateIntent,
    string? DelegationProvenance,
    DurableTaskProgress Progress,
    int StepNumber,
    string StepKey,
    long Fence,
    string LeaseOwner,
    string WorkerId,
    DateTimeOffset LeaseExpiresAt,
    string TargetDomain,
    string TargetId,
    string? Action,
    string? Phase)
{
    private bool PrintMembers(StringBuilder builder)
    {
        builder.Append("Task = ");
        builder.Append(Task);
        builder.Append(", HasPrivateIntent = ");
        builder.Append(PrivateIntent is not null);
        builder.Append(", HasDelegationProvenance = ");
        builder.Append(DelegationProvenance is not null);
        builder.Append(", Progress = ");
        builder.Append(Progress);
        builder.Append(", StepNumber = ");
        builder.Append(StepNumber);
        builder.Append(", StepKey = ");
        builder.Append(StepKey);
        builder.Append(", Fence = ");
        builder.Append(Fence);
        builder.Append(", HasLeaseOwner = ");
        builder.Append(!string.IsNullOrEmpty(LeaseOwner));
        builder.Append(", WorkerId = ");
        builder.Append(WorkerId);
        builder.Append(", LeaseExpiresAt = ");
        builder.Append(LeaseExpiresAt);
        builder.Append(", TargetDomain = ");
        builder.Append(TargetDomain);
        builder.Append(", TargetId = ");
        builder.Append(TargetId);
        builder.Append(", Action = ");
        builder.Append(Action);
        builder.Append(", Phase = ");
        builder.Append(Phase);
        return true;
    }
}
